// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Diagnostics;
using System.Reflection;
using MauiNt.Platform.DBus;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.AtSpi;

/// <summary>
/// The AT-SPI2 bridge (Linux desktop accessibility, docs/ACCESSIBILITY.md), ported from WPF NT's: puts the drawn
/// scene's accessibility tree on the accessibility bus, where Orca and other assistive technologies read it.
/// </summary>
/// <remarks>
/// <para>
/// The bridge asks the session bus for the accessibility bus (<c>org.a11y.Bus.GetAddress</c>, or
/// <c>AT_SPI_BUS_ADDRESS</c>), connects with the platform layer's D-Bus client and embeds its application object in the
/// registry's desktop. Each window and each node of its tree (<see cref="MgSemanticNode"/>) is an object at
/// <c>/org/a11y/atspi/accessible/&lt;id&gt;</c>.
/// </para>
/// <para>
/// The UI thread takes <see cref="AccessibilitySnapshot"/>s; the D-Bus thread answers from the latest one and asks for
/// a new one when the scene changed since. Actions and edits are queued to the UI thread. While an assistive technology
/// listens for events, the windows' <see cref="MgSemanticsMonitor"/>s report changes, and the differences between two
/// snapshots are sent as events.
/// </para>
/// </remarks>
internal sealed partial class AtSpiBridge : IDisposable
{
	internal const string RootPath = "/org/a11y/atspi/accessible/root";
	internal const string NodePrefix = "/org/a11y/atspi/accessible/";
	internal const string NullPath = "/org/a11y/atspi/null";
	internal const string CachePath = "/org/a11y/atspi/cache";
	const string RegistryName = "org.a11y.atspi.Registry";

	static readonly TimeSpan UiTimeout = TimeSpan.FromSeconds(2);
	static readonly bool s_trace = Environment.GetEnvironmentVariable("MAUINT_ACCESSIBILITY_TRACE") is { Length: > 0 };

	readonly MgMauiApplication _application;
	readonly IDispatcher _dispatcher;
	readonly List<AccessibleWindow> _windows = [];
	readonly string _applicationName = Assembly.GetEntryAssembly()?.GetName().Name ?? AppDomain.CurrentDomain.FriendlyName;
	AccessibilitySnapshot? _snapshot;
	AccessibilitySnapshot? _reported;   // what the events sent so far told (UI thread)
	long _builtAt;
	volatile bool _stale = true;
	volatile bool _disposed;
	bool _rebuildScheduled;
	DBusConnection? _bus;
	object?[] _desktop = NullRef;
	int _eventListeners;
	int _applicationId;

	/// <summary>Creates the bridge (UI thread).</summary>
	public AtSpiBridge(MgMauiApplication application, IDispatcher dispatcher)
	{
		_application = application;
		_dispatcher = dispatcher;
		application.WindowsChanged += OnWindowsChanged;
	}

	bool EventsWanted => !_disposed && _bus is { IsConnected: true } && Volatile.Read(ref _eventListeners) > 0;

	/// <summary>Finds the accessibility bus and connects in the background: the application doesn't wait for it.</summary>
	public void Start() => _ = Task.Run(async () =>
	{
		try
		{
			if (await FindAccessibilityBusAsync().ConfigureAwait(false) is { Length: > 0 } address)
				await ConnectAsync(address).ConfigureAwait(false);
			else
				Trace("no accessibility bus");
		}
		catch (Exception ex)
		{
			// No accessibility bus, or no registry: the application runs without the bridge.
			Trace("not connected: " + ex.Message);
		}
	});

	static async Task<string?> FindAccessibilityBusAsync()
	{
		if (Environment.GetEnvironmentVariable("AT_SPI_BUS_ADDRESS") is { Length: > 0 } address)
			return address;
		var session = Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS");
		if (string.IsNullOrEmpty(session) && Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } runtime
			&& File.Exists(Path.Combine(runtime, "bus")))
			session = "unix:path=" + Path.Combine(runtime, "bus");
		if (string.IsNullOrEmpty(session))
			return null;

		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
		using var connection = await DBusConnection.ConnectAsync(session, timeout.Token).ConfigureAwait(false);
		var reply = await connection.CallAsync(DBusMessage.MethodCall("org.a11y.Bus", "/org/a11y/bus", "org.a11y.Bus", "GetAddress"), timeout.Token).ConfigureAwait(false);
		return reply.Values[0] as string;
	}

	/// <summary>Connects to an accessibility bus and registers the application with its registry.</summary>
	async Task ConnectAsync(string address)
	{
		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
		var bus = await DBusConnection.ConnectAsync(address, timeout.Token).ConfigureAwait(false);
		bus.MethodCallHandler = HandleCall;
		bus.SignalReceived += OnSignal;
		bus.Closed += _ => Trace("accessibility bus closed");
		_bus = bus;
		if (_disposed)
		{
			bus.Dispose();
			return;
		}
		Trace("connected as " + bus.UniqueName);

		await bus.CallBusAsync("AddMatch", "s", $"type='signal',interface='{RegistryName}'").ConfigureAwait(false);
		var embedded = await bus.CallAsync(
			DBusMessage.MethodCall(RegistryName, RootPath, "org.a11y.atspi.Socket", "Embed", "(so)", new object?[] { RootRef }),
			timeout.Token).ConfigureAwait(false);
		if (embedded.Values is [object?[] desktop, ..])
			_desktop = desktop;

		try
		{
			var events = await bus.CallAsync(
				DBusMessage.MethodCall(RegistryName, "/org/a11y/atspi/registry", RegistryName, "GetRegisteredEvents"),
				timeout.Token).ConfigureAwait(false);
			if (events.Values is [ICollection list, ..])
				Interlocked.Add(ref _eventListeners, list.Count);
		}
		catch (DBusException ex)
		{
			// An older registry: assume a listener.
			Trace("GetRegisteredEvents: " + ex.Message);
			Interlocked.Increment(ref _eventListeners);
		}
		OnListenersChanged();
	}

	void OnSignal(DBusMessage signal)
	{
		if (signal.Interface != RegistryName)
			return;
		if (signal.Member == "EventListenerRegistered")
			Interlocked.Increment(ref _eventListeners);
		else if (signal.Member == "EventListenerDeregistered")
			Interlocked.Decrement(ref _eventListeners);
		else
			return;
		OnListenersChanged();
	}

	void OnListenersChanged() => _dispatcher.Dispatch(() =>
	{
		foreach (var window in _windows)
			window.Monitor.IsActive = EventsWanted;
		ScheduleRebuild();
	});

	static void Trace(string message)
	{
		if (s_trace)
			Console.Error.WriteLine("MAUI NT AT-SPI: " + message);
	}

	// ── UI thread: snapshots ────────────────────────────────────────────────

	void OnWindowsChanged(object? sender, EventArgs e) => ScheduleRebuild();

	/// <summary>
	/// Something the scenes don't report changed (a window, its title): the snapshot is stale, and with event listeners
	/// a new one is taken soon.
	/// </summary>
	void ScheduleRebuild()
	{
		_stale = true;
		if (_rebuildScheduled || !EventsWanted)
			return;
		_rebuildScheduled = true;
		_dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(50), () =>
		{
			_rebuildScheduled = false;
			Rebuild();
		});
	}

	/// <summary>Follows the application's windows as they open and close.</summary>
	void UpdateWindows()
	{
		var open = _application.Windows
			.Select(w => (Window: w, Root: w.Handler?.PlatformView as MgRoot))
			.Where(w => w.Root is not null)
			.ToList();
		foreach (var closed in _windows.Where(w => open.All(o => o.Root != w.Root)).ToList())
		{
			_windows.Remove(closed);
			closed.Dispose();
		}
		foreach (var (window, root) in open.Where(o => _windows.All(w => w.Root != o.Root)))
		{
			var added = new AccessibleWindow(window, root!, ScheduleRebuild);
			added.Monitor.Changed += OnTreeChanged;
			added.Monitor.Requested += OnRequested;
			added.Monitor.IsActive = EventsWanted;
			_windows.Add(added);
		}
	}

	/// <summary>Takes a new snapshot (UI thread) and sends the differences as events.</summary>
	AccessibilitySnapshot Rebuild()
	{
		if (_disposed)
			return AccessibilitySnapshot.Empty;
		_stale = false;
		UpdateWindows();
		var snapshot = SnapshotBuilder.Build(_windows, _application.ActiveWindow);
		Volatile.Write(ref _snapshot, snapshot);
		Volatile.Write(ref _builtAt, Stopwatch.GetTimestamp());
		if (EventsWanted)
		{
			// The first time, every window is news: a screen reader learns which one is active from its events.
			EmitDifferences(_reported ?? AccessibilitySnapshot.Empty, snapshot);
			_reported = snapshot;
		}
		else
			_reported = null;
		return snapshot;
	}

	void OnTreeChanged(object? sender, MgSemanticChanges changes)
	{
		var snapshot = Rebuild();
		foreach (var change in changes.Nodes.Where(c => c.Kind.HasFlag(MgSemanticChangeKind.LiveRegion)))
		{
			var text = string.Join(", ", new[] { change.Node.Label, change.Node.Value }.Where(t => !string.IsNullOrEmpty(t)));
			if (snapshot.Get(SnapshotBuilder.NodeId(change.Node.Id)) is { } node && text.Length > 0)
				Announce(node.Id, text, change.Node.LiveSetting);
		}
	}

	/// <summary>SemanticScreenReader.Announce. (AT-SPI has no way to move a screen reader's cursor: that stays unhandled.)</summary>
	void OnRequested(object? sender, MgSemanticRequest request)
	{
		if (request is not { Kind: MgSemanticRequestKind.Announce, Text: { Length: > 0 } text } || !EventsWanted
			|| _windows.Find(w => w.Monitor == sender) is not { } window)
			return;
		Announce(window.Id, text, request.Politeness);
		request.Handled = true;
	}

	// ── The D-Bus thread ────────────────────────────────────────────────────

	/// <summary>The current snapshot: a new one when the scene changed since the last (or it is half a second old: a window that moved).</summary>
	AccessibilitySnapshot Current()
	{
		var snapshot = Volatile.Read(ref _snapshot);
		if (snapshot is not null && !_stale && !snapshot.Windows.Any(id => snapshot.Nodes[id].Window.IsStale)
			&& Stopwatch.GetElapsedTime(Volatile.Read(ref _builtAt)).TotalMilliseconds < 500)
			return snapshot;
		return OnUiThread(Rebuild, snapshot ?? AccessibilitySnapshot.Empty);
	}

	/// <summary>Runs a function on the UI thread and waits for it; <paramref name="fallback"/> when the UI thread is busy too long, or ends.</summary>
	T OnUiThread<T>(Func<T> function, T fallback)
	{
		var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
		_dispatcher.Dispatch(() =>
		{
			try
			{
				result.TrySetResult(function());
			}
			catch (Exception ex)
			{
				MgDiagnostics.ReportUnhandled("accessibility", ex);
				result.TrySetResult(fallback);
			}
		});
		return result.Task.Wait(UiTimeout) ? result.Task.Result : fallback;
	}

	/// <summary>Queues an action to the UI thread; the tree is read again after it.</summary>
	void Post(AccessibleNode node, Action action)
	{
		_stale = true;
		_dispatcher.Dispatch(() =>
		{
			action();
			_stale = true;
			node.Window.Monitor.Invalidate();
		});
	}

	public void Dispose()
	{
		if (_disposed)
			return;
		_disposed = true;
		_application.WindowsChanged -= OnWindowsChanged;
		foreach (var window in _windows)
			window.Dispose();
		_windows.Clear();
		_bus?.Dispose();
	}
}
