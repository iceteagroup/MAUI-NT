// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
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
/// </remarks>
internal sealed partial class AtSpiBridge(MgMauiApplication application, IDispatcher dispatcher) : AccessibilityBridge(application, dispatcher)
{
	internal const string RootPath = "/org/a11y/atspi/accessible/root";
	internal const string NodePrefix = "/org/a11y/atspi/accessible/";
	internal const string NullPath = "/org/a11y/atspi/null";
	internal const string CachePath = "/org/a11y/atspi/cache";
	const string RegistryName = "org.a11y.atspi.Registry";

	readonly string _applicationName = Assembly.GetEntryAssembly()?.GetName().Name ?? AppDomain.CurrentDomain.FriendlyName;
	DBusConnection? _bus;
	object?[] _desktop = NullRef;
	int _eventListeners;
	int _applicationId;

	protected override bool EventsWanted => !IsDisposed && _bus is { IsConnected: true } && Volatile.Read(ref _eventListeners) > 0;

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
		if (IsDisposed)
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

	static void Trace(string message) => Trace("AT-SPI", message);

	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		_bus?.Dispose();
	}
}
