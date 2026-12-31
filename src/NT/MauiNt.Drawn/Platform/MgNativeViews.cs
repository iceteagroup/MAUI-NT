using System.Net;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>
/// A real platform view shown over the drawn canvas (a web view: web content can't be drawn by Mg). The host
/// positions it each frame where its node is, clipped to what the node's ancestors show.
/// </summary>
public interface IMgNativeView : IDisposable
{
	/// <summary>Places the view at <paramref name="bounds"/>, showing only <paramref name="clip"/> (both in window units), or hides it.</summary>
	void Place(Rect bounds, Rect clip, bool visible);
}

public interface IMgWebView : IMgNativeView
{
	/// <summary>A page is about to load, before the host asks for it; <see cref="MgWebNavigating.Cancel"/> keeps the page that is shown.</summary>
	event EventHandler<MgWebNavigating>? Navigating;

	/// <summary>A page finished loading, failed or was canceled (cross-origin pages hide their URL from some hosts).</summary>
	event EventHandler<MgWebNavigated>? Navigated;

	/// <summary><see cref="CanGoBack"/> or <see cref="CanGoForward"/> may have changed.</summary>
	event EventHandler? HistoryChanged;

	/// <summary>The process that drew the page ended, by a fault or as the system needed its memory: the view shows nothing until a page is loaded again, on some systems in a new view.</summary>
	event EventHandler? ProcessEnded;

	/// <summary>The page asks for a permission; the host reads the answer when the arguments are complete.</summary>
	event EventHandler<Microsoft.Maui.Controls.WebViewPermissionRequestedEventArgs>? PermissionRequested;

	bool CanGoBack { get; }
	bool CanGoForward { get; }

	/// <summary>The browser's user agent; null before the engine knows it. Applies from the next page on.</summary>
	string? UserAgent { get; set; }

	/// <summary>The application's cookies (WebView.Cookies), kept the same as the engine's for the pages shown; null leaves the engine's alone.</summary>
	CookieContainer? Cookies { get; set; }

	void LoadUrl(string url);
	void LoadHtml(string html, string? baseUrl);
	void GoBack();
	void GoForward();
	void Reload();
	Task<string?> EvaluateJavaScriptAsync(string script);
}

/// <summary>A navigation that <see cref="IMgWebView.Navigating"/> can call off.</summary>
public sealed class MgWebNavigating(WebNavigationEvent kind, string url) : EventArgs
{
	public WebNavigationEvent Kind { get; } = kind;
	public string Url { get; } = url;
	public bool Cancel { get; set; }
}

/// <summary>The end of a navigation (<see cref="IMgWebView.Navigated"/>).</summary>
public sealed class MgWebNavigated(WebNavigationEvent kind, string url, WebNavigationResult result) : EventArgs
{
	public WebNavigationEvent Kind { get; } = kind;
	public string Url { get; } = url;
	public WebNavigationResult Result { get; } = result;
}

/// <summary>A web view showing the app's own page with .NET MAUI's window.HybridWebView bridge.</summary>
public interface IMgHybridWebView : IMgNativeView
{
	event EventHandler<string>? RawMessageReceived;

	/// <summary>window.HybridWebView.InvokeDotNet: a request id and its JSON body; answer with <see cref="InvokeResult"/>.</summary>
	event EventHandler<(string Id, string Body)>? InvokeDotNetRequested;

	/// <summary>The page asks for a permission; the host reads the answer when the arguments are complete.</summary>
	event EventHandler<Microsoft.Maui.Controls.WebViewPermissionRequestedEventArgs>? PermissionRequested;

	/// <summary>Shows a page of the app's files; completes when it loaded or failed.</summary>
	Task LoadAsync(string pageUrl);
	/// <summary>Shows the page at an absolute address; completes when it loaded or failed.</summary>
	Task NavigateAsync(string url);
	void InvokeResult(string id, string json);
	void SendRawMessage(string message);
	/// <summary>The script's value as JSON, or null when it throws or has none (as .NET MAUI's native platforms report it).</summary>
	Task<string?> EvaluateAsync(string script);
	Task<string?> InvokeAsync(string methodName, string argumentsJson);

	/// <summary>Adds (or replaces) a script that runs in every frame when its document is created.</summary>
	void AddUserScript(string id, string source);
	void RemoveUserScript(string id);
	/// <summary>The page's zoom (1 is 100%).</summary>
	void SetZoom(double zoom);
	/// <summary>The color behind the page (alpha 0 is transparent).</summary>
	void SetBackgroundColor(Color color);
}

/// <summary>
/// A platform view whose engine renders off screen (WebKitGTK): instead of placing a view over the canvas, the node
/// draws the engine's frames and hands the engine its pointer, key and text input. One of the system's own (see
/// <see cref="DrawsFrames"/>) has a frame only while something lies over it.
/// </summary>
public interface IMgFramedNativeView : IMgNativeView
{
	/// <summary>The node that shows the view (set by the node; null once it lets the view go).</summary>
	MgNativeViewHost? Host { get; set; }

	/// <summary>The newest frame (device pixels), or null before the first.</summary>
	RenderImage? Frame { get; }

	/// <summary>
	/// True when the page is drawn into the window, frame by frame: menus, tooltips and dialogs lie over it as over any
	/// other node, so it is never hidden for them. False for a view of the system's own (WebView2, WKWebView), which lies
	/// over everything the window draws and has to go for them (<see cref="SetCovered"/>).
	/// </summary>
	bool DrawsFrames => true;

	/// <summary>The view has its own keyboard input where it is shown now, soft keyboard and input method included: the window asks for none on its behalf.</summary>
	bool HasOwnInput => false;

	/// <summary>
	/// A menu, a tooltip, a dialog or a modal page is shown over the window, or is gone again (called for a view that does
	/// not draw frames). The view hides itself meanwhile, and gives a still picture of its page as <see cref="Frame"/>.
	/// </summary>
	void SetCovered(bool covered) { }

	/// <summary>The pointer cursor the page asks for.</summary>
	MgCursor Cursor { get; }

	/// <summary>A new frame or cursor (on the UI thread): the node redraws.</summary>
	event EventHandler? Changed;

	/// <summary>A pointer event at <paramref name="position"/> (the node's coordinates).</summary>
	void OnPointer(MgNativePointerKind kind, MgPointerEventArgs e, Point position);

	/// <summary>A key the page handles: named keys ("Enter", "ArrowLeft") and shortcuts ("c" with Control).</summary>
	void OnKey(MgKeyEventArgs e, bool down);

	/// <summary>Typed text.</summary>
	void OnText(string text);

	void OnFocusChanged(bool focused);

	/// <summary>The held pointer was taken away (the window lost the focus): no release follows.</summary>
	void OnPointerCanceled() { }

	/// <summary>Text the input method is composing, with its caret; empty when the composition ends without text.</summary>
	void OnComposition(string text, int cursor) { }

	/// <summary>The text the input method composed, in place of the composition.</summary>
	void OnCompositionCommitted(string text) => OnText(text);

	/// <summary>Where the caret of the page's text field is (the node's coordinates), or null when that isn't known.</summary>
	Rect? CaretBounds => null;

	/// <summary>A finger on the view at <paramref name="position"/> (the node's coordinates); false when the view takes no touch, which is then the scene's.</summary>
	bool OnTouch(MgTouchKind kind, int id, Point position) => false;

	/// <summary>A drag over the view (the node's coordinates): the effect the page chose, None when it takes no drop there.</summary>
	MgDragEffects OnDrag(MgFileDropKind kind, Point position, MgDragData data, MgDragEffects allowed) => MgDragEffects.None;

	/// <summary>Draws what goes over the frame (the picture of a drag the page started).</summary>
	void DrawOver(MgCanvas canvas) { }
}

public enum MgTouchKind
{
	Down,
	Move,
	Up,
	Cancel,
}

public enum MgNativePointerKind
{
	Move,
	Down,
	Up,
	Wheel,
	Enter,
	Leave,
}

/// <summary>
/// Implemented by window hosts whose platform has system date and time pickers (a phone's, a phone browser's): the
/// picker fields open those instead of the drawn calendar and clock.
/// </summary>
public interface IMgNativePickers
{
	/// <summary>Shows the system date picker: the chosen date, or null when cancelled; null (no task) when there is none now.</summary>
	Task<DateTime?>? PickDateAsync(DateTime value, DateTime minimum, DateTime maximum);

	/// <summary>Shows the system time picker: the chosen time, or null when cancelled; null (no task) when there is none now.</summary>
	Task<TimeSpan?>? PickTimeAsync(TimeSpan value, bool is24Hour);
}

/// <summary>Implemented by window hosts that can show platform views over the canvas.</summary>
public interface IMgNativeViews
{
	IMgWebView? CreateWebView();
	IMgHybridWebView? CreateHybridWebView();

	/// <summary>Why the last web view could not be made, for the view to show in its place; null when the host has nothing to say.</summary>
	string? WebViewProblem => null;
}

/// <summary>
/// A node whose content is a platform view (<see cref="IMgNativeView"/>): after each frame it places that view at its
/// window bounds, clipped by clipping ancestors (scroll views), and hides it when it's detached, or covered by a modal
/// page or an overlay: a page that is drawn into the window stays, and one that isn't leaves its picture where it was.
/// Without a native view (the host can't make one) it draws a placeholder.
/// </summary>
public class MgNativeViewHost : MgView, IMgTextInputClient, IMgDragTarget
{
	IMgNativeView? _native;
	string _placeholder = "";

	public IMgNativeView? Native
	{
		get => _native;
		set
		{
			if (_native is IMgFramedNativeView old)
			{
				old.Changed -= OnFramedChanged;
				old.Host = null;
			}
			_native = value;
			if (value is IMgFramedNativeView framed)
			{
				framed.Host = this;
				framed.Changed += OnFramedChanged;
			}
			IsFocusable = HandlesInput = value is IMgFramedNativeView;
			Invalidate();
		}
	}

	/// <summary>
	/// Tab and Shift+Tab go to the page while it has the focus, as every other key does: a page that is an application of its
	/// own (a code editor, which indents with Tab) needs them. False, the default, moves the focus out of the page to the
	/// next view of the window. Only a view that is drawn into the window asks: one of the system's own has the keys itself.
	/// </summary>
	public bool AcceptsTab { get; set; }

	/// <summary>
	/// The application draws something over the page: a layer of its own page, such as a command palette, which the window doesn't
	/// know for one as it knows its menus and dialogs. A view of the system's own leaves its picture in its place while this is set.
	/// </summary>
	public bool MakesWay
	{
		get => _makesWay;
		set
		{
			if (_makesWay == value)
				return;
			_makesWay = value;
			Invalidate();
		}
	}

	bool _makesWay;

	IMgFramedNativeView? Framed => _native as IMgFramedNativeView;

	void OnFramedChanged(object? sender, EventArgs e)
	{
		if (Framed is { } framed)
			Cursor = framed.Cursor;
		Invalidate();
	}

	/// <summary>Shown when the host has no platform view for this content.</summary>
	public string Placeholder { get => _placeholder; set { _placeholder = value; Invalidate(); } }

	protected override void OnAttached()
	{
		base.OnAttached();
		if (Root is { } root)
			root.FrameRendered += OnFrameRendered;
	}

	protected override void OnDetached()
	{
		_native?.Place(Rect.Zero, Rect.Zero, false);
		base.OnDetached();
	}

	internal void DetachFrom(MgRoot root) => root.FrameRendered -= OnFrameRendered;

	void OnFrameRendered(object? sender, EventArgs e)
	{
		if (sender is MgRoot root && Root != root)
		{
			root.FrameRendered -= OnFrameRendered;
			return;
		}
		if (_native is null || Root is not { } current)
			return;
		var bounds = BoundsInRoot();
		var clip = bounds;
		var visible = IsVisible && Width > 0 && Height > 0;
		for (var v = Parent; v is not null && v is not MgRoot; v = v.Parent)
		{
			visible &= v.IsVisible && v.Opacity > 0;
			if (v.ClipsToBounds)
				clip = clip.Intersect(v.BoundsInRoot());
		}
		visible &= clip.Width > 0 && clip.Height > 0;
		var covered = _makesWay || current.IsCovered(this);
		if (Framed is not { } framed)
			visible &= !covered;
		else if (!framed.DrawsFrames)
			framed.SetCovered(visible && covered);
		_native.Place(bounds, clip, visible);
	}

	protected override void OnDraw(MgCanvas canvas)
	{
		if (Framed is { } framed)
		{
			if (framed.Frame is { } frame)
				canvas.DrawImage(frame, Bounds.ToRenderRect());
			framed.DrawOver(canvas);
			return;
		}
		if (_native is not null || _placeholder.Length == 0)
			return;
		var theme = MgTheme.Current;
		var paint = new RenderPaint { Color = theme.SurfaceVariant.WithOpacity(0.4) };
		canvas.DrawRect(Bounds.ToRenderRect(), paint);
		var text = new TextLayout(_placeholder, new TextStyle { FontSize = 13, Color = theme.OnSurfaceMuted }, new TextLayoutOptions { MaxWidth = (float)Width - 24, Alignment = TextAlignment.Center });
		text.Draw(canvas, 12, (float)(Height - text.Size.Height) / 2, (float)Width - 24);
	}

	// Input of frame-drawn views: everything over the node goes to the page.

	public override bool AcceptsTextInput => Framed is { HasOwnInput: false };

	protected internal override bool DrawsDefaultFocusRing => Framed is null;

	void Pointer(MgNativePointerKind kind, MgPointerEventArgs e)
	{
		if (Framed is not { } framed)
			return;
		framed.OnPointer(kind, e, e.Position);
		e.Handled = true;
	}

	internal override bool TakesScroll => true;

	protected override void OnPointerPressed(MgPointerEventArgs e) => Pointer(MgNativePointerKind.Down, e);
	protected override void OnPointerMoved(MgPointerEventArgs e) => Pointer(MgNativePointerKind.Move, e);
	protected override void OnPointerReleased(MgPointerEventArgs e) => Pointer(MgNativePointerKind.Up, e);
	protected override void OnPointerCanceled(MgPointerEventArgs e) => Framed?.OnPointerCanceled();
	protected override void OnPointerWheel(MgPointerEventArgs e) => Pointer(MgNativePointerKind.Wheel, e);
	protected override void OnPointerEntered(MgPointerEventArgs e) => Pointer(MgNativePointerKind.Enter, e);
	protected override void OnPointerExited(MgPointerEventArgs e) => Pointer(MgNativePointerKind.Leave, e);

	protected override void OnKeyDown(MgKeyEventArgs e) => Key(e, true);
	protected override void OnKeyUp(MgKeyEventArgs e) => Key(e, false);

	void Key(MgKeyEventArgs e, bool down)
	{
		if (Framed is not { } framed)
			return;
		// Characters come as text input; named keys and shortcuts as keys. Tab moves the focus out of the page, unless it takes Tab.
		var shortcut = (e.Modifiers & (MgKeyModifiers.Control | MgKeyModifiers.Alt | MgKeyModifiers.Meta)) != 0;
		if ((e.Key == "Tab" && !AcceptsTab) || (e.Key.Length == 1 && !shortcut))
			return;
		framed.OnKey(e, down);
		e.Handled = true;
	}

	protected internal override void OnTextInput(string text) => Framed?.OnText(text);

	protected internal override void OnCompositionChanged(string text, int cursor) => Framed?.OnComposition(text, cursor);

	protected internal override void OnCompositionCommitted(string text) => Framed?.OnCompositionCommitted(text);

	/// <summary>Where the page's caret is, for the input method's candidate window.</summary>
	public override Rect? TextInputCaretBounds => Framed?.CaretBounds;

	MgTextInputState IMgTextInputClient.GetTextInputState(Rect caretInWindow)
		=> new(caretInWindow, Keyboard.Default, IsMultiline: false, IsPassword: false, string.Empty, 0, 0);

	/// <summary>Whether the page takes touches itself (its engine draws into the window).</summary>
	internal bool OnTouch(MgTouchKind kind, int id, Point position) => Framed?.OnTouch(kind, id, position) == true;

	MgDragEffects IMgDragTarget.OnDrag(MgFileDropKind kind, Point position, MgDragData data, MgDragEffects allowed)
		=> Framed?.OnDrag(kind, position, data, allowed) ?? MgDragEffects.None;

	protected override void OnFocusChanged(bool focused) => Framed?.OnFocusChanged(focused);
}
