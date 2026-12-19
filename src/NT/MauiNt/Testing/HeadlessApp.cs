// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.ExceptionServices;
using MauiNt.Mcp;
using MauiNt.Platform;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform.MauiGraphics;
using MauiWindow = Microsoft.Maui.Controls.Window;

namespace MauiNt.Testing;

/// <summary>
/// MAUI NT: runs an app on the headless platform for UI tests, in any test framework: no display, no window manager, the
/// same pixels on every machine. Input goes through the window as a desktop delivers it, so hit testing, gestures,
/// commands, focus, bindings and drawing run as for a user.
/// </summary>
/// <remarks>
/// MAUI starts once per process: the first <see cref="Start(Func{MauiApp})"/> starts the app (its first window too) on
/// the calling thread, which is the UI thread from then on; later calls on that thread join it. Disposing an instance
/// closes the windows it opened with <see cref="Show(Page)"/>; the app keeps running for the next test. Run the UI tests
/// of an assembly one after the other, on one thread (xUnit: <c>[assembly: CollectionBehavior(DisableTestParallelization
/// = true)]</c>). An exception a handler throws on the UI thread is thrown again by the call that ran it
/// (<see cref="Click(VisualElement)"/>, <see cref="DoEvents"/>...), so the test fails with it.
/// </remarks>
/// <example>
/// <code>
/// using var app = HeadlessApp.Start(MauiProgram.CreateMauiApp);
/// app.Type("NameEntry", "Linus");
/// app.Click("OkButton");
/// Assert.Equal("Hello, Linus", app.Find&lt;Label&gt;("Status").Text);
/// File.WriteAllBytes("main.png", app.Screenshot());
/// </code>
/// </example>
public sealed class HeadlessApp : IDisposable
{
	static NtMauiApplication? s_application;
	static int s_thread;

	readonly List<MauiWindow> _opened = [];
	ExceptionDispatchInfo? _exception;
	bool _disposed;

	HeadlessApp()
	{
		MgDiagnostics.UnhandledException += OnUnhandledException;
	}

	/// <summary>The MAUI application.</summary>
	public Application Application => (Application)(Application.Current ?? throw new InvalidOperationException("The app has no Application."));

	/// <summary>The shown windows, oldest first.</summary>
	public IReadOnlyList<MauiWindow> Windows => [.. McpEngine.Hosts().Select(h => h.Root!.VirtualWindow).OfType<MauiWindow>()];

	/// <summary>
	/// Starts the app <paramref name="createMauiApp"/> builds (<c>MauiProgram.CreateMauiApp</c>) on the headless platform
	/// and waits for its first window; or, when it runs already, joins it.
	/// </summary>
	/// <param name="createMauiApp">Builds the app; used by the first call of the process only.</param>
	/// <param name="timeout">How long to wait for the first window (default 30 seconds).</param>
	/// <exception cref="InvalidOperationException">Another platform is in use, the app runs on another thread, or it did not start.</exception>
	public static HeadlessApp Start(Func<MauiApp> createMauiApp, TimeSpan? timeout = null)
	{
		ArgumentNullException.ThrowIfNull(createMauiApp);
		if (s_application is null)
		{
			Environment.SetEnvironmentVariable("MAUINT_PLATFORM", "headless");
			if (PlatformServices.Current is not MauiNt.Platform.Headless.HeadlessPlatform)
				throw new InvalidOperationException($"The {PlatformServices.Current.Name} platform is in use: start the HeadlessApp before anything else of MAUI NT.");
			s_thread = Environment.CurrentManagedThreadId;
			s_application = NtMauiApplication.StartPumped(createMauiApp, out _);
			var app = new HeadlessApp();
			app.Pump(() => s_application.Launched && (s_application.LaunchFailure is not null || s_application.WindowHosts.Count > 0), timeout ?? TimeSpan.FromSeconds(30), "the first window");
			if (s_application.LaunchFailure is { } failure)
				throw new InvalidOperationException($"The app did not start: {failure.Message}", failure);
			app.DoEvents();
			return app;
		}

		if (Environment.CurrentManagedThreadId != s_thread)
			throw new InvalidOperationException("The app runs on another thread: run every UI test on the thread that started it.");
		return new HeadlessApp();
	}

	/// <summary>Opens a window with <paramref name="page"/>, lays it out and draws it; closed when this instance is disposed.</summary>
	public MauiWindow Show(Page page)
	{
		ArgumentNullException.ThrowIfNull(page);
		ThrowIfDisposed();
		var window = new MauiWindow(page);
		_opened.Add(window);
		Application.OpenWindow(window);
		Pump(() => Windows.Contains(window), TimeSpan.FromSeconds(10), "the window");
		DoEvents();
		return window;
	}

	/// <summary>Runs pending work: input, layout, bindings, dispatched actions, timers due, drawing.</summary>
	public void DoEvents()
	{
		ThrowIfDisposed();
		for (var i = 0; i < 3; i++)
		{
			var done = false;
			Loop.Post(() => done = true);
			Loop.RunUntil(() => done);
		}
		ThrowPending();
	}

	/// <summary>
	/// Runs pending work until <paramref name="condition"/> is true (an async load finished, a timer fired), for at most
	/// <paramref name="timeout"/> (default 5 seconds).
	/// </summary>
	/// <exception cref="TimeoutException">The condition stayed false.</exception>
	public void WaitUntil(Func<bool> condition, TimeSpan? timeout = null)
	{
		ArgumentNullException.ThrowIfNull(condition);
		ThrowIfDisposed();
		Pump(condition, timeout ?? TimeSpan.FromSeconds(5), "the condition");
	}

	/// <summary>An element of a shown window by its x:Name or AutomationId (the newest window first).</summary>
	/// <exception cref="InvalidOperationException">No shown window has such an element.</exception>
	public VisualElement Find(string name) => Find<VisualElement>(name);

	/// <summary>An element of type <typeparamref name="T"/> of a shown window by its x:Name or AutomationId.</summary>
	/// <exception cref="InvalidOperationException">No shown window has such an element.</exception>
	public T Find<T>(string name) where T : Element
	{
		ArgumentException.ThrowIfNullOrEmpty(name);
		ThrowIfDisposed();
		foreach (var window in Windows.Reverse())
		{
			if (McpEngine.DescendantsAndSelf(window).OfType<T>().FirstOrDefault(e => e.StyleId == name || e.AutomationId == name) is { } found)
				return found;
		}
		throw new InvalidOperationException($"No shown window has a {typeof(T).Name} named '{name}'.");
	}

	/// <summary>Clicks (taps) the middle of an element, or the point <paramref name="x"/>, <paramref name="y"/> of it.</summary>
	public void Click(VisualElement element, double? x = null, double? y = null)
	{
		ArgumentNullException.ThrowIfNull(element);
		Input(() => McpInput.Click(McpInput.At(element, x, y)));
	}

	/// <summary>Clicks (taps) the middle of an element.</summary>
	public void Click(VisualElement element) => Click(element, null, null);

	/// <summary>Clicks (taps) the middle of the element named <paramref name="name"/>.</summary>
	public void Click(string name) => Click(Find(name));

	/// <summary>Double-clicks the middle of an element.</summary>
	public void DoubleClick(VisualElement element)
	{
		ArgumentNullException.ThrowIfNull(element);
		Input(() => McpInput.DoubleClick(McpInput.At(element)));
	}

	/// <summary>Focuses an element and types <paramref name="text"/> into it, a key at a time (\n is Enter, \t is Tab).</summary>
	public void Type(VisualElement element, string text)
	{
		ArgumentNullException.ThrowIfNull(element);
		ArgumentNullException.ThrowIfNull(text);
		Input(() =>
		{
			var point = McpInput.At(element);
			element.Focus();
			McpInput.Type(point.Host, text);
		});
	}

	/// <summary>Focuses the element named <paramref name="name"/> and types <paramref name="text"/> into it.</summary>
	public void Type(string name, string text) => Type(Find(name), text);

	/// <summary>
	/// Presses keys on the focused element of the newest window: "Enter", "Escape", "Ctrl+S", "Alt+F4", "Shift+Tab".
	/// </summary>
	public void Press(string keys)
	{
		ArgumentException.ThrowIfNullOrEmpty(keys);
		Input(() => McpInput.Press(McpInput.ActiveHost(), McpInput.ParseKeys(keys)));
	}

	/// <summary>The frame of a window (default: the newest one) drawn now, as a PNG file's bytes.</summary>
	public byte[] Screenshot(MauiWindow? window = null)
	{
		DoEvents();
		var host = window is null
			? McpEngine.Hosts().LastOrDefault()
			: McpEngine.Hosts().FirstOrDefault(h => h.Root!.VirtualWindow == window);
		if (host is null)
			throw new InvalidOperationException("The window is not shown.");
		((MauiNt.Platform.Windowing.IPlatformWindowClient)host).RenderNow();
		var frame = host.LastFrame ?? throw new InvalidOperationException("The window has not drawn a frame.");
		using var stream = new MemoryStream();
		frame.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
		return stream.ToArray();
	}

	/// <summary>Closes the windows this instance opened with <see cref="Show(Page)"/>; the app keeps running.</summary>
	public void Dispose()
	{
		if (_disposed)
			return;
		foreach (var window in _opened)
			Application.CloseWindow(window);
		_opened.Clear();
		DoEvents();
		_disposed = true;
		MgDiagnostics.UnhandledException -= OnUnhandledException;
	}

	static NtUiLoop Loop => s_application?.Loop ?? throw new InvalidOperationException("The app is not running.");

	void Input(Action action)
	{
		ThrowIfDisposed();
		try
		{
			action();
		}
		catch (McpToolException e)
		{
			throw new InvalidOperationException(e.Message, e);
		}
		DoEvents();
	}

	void Pump(Func<bool> condition, TimeSpan timeout, string what)
	{
		var watch = System.Diagnostics.Stopwatch.StartNew();
		while (!condition())
		{
			if (watch.Elapsed > timeout)
				throw new TimeoutException($"Waited {timeout.TotalSeconds:0.#} s for {what}.");
			// A timer wakes the loop when nothing else does.
			var woke = false;
			Loop.PostDelayed(TimeSpan.FromMilliseconds(10), () => woke = true);
			Loop.RunUntil(() => woke || condition());
			ThrowPending();
		}
		ThrowPending();
	}

	void OnUnhandledException(object? sender, UnhandledExceptionEventArgs e)
	{
		if (e.ExceptionObject is Exception exception)
			_exception ??= ExceptionDispatchInfo.Capture(exception);
	}

	void ThrowPending()
	{
		if (_exception is { } pending)
		{
			_exception = null;
			pending.Throw();
		}
	}

	void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
