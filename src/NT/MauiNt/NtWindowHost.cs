// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Drawing.Imaging;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;
using Microsoft.Maui.Platform.MauiGraphics.Sdm;
using MauiNt.Platform;
using MauiNt.Platform.Web;
using MauiNt.Platform.Windowing;
using MauiPoint = Microsoft.Maui.Graphics.Point;
using MauiRect = Microsoft.Maui.Graphics.Rect;
using MauiSize = Microsoft.Maui.Graphics.Size;
using MauiWindow = Microsoft.Maui.Controls.Window;
using View = Microsoft.Maui.Controls.View;

namespace MauiNt;

/// <summary>
/// One MAUI window in a window of the NT platform layer: the scene (<see cref="MgRoot"/>) is drawn by SDM into a
/// retained bitmap (only the damage is repainted) and presented to the platform window's surface; the platform's
/// pointer, wheel, key, text and composition events go to the scene in device-independent units.
/// </summary>
internal sealed partial class NtWindowHost : IMgWindowHost, IMgPositionedWindowHost, IMgActivatableWindowHost, IMgTitleBarWindowHost, IMgNativeViews, IMgNativePickers, IMgTextEditMenu, IMgContextMenu, IPlatformWindowClient
{
	readonly NtMauiApplication _application;
	// (the page's while the window is shown there: NtWindowHost.Remote.cs)
	IPlatformWindow _window;
	readonly IPlatform _platform;
	readonly SdmRenderer _renderer = new();
	IMgClipboard _clipboard;
	MgRoot? _root;
	bool _framePending;
	bool _closed;
	bool _shown;
	long _lastFrame;
	long _lastFrameEnd;
	MgPointerButtons _buttons;
	MauiPoint _pointer;

	internal NtWindowHost(NtMauiApplication application, IWindow window, IPlatform platform)
	{
		_application = application;
		_platform = platform;
		var windowing = platform.Windowing ?? throw new PlatformNotSupportedException($"MAUI NT: the {platform.Name} platform has no windows.");
		var width = window.Width is > 0 and < double.PositiveInfinity ? window.Width : 1024;
		var height = window.Height is > 0 and < double.PositiveInfinity ? window.Height : 720;
		(width, height) = WindowHandler.Limited(window, new MauiSize(width, height));
		var options = new PlatformWindowOptions
		{
			Title = window.Title ?? string.Empty,
			Width = width,
			Height = height,
			ApplicationMain = true,
		};
		if (window.X is > double.MinValue and < double.MaxValue && window.Y is > double.MinValue and < double.MaxValue && !double.IsNaN(window.X) && !double.IsNaN(window.Y))
			options.Position = (window.X, window.Y);
		var (minimum, maximum) = _limits = WindowHandler.SizeLimits(window);
		(options.MinSize, options.MaxSize) = PlatformLimits(minimum, maximum);
		_window = _home = windowing.CreateWindow(options, platform.Browser is null ? new HomeClient(this) : this);
		_clipboard = platform.Clipboard is { } clipboard ? new NtClipboard(clipboard) : InProcessClipboard.Shared;
	}

	/// <summary>Gets the platform window.</summary>
	public IPlatformWindow PlatformWindow => _window;

	/// <summary>Gets the last frame drawn (BGRA premultiplied), or null before the first.</summary>
	public System.Drawing.Bitmap? LastFrame => _renderer.Bitmap;

	/// <summary>Gets the scene of the window.</summary>
	public MgRoot? Root => _root;

	/// <summary>Gets whether a frame is requested and not drawn yet.</summary>
	public bool IsFramePending => _framePending;

	/// <summary>Gets whether the window was closed.</summary>
	public bool IsClosed => _closed;

	/// <summary>Gets how many frames every window presented so far (automation waits for the screen to settle with it).</summary>
	public static long PresentedFrames => Interlocked.Read(ref s_presentedFrames);

	static long s_presentedFrames;

	// ── IMgNativeViews ──────────────────────────────────────────────────────

	public IMgWebView? CreateWebView() => NtWebView.TryCreate(() => new NtPlainWebView(this));

	public string? WebViewProblem => NtWebView.Problem;

	// The page's iframes can't serve the app's files from a custom scheme.
	public IMgHybridWebView? CreateHybridWebView() => PlatformWeb.Current is PageFrameWebEngine
		? null
		: NtWebView.TryCreate(() => new NtHybridWebView(this));

	// ── IMgNativePickers ────────────────────────────────────────────────────

	// The system pickers of a phone or tablet (an app, or a phone browser's page), unless NativeUI.DateTimePicker is Nt.
	static IPlatformDateTimePicker? SystemPicker
		=> NativeUI.DateTimePicker == NativeUIMode.Native ? PlatformServices.Device?.DateTimePicker : null;

	public Task<DateTime?>? PickDateAsync(DateTime value, DateTime minimum, DateTime maximum)
		=> SystemPicker?.PickDateAsync(value, minimum, maximum);

	public Task<TimeSpan?>? PickTimeAsync(TimeSpan value, bool is24Hour)
		=> SystemPicker?.PickTimeAsync(value, is24Hour);

	// ── IMgTextEditMenu ─────────────────────────────────────────────────────

	// The system's edit menu of a phone or tablet app (Android's text toolbar, iOS's edit menu), unless NativeUI.TextSelection is Nt.
	IPlatformTextEditMenu? SystemEditMenu
		=> NativeUI.TextSelection == NativeUIMode.Native ? _platform.TextEditMenu : null;

	public bool ShowEditMenu(MauiRect selection, MgEditActions actions, Action<MgEditActions> chosen)
	{
		if (SystemEditMenu is not { } menu || NtUiLoop.Current is not { } loop)
			return false;
		return menu.Show(_window, selection.X, selection.Y, selection.Width, selection.Height, (PlatformEditActions)actions,
			action => loop.Post(() => chosen((MgEditActions)action)));
	}

	public bool ShowEditMenu(MauiRect selection, MgEditActions actions, IReadOnlyList<MgMenuEntry> items, Action<MgEditActions> chosen)
	{
		if (SystemEditMenu is not { } menu || NtUiLoop.Current is not { } loop)
			return false;
		return menu.Show(_window, selection.X, selection.Y, selection.Width, selection.Height, (PlatformEditActions)actions,
			ToPlatform(items, loop), action => loop.Post(() => chosen((MgEditActions)action)));
	}

	public void HideEditMenu() => SystemEditMenu?.Hide();

	// ── IMgContextMenu ──────────────────────────────────────────────────────

	// The system's context menu of a phone or tablet app (Android's, UIKit's), unless NativeUI.ContextMenu is Nt.
	public bool ShowContextMenu(MauiPoint position, IReadOnlyList<MgMenuEntry> entries)
	{
		if (NativeUI.ContextMenu != NativeUIMode.Native || _platform.ContextMenu is not { } menu || NtUiLoop.Current is not { } loop)
			return false;
		return menu.Show(_window, position.X, position.Y, ToPlatform(entries, loop));
	}

	/// <summary>Drawn menu entries as the system's menu items: their actions run on the UI loop, pictures as PNGs.</summary>
	static IReadOnlyList<PlatformMenuItem> ToPlatform(IReadOnlyList<MgMenuEntry> entries, NtUiLoop loop)
		=> entries.Select(entry => entry.IsSeparator ? PlatformMenuItem.Separator : new PlatformMenuItem
		{
			Text = entry.Text,
			IsEnabled = entry.IsEnabled,
			IconPng = IconPng(entry.Icon, out var scale),
			IconScale = scale,
			Children = entry.Children is { } children ? ToPlatform(children, loop) : null,
			Invoked = entry.Invoked is { } invoked ? () => loop.Post(invoked) : null,
		}).ToList();

	static byte[]? IconPng(RenderImage? image, out double scale)
	{
		// Pictures are drawn at twice their size (font glyphs) or their own (files); menus show them at 16 units.
		scale = image is null ? 1 : Math.Max(1, Math.Max(image.Width, image.Height) / 16.0);
		if (image is null)
			return null;
		try
		{
			var bitmap = image.Bitmap ?? (image.Picture is { } picture ? MgGraphics.Rasterizer?.Invoke(picture, image.Width, image.Height) : null);
			return bitmap?.EncodePng();
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine($"[maui-nt] Menu picture failed: {ex.Message}");
			return null;
		}
	}

	// ── IMgWindowHost ───────────────────────────────────────────────────────

	public void Attach(MgRoot root)
	{
		_root = root;
		root.WindowButtons.Clicked += OnWindowButton;
		// (before it is shown, so the system's title bar is never seen)
		ApplyTitleBar();
		root.OnHostResized();
		if (!_shown)
		{
			_shown = true;
			_window.Show();
			_density = Scale;
			if (root.VirtualWindow is MauiWindow window && NtWindow.GetState(window) is var state && state != PlatformWindowState.Normal)
				ApplyState(state);
		}
		RequestFrame();
	}

	public MauiSize Size
	{
		get
		{
			var size = _window.ClientSize;
			var scale = Scale;
			return new MauiSize(size.Width / scale, size.Height / scale);
		}
	}

	public double Scale => _window.Scale > 0 ? _window.Scale : 1;

	public void RequestFrame()
	{
		if (_framePending || _closed)
			return;
		_framePending = true;
		// At most one frame per display refresh (about 60 a second): animations and bursts of input coalesce.
		var now = Environment.TickCount64;
		var wait = 16 - (now - _lastFrame);
		// A frame asked for while one is drawn, or right after it, waits for a timer even when that one took longer than
		// 16 ms: posted work comes before input and timers (as in the Win32 queue), so frames that post the next one
		// at once would let neither through, and MAUI's animations, which run on a timer, would stand still.
		if (now <= _lastFrameEnd)
			wait = Math.Max(wait, 1);
		if (wait <= 0)
			NtUiLoop.Current!.Post(RenderNow);
		else
			NtUiLoop.Current!.PostDelayed(TimeSpan.FromMilliseconds(wait), RenderNow);
	}

	void RenderNow()
	{
		_framePending = false;
		if (_closed || _root is not { } root)
			return;
		var size = _window.ClientSize;
		if (size.Width <= 0 || size.Height <= 0)
			return;
		_lastFrame = Environment.TickCount64;
		_lastFrameEnd = long.MaxValue;
		try
		{
			var start = System.Diagnostics.Stopwatch.GetTimestamp();
			var bitmap = _renderer.Render(root, size.Width, size.Height);
			var rendered = System.Diagnostics.Stopwatch.GetTimestamp();
			var damage = _renderer.LastDamage;
			// A frame that changed nothing isn't presented; one that changed a part presents only that part (a web page
			// converts and uploads every presented pixel, so a caret's blink must not upload the whole window).
			long pixels = (long)bitmap.Width * bitmap.Height;
			long presented = 0;
			if (damage.IsFull)
			{
				Present(bitmap, ReadOnlySpan<PixelRect>.Empty);
				presented = pixels;
			}
			else if (!damage.IsEmpty)
			{
				var rects = damage.Rects;
				Span<PixelRect> dirty = rects.Count <= 16 ? stackalloc PixelRect[rects.Count] : new PixelRect[rects.Count];
				for (var i = 0; i < rects.Count; i++)
				{
					var r = rects[i];
					dirty[i] = new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
					presented += (long)dirty[i].Width * dirty[i].Height;
				}
				Present(bitmap, dirty);
			}
			// The page's text field over the focused field follows what this frame shows (phones and tablets in a browser).
			if (!damage.IsEmpty)
				NtPageToolkit.Instance.OnFrame();
			// The renderer's counters and the MauiNt meter (docs/TELEMETRY.md).
			MauiNt.Platform.Diagnostics.RenderStatistics.RecordFrame(rendered - start, System.Diagnostics.Stopwatch.GetTimestamp() - rendered, Math.Min(presented, pixels), Math.Min(presented, pixels), full: damage.IsFull);
		}
		catch (Exception ex)
		{
			MgDiagnostics.ReportUnhandled("frame", ex);
		}
		finally
		{
			_lastFrameEnd = Environment.TickCount64;
		}
	}

	// Whether the last frame was shown from the GPU: the surface has no older one in memory to change a part of.
	bool _onGpu;

	unsafe void Present(System.Drawing.Bitmap bitmap, ReadOnlySpan<PixelRect> dirty)
	{
		// The GPU package of SDM may hold the pixels: SDM then shows them itself, and nothing is copied to memory.
		if (_window.Surface is IPlatformGpuSurface surface && WindowPresenter.CanPresent(bitmap))
		{
			var result = surface.Present(bitmap);
			if (result != PresentResult.InMemory)
			{
				_onGpu = true;
				if (result == PresentResult.PixelsLost)
				{
					// The GPU failed with the only copy of the pixels: the window is painted again, in memory.
					_renderer.Invalidate();
					RequestFrame();
				}
				else
				{
					Interlocked.Increment(ref s_presentedFrames);
				}
				return;
			}
		}
		if (_onGpu)
		{
			_onGpu = false;
			dirty = ReadOnlySpan<PixelRect>.Empty;
		}
		var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
		try
		{
			var span = new ReadOnlySpan<byte>((void*)data.Scan0, data.Stride * bitmap.Height);
			if (dirty.IsEmpty)
				_window.Surface.Present(span, bitmap.Width, bitmap.Height, data.Stride);
			else
				_window.Surface.Present(span, bitmap.Width, bitmap.Height, data.Stride, dirty);
			Interlocked.Increment(ref s_presentedFrames);
		}
		finally
		{
			bitmap.UnlockBits(data);
		}
	}

	public void SetCursor(MgCursor cursor) => _window.SetCursor(cursor switch
	{
		MgCursor.Hand => PlatformCursor.Hand,
		MgCursor.IBeam => PlatformCursor.IBeam,
		MgCursor.Move => PlatformCursor.SizeAll,
		MgCursor.ResizeHorizontal => PlatformCursor.SizeWE,
		MgCursor.ResizeVertical => PlatformCursor.SizeNS,
		MgCursor.NotAllowed => PlatformCursor.No,
		_ => PlatformCursor.Arrow,
	});

	public void SetTitle(string? title) => _window.Title = title ?? string.Empty;

	public void UpdateTextInput(MgTextInputState? state)
	{
		NtPageToolkit.Instance.OnTextInputChanged();
		if (state is null)
			return;
		var scale = Scale;
		var caret = state.CaretBounds;
		_window.SetTextInputArea(new PixelRect((int)(caret.X * scale), (int)(caret.Y * scale), Math.Max(1, (int)(caret.Width * scale)), Math.Max(1, (int)(caret.Height * scale))), state.SelectionStart);
	}

	public IMgClipboard Clipboard => _clipboard;

	public void Close()
	{
		if (_closed)
			return;
		_home.Hide();
		((IPlatformWindowClient)this).OnClosed();
		_home.Dispose();
	}

	// ── IMgPositionedWindowHost ─────────────────────────────────────────────

	public MauiRect WindowFrame
	{
		get
		{
			var scale = Scale;
			var position = _home.ScreenPosition;
			var size = Size;
			return new MauiRect(position.X / scale, position.Y / scale, size.Width, size.Height);
		}
	}

	public void SetWindowFrame(MauiRect frame)
	{
		if (_remote is not null)
			return;
		// The platform reports the move at once (X11), before the resize: not to MAUI, which would set the old size back.
		_settingFrame = true;
		try
		{
			_window.Move(frame.X, frame.Y);
			_window.Resize(frame.Width, frame.Height);
		}
		finally
		{
			_settingFrame = false;
		}
		_reportedPosition = _window.ScreenPosition;
	}

	(MauiSize Minimum, MauiSize Maximum) _limits;

	public void SetSizeLimits(MauiSize minimum, MauiSize maximum)
	{
		if (_closed || _limits == (minimum, maximum))
			return;
		_limits = (minimum, maximum);
		var (min, max) = PlatformLimits(minimum, maximum);
		_window.SetSizeLimits(min, max);
	}

	static ((double, double)? Min, (double, double)? Max) PlatformLimits(MauiSize minimum, MauiSize maximum) => (
		minimum.Width > 0 || minimum.Height > 0 ? (minimum.Width, minimum.Height) : null,
		double.IsFinite(maximum.Width) || double.IsFinite(maximum.Height) ? (maximum.Width, maximum.Height) : null);

	bool _settingFrame;
	PixelPoint? _reportedPosition;

	// ── IPlatformWindowClient ───────────────────────────────────────────────

	void IPlatformWindowClient.OnResized(PixelSize size, double scale)
	{
		if (_root is null)
			return;
		_renderer.Invalidate();
		_root.OnHostResized();
		RequestFrame();
		// Another display, or another scale of this one (Window.DisplayDensityChanged)
		var density = Scale;
		var changed = density != _density;
		_density = density;
		if (changed)
			_root.VirtualWindow?.DisplayDensityChanged((float)density);
	}

	double _density;

	void IPlatformWindowClient.RenderNow()
	{
		_framePending = false;
		RenderNow();
	}

	void IPlatformWindowClient.OnMoved(PixelPoint position)
	{
		// MAUI's Window.X and Y follow the platform window when the user moves it (applications remember where their
		// windows were): only a new position, and only the position (the size is OnResized's).
		if (_settingFrame || _closed || _remote is not null || _root?.VirtualWindow is not { } window || position == _reportedPosition)
			return;
		_reportedPosition = position;
		var frame = WindowFrame;
		var width = double.IsFinite(window.Width) && window.Width > 0 ? window.Width : frame.Width;
		var height = double.IsFinite(window.Height) && window.Height > 0 ? window.Height : frame.Height;
		window.FrameChanged(new MauiRect(frame.X, frame.Y, width, height));
	}

	void IPlatformWindowClient.OnExposed()
	{
		_renderer.Invalidate();
		RequestFrame();
	}

	void IPlatformWindowClient.OnActivated(bool active)
	{
		if (_root is not { } root || _closed)
			return;
		if (active)
			_application.OnWindowActivated(root);
		else
		{
			root.OnHostDeactivated();
			_application.OnWindowDeactivated(root);
		}
	}

	// The platform destroys the window next. As in Close(), what is in it goes first: a WebView2 left in a destroyed
	// window throws when it is taken out of it.
	bool IPlatformWindowClient.OnCloseRequested()
	{
		if (!MayClose())
			return false;
		if (!_closed)
		{
			_home.Hide();
			((IPlatformWindowClient)this).OnClosed();
		}
		return true;
	}

	bool IPlatformWindowClient.OnCloseQuery() => MayClose();

	// Window.Closing. A handler that throws doesn't hold the window open.
	bool MayClose()
	{
		try
		{
			return _root?.VirtualWindow is not MauiWindow window || window.SendClosing();
		}
		catch (Exception ex)
		{
			MgDiagnostics.ReportUnhandled("window closing", ex);
			return true;
		}
	}

	/// <summary>Closes the window as its close button does; false when the application called it off.</summary>
	public bool RequestClose()
	{
		if (_closed || !MayClose())
			return false;
		Close();
		return true;
	}

	// ── The window's state and its own title bar (NtWindow) ─────────────────

	// how far from a window's edge the pointer resizes it, where the system's frame is gone
	const double ResizeBorder = 5;

	PlatformWindowState _state;
	double _captionHeight = -1;
	View? _titleBar;
	// (_titleBar is Window.TitleBar, which the scene draws with the window buttons, and not a view of the page)
	bool _standardTitleBar;

	/// <summary>Gets whether the title bar is the application's: a view of its page, or Window.TitleBar.</summary>
	public bool HasTitleBar { get; private set; }

	/// <summary>Brings the window to the state <see cref="NtWindow.StateProperty"/> was set to.</summary>
	internal void ApplyState(PlatformWindowState state)
	{
		if (_closed || !_shown || state == _state)
			return;
		_state = state;
		var changed = _home.SetState(state);
		if (_root is { } root)
			root.WindowButtons.IsMaximized = state == PlatformWindowState.Maximized;
		if (changed)
			UpdateStopped();
	}

	bool _stopped, _inBackground;

	internal bool IsMinimized => _state == PlatformWindowState.Minimized && _remote is null;

	/// <summary>A phone's application went behind others (Home) or came back. A desktop's window that is only covered or hidden goes on.</summary>
	void IPlatformWindowClient.OnVisibilityChanged(bool visible)
	{
		if (!OperatingSystem.IsAndroid() && !OperatingSystem.IsIOS())
			return;
		_inBackground = !visible;
		UpdateStopped();
	}

	/// <summary>A minimized window is stopped and a restored one resumed, as on Windows (Window.Stopped, Application.OnSleep); so is a phone's in the background.</summary>
	void UpdateStopped()
	{
		var stopped = IsMinimized || _inBackground;
		if (_closed || stopped == _stopped || _root?.VirtualWindow is not { } window)
			return;
		_stopped = stopped;
		if (stopped)
			window.Stopped();
		else
			window.Resumed();
	}

	void IPlatformWindowClient.OnStateChanged(PlatformWindowState state)
	{
		// (a page is always as large as it is: the window's state is the one it has at home)
		if (_remote is not null)
			return;
		_state = state;
		if (_root is { } root)
			root.WindowButtons.IsMaximized = state == PlatformWindowState.Maximized;
		if (!_closed && _root?.VirtualWindow is MauiWindow window)
			NtWindow.SetState(window, state);
		UpdateStopped();
	}

	public void Activate()
	{
		if (_closed)
			return;
		if (_state == PlatformWindowState.Minimized)
		{
			_home.SetState(PlatformWindowState.Normal);
			((IPlatformWindowClient)this).OnStateChanged(PlatformWindowState.Normal);
		}
		_home.Show(activate: true);
	}

	void IMgTitleBarWindowHost.UpdateTitleBar() => ApplyTitleBar();

	void OnWindowButton(MgWindowButton button)
	{
		if (_closed || _root?.VirtualWindow is not MauiWindow window)
			return;
		switch (button)
		{
			case MgWindowButton.Minimize:
				NtWindow.SetState(window, PlatformWindowState.Minimized);
				break;
			case MgWindowButton.Maximize:
				NtWindow.SetState(window, _state == PlatformWindowState.Maximized ? PlatformWindowState.Normal : PlatformWindowState.Maximized);
				break;
			default:
				RequestClose();
				break;
		}
	}

	/// <summary>
	/// Gives the window the title bar <see cref="NtWindow.TitleBarViewProperty"/> names, else .NET MAUI's
	/// <see cref="MauiWindow.TitleBar"/>, or the system's back.
	/// </summary>
	internal void ApplyTitleBar()
	{
		if (_closed || _root?.VirtualWindow is not MauiWindow window)
			return;
		var titleBar = NtWindow.GetTitleBarView(window);
		_standardTitleBar = titleBar is null && window.TitleBar is not null;
		titleBar ??= window.TitleBar as View;
		if (_titleBar != titleBar)
		{
			if (_titleBar is not null)
			{
				_titleBar.SizeChanged -= OnTitleBarResized;
				_titleBar.PropertyChanged -= OnTitleBarPropertyChanged;
			}
			_titleBar = titleBar;
			_captionHeight = -1;
			if (titleBar is not null)
			{
				titleBar.SizeChanged += OnTitleBarResized;
				titleBar.PropertyChanged += OnTitleBarPropertyChanged;
			}
		}

		if (titleBar is null)
		{
			if (HasTitleBar)
				_window.SetChrome(null);
			SetHasTitleBar(window, false);
			return;
		}

		// (macOS centers its window buttons in the caption, so its height is told when it changes)
		var height = titleBar.Height > 0 ? titleBar.Height : titleBar.HeightRequest > 0 ? titleBar.HeightRequest : 32;
		if (height == _captionHeight)
			return;
		_captionHeight = height;
		SetHasTitleBar(window, _window.SetChrome(new PlatformWindowChrome
		{
			CaptionHeight = height,
			// Windows keeps its invisible resize border and the shadow at three sides: a web view at the window's edge is a window of its own and
			// would take the press that resizes. The other platforms ignore it.
			NonClientFrameEdges = PlatformFrameEdges.Left | PlatformFrameEdges.Right | PlatformFrameEdges.Bottom,
		}));
	}

	void SetHasTitleBar(MauiWindow window, bool value)
	{
		HasTitleBar = value;
		// (an application that draws window buttons of its own asks for a title bar of its own)
		window.SetValue(NtWindow.HasTitleBarPropertyKey, value && !_standardTitleBar);
		if (_root is not { } root)
			return;
		root.ShowsTitleBar = value && _standardTitleBar;
		// macOS keeps its three window buttons.
		root.WindowButtons.IsVisible = root.ShowsTitleBar && !OperatingSystem.IsMacOS();
		root.WindowButtons.Foreground = (_titleBar as TitleBar)?.ForegroundColor;
		root.InvalidateLayout();
	}

	void OnTitleBarPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
	{
		if (_root is not { } root || !_standardTitleBar)
			return;
		if (e.PropertyName == nameof(TitleBar.ForegroundColor))
			root.WindowButtons.Foreground = (_titleBar as TitleBar)?.ForegroundColor;
		else if (e.PropertyName is nameof(View.IsVisible) or nameof(View.FlowDirection))
			root.InvalidateLayout();
	}

	void OnTitleBarResized(object? sender, EventArgs e) => ApplyTitleBar();

	PlatformHitTest IPlatformWindowClient.HitTest(double x, double y)
	{
		if (!HasTitleBar || _root is not { } root || _titleBar is not { } titleBar)
			return PlatformHitTest.Client;
		var scale = Scale;
		var position = new MauiPoint(x / scale, y / scale);

		if (_state == PlatformWindowState.Normal && Border(position) is { } border)
			return border;
		if (_standardTitleBar)
			return HitTestTitleBar(root, position);
		if (titleBar.Handler?.PlatformView is not MgView caption || caption.Root != root || !caption.BoundsInRoot().Contains(position))
			return PlatformHitTest.Client;

		// What is over the bar (a menu, a dialog) isn't the caption, and neither is what takes a press in it.
		var hit = root.HitTestWindow(position);
		if (hit is not null && !hit.IsAncestorOf(caption))
		{
			var maximize = (_root.VirtualWindow is MauiWindow window ? NtWindow.GetMaximizeButton(window) : null)?.Handler?.PlatformView as MgView;
			for (var view = hit; view != caption; view = view.Parent)
			{
				if (view is null)
					return PlatformHitTest.Client;
				if (view == maximize)
					return PlatformHitTest.MaximizeButton;
				if (view.IsFocusable || view.HandlesInput || view.HandlesPointerNatively)
					return PlatformHitTest.Client;
			}
		}
		else if (hit is null && root.IsCovered(caption))
			return PlatformHitTest.Client;
		return PlatformHitTest.Caption;
	}

	// Window.TitleBar: the window buttons, what takes a press in the bar, and the rest is the caption. Where the bar is hidden (IsVisible
	// false) the page has its place, and the top of the page is the caption.
	PlatformHitTest HitTestTitleBar(MgRoot root, MauiPoint position)
	{
		root.UpdateLayout();
		var buttons = root.WindowButtons;
		if (buttons.IsVisible && buttons.Frame.Contains(position))
			return buttons.CanMaximize && buttons.ButtonAt(buttons.FromRoot(position)) == MgWindowButton.Maximize ? PlatformHitTest.MaximizeButton : PlatformHitTest.Client;
		if (position.Y >= (root.TitleBarHeight > 0 ? root.TitleBarHeight : MgRoot.MinimumTitleBarHeight) || root.Overlays.Any())
			return PlatformHitTest.Client;

		var titleBar = _titleBar as TitleBar;
		for (var view = root.HitTestWindow(position); view is not null && view != root; view = view.Parent)
		{
			if (view.IsFocusable || view.HandlesInput || view.HandlesPointerNatively || IsPassthrough(view.VirtualView))
				return PlatformHitTest.Client;
		}
		return PlatformHitTest.Caption;

		// The elements the application added. (The template's own are the slots around LeadingContent, Content and TrailingContent, as wide as
		// the bar: what takes a press in them does so by itself, and the window is dragged on the rest.)
		bool IsPassthrough(IView? view)
			=> view is not null && titleBar is not null && titleBar.PassthroughElements.Contains(view)
				&& !(view is ContentView { Content: var content } && (content is null || content == titleBar.LeadingContent || content == titleBar.Content || content == titleBar.TrailingContent));
	}

	PlatformHitTest? Border(MauiPoint position)
	{
		// AppKit resizes its windows itself; Windows does at the three sides that kept their frame.
		if (OperatingSystem.IsMacOS())
			return null;
		var size = Size;
		var sides = !OperatingSystem.IsWindows();
		var top = position.Y < ResizeBorder;
		var bottom = sides && position.Y >= size.Height - ResizeBorder;
		var left = (sides || top) && position.X < ResizeBorder;
		var right = (sides || top) && position.X >= size.Width - ResizeBorder;
		return (top, bottom, left, right) switch
		{
			(true, _, true, _) => PlatformHitTest.TopLeft,
			(true, _, _, true) => PlatformHitTest.TopRight,
			(_, true, true, _) => PlatformHitTest.BottomLeft,
			(_, true, _, true) => PlatformHitTest.BottomRight,
			(true, _, _, _) => PlatformHitTest.Top,
			(_, true, _, _) => PlatformHitTest.Bottom,
			(_, _, true, _) => PlatformHitTest.Left,
			(_, _, _, true) => PlatformHitTest.Right,
			_ => null,
		};
	}

	void IPlatformWindowClient.OnClosed()
	{
		// (the page's window is gone, not the window)
		if (_closed || _changesPlace)
			return;
		_closed = true;
		EndRemote();
		_renderer.Dispose();
		_application.OnHostClosed(this);
		if (_root is { } root)
			_application.OnWindowClosed(root);
	}

	void IPlatformWindowClient.OnPointer(in PointerEvent e)
	{
		if (_root is not { } root)
			return;
		var scale = Scale;
		var position = new MauiPoint(e.X / scale, e.Y / scale);
		var device = e.Source switch
		{
			PointerSource.Touch => MgPointerDevice.Touch,
			PointerSource.Pen => MgPointerDevice.Pen,
			_ => MgPointerDevice.Mouse,
		};
		var id = device == MgPointerDevice.Touch ? 2L : 1L;
		var modifiers = Modifiers(e.Modifiers);
		switch (e.Kind)
		{
			case PointerEventKind.Move:
				_pointer = position;
				root.OnPointerMoved(id, position, device, _buttons, modifiers);
				break;
			case PointerEventKind.ButtonDown when Button(e.Button) is { } pressed:
				_pointer = position;
				_buttons |= pressed;
				_window.SetCapture(true);
				root.OnPointerPressed(id, position, device, pressed, modifiers);
				break;
			case PointerEventKind.ButtonUp when Button(e.Button) is { } released:
				_pointer = position;
				_buttons &= ~released;
				if (_buttons == MgPointerButtons.None)
					_window.SetCapture(false);
				root.OnPointerReleased(id, position, device, released, modifiers);
				break;
			case PointerEventKind.Wheel:
				// Platform wheel deltas are notches (positive: away from the user, or right); the scene scrolls by
				// pixels, 48 a notch, positive down.
				root.OnPointerWheel(_pointer = position, new Vector2((float)(e.WheelDeltaX * 48), (float)(-e.WheelDeltaY * 48)), modifiers);
				break;
			case PointerEventKind.Leave:
				root.OnPointerExitedWindow();
				break;
		}
	}

	// Fingers go to the scene as fingers, not as the mouse: it scrolls and flings under them, drags after a long press, and
	// a second one pinches. A page the window draws takes the fingers that go down on it itself. (1 is the mouse and 2 the finger of the backends that report it as a pointer.)
	void IPlatformWindowClient.OnTouch(in TouchEvent e)
	{
		if (_root is not { } root)
			return;
		var scale = Scale;
		var position = new MauiPoint(e.X / scale, e.Y / scale);
		var kind = e.Kind switch
		{
			TouchEventKind.Down => MgTouchKind.Down,
			TouchEventKind.Move => MgTouchKind.Move,
			TouchEventKind.Up => MgTouchKind.Up,
			_ => MgTouchKind.Cancel,
		};
		if (root.OnTouch(kind, e.Id, position))
			return;
		var id = 16L + (uint)e.Id;
		const MgKeyModifiers modifiers = MgKeyModifiers.None;
		switch (e.Kind)
		{
			case TouchEventKind.Down:
				_pointer = position;
				root.OnPointerPressed(id, position, MgPointerDevice.Touch, MgPointerButtons.Primary, modifiers);
				break;
			case TouchEventKind.Move:
				root.OnPointerMoved(id, position, MgPointerDevice.Touch, MgPointerButtons.Primary, modifiers);
				break;
			case TouchEventKind.Up:
				root.OnPointerReleased(id, position, MgPointerDevice.Touch, MgPointerButtons.Primary, modifiers);
				break;
			default:
				root.OnPointerCanceled(id);
				break;
		}
	}

	static MgPointerButtons? Button(PointerButton button) => button switch
	{
		PointerButton.Left => MgPointerButtons.Primary,
		PointerButton.Right => MgPointerButtons.Secondary,
		PointerButton.Middle => MgPointerButtons.Middle,
		_ => null,
	};

	static MgKeyModifiers Modifiers(KeyModifiers modifiers)
	{
		var result = MgKeyModifiers.None;
		if ((modifiers & KeyModifiers.Shift) != 0)
			result |= MgKeyModifiers.Shift;
		if ((modifiers & KeyModifiers.Control) != 0)
			result |= MgKeyModifiers.Control;
		if ((modifiers & KeyModifiers.Alt) != 0)
			result |= MgKeyModifiers.Alt;
		if ((modifiers & KeyModifiers.Meta) != 0)
			result |= MgKeyModifiers.Meta;
		return result;
	}

	bool IPlatformWindowClient.OnFileDrop(in FileDropEvent e)
	{
		if (_root is not { } root)
			return false;
		var kind = e.Kind switch
		{
			FileDropEventKind.Enter => MgFileDropKind.Enter,
			FileDropEventKind.Over => MgFileDropKind.Over,
			FileDropEventKind.Leave => MgFileDropKind.Leave,
			_ => MgFileDropKind.Drop,
		};
		var scale = Scale;
		return root.OnFileDrop(kind, new MauiPoint(e.X / scale, e.Y / scale), e.Files, e.Text);
	}

	PlatformDragEffects IPlatformWindowClient.OnDragDrop(in FileDropEvent e)
	{
		if (_root is not { } root)
			return PlatformDragEffects.None;
		var kind = e.Kind switch
		{
			FileDropEventKind.Enter => MgFileDropKind.Enter,
			FileDropEventKind.Over => MgFileDropKind.Over,
			FileDropEventKind.Leave => MgFileDropKind.Leave,
			_ => MgFileDropKind.Drop,
		};
		var scale = Scale;
		// (a system that doesn't tell the effects allows what FileDropEvent says)
		var allowed = e.AllowedEffects != PlatformDragEffects.None ? e.AllowedEffects
			: e.Files.Count > 0 ? PlatformDragEffects.Copy | PlatformDragEffects.Link
			: PlatformDragEffects.Copy | PlatformDragEffects.Move;
		var data = new MgDragData { Files = e.Files, Uris = e.Content?.Uris ?? [], Text = e.Text, Html = e.Content?.Html };
		return (PlatformDragEffects)root.OnDrag(kind, new MauiPoint(e.X / scale, e.Y / scale), data, (MgDragEffects)allowed);
	}

	void IPlatformWindowClient.OnKey(in KeyEvent e)
	{
		if (_root is not { } root)
			return;
		var name = NtKeys.Name(e.VirtualKey, (e.Modifiers & KeyModifiers.Shift) != 0);
		if (name is null)
			return;
		_altKeyUsed = false;
		if (!e.IsDown)
			root.OnKeyUp(name, Modifiers(e.Modifiers));
		else if (root.OnKeyDown(name, Modifiers(e.Modifiers), e.IsRepeat))
			_altKeyUsed = (e.Modifiers & KeyModifiers.Alt) != 0;
	}

	// The key that went down last was held with Alt and did something. On macOS Option makes a letter of nearly every key, which
	// the system enters after the key was told of: a shortcut would leave its letter in the field that has the keyboard.
	bool _altKeyUsed;

	void IPlatformWindowClient.OnTextInput(string text)
	{
		if (_root is not { } root || string.IsNullOrEmpty(text))
			return;
		// Control characters come as keys (Enter, Tab, Backspace, Escape).
		if (text.Length == 1 && (char.IsControl(text[0]) || text[0] == '\u007f'))
			return;
		if (_altKeyUsed)
			return;
		root.OnTextInput(text);
	}

	void IPlatformWindowClient.OnComposition(in CompositionEvent e)
	{
		if (_root is not { } root)
			return;
		switch (e.Kind)
		{
			case CompositionEventKind.Start:
				break;
			case CompositionEventKind.Update:
				root.OnCompositionChanged(e.Text, e.Caret < 0 ? e.Text.Length : e.Caret);
				break;
			default:
				root.OnCompositionCommitted(e.Kind == CompositionEventKind.Commit ? e.Text : string.Empty);
				break;
		}
	}
}

/// <summary>The platform's clipboard (text, and files and pictures to paste).</summary>
sealed class NtClipboard(IPlatformClipboard clipboard) : IMgClipboard
{
	public Task<string?> GetTextAsync()
	{
		try
		{
			return Task.FromResult(clipboard.GetText());
		}
		catch (Exception)
		{
			return Task.FromResult<string?>(null);
		}
	}

	public Task SetTextAsync(string? text)
	{
		clipboard.SetText(text);
		return Task.CompletedTask;
	}

	public Task<(IReadOnlyList<string> Files, byte[]? Png)> GetFilesAsync()
	{
		try
		{
			// A peek tells the formats without reading them, where reading asks the user.
			if (clipboard.PeekContent() is not { Files: null, Png: null } && clipboard.GetContent() is { } content)
			{
				if (content.Files is { Count: > 0 } files)
					return Task.FromResult<(IReadOnlyList<string>, byte[]?)>((files, null));
				if (content.Png is { Length: > 0 } png && string.IsNullOrEmpty(content.Text))
					return Task.FromResult<(IReadOnlyList<string>, byte[]?)>(([], png));
			}
		}
		catch (Exception)
		{
			// Another application holds the clipboard.
		}
		return Task.FromResult<(IReadOnlyList<string>, byte[]?)>(([], null));
	}

	public Task RefreshAsync()
	{
		var done = new TaskCompletionSource();
		clipboard.RefreshThen(done.SetResult);
		return done.Task;
	}
}
