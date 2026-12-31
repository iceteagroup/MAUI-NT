// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Diagnostics;
using MauiNt.Platform.Windowing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility;

/// <summary>
/// What the bridges share (AT-SPI, UI Automation, NSAccessibility, Android, iOS): the application's windows, their latest <see cref="AccessibilitySnapshot"/>,
/// and how the platform's threads reach the UI thread.
/// </summary>
/// <remarks>
/// The UI thread takes snapshots; the platform's threads answer from the latest one and ask for a new one when the scene
/// changed since. Actions and edits are queued to the UI thread. While an assistive technology listens for events, the
/// windows' <see cref="MgSemanticsMonitor"/>s report changes, and <see cref="Report"/> gets the snapshots to compare.
/// </remarks>
internal abstract class AccessibilityBridge : IDisposable
{
	static readonly TimeSpan UiTimeout = TimeSpan.FromSeconds(2);
	static readonly bool s_trace = Environment.GetEnvironmentVariable("MAUINT_ACCESSIBILITY_TRACE") is { Length: > 0 };

	readonly MgMauiApplication _application;
	readonly IDispatcher _dispatcher;
	readonly List<AccessibleWindow> _windows = [];
	AccessibilitySnapshot? _snapshot;
	AccessibilitySnapshot? _reported;   // what the events sent so far told (UI thread)
	long _builtAt;
	volatile bool _stale = true;
	volatile bool _disposed;
	bool _rebuildScheduled;
	bool _building;

	/// <summary>Creates the bridge (UI thread).</summary>
	protected AccessibilityBridge(MgMauiApplication application, IDispatcher dispatcher)
	{
		_application = application;
		_dispatcher = dispatcher;
		application.WindowsChanged += OnWindowsChanged;
	}

	internal MgMauiApplication Application => _application;

	protected bool IsDisposed => _disposed;

	/// <summary>The application's windows as of the last snapshot (UI thread).</summary>
	protected IReadOnlyList<AccessibleWindow> OpenWindows => _windows;

	/// <summary>An assistive technology listens for events (any thread).</summary>
	protected abstract bool EventsWanted { get; }

	/// <summary>How the windows' trees are read.</summary>
	protected virtual MgSemanticsOptions Options => MgSemanticsOptions.Flat;

	/// <summary>The window whose content a platform window shows, as of the last snapshot (UI thread).</summary>
	protected AccessibleWindow? WindowOf(IPlatformWindowClient client) => _windows.Find(w => ReferenceEquals(w.Root.Host, client.Content));

	/// <summary>A window is gone (UI thread).</summary>
	protected virtual void OnWindowClosed(AccessibleWindow window)
	{
	}

	/// <summary>Sends the differences between two snapshots as events (UI thread).</summary>
	protected abstract void Report(AccessibilitySnapshot before, AccessibilitySnapshot after);

	/// <summary>Has a text spoken, as said by a node (UI thread).</summary>
	protected abstract void Announce(string id, string text, MgLiveSetting politeness);

	/// <summary>The label or value of a live region changed (UI thread).</summary>
	protected virtual void ReportLiveRegion(AccessibleNode node, string text, MgLiveSetting politeness) => Announce(node.Id, text, politeness);

	/// <summary>A dialog or modal page opened or closed (UI thread), before the snapshot with it is reported.</summary>
	protected virtual void OnScreenChanged(AccessibleWindow window, MgScreenChange change)
	{
	}

	/// <summary>Moves the screen reader's cursor to a node (UI thread); false where the platform has no way to.</summary>
	protected virtual bool MoveCursor(AccessibleNode node) => false;

	/// <summary>Listeners came or went: the scenes' changes are followed while there are any (any thread).</summary>
	protected void OnListenersChanged() => _dispatcher.Dispatch(() =>
	{
		foreach (var window in _windows)
			window.Monitor.IsActive = EventsWanted;
		ScheduleRebuild();
	});

	// ── UI thread: snapshots ────────────────────────────────────────────────

	void OnWindowsChanged(object? sender, EventArgs e) => ScheduleRebuild();

	/// <summary>
	/// Something the scenes don't report changed (a window, its title): the snapshot is stale, and with event listeners
	/// a new one is taken soon.
	/// </summary>
	protected void ScheduleRebuild()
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
			OnWindowClosed(closed);
		}
		foreach (var (window, root) in open.Where(o => _windows.All(w => w.Root != o.Root)))
		{
			var added = new AccessibleWindow(window, root!, Options, ScheduleRebuild);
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
		// Reading the tree lays the scene out, and that can ask for the tree again.
		if (_building)
			return _snapshot ?? AccessibilitySnapshot.Empty;
		_building = true;
		AccessibilitySnapshot snapshot;
		try
		{
			_stale = false;
			UpdateWindows();
			snapshot = SnapshotBuilder.Build(_windows, _application.ActiveWindow);
		}
		finally
		{
			_building = false;
		}
		Volatile.Write(ref _snapshot, snapshot);
		Volatile.Write(ref _builtAt, Stopwatch.GetTimestamp());
		if (EventsWanted)
		{
			// The first time, every window is news: a screen reader learns which one is active from its events.
			Report(_reported ?? AccessibilitySnapshot.Empty, snapshot);
			_reported = snapshot;
		}
		else
			_reported = null;
		return snapshot;
	}

	void OnTreeChanged(object? sender, MgSemanticChanges changes)
	{
		if (changes.Screen is { } screen && _windows.Find(w => w.Monitor == sender) is { } window)
			OnScreenChanged(window, screen);
		var snapshot = Rebuild();
		foreach (var change in changes.Nodes.Where(c => c.Kind.HasFlag(MgSemanticChangeKind.LiveRegion)))
		{
			var text = string.Join(", ", new[] { change.Node.Label, change.Node.Value }.Where(t => !string.IsNullOrEmpty(t)));
			if (snapshot.Get(SnapshotBuilder.NodeId(change.Node.Id)) is { } node && text.Length > 0)
				ReportLiveRegion(node, text, change.Node.LiveSetting);
		}
	}

	/// <summary>SemanticScreenReader.Announce and SetSemanticFocus. (The desktop platforms have no way to move a screen reader's cursor: that stays unhandled.)</summary>
	void OnRequested(object? sender, MgSemanticRequest request)
	{
		if (request is { Kind: MgSemanticRequestKind.MoveAccessibilityFocus, Node: { } target })
		{
			if (EventsWanted && Rebuild().Get(SnapshotBuilder.NodeId(target.Id)) is { } node)
				request.Handled = MoveCursor(node);
			return;
		}
		if (request is not { Kind: MgSemanticRequestKind.Announce, Text: { Length: > 0 } text } || !EventsWanted
			|| _windows.Find(w => w.Monitor == sender) is not { } window)
			return;
		Announce(window.Id, text, request.Politeness);
		request.Handled = true;
	}

	// ── The platform's threads ────────────────────────────────────────────────────

	/// <summary>The current snapshot: a new one when the scene changed since the last (or it is half a second old: a window that moved).</summary>
	internal AccessibilitySnapshot Current()
	{
		var snapshot = Volatile.Read(ref _snapshot);
		if (snapshot is not null && !_stale && !snapshot.Windows.Any(id => snapshot.Nodes[id].Window.IsStale)
			&& Stopwatch.GetElapsedTime(Volatile.Read(ref _builtAt)).TotalMilliseconds < 500)
			return snapshot;
		return OnUiThread(Rebuild, snapshot ?? AccessibilitySnapshot.Empty);
	}

	/// <summary>The latest snapshot, which may be behind the scene; the first one is waited for.</summary>
	internal AccessibilitySnapshot Latest() => Volatile.Read(ref _snapshot) ?? Current();

	/// <summary>Runs a function on the UI thread and waits for it; <paramref name="fallback"/> when the UI thread is busy too long, or ends.</summary>
	internal T OnUiThread<T>(Func<T> function, T fallback, TimeSpan? timeout = null)
	{
		if (!_dispatcher.IsDispatchRequired)
			return function();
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
		return result.Task.Wait(timeout ?? UiTimeout) ? result.Task.Result : fallback;
	}

	/// <summary>Queues an action to the UI thread; the tree is read again after it.</summary>
	internal void Post(AccessibleNode node, Action action)
	{
		_stale = true;
		_dispatcher.Dispatch(() =>
		{
			action();
			_stale = true;
			node.Window.Monitor.Invalidate();
		});
	}

	// ── What clients ask of nodes ───────────────────────────────────────────

	/// <summary>The deepest node at a point below (or at) <paramref name="node"/>, the last drawn one first.</summary>
	internal static AccessibleNode? HitTest(AccessibilitySnapshot snapshot, AccessibleNode node, Point point)
	{
		if (!node.IsShown || !node.Bounds.Contains(point))
			return null;
		return node.Children.AsEnumerable().Reverse().Select(id => HitTest(snapshot, snapshot.Nodes[id], point)).FirstOrDefault(n => n is not null) ?? node;
	}

	internal static void Perform(AccessibleNode node, MgSemanticAction action) => MgAccessibility.Perform(node.Window.Root, node.Item!.Id, action);

	/// <summary>Queues an action (not for windows).</summary>
	internal bool Do(AccessibleNode node, MgSemanticAction action)
	{
		Post(node, () => Perform(node, action));
		return true;
	}

	/// <summary>The view's text services (UI thread), when it shows the text the snapshot has.</summary>
	internal static IMgSemanticText? Services(AccessibleNode node, string text)
		=> MgAccessibility.Text(node.Window.Root, node.Item!.Id) is { } services && services.SemanticTextValue == text ? services : null;

	/// <summary>The unit of text around an index. Lines are the ones laid out, which the UI thread knows.</summary>
	internal (int Start, int End) Boundary(AccessibleNode node, string text, int index, MgTextGranularity unit)
	{
		var plain = MgTextNavigation.Boundary(text, index, unit);
		return unit == MgTextGranularity.Line ? OnUiThread(() => Services(node, text)?.GetBoundary(index, unit) ?? plain, plain) : plain;
	}

	/// <summary>A rectangle of a window's scene on the screen, in device pixels (UI thread).</summary>
	internal static Rect ToScreen(AccessibleNode node, Rect bounds)
	{
		var host = node.Window.Root.Host;
		var origin = host is IMgPositionedWindowHost positioned ? positioned.WindowFrame.Location : Point.Zero;
		return new Rect((bounds.X + origin.X) * host.Scale, (bounds.Y + origin.Y) * host.Scale, bounds.Width * host.Scale, bounds.Height * host.Scale);
	}

	/// <summary>The index in the node's text nearest a point of the screen, or -1.</summary>
	internal int OffsetAtPoint(AccessibilitySnapshot snapshot, AccessibleNode node, string text, Point screen)
	{
		if (!node.Bounds.Contains(screen))
			return -1;
		var window = snapshot.Nodes[node.Window.Id].Bounds;
		return OnUiThread(() =>
		{
			var scale = node.Window.Root.Host.Scale;
			return Services(node, text)?.GetOffsetAtPoint(new Point((screen.X - window.X) / scale, (screen.Y - window.Y) / scale)) ?? -1;
		}, -1);
	}

	internal static void SetSelection(AccessibleNode node, int start, int end) => MgAccessibility.SetSelection(node.Window.Root, node.Item!.Id, start, end - start);

	internal static List<AccessibleNode> SelectedChildren(AccessibilitySnapshot snapshot, AccessibleNode node)
		=> node.Children.Select(id => snapshot.Nodes[id]).Where(n => n.Item!.Selected == true).ToList();

	/// <summary>A grid's cell at a row and column. Only the cells that are realized are in the tree.</summary>
	internal static AccessibleNode? CellAt(AccessibilitySnapshot snapshot, AccessibleNode grid, int row, int column)
		=> grid.Children.Select(id => snapshot.Nodes[id]).FirstOrDefault(n => n.Cell is { } c && c.Row == row && c.Column == column);

	/// <summary>
	/// Selects or deselects an item of a container: activating it selects it, and where several can be selected, activating
	/// it again takes it out. False when it can't be done.
	/// </summary>
	internal bool Select(AccessibleNode container, AccessibleNode? child, bool select)
	{
		if (child?.Item is not { Selected: { } isSelected, Enabled: true })
			return false;
		return isSelected == select || ((select || container.IsMultipleSelection) && Do(child, MgSemanticAction.Activate));
	}

	protected static void Trace(string bridge, string message)
	{
		if (s_trace)
			Console.Error.WriteLine($"MAUI NT {bridge}: {message}");
	}

	public void Dispose()
	{
		if (!_disposed)
			Dispose(true);
	}

	protected virtual void Dispose(bool disposing)
	{
		_disposed = true;
		_application.WindowsChanged -= OnWindowsChanged;
		foreach (var window in _windows)
			window.Dispose();
		_windows.Clear();
	}
}
