// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Drawing.Imaging;
using MauiNt.Platform;
using MauiNt.Platform.Input;
using MauiNt.Platform.Remote;
using MauiNt.Platform.Web;
using MauiNt.Platform.Windowing;
using Microsoft.Maui.Platform.MauiGraphics;
using MauiWindow = Microsoft.Maui.Controls.Window;

namespace MauiNt;

// The window in a web page (NtRemoteWindow): the scene stays as it is, and the platform window under it is another one, the page's. The computer's own window
// stays where it is and says that its content is away.
internal sealed partial class NtWindowHost
{
	readonly IPlatformWindow _home;
	RemoteSession? _remote;
	NtRemoteWindow? _remoteOwner;
	IMgClipboard? _homeClipboard;
	bool _changesPlace;

	/// <summary>Gets the window on the computer, also while a page shows its content.</summary>
	internal IPlatformWindow HomeWindow => _home;

	/// <summary>Gets whether a page shows the window now.</summary>
	internal bool IsRemote => _remote is not null;

	/// <summary>Gets the web engine of the page that shows the window: iframes in it. Null when the window is at home.</summary>
	internal IPlatformWebEngine? RemoteWeb => _remote?.Platform.Web;

	/// <summary>Gets the window's web views, which follow it to the page and back.</summary>
	internal List<NtWebView> WebViews { get; } = new();

	/// <summary>The scene goes on in the session's page, at the page's size. UI thread.</summary>
	internal void GoRemote(RemoteSession session, NtRemoteWindow owner)
	{
		if (_closed || _remote is not null)
			return;
		ReleaseInput();
		_remote = session;
		_remoteOwner = owner;
		_homeClipboard = _clipboard;
		var platform = session.Platform;
		if (platform.Clipboard is { } clipboard)
			_clipboard = new NtClipboard(clipboard);
		_window = session.CreateWindow((_root?.VirtualWindow as MauiWindow)?.Title ?? string.Empty, this);
		MovedIn();
		_window.Show();
		ShowAway();
	}

	/// <summary>The scene is the computer's window's again. UI thread.</summary>
	internal void ComeHome()
	{
		if (_remote is null)
			return;
		ReleaseInput();
		var page = _window;
		_changesPlace = true;
		try
		{
			page.Dispose();
		}
		finally
		{
			_changesPlace = false;
		}
		_window = _home;
		_remote = null;
		_remoteOwner = null;
		_clipboard = _homeClipboard ?? _clipboard;
		_homeClipboard = null;
		if (_closed)
			return;
		MovedIn();
	}

	// (a window that closes takes its page along)
	void EndRemote() => _remoteOwner?.TakeBack();

	// The scene has another window under it: another size and scale, and another title bar.
	void MovedIn()
	{
		_captionHeight = -1;
		ApplyTitleBar();
		UpdateStopped();
		foreach (var view in WebViews.ToArray())
			view.FollowWindow();
		((IPlatformWindowClient)this).OnResized(_window.ClientSize, Scale);
	}

	// What was pressed in one place is not released in the other.
	void ReleaseInput()
	{
		if (_buttons != MgPointerButtons.None)
			_window.SetCapture(false);
		_buttons = MgPointerButtons.None;
		_root?.OnHostDeactivated();
	}

	/// <summary>Draws what the computer's window says while its content is away.</summary>
	unsafe void ShowAway()
	{
		var size = _home.ClientSize;
		if (_remoteOwner is not { } owner || size.Width <= 0 || size.Height <= 0)
			return;
		var scale = (float)(_home.Scale > 0 ? _home.Scale : 1);
		var dark = Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
		using var picture = new System.Drawing.Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
		using (var graphics = System.Drawing.Graphics.FromImage(picture))
		using (var title = new System.Drawing.Font(MgFonts.DefaultFamily, 20 * scale, System.Drawing.GraphicsUnit.Pixel))
		using (var hint = new System.Drawing.Font(MgFonts.DefaultFamily, 14 * scale, System.Drawing.GraphicsUnit.Pixel))
		using (var strong = new System.Drawing.SolidBrush(dark ? System.Drawing.Color.FromArgb(0xF2, 0xF2, 0xF2) : System.Drawing.Color.FromArgb(0x1C, 0x1C, 0x1C)))
		using (var quiet = new System.Drawing.SolidBrush(dark ? System.Drawing.Color.FromArgb(0xB8, 0xB8, 0xB8) : System.Drawing.Color.FromArgb(0x5C, 0x5C, 0x5C)))
		using (var middle = new System.Drawing.StringFormat { Alignment = System.Drawing.StringAlignment.Center, LineAlignment = System.Drawing.StringAlignment.Far })
		{
			graphics.Clear(dark ? System.Drawing.Color.FromArgb(0x20, 0x20, 0x20) : System.Drawing.Color.FromArgb(0xF7, 0xF7, 0xF7));
			var half = size.Height / 2f;
			graphics.DrawString(owner.AwayTitle, title, strong, new System.Drawing.RectangleF(0, 0, size.Width, half), middle);
			middle.LineAlignment = System.Drawing.StringAlignment.Near;
			graphics.DrawString(owner.AwayHint, hint, quiet, new System.Drawing.RectangleF(0, half + 8 * scale, size.Width, half - 8 * scale), middle);
		}
		var data = picture.LockBits(new System.Drawing.Rectangle(0, 0, picture.Width, picture.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
		try
		{
			_home.Surface.Present(new ReadOnlySpan<byte>((void*)data.Scan0, data.Stride * picture.Height), picture.Width, picture.Height, data.Stride);
		}
		finally
		{
			picture.UnlockBits(data);
		}
		_home.SetCursor(PlatformCursor.Hand);
	}

	/// <summary>
	/// What the computer's window hears: the scene's while the scene is there. While a page shows it, the window only says so, and a press or a key
	/// (or its close button) brings the scene back.
	/// </summary>
	sealed class HomeClient(NtWindowHost host) : IPlatformWindowClient
	{
		IPlatformWindowClient Scene => host;

		bool Away => host._remote is not null;

		// (while the scene is away, a screen reader finds nothing of it in the computer's window)
		public object Content => Away ? this : host;

		public void OnResized(PixelSize size, double scale)
		{
			if (Away)
				host.ShowAway();
			else
				Scene.OnResized(size, scale);
		}

		public void RenderNow()
		{
			if (Away)
				host.ShowAway();
			else
				Scene.RenderNow();
		}

		public void OnExposed()
		{
			if (Away)
				host.ShowAway();
			else
				Scene.OnExposed();
		}

		public void OnMoved(PixelPoint position)
		{
			if (!Away)
				Scene.OnMoved(position);
		}

		// (the application stays active in its page, whatever the computer's windows do)
		public void OnActivated(bool active)
		{
			if (!Away)
				Scene.OnActivated(active);
		}

		public void OnStateChanged(PlatformWindowState state)
		{
			if (Away)
				host._state = state;
			else
				Scene.OnStateChanged(state);
		}

		public void OnVisibilityChanged(bool visible)
		{
			if (!Away)
				Scene.OnVisibilityChanged(visible);
		}

		// What a close asks is asked where it was pressed.
		public bool OnCloseRequested()
		{
			host._remoteOwner?.TakeBack();
			return Scene.OnCloseRequested();
		}

		public bool OnCloseQuery()
		{
			host._remoteOwner?.TakeBack();
			return Scene.OnCloseQuery();
		}

		public void OnClosed() => Scene.OnClosed();

		// (the press that brings the scene back is not the scene's: only its end is, which nothing waits for)
		public void OnPointer(in PointerEvent e)
		{
			if (!Away)
				Scene.OnPointer(e);
			else if (e.Kind == PointerEventKind.ButtonUp)
				host._remoteOwner?.TakeBack();
		}

		public void OnTouch(in TouchEvent e)
		{
			if (!Away)
				Scene.OnTouch(e);
			else if (e.Kind == TouchEventKind.Up)
				host._remoteOwner?.TakeBack();
		}

		public void OnPen(in PenEvent e)
		{
			if (!Away)
				Scene.OnPen(e);
			else if (e.Kind == PenEventKind.Up)
				host._remoteOwner?.TakeBack();
		}

		public void OnKey(in KeyEvent e)
		{
			if (!Away)
				Scene.OnKey(e);
			else if (!e.IsDown && NtKeys.Name(e.VirtualKey, false) is "Enter" or "Space" or " ")
				host._remoteOwner?.TakeBack();
		}

		public void OnTextInput(string text)
		{
			if (!Away)
				Scene.OnTextInput(text);
		}

		public void OnComposition(in CompositionEvent e)
		{
			if (!Away)
				Scene.OnComposition(e);
		}

		public PlatformHitTest HitTest(double x, double y) => Away ? PlatformHitTest.Client : Scene.HitTest(x, y);

		public bool OnFileDrop(in FileDropEvent e) => !Away && Scene.OnFileDrop(e);

		public PlatformDragEffects OnDragDrop(in FileDropEvent e) => Away ? PlatformDragEffects.None : Scene.OnDragDrop(e);
	}
}
