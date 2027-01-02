// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Maui;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using MauiNt.Platform.Web;
using MauiNt.Platform.Windowing;
using MauiPoint = Microsoft.Maui.Graphics.Point;
using MauiRect = Microsoft.Maui.Graphics.Rect;

namespace MauiNt;

/// <summary>
/// WebView and HybridWebView on MAUI NT: a view of the platform's web engine (<see cref="PlatformWeb.Current"/>,
/// chosen with <see cref="MauiNt.Platform.NativeUI.WebView"/>). Engines with their own view (WKWebView, Android's
/// WebView, the browser's iframe) place it over the canvas; engines that render off screen (WebKitGTK) hand frames
/// that the node draws, and get the node's input.
/// </summary>
internal abstract class NtWebView : IMgFramedNativeView, IPlatformWebViewClient, IPlatformWebInputClient
{
	static IPlatformWebContext? s_context;
	static IPlatformWebContext? s_hybridContext;

	readonly NtUiLoop _loop;
	readonly NtWindowHost _window;
	RenderImage? _frame;
	MauiRect _placed;
	bool? _shown;
	bool _disposed;

	// Of a view of the system's own: something is drawn over the window (a menu, a tooltip), and the page has left its place to
	// its picture. The number is of the covering, so that a picture that comes when it is over is not taken for the next one's.
	bool _covered;
	bool _makesWay;
	int _covering;
	bool _coverAsked;

	// While a page shows the window (NtRemoteWindow), a view of the application's own files goes on in an iframe of that page: this computer's
	// view stays what it is, unseen, and loads its page anew when the window is back.
	readonly IPlatformWebView _home;
	IPlatformWebView? _away;

	protected NtWebView(NtWindowHost window, bool hybrid)
	{
		_loop = NtUiLoop.Current ?? throw new InvalidOperationException("MAUI NT: web views are created on the UI thread.");
		_window = window;
		_home = Context(hybrid).CreateView(this);
		window.WebViews.Add(this);
		if (View.Presentation == PlatformWebPresentation.NativeView)
			View.SetHost(window.HomeWindow);
		else
		{
			// The page gets the window's input (docs/NATIVE-UI.md): the input method, fingers and drags too.
			View.SetInputClient(this);
			window.HomeWindow.EnableTouch();
		}
	}

	/// <summary>Why the engine could not make the last web view, shown in its place; null when it did.</summary>
	internal static string? Problem { get; private set; }

	/// <summary>Creates the view's web view, or null (with the reason on the error output and in <see cref="Problem"/>) when the engine can't run here.</summary>
	internal static T? TryCreate<T>(Func<T> create) where T : NtWebView
	{
		Problem = null;
		var engine = PlatformWeb.Current;
		if (!engine.IsAvailable(out var reason))
		{
			Console.Error.WriteLine($"MAUI NT: no web view ({engine.Name}): {reason}");
			Problem = reason;
			return null;
		}
		try
		{
			return create();
		}
		catch (Exception ex) when (ex is PlatformNotSupportedException or DllNotFoundException or EntryPointNotFoundException)
		{
			Console.Error.WriteLine($"MAUI NT: no web view ({engine.Name}): {ex.Message}");
			Problem = ex.Message;
			return null;
		}
	}

	protected static IPlatformWebContext Context(bool hybrid)
	{
		if (!hybrid)
			return s_context ??= PlatformWeb.Current.CreateContext(new PlatformWebContextOptions());
		if (s_hybridContext is null)
		{
			var options = new PlatformWebContextOptions();
			var scheme = new PlatformWebScheme(NtHybridWebView.Scheme) { TreatAsSecure = true, HasAuthorityComponent = true };
			scheme.AllowedOrigins.Add("*");
			options.Schemes.Add(scheme);
			s_hybridContext = PlatformWeb.Current.CreateContext(options);
		}
		return s_hybridContext;
	}

	/// <summary>The view that shows the page: this computer's, or the one in the web page the window is shown in.</summary>
	protected IPlatformWebView View => _away ?? _home;

	/// <summary>Gets whether the page is in the web page the window is shown in.</summary>
	protected bool IsAway => _away is not null;

	/// <summary>The address of what is shown for the web page the window is shown in; null when it can't be shown there.</summary>
	protected virtual string? AwayAddress => null;

	/// <summary>Gives the view in the web page what this computer's view was given, before it loads.</summary>
	protected virtual void PrepareAway(IPlatformWebView view)
	{
	}

	/// <summary>Loads the page again on this computer, as the window is back.</summary>
	protected virtual void Return(IPlatformWebView home)
	{
	}

	/// <summary>
	/// The window went to a web page or came back, or another page is to be shown there. True when the view that shows the page now was given
	/// its address. UI thread.
	/// </summary>
	internal bool FollowWindow()
	{
		if (_disposed)
			return false;
		var address = _window.RemoteWeb is null ? null : AwayAddress;
		if (address is not null && _away is not null)
		{
			_away.Navigate(address);
			return true;
		}
		if (address is null && _away is null)
			return false;
		EndDrag();
		_frame?.Dispose();
		_frame = null;
		CaretBounds = null;
		if (address is null)
		{
			var away = _away!;
			_away = null;
			away.Dispose();
			Return(_home);
		}
		else
		{
			_home.SetVisible(false);
			_away = _window.RemoteWeb!.CreateContext(new PlatformWebContextOptions()).CreateView(this);
			PrepareAway(_away);
			_away.SetHost(_window.PlatformWindow);
			_away.Navigate(address);
		}
		View.SetBounds(_placed.X, _placed.Y, _placed.Width, _placed.Height, WindowScale);
		// (what is drawn next says whether it is seen)
		View.SetVisible(false);
		_shown = false;
		Cover();
		Changed?.Invoke(this, EventArgs.Empty);
		return true;
	}

	protected bool IsDisposed => _disposed;

	/// <summary>Runs <paramref name="action"/> on the UI thread (engines notify on their own thread).</summary>
	protected void OnUi(Action action) => _loop.Post(() =>
	{
		if (!_disposed)
			action();
	});

	protected bool IsUiThread => _loop.IsUiThread;

	// ── IMgNativeView ────────────────────────────────────────────────────────

	public void Place(MauiRect bounds, MauiRect clip, bool visible)
	{
		if (_disposed)
			return;
		var scale = _window.Scale > 0 ? _window.Scale : 1;
		if (bounds != _placed)
		{
			_placed = bounds;
			View.SetBounds(bounds.X, bounds.Y, bounds.Width, bounds.Height, scale);
			UpdateTextInput();
			if (!_covered)
				DropStill();
		}
		// A platform view can't be clipped by the canvas: it shows only while all of it is visible.
		// (and one of this computer's can't be seen in the page the window is shown in: NtRemoteWindow)
		var shown = visible && !_makesWay && (DrawsFrames || IsAway || !_window.IsRemote) && (DrawsFrames || clip.Contains(bounds));
		if (!shown && !_covered)
			DropStill();
		if (shown != _shown)
		{
			_shown = shown;
			View.SetVisible(shown);
		}
	}

	public bool DrawsFrames => View.Presentation == PlatformWebPresentation.Frames;

	/// <summary>How long what covers the window waits, under the page, for the page's picture.</summary>
	static readonly TimeSpan StillWait = TimeSpan.FromMilliseconds(250);

	/// <summary>
	/// What the window draws can't lie over a view of the system's own. So the page is drawn once more, as a picture, and then hidden:
	/// a menu or a tooltip that is shown over the window leaves the page where it was, instead of an empty place.
	/// </summary>
	public void SetCovered(bool covered)
	{
		_coverAsked = covered;
		if (!_disposed)
			Cover();
	}

	void Cover()
	{
		var covered = _coverAsked && !DrawsFrames;
		if (covered == _covered)
			return;
		_covered = covered;
		_covering++;
		if (covered && _shown == true)
			_ = MakeWayAsync(_covering);
		else
			_makesWay = covered;
		// (when it is over, the picture stays under the page, which takes a moment to be there again: the next picture, another size or a hidden page ends it)
	}

	async Task MakeWayAsync(int covering)
	{
		RenderImage? still = null;
		try
		{
			var png = new MemoryStream();
			var capture = View.CapturePngAsync(png);
			// (the stream is left to a capture that takes too long: it is read only when it was finished in time)
			if (await Task.WhenAny(capture, Task.Delay(StillWait)) == capture && await capture)
				still = RenderImage.FromEncodedData(png.ToArray());
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			// a page that is loading or whose process ended has no picture: its place is empty meanwhile
		}
		OnUi(() =>
		{
			if (covering != _covering)
			{
				still?.Dispose();
				return;
			}
			_frame?.Dispose();
			_frame = still;
			_makesWay = true;
			Changed?.Invoke(this, EventArgs.Empty);
		});
	}

	// The picture of a page that is there itself again, once it is not the page's any more.
	void DropStill()
	{
		if (DrawsFrames || _frame is null)
			return;
		_frame.Dispose();
		_frame = null;
	}

	public virtual void Dispose()
	{
		if (_disposed)
			return;
		_disposed = true;
		EndDrag();
		Host = null;
		_window.WebViews.Remove(this);
		_away?.Dispose();
		_home.SetInputClient(null);
		_home.SetHost(null);
		_home.Dispose();
		_frame?.Dispose();
	}

	// ── Captures ─────────────────────────────────────────────────────────────

	/// <summary>The page's picture while a capture draws the scene, for an engine whose own view is placed over the window.</summary>
	RenderImage? _page;

	/// <summary>How long a capture waits for an engine that doesn't answer; the picture is then without the page.</summary>
	static readonly TimeSpan CaptureTimeout = TimeSpan.FromSeconds(5);

	/// <summary>
	/// Runs <paramref name="draw"/> with the pages of the web views in <paramref name="scene"/> in place: a page that the engine
	/// shows in a view of its own isn't part of the scene. On the UI thread.
	/// </summary>
	internal static async Task<T> DrawWithPagesAsync<T>(MgView? scene, Func<T> draw)
	{
		var views = new List<NtWebView>();
		// The page of a minimized window isn't on the screen, and WebView2 can show wrong colors after a capture of it.
		if (scene?.Root?.Host is not NtWindowHost { IsMinimized: true })
			Find(scene);
		if (views.Count == 0)
			return draw();
		var pages = await Task.WhenAll(views.Select(v => v.CapturePageAsync())).ConfigureAwait(true);
		try
		{
			for (var i = 0; i < views.Count; i++)
				views[i].SetPage(pages[i]);
			return draw();
		}
		finally
		{
			foreach (var view in views)
				view.SetPage(null);
		}

		void Find(MgView? node)
		{
			if (node is null)
				return;
			// (a view that isn't shown, such as one that is partly scrolled out, isn't on the screen either)
			if (node is MgNativeViewHost { Native: NtWebView { _disposed: false, _shown: true, View.Presentation: PlatformWebPresentation.NativeView } view })
				views.Add(view);
			foreach (var child in node.Children)
				Find(child);
		}
	}

	void SetPage(RenderImage? page)
	{
		if (_page == page || _disposed)
			return;
		_page = page;
		Changed?.Invoke(this, EventArgs.Empty);
	}

	async Task<RenderImage?> CapturePageAsync()
	{
		try
		{
			var png = new MemoryStream();
			var capture = View.CapturePngAsync(png);
			if (await Task.WhenAny(capture, Task.Delay(CaptureTimeout)).ConfigureAwait(true) != capture || !await capture.ConfigureAwait(true))
				return null;
			return await RenderImage.FromEncodedDataAsync(png.ToArray()).ConfigureAwait(true) is { } page ? Fit(page) : null;
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			Console.Error.WriteLine($"MAUI NT: no picture of the web page: {ex.Message}");
			return null;
		}
	}

	/// <summary>
	/// The part of the picture that the view shows. The engine's can be a little larger, because a page has whole CSS pixels
	/// (702 for a view of 700 at 175%): scaled down instead, its text would be blurred.
	/// </summary>
	RenderImage Fit(RenderImage page)
	{
		var scale = WindowScale;
		// (as the engines place their view)
		var width = (int)Math.Round(_placed.Width * scale);
		var height = (int)Math.Round(_placed.Height * scale);
		var (right, bottom) = (page.Width - width, page.Height - height);
		// (up to a CSS pixel, and the view's own rounding to device pixels)
		var rounding = Math.Ceiling(scale) + 1;
		if (page.Bitmap is not { } bitmap || width <= 0 || height <= 0 || right < 0 || bottom < 0 || (right == 0 && bottom == 0) || right > rounding || bottom > rounding)
			return page;
		var fitted = new RenderBitmap(width, height);
		for (var y = 0; y < height; y++)
			bitmap.Pixels.AsSpan(y * bitmap.RowBytes, fitted.RowBytes).CopyTo(fitted.Pixels.AsSpan(y * fitted.RowBytes));
		return RenderImage.FromBitmap(fitted);
	}

	double WindowScale => _window.Scale > 0 ? _window.Scale : 1;

	/// <summary>Draws the page on whole device pixels, where the engine's view is; stretched where the scene is transformed.</summary>
	void DrawPage(MgCanvas canvas, RenderImage page)
	{
		var bounds = new MauiRect(0, 0, _placed.Width, _placed.Height);
		var scale = WindowScale;
		var (width, height) = (page.Width / scale, page.Height / scale);
		var matrix = canvas.TotalMatrix;
		if (matrix.SkewX == 0 && matrix.SkewY == 0 && Math.Abs(matrix.ScaleX - scale) < 0.001 && Math.Abs(matrix.ScaleY - scale) < 0.001
			&& Math.Abs(width - bounds.Width) < 1 && Math.Abs(height - bounds.Height) < 1)
		{
			bounds = new MauiRect((Math.Round(matrix.TransX) - matrix.TransX) / scale, (Math.Round(matrix.TransY) - matrix.TransY) / scale, width, height);
		}
		canvas.DrawImage(page, bounds.ToRenderRect());
	}

	// ── IMgFramedNativeView (frame-presenting engines) ───────────────────────

	public MgNativeViewHost? Host { get; set; }

	public RenderImage? Frame => _frame;

	public MgCursor Cursor => _drag is not null ? _drag.Effect == MgDragEffects.None ? MgCursor.NotAllowed : MgCursor.Default : _cursor;

	public event EventHandler? Changed;

	public void OnPointer(MgNativePointerKind kind, MgPointerEventArgs e, MauiPoint position)
	{
		if (_drag is not null)
		{
			DragPointer(kind, e, position);
			return;
		}
		if (_dragCanceled)
		{
			// The page's press ended with the drag that was canceled; its release says nothing more.
			_dragCanceled = kind != MgNativePointerKind.Down && !(kind == MgNativePointerKind.Up && e.Buttons.HasFlag(MgPointerButtons.Primary));
			if (kind == MgNativePointerKind.Up && !_dragCanceled)
				return;
		}
		if (kind is MgNativePointerKind.Down or MgNativePointerKind.Up && e.Buttons.HasFlag(MgPointerButtons.Primary))
		{
			_pressed = kind == MgNativePointerKind.Down;
			if (_pressed)
				_pressedAt = position;
		}
		_pointer = position;
		_windowPointer = e.WindowPosition;
		var held = kind == MgNativePointerKind.Up ? MgPointerButtons.None : e.Buttons;
		var modifiers = Modifiers(e.Modifiers) | (held.HasFlag(MgPointerButtons.Primary) ? PlatformWebModifiers.LeftButton : 0)
			| (held.HasFlag(MgPointerButtons.Secondary) ? PlatformWebModifiers.RightButton : 0)
			| (held.HasFlag(MgPointerButtons.Middle) ? PlatformWebModifiers.MiddleButton : 0);
		var button = kind is MgNativePointerKind.Down or MgNativePointerKind.Up
			? e.Buttons.HasFlag(MgPointerButtons.Secondary) ? 3 : e.Buttons.HasFlag(MgPointerButtons.Middle) ? 2 : 1
			: 0;
		// The scene scrolls 48 units a wheel notch, positive down; engines take notches, positive up.
		View.SendPointer(new PlatformWebPointerEvent((PlatformWebPointerKind)kind, position.X, position.Y, button, e.ClickCount,
			e.WheelDelta.X / 48, -e.WheelDelta.Y / 48, modifiers));
	}

	public void OnPointerCanceled()
	{
		_pressed = false;
		EndDrag();
	}

	public void OnKey(MgKeyEventArgs e, bool down)
	{
		// Keys don't reach the page during a drag; Escape ends it.
		if (_drag is not null)
		{
			if (down && e.Key == "Escape")
			{
				_dragCanceled = true;
				_pressed = false;
				EndDrag();
			}
			return;
		}
		View.SendKey(new PlatformWebKeyEvent(e.Key, down, e.IsRepeat, Modifiers(e.Modifiers)));
	}

	public void OnText(string text) => View.SendText(text);

	public void OnFocusChanged(bool focused) => View.SetFocus(focused);

	public bool HasOwnInput => IsAway;

	public void OnFocusTaken() => OnUi(() =>
	{
		if (!IsAway || Host is not { Root: { } root } host)
			return;
		if (root.FocusedView != host)
			root.Focus(host);
		else
			View.SetFocus(true);
	});

	// ── The input method ─────────────────────────────────────────────────────

	bool _composing;

	public MauiRect? CaretBounds { get; private set; }

	public void OnComposition(string text, int cursor)
	{
		_composing = text.Length > 0;
		View.SetComposition(text, cursor);
	}

	public void OnCompositionCommitted(string text)
	{
		_composing = false;
		if (text.Length > 0)
			View.CommitComposition(text);
		else
			View.SetComposition(string.Empty, 0);
	}

	public void OnCaretMoved(PlatformWebRect caret) => OnUi(() =>
	{
		CaretBounds = new MauiRect(caret.X, caret.Y, caret.Width, caret.Height);
		UpdateTextInput();
	});

	public void OnCompositionReset() => OnUi(() =>
	{
		if (!_composing)
			return;
		_composing = false;
		_window.PlatformWindow.EndComposition();
	});

	// The caret's place in the window, which moves with the page too.
	void UpdateTextInput()
	{
		if (CaretBounds is not null && Host is { Root: { } root } host && root.FocusedView == host)
			root.UpdateTextInputState();
	}

	// ── Touch ────────────────────────────────────────────────────────────────

	public bool OnTouch(MgTouchKind kind, int id, MauiPoint position)
	{
		if (View.Presentation != PlatformWebPresentation.Frames)
			return false;
		View.SendTouch(new PlatformWebTouchEvent((TouchEventKind)kind, id, position.X, position.Y, PlatformWebModifiers.None));
		return true;
	}

	// ── Drags ────────────────────────────────────────────────────────────────

	public MgDragEffects OnDrag(MgFileDropKind kind, MauiPoint position, MgDragData data, MgDragEffects allowed)
		=> (MgDragEffects)View.SendDrag(new PlatformWebDragEvent(
			kind switch
			{
				MgFileDropKind.Leave => PlatformWebDragKind.Leave,
				MgFileDropKind.Drop => PlatformWebDragKind.Drop,
				_ => PlatformWebDragKind.Over,
			},
			position.X, position.Y,
			new PlatformWebDragData { Files = data.Files, Uris = data.Uris, Text = data.Text, Html = data.Html },
			(PlatformDragEffects)allowed));

	/// <summary>A drag the page started, which the held pointer moves over the window until the button is released.</summary>
	sealed class PageDrag
	{
		public required MgDragData Data;
		public required MgDragEffects Allowed;
		public required MauiRect Element;
		public RenderImage? Picture;
		public MgDragEffects Effect;
		public MauiPoint Position;
	}

	static readonly RenderPaint DragPaint = new() { Color = RenderColors.White.WithOpacity(0.7) };

	MgCursor _cursor;
	PageDrag? _drag;
	bool _pressed;
	bool _dragCanceled;
	MauiPoint _pointer;
	MauiPoint _windowPointer;
	MauiPoint _pressedAt;

	public void OnDragStarted(PlatformWebDragStart drag) => OnUi(() =>
	{
		// The button may be up by now, and any page can ask for a drag.
		if (!_pressed || _drag is not null || Host?.Root is null)
		{
			View.EndDrag(PlatformDragEffects.None);
			return;
		}
		var element = new MauiRect(drag.Element.X, drag.Element.Y, drag.Element.Width, drag.Element.Height);
		_drag = new PageDrag
		{
			Data = new MgDragData { Uris = drag.Data.Uris, Text = drag.Data.Text, Html = drag.Data.Html },
			Allowed = (MgDragEffects)drag.AllowedEffects,
			Element = element,
			Picture = Picture(element.Offset(_pressedAt)),
			Position = _pointer,
		};
		MoveDrag(MgFileDropKind.Over, _windowPointer, MgKeyModifiers.None);
	});

	void DragPointer(MgNativePointerKind kind, MgPointerEventArgs e, MauiPoint position)
	{
		_pointer = _drag!.Position = position;
		if (kind == MgNativePointerKind.Move)
			MoveDrag(MgFileDropKind.Over, e.WindowPosition, e.Modifiers);
		else if (kind == MgNativePointerKind.Up && e.Buttons.HasFlag(MgPointerButtons.Primary))
		{
			_pressed = false;
			MoveDrag(MgFileDropKind.Drop, e.WindowPosition, e.Modifiers);
			FinishDrag();
		}
	}

	void MoveDrag(MgFileDropKind kind, MauiPoint position, MgKeyModifiers modifiers)
	{
		if (_drag is not { } drag || Host?.Root is not { } root)
			return;
		// Ctrl copies and Shift moves, as in the system's drags.
		var wanted = modifiers.HasFlag(MgKeyModifiers.Control) ? MgDragEffects.Copy : modifiers.HasFlag(MgKeyModifiers.Shift) ? MgDragEffects.Move : MgDragEffects.None;
		var allowed = (drag.Allowed & wanted) != 0 ? wanted : drag.Allowed;
		drag.Effect = root.OnDrag(kind, position, drag.Data, allowed);
		Changed?.Invoke(this, EventArgs.Empty);
	}

	// Ends the drag without a drop (Escape, the window lost the focus, the view goes).
	void EndDrag()
	{
		if (_drag is not { } drag)
			return;
		Host?.Root?.OnDrag(MgFileDropKind.Leave, MauiPoint.Zero, drag.Data, MgDragEffects.None);
		drag.Effect = MgDragEffects.None;
		FinishDrag();
	}

	void FinishDrag()
	{
		var drag = _drag!;
		_drag = null;
		// The page still has the button down: the release ends its press, without a click.
		View.SendPointer(new PlatformWebPointerEvent(PlatformWebPointerKind.Up, _pointer.X, _pointer.Y, 1, 1, 0, 0, PlatformWebModifiers.None));
		View.EndDrag((PlatformDragEffects)drag.Effect);
		drag.Picture?.Dispose();
		Changed?.Invoke(this, EventArgs.Empty);
	}

	// The part of the frame that shows the dragged element.
	RenderImage? Picture(MauiRect element)
	{
		if (_frame?.Bitmap is not { } frame || _placed.Width <= 0)
			return null;
		var scale = frame.Width / _placed.Width;
		int left = Math.Max(0, (int)Math.Floor(element.Left * scale)), top = Math.Max(0, (int)Math.Floor(element.Top * scale));
		int width = Math.Min(frame.Width, (int)Math.Ceiling(element.Right * scale)) - left, height = Math.Min(frame.Height, (int)Math.Ceiling(element.Bottom * scale)) - top;
		if (width <= 0 || height <= 0)
			return null;
		var picture = new RenderBitmap(width, height);
		for (var y = 0; y < height; y++)
			Array.Copy(frame.Pixels, ((top + y) * frame.Width + left) * 4, picture.Pixels, y * width * 4, width * 4);
		return RenderImage.FromBitmap(picture);
	}

	public void DrawOver(MgCanvas canvas)
	{
		if (_page is { } page)
			DrawPage(canvas, page);
		if (_drag is not { Picture: { } picture } drag || _frame is null || _placed.Width <= 0)
			return;
		var scale = _frame.Width / _placed.Width;
		// (an element that begins above or left of the view shows from the view's edge on)
		var x = drag.Position.X + Math.Max(drag.Element.X, -_pressedAt.X);
		var y = drag.Position.Y + Math.Max(drag.Element.Y, -_pressedAt.Y);
		canvas.Save();
		canvas.ClipRect(new MauiRect(0, 0, _placed.Width, _placed.Height).ToRenderRect());
		canvas.DrawImage(picture, new MauiRect(x, y, picture.Width / scale, picture.Height / scale).ToRenderRect(), DragPaint);
		canvas.Restore();
	}

	static PlatformWebModifiers Modifiers(MgKeyModifiers modifiers)
		=> (modifiers.HasFlag(MgKeyModifiers.Shift) ? PlatformWebModifiers.Shift : 0)
			| (modifiers.HasFlag(MgKeyModifiers.Control) ? PlatformWebModifiers.Control : 0)
			| (modifiers.HasFlag(MgKeyModifiers.Alt) ? PlatformWebModifiers.Alt : 0)
			| (modifiers.HasFlag(MgKeyModifiers.Meta) ? PlatformWebModifiers.Meta : 0);

	void ReadFrame()
	{
		var replaced = false;
		View.ReadFrame((pixels, width, height, stride, dirty) =>
		{
			if (_frame?.Bitmap is not { } bitmap || bitmap.Width != width || bitmap.Height != height)
			{
				_frame?.Dispose();
				_frame = RenderImage.FromBitmap(new RenderBitmap(width, height));
				dirty = new MauiNt.Platform.PixelRect(0, 0, width, height);
				replaced = true;
			}
			var target = _frame.Bitmap!.Pixels;
			// The engine's BGRA rows to the scene's RGBA.
			var row = new byte[dirty.Width * 4];
			for (var y = dirty.Y; y < dirty.Y + dirty.Height; y++)
			{
				Marshal.Copy(pixels + y * stride + dirty.X * 4, row, 0, row.Length);
				var offset = (y * width + dirty.X) * 4;
				for (var i = 0; i < row.Length; i += 4)
				{
					target[offset + i] = row[i + 2];
					target[offset + i + 1] = row[i + 1];
					target[offset + i + 2] = row[i];
					target[offset + i + 3] = row[i + 3];
				}
			}
		});
		if (!replaced)
			_frame?.PixelsChanged();
		Changed?.Invoke(this, EventArgs.Empty);
	}

	// ── IPlatformWebViewClient ───────────────────────────────────────────────

	public virtual void OnNavigationStarting(PlatformWebNavigation navigation, Action<bool> decide) => decide(true);

	public void OnContentLoading(ulong navigationId)
	{
	}

	public void OnSourceChanged(string uri, bool isNewDocument) => OnUi(() => SourceChanged(uri));

	protected virtual void SourceChanged(string uri)
	{
	}

	public void OnHistoryChanged(bool canGoBack, bool canGoForward) => OnUi(() => HistoryChange(canGoBack, canGoForward));

	protected virtual void HistoryChange(bool canGoBack, bool canGoForward)
	{
	}

	public void OnDomContentLoaded(ulong navigationId)
	{
	}

	public virtual void OnNavigationCompleted(ulong navigationId, bool success, int httpStatusCode, PlatformWebError error)
		=> OnUi(() => NavigationCompleted(success, error));

	protected abstract void NavigationCompleted(bool success, PlatformWebError error);

	/// <summary>Tells this computer's view, and the one in the web page the window is shown in when it has one.</summary>
	protected void Both(Action<IPlatformWebView> tell)
	{
		tell(_home);
		if (_away is not null)
			tell(_away);
	}

	public void OnTitleChanged(string title)
	{
	}

	public void OnWebMessage(string json, string sourceUri) => OnUi(() => WebMessage(json, sourceUri));

	protected virtual void WebMessage(string json, string sourceUri)
	{
	}

	public virtual void OnResourceRequested(PlatformWebRequest request, Action<PlatformWebResponse?> respond) => respond(null);

	public void OnNewWindowRequested(string uri, bool isUserInitiated, Action<bool> handled)
	{
		// The link opens in the view itself (a MAUI WebView has one page).
		handled(true);
		OnUi(() => View.Navigate(uri));
	}

	/// <summary>WebView.PermissionRequested and HybridWebView.PermissionRequested; both have the values of the engines' permissions.</summary>
	public event EventHandler<Microsoft.Maui.Controls.WebViewPermissionRequestedEventArgs>? PermissionRequested;

	// (a view that is disposed raises nothing: its engine denies what is still open)
	public void OnPermissionRequested(PlatformWebPermission permission, string uri, bool isUserInitiated, Action<bool?> decide) => OnUi(() =>
	{
		var args = new Microsoft.Maui.Controls.WebViewPermissionRequestedEventArgs(uri, (Microsoft.Maui.Controls.WebViewPermissionKind)(int)permission, isUserInitiated);
		try
		{
			PermissionRequested?.Invoke(this, args);
		}
		finally
		{
			args.WhenComplete(() =>
			{
				bool? allow = args.State switch
				{
					Microsoft.Maui.Controls.WebViewPermissionState.Allow => true,
					Microsoft.Maui.Controls.WebViewPermissionState.Deny => false,
					_ => null,
				};
				// The deferral can be completed on another thread; the system's own views are answered on theirs.
				if (IsUiThread)
					decide(allow);
				else
					_loop.Post(() => decide(allow));
			});
		}
	});

	public void OnAuthenticationRequested(string uri, string realm, Action<(string UserName, string Password)?> respond) => respond(null);

	public void OnCloseRequested()
	{
	}

	public void OnProcessFailed(PlatformWebProcessFailure failure)
	{
		Console.Error.WriteLine($"MAUI NT: the web view's content process failed ({failure}).");
		// (one that does not answer may still come round: it has not ended)
		if (failure != PlatformWebProcessFailure.Unresponsive)
			OnUi(ProcessGone);
	}

	/// <summary>The process that drew the page ended. UI thread.</summary>
	protected virtual void ProcessGone()
	{
	}

	public void OnFrameReady() => OnUi(ReadFrame);

	public void OnCursorChanged(PlatformWebCursor cursor) => OnUi(() =>
	{
		_cursor = cursor switch
		{
			PlatformWebCursor.Hand => MgCursor.Hand,
			PlatformWebCursor.IBeam => MgCursor.IBeam,
			_ => MgCursor.Default,
		};
		Changed?.Invoke(this, EventArgs.Empty);
	});

	public void OnStatusTextChanged(string text)
	{
	}

	public void OnShowOptionMenu(IReadOnlyList<PlatformWebMenuItem> items, PlatformWebRect bounds, Action<int> choose) => OnUi(() =>
	{
		// A <select>'s list, drawn by MAUI NT under the element.
		if (Host is not { Root: { } root } host)
		{
			choose(-1);
			return;
		}
		var entries = new List<MgMenuEntry>(items.Count);
		for (var i = 0; i < items.Count; i++)
		{
			var index = i;
			var item = items[i];
			entries.Add(new MgMenuEntry
			{
				Text = item.Label,
				IsEnabled = item.IsEnabled && !item.IsGroupLabel,
				IsChecked = item.IsSelected,
				Invoked = () => choose(index),
			});
		}
		var origin = host.BoundsInRoot();
		var menu = MgMenu.ShowBelow(root, entries, new MauiRect(origin.X + bounds.X, origin.Y + bounds.Y, bounds.Width, bounds.Height));
		// A menu closes before its entry runs, and the page's list takes one answer: it is gone after that.
		var dismissed = false;
		menu.Closed += (_, _) =>
		{
			if (menu.Chosen is null && !dismissed)
			{
				dismissed = true;
				choose(-1);
			}
		};
	});
}

/// <summary>A MAUI WebView's page.</summary>
internal sealed class NtPlainWebView : NtWebView, IMgWebView
{
	// The navigations under way, by the engine's id: what asked for them, and their address.
	readonly ConcurrentDictionary<ulong, (WebNavigationEvent Kind, string Url)> _navigations = new();
	WebNavigationEvent _asked = WebNavigationEvent.NewPage;
	string? _userAgent;
	string? _source;

	internal NtPlainWebView(NtWindowHost window) : base(window, false)
	{
	}

	public event EventHandler<MgWebNavigating>? Navigating;

	public event EventHandler<MgWebNavigated>? Navigated;

	public event EventHandler? HistoryChanged;

	public event EventHandler? ProcessEnded;

	protected override void ProcessGone() => ProcessEnded?.Invoke(this, EventArgs.Empty);

	public bool CanGoBack { get; private set; }

	public bool CanGoForward { get; private set; }

	public string? UserAgent
	{
		get => _userAgent ?? (View.UserAgent is { Length: > 0 } agent ? agent : null);
		set
		{
			if (value is null || value == UserAgent)
				return;
			_userAgent = value;
			View.ApplySettings(new PlatformWebSettings { UserAgent = value });
		}
	}

	NtWebCookies? _cookies;

	public System.Net.CookieContainer? Cookies
	{
		get => _cookies?.Jar;
		set
		{
			if (value != _cookies?.Jar)
				_cookies = value is null ? null : new NtWebCookies(Context(false), value);
		}
	}

	/// <summary>How long a page waits for an engine that doesn't answer about its cookies.</summary>
	static readonly TimeSpan CookieWait = TimeSpan.FromSeconds(3);

	public void LoadUrl(string url) => Go(WebNavigationEvent.NewPage, () => View.Navigate(url));

	public void LoadHtml(string html, string? baseUrl) => Go(WebNavigationEvent.NewPage, () => View.LoadHtml(WithBase(html, baseUrl)));

	public void GoBack()
	{
		if (CanGoBack)
			Go(WebNavigationEvent.Back, View.GoBack);
	}

	public void GoForward()
	{
		if (CanGoForward)
			Go(WebNavigationEvent.Forward, View.GoForward);
	}

	public void Reload() => Go(WebNavigationEvent.Refresh, View.Reload);

	void Go(WebNavigationEvent kind, Action navigate)
	{
		_asked = kind;
		// (engines that take cookies at once have them for the request; the others are waited for when the navigation starts)
		_ = _cookies?.SendAsync();
		navigate();
	}

	/// <summary>The page with a base element, which relative addresses in it follow; a page with its own keeps that.</summary>
	internal static string WithBase(string html, string? baseUrl)
	{
		if (string.IsNullOrEmpty(baseUrl) || Regex.IsMatch(html, @"<base\s", RegexOptions.IgnoreCase))
			return html;
		return WithFirst(html, $"<base href=\"{System.Net.WebUtility.HtmlEncode(baseUrl)}\">");
	}

	/// <summary>The page with <paramref name="element"/> before everything else in it.</summary>
	internal static string WithFirst(string html, string element)
	{
		// In the head, else before what isn't the document type (text before that would put the page in quirks mode).
		foreach (var place in new[] { @"<head(\s[^>]*)?>", @"<html(\s[^>]*)?>", @"^\s*<!doctype[^>]*>" })
		{
			if (Regex.Match(html, place, RegexOptions.IgnoreCase) is { Success: true } match)
				return html.Insert(match.Index + match.Length, element);
		}
		return element + html;
	}

	// The engines wait for the answer, except that WebView2 needs it at once; it asks on the UI thread.
	public override void OnNavigationStarting(PlatformWebNavigation navigation, Action<bool> decide)
	{
		if (!navigation.IsMainFrame)
			decide(true);
		else if (IsUiThread)
			Decide();
		else
			OnUi(Decide);

		void Decide()
		{
			// A redirect goes on with what asked for the page.
			var kind = _navigations.TryGetValue(navigation.Id, out var known) ? known.Kind : _asked;
			_asked = WebNavigationEvent.NewPage;
			_navigations[navigation.Id] = (kind, navigation.Uri);
			var e = new MgWebNavigating(kind, navigation.Uri);
			try
			{
				Navigating?.Invoke(this, e);
			}
			catch
			{
				decide(!e.Cancel);
				throw;
			}
			// What the application put into WebView.Cookies, up to its Navigating handler, goes with the request.
			if (e.Cancel || _cookies?.SendAsync() is not { IsCompleted: false } sending)
				decide(!e.Cancel);
			else
				_ = DecideAfter(sending);

			async Task DecideAfter(Task sending)
			{
				await Task.WhenAny(sending, Task.Delay(CookieWait)).ConfigureAwait(true);
				decide(true);
			}
		}
	}

	public override void OnNavigationCompleted(ulong navigationId, bool success, int httpStatusCode, PlatformWebError error) => OnUi(() =>
	{
		// Android's WebView doesn't announce a step in the history: what was asked for tells.
		var (kind, url) = _navigations.TryRemove(navigationId, out var known) ? known : (_asked, _source ?? "");
		_asked = WebNavigationEvent.NewPage;
		var result = success
			? WebNavigationResult.Success
			: error switch
			{
				PlatformWebError.OperationCanceled => WebNavigationResult.Cancel,
				PlatformWebError.Timeout => WebNavigationResult.Timeout,
				_ => WebNavigationResult.Failure,
			};
		var address = success ? _source ?? url : url;
		// The site's cookies are in WebView.Cookies when the application hears of the page.
		if (success && _cookies?.ReceiveAsync(address) is { IsCompleted: false } receiving)
			_ = RaiseAfter(receiving);
		else
			Raise();

		void Raise() => Navigated?.Invoke(this, new MgWebNavigated(kind, address, result));

		async Task RaiseAfter(Task receiving)
		{
			await Task.WhenAny(receiving, Task.Delay(CookieWait)).ConfigureAwait(false);
			OnUi(Raise);
		}
	});

	protected override void HistoryChange(bool canGoBack, bool canGoForward)
	{
		(CanGoBack, CanGoForward) = (canGoBack, canGoForward);
		HistoryChanged?.Invoke(this, EventArgs.Empty);
	}

	// The script's value as the native platforms give it (a string's text, other values as JSON): WebView wraps the
	// caller's script in JSON.stringify and takes the quotes off.
	public async Task<string?> EvaluateJavaScriptAsync(string script)
	{
		var json = await View.ExecuteScriptAsync(script);
		if (json is null or "null" or "undefined")
			return null;
		try
		{
			using var document = JsonDocument.Parse(json);
			return document.RootElement.ValueKind == JsonValueKind.String ? document.RootElement.GetString() : json;
		}
		catch (JsonException)
		{
			return json;
		}
	}

	protected override void SourceChanged(string uri) => _source = uri;

	protected override void NavigationCompleted(bool success, PlatformWebError error)
	{
	}
}

/// <summary>
/// A MAUI HybridWebView's page: the app's files (Resources/Raw) at <c>app://0.0.0.1/</c>, .NET MAUI's
/// <c>_framework/hybridwebview.js</c>, and its messages over the engine's <c>chrome.webview</c> channel (the script
/// takes the WebView2 path) and its <c>__hwvInvokeDotNet</c> requests.
/// </summary>
internal sealed class NtHybridWebView : NtWebView, IMgHybridWebView
{
	internal const string Scheme = "app";
	const string Origin = "app://0.0.0.1/";

	/// <summary>Where the application's files are in the web page the window is shown in (<see cref="AwayFileAsync"/>).</summary>
	internal const string AwayFolder = "app/";

	readonly ConcurrentDictionary<string, Action<PlatformWebResponse?>> _invocations = new();
	readonly Dictionary<string, TaskCompletionSource<string?>> _scripts = new();
	TaskCompletionSource? _loading;
	readonly List<(string Id, string Source)> _userScripts = new();
	uint? _background;
	string _url = "";
	bool _awayLoaded;
	int _replaced;
	int _nextId;

	internal NtHybridWebView(NtWindowHost window) : base(window, true)
	{
	}

	public event EventHandler<string>? RawMessageReceived;

	public event EventHandler<(string Id, string Body)>? InvokeDotNetRequested;

	public Task LoadAsync(string pageUrl) => NavigateAsync(Origin + pageUrl.TrimStart('/'));

	public Task NavigateAsync(string url)
	{
		if (_loading?.TrySetCanceled() == true)
			_replaced++;
		_url = url;
		var loading = _loading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		_awayLoaded = false;
		if (!FollowWindow())
			View.Navigate(url);
		return loading.Task;
	}

	// Only the application's files are served to that page; a page of a server on this computer is not there.
	protected override string? AwayAddress => _url.StartsWith(Origin, StringComparison.OrdinalIgnoreCase) ? AwayFolder + _url[Origin.Length..] : null;

	protected override void PrepareAway(IPlatformWebView view)
	{
		_awayLoaded = false;
		foreach (var (id, source) in _userScripts)
			view.AddUserScript(id, source);
		if (_background is { } background)
			view.SetBackgroundColor(background);
	}

	protected override void Return(IPlatformWebView home)
	{
		if (_url.Length > 0)
			home.Navigate(_url);
	}

	protected override void NavigationCompleted(bool success, PlatformWebError error)
	{
		// The end of a page this load replaced, not of this load.
		if (_replaced > 0 && error == PlatformWebError.OperationCanceled)
		{
			_replaced--;
			return;
		}
		// As on .NET MAUI's platforms, a page that fails (a missing file) still ends the load: the view shows the error.
		if (!success && _loading is not null)
			Console.Error.WriteLine(_url.StartsWith(Origin, StringComparison.OrdinalIgnoreCase)
				? "MAUI NT: the HybridWebView page did not load (is it in Resources/Raw?)."
				: $"MAUI NT: the HybridWebView page did not load ({error}).");
		_awayLoaded = IsAway;
		_replaced = 0;
		_loading?.TrySetResult();
		_loading = null;
	}

	public void AddUserScript(string id, string source)
	{
		_userScripts.RemoveAll(script => script.Id == id);
		_userScripts.Add((id, source));
		Both(view => view.AddUserScript(id, source));
	}

	public void RemoveUserScript(string id)
	{
		_userScripts.RemoveAll(script => script.Id == id);
		Both(view => view.RemoveUserScript(id));
	}

	public void SetZoom(double zoom) => Both(view => view.SetZoom(zoom));

	public void SetBackgroundColor(Microsoft.Maui.Graphics.Color color)
	{
		var background = color.ToUint();
		_background = background;
		Both(view => view.SetBackgroundColor(background));
	}

	public void InvokeResult(string id, string json)
	{
		if (!_invocations.TryRemove(id, out var respond))
			return;
		var response = new PlatformWebResponse { Body = System.Text.Encoding.UTF8.GetBytes(json) };
		response.Headers.Add(new("Content-Type", "application/json"));
		respond(response);
	}

	// hybridwebview.js decodes what it gets (encodeURIComponent on the way out keeps NULs in WebView2).
	// The escaped text needs no JSON escapes; JsonSerializer has no reflection in a Native AOT application.
	public void SendRawMessage(string message) => View.PostWebMessage("\"" + Uri.EscapeDataString(message) + "\"");

	public async Task<string?> EvaluateAsync(string script)
	{
		try
		{
			var json = await View.ExecuteScriptAsync(script);
			return json is null or "null" or "undefined" ? null : json;
		}
		catch
		{
			return null;
		}
	}

	public async Task<string?> InvokeAsync(string methodName, string argumentsJson)
	{
		var id = Interlocked.Increment(ref _nextId).ToString(System.Globalization.CultureInfo.InvariantCulture);
		var result = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
		_scripts[id] = result;
		try
		{
			await View.ExecuteScriptAsync($"window.HybridWebView.__InvokeJavaScript({id}, {methodName}, {argumentsJson})");
			return await result.Task;
		}
		finally
		{
			_scripts.Remove(id);
		}
	}

	protected override void WebMessage(string json, string sourceUri)
	{
		// Only the application's own pages talk to .NET: a page the view navigated to (a link to another site) does not.
		// (the web page the window is shown in lets only documents of its own origin talk, which are the application's files. This computer's page still
		// says its last word, such as what was typed a moment ago, until the one there has loaded.)
		var home = sourceUri.StartsWith(Origin, StringComparison.OrdinalIgnoreCase);
		if (IsAway ? home && _awayLoaded : !IsAllowedSource(sourceUri))
			return;
		string? message;
		try
		{
			using var document = JsonDocument.Parse(json);
			message = document.RootElement.ValueKind == JsonValueKind.String ? document.RootElement.GetString() : null;
		}
		catch (JsonException)
		{
			return;
		}
		if (message is not null)
			Message(Uri.UnescapeDataString(message));
	}

	/// <summary>
	/// Whether a message's page may reach .NET: the application's origin (<c>app://0.0.0.1/</c>), or an origin listed in
	/// <c>MAUINT_HYBRIDWEBVIEW_ORIGINS</c> (comma-separated, such as <c>http://127.0.0.1:5173</c>: a development
	/// server whose page uses the bridge, during development only).
	/// </summary>
	internal static bool IsAllowedSource(string sourceUri)
	{
		if (sourceUri.StartsWith(Origin, StringComparison.OrdinalIgnoreCase))
			return true;
		if (!Uri.TryCreate(sourceUri, UriKind.Absolute, out var source) || source.Scheme is not ("http" or "https"))
			return false;
		var allowed = Environment.GetEnvironmentVariable("MAUINT_HYBRIDWEBVIEW_ORIGINS");
		if (string.IsNullOrWhiteSpace(allowed))
			return false;
		foreach (var entry in allowed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			if (Uri.TryCreate(entry, UriKind.Absolute, out var origin)
				&& string.Equals(origin.GetLeftPart(UriPartial.Authority), source.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase))
				return true;
		}
		return false;
	}

	// hybridwebview.js's "<type>|<payload>" messages.
	void Message(string message)
	{
		var bar = message.IndexOf('|');
		if (bar < 0)
			return;
		var payload = message[(bar + 1)..];
		switch (message[..bar])
		{
			case "__RawMessage":
				RawMessageReceived?.Invoke(this, Uri.UnescapeDataString(payload));
				break;
			case "__InvokeJavaScriptCompleted" or "__InvokeJavaScriptFailed":
				var split = payload.IndexOf('|');
				if (split > 0 && _scripts.TryGetValue(payload[..split], out var script))
				{
					var json = payload[(split + 1)..];
					if (message.StartsWith("__InvokeJavaScriptCompleted", StringComparison.Ordinal))
						script.TrySetResult(json is "null" or "undefined" or "" ? null : json);
					else
						script.TrySetException(new InvalidOperationException("The JavaScript method failed: " + json));
				}
				break;
		}
	}

	public override void OnResourceRequested(PlatformWebRequest request, Action<PlatformWebResponse?> respond)
	{
		if (!request.Uri.StartsWith(Origin, StringComparison.OrdinalIgnoreCase))
		{
			respond(null);
			return;
		}
		var path = Uri.UnescapeDataString(request.Uri[Origin.Length..].Split('?', '#')[0]);
		if (path.EndsWith("_framework/hybridwebview.js", StringComparison.Ordinal))
		{
			respond(Script());
			return;
		}
		switch (path)
		{
			case "__hwvInvokeDotNet":
			{
				var id = Guid.NewGuid().ToString("N");
				_invocations[id] = respond;
				var body = Body(request);
				OnUi(() => InvokeDotNetRequested?.Invoke(this, (id, body)));
				return;
			}
			case "__hwvSendMessage":
			{
				var body = Body(request);
				OnUi(() => Message(body));
				respond(new PlatformWebResponse());
				return;
			}
		}
		_ = ServeFileAsync(path, respond);
	}

	static string Body(PlatformWebRequest request)
	{
		foreach (var header in request.Headers)
		{
			if (string.Equals(header.Key, "X-Maui-Request-Body", StringComparison.OrdinalIgnoreCase))
				return header.Value;
		}
		return request.Body is { } body ? System.Text.Encoding.UTF8.GetString(body) : "";
	}

	static PlatformWebResponse? Script()
	{
		using var stream = typeof(Microsoft.Maui.IHybridWebView).Assembly.GetManifestResourceStream("_framework/hybridwebview.js");
		if (stream is null)
			return null;
		using var memory = new MemoryStream();
		stream.CopyTo(memory);
		var response = new PlatformWebResponse { Body = memory.ToArray() };
		response.Headers.Add(new("Content-Type", "text/javascript"));
		return response;
	}

	// What the page asks for before anything else in it runs: the bridge and the user scripts (maui-nt.js, mauiNtFrameStarts).
	const string AwayStart = "<script>window.parent!==window&&window.parent.mauiNtFrameStarts&&window.parent.mauiNtFrameStarts(window)</script>";

	/// <summary>
	/// A file of the application for the web page the window is shown in: <paramref name="path"/> is under <see cref="AwayFolder"/>, and the file
	/// is what <c>app://0.0.0.1/</c> has under the same path. Null when there is none.
	/// </summary>
	internal static async Task<(string ContentType, byte[] Body)?> AwayFileAsync(string path)
	{
		path = Uri.UnescapeDataString(path.Split('?', '#')[0]);
		// (a file of the application, and nothing beside its folder)
		if (path.Length == 0 || Path.IsPathRooted(path) || path.Contains('\\') || path.Split('/').Any(part => part is "" or "." or "..") || path.Contains(':'))
			return null;
		if (path.EndsWith("_framework/hybridwebview.js", StringComparison.Ordinal))
			return Script() is { Body: { } script } ? ("text/javascript; charset=utf-8", script) : null;
		try
		{
			using var stream = await Microsoft.Maui.Storage.FileSystem.Current.OpenAppPackageFileAsync(path).ConfigureAwait(false);
			var type = ContentType(path);
			if (type == "text/html")
			{
				using var reader = new StreamReader(stream);
				var html = await reader.ReadToEndAsync().ConfigureAwait(false);
				return ("text/html; charset=utf-8", System.Text.Encoding.UTF8.GetBytes(NtPlainWebView.WithFirst(html, AwayStart)));
			}
			using var memory = new MemoryStream();
			await stream.CopyToAsync(memory).ConfigureAwait(false);
			return (type is "text/javascript" or "text/css" ? type + "; charset=utf-8" : type, memory.ToArray());
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
		{
			return null;
		}
	}

	static async Task ServeFileAsync(string path, Action<PlatformWebResponse?> respond)
	{
		try
		{
			// The page is "<HybridRoot>/<DefaultFile>": its relative requests carry the root.
			var file = path;
			using var stream = await Microsoft.Maui.Storage.FileSystem.Current.OpenAppPackageFileAsync(file);
			using var memory = new MemoryStream();
			await stream.CopyToAsync(memory);
			var response = new PlatformWebResponse { Body = memory.ToArray() };
			response.Headers.Add(new("Content-Type", ContentType(file)));
			respond(response);
		}
		catch (Exception)
		{
			// Not an app file: 404.
			respond(null);
		}
	}

	static string ContentType(string file) => Path.GetExtension(file).ToLowerInvariant() switch
	{
		".html" or ".htm" => "text/html",
		".js" or ".mjs" => "text/javascript",
		".css" => "text/css",
		".json" => "application/json",
		".svg" => "image/svg+xml",
		".png" => "image/png",
		".jpg" or ".jpeg" => "image/jpeg",
		".gif" => "image/gif",
		".webp" => "image/webp",
		".ico" => "image/x-icon",
		".wasm" => "application/wasm",
		".woff" => "font/woff",
		".woff2" => "font/woff2",
		".ttf" => "font/ttf",
		".txt" => "text/plain",
		".xml" => "application/xml",
		_ => "application/octet-stream",
	};
}
