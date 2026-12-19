using SizeF = System.Drawing.SizeF;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using MauiNt.Platform.Web;
using MauiNt.Platform.Windowing;
using Rect = Microsoft.Maui.Graphics.Rect;
using MauiPoint = Microsoft.Maui.Graphics.Point;

namespace MauiNt;

/// <summary>
/// MAUI NT on the remote backend (docs/REMOTE.md): what the browser page asks of the drawn views. The soft keyboard of
/// phones and tablets follows the focused text field (its MAUI <see cref="Keyboard"/> picks the keyboard), the page
/// learns where the text fields are (it opens the keyboard on the lift of a tap, inside the user's gesture), and the end
/// of the session quits the application.
/// </summary>
sealed class NtPageToolkit : IPageToolkit, IPageTextMirror
{
	public static readonly NtPageToolkit Instance = new();

	WeakReference<MgView>? _focused;

	public event Action? FocusChanged;

	/// <summary>A window's text input state changed (focus, caret): the page hears of a change of the keyboard.</summary>
	internal void OnTextInputChanged()
	{
		if (FocusChanged is null)
			return;
		MgView? focused = null;
		foreach (var host in Hosts().Reverse())
		{
			if (host.Root?.FocusedView is MgTextBoxView box)
			{
				focused = box;
				break;
			}
		}
		MgView? previous = null;
		if (_focused is not null && _focused.TryGetTarget(out var target))
			previous = target;
		if (ReferenceEquals(previous, focused))
			return;
		_focused = focused is null ? null : new WeakReference<MgView>(focused);
		FocusChanged.Invoke();
	}

	// ── IPageTextMirror: the page's invisible text field over the focused field (phones and tablets) ──

	public event Action? TextFieldChanged;

	/// <summary>A window drew a frame: the focused field may have changed (text, selection, scroll, place).</summary>
	internal void OnFrame() => TextFieldChanged?.Invoke();

	public (IPlatformWindowClient Client, PageTextField Field)? FocusedTextField
	{
		get
		{
			if (FocusedBox() is not ({ } host, { } box) || box.TextMirrorState is not { } s)
				return null;
			var textField = new PageTextField(
				new RectangleF((float)s.Area.X, (float)s.Area.Y, (float)s.Area.Width, (float)s.Area.Height),
				s.Text, s.SelectionStart, s.SelectionEnd, s.Backward, s.Multiline, s.ReadOnly, s.RightToLeft,
				s.FontFamily, (float)s.FontSize, (float)s.LineHeight, (float)s.ScrollX, (float)s.ScrollY);
			return ((IPlatformWindowClient)host, textField);
		}
	}

	public void EditTextField(int start, int end, string text) => FocusedBox().Box?.ApplyMirrorEdit(start, end, text);

	public void SelectTextField(int anchor, int caret) => FocusedBox().Box?.ApplyMirrorSelection(anchor, caret);

	public void ScrollTextField(float x, float y) => FocusedBox().Box?.ApplyMirrorScroll(x, y);

	static (NtWindowHost? Host, MgTextBoxView? Box) FocusedBox()
	{
		foreach (var host in Hosts().Reverse())
		{
			if (host.Root?.FocusedView is MgTextBoxView box && box.IsEnabled && box.IsVisible)
				return (host, box);
		}
		return (null, null);
	}

	public PageKeyboard? FocusedKeyboard
	{
		get
		{
			foreach (var host in Hosts().Reverse())
			{
				if (host.Root?.FocusedView is MgTextBoxView focused)
					return KeyboardOf(focused);
			}
			return null;
		}
	}

	public void CollectTextAreas(IPlatformWindowClient client, SizeF size, List<PageTextArea> areas)
	{
		if (client is not NtWindowHost { Root: { } root })
			return;
		Walk(root, new Rect(0, 0, size.Width, size.Height));

		void Walk(MgView view, Rect clip)
		{
			if (!view.IsVisible || view.InputTransparent)
				return;
			if (view is MgTextBoxView box)
			{
				if (KeyboardOf(box) is { } keyboard)
				{
					var b = box.BoundsInRoot().Intersect(clip);
					if (b.Width >= 1 && b.Height >= 1)
						areas.Add(new PageTextArea(new RectangleF((float)b.X, (float)b.Y, (float)b.Width, (float)b.Height), keyboard));
				}
				return;
			}
			if (view.ClipsToBounds && view != root)
			{
				clip = clip.Intersect(view.BoundsInRoot());
				if (clip.Width <= 0 || clip.Height <= 0)
					return;
			}
			foreach (var child in view.Children)
				Walk(child, clip);
		}
	}

	public PageKeyboard? EditableAt(IPlatformWindowClient client, PointF point)
	{
		if (client is not NtWindowHost { Root: { } root })
			return null;
		for (var view = root.HitTest(new MauiPoint(point.X, point.Y)); view is not null; view = view.Parent)
		{
			if (view is MgTextBoxView)
				return KeyboardOf(view);
			if (view.HandlesInput)
				return null;
		}
		return null;
	}

	public void BringFocusedIntoView()
	{
		foreach (var host in Hosts())
		{
			if (host.Root?.FocusedView is MgTextBoxView box)
				NtUiLoop.Current?.Post(() => BringIntoView(box));
		}
	}

	static IEnumerable<NtWindowHost> Hosts()
		=> MgMauiApplication.Current is NtMauiApplication app ? app.WindowHosts.Where(h => !h.IsClosed) : [];

	// Scrolls every scroll view around the view so that the view shows (the soft keyboard took the bottom of the page).
	static void BringIntoView(MgView view)
	{
		for (var parent = view.Parent; parent is not null; parent = parent.Parent)
		{
			if (parent is not MgScrollView scroll)
				continue;
			var viewport = scroll.BoundsInRoot();
			var bounds = view.BoundsInRoot();
			var dy = bounds.Bottom > viewport.Bottom ? bounds.Bottom - viewport.Bottom + 8 : bounds.Top < viewport.Top ? bounds.Top - viewport.Top - 8 : 0;
			if (dy != 0)
				scroll.ScrollTo(scroll.ScrollOffset.X, Math.Max(0, scroll.ScrollOffset.Y + dy), animated: true);
		}
	}

	public void Shutdown()
	{
		var loop = NtUiLoop.Current;
		if (loop is null)
		{
			Environment.Exit(0);
			return;
		}
		loop.Post(() =>
		{
			if (Microsoft.Maui.Controls.Application.Current is { } application)
				application.Quit();
			else
				loop.Quit();
		});
	}

	/// <summary>The keyboard a view asks for, or null when it takes no text (not a text field, disabled, read-only).</summary>
	static PageKeyboard? KeyboardOf(MgView view)
	{
		if (view is not MgTextBoxView box || !box.IsEnabled || box.IsReadOnly)
			return null;
		if (box.IsPassword)
			return new PageKeyboard("text", "done", "off", Password: true);
		var keyboard = box.Keyboard;
		var mode = keyboard == Keyboard.Numeric ? "decimal"
			: keyboard == Keyboard.Telephone ? "tel"
			: keyboard == Keyboard.Email ? "email"
			: keyboard == Keyboard.Url ? "url"
			: "text";
		var hint = box.IsMultiline ? "enter" : "done";
		var capitalize = mode == "text" && (box.IsMultiline || keyboard == Keyboard.Chat || keyboard == Keyboard.Text) ? "sentences" : "off";
		return new PageKeyboard(mode, hint, capitalize);
	}
}
