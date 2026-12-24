using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

/// <summary>A button of <see cref="MgWindowButtons"/>.</summary>
public enum MgWindowButton
{
	Minimize,
	Maximize,
	Close,
}

/// <summary>
/// Minimize, maximize (restore) and close at the end of Window.TitleBar, drawn as Windows' own: no frame, a light
/// highlight under the pointer (red for close).
/// </summary>
public sealed class MgWindowButtons : MgView
{
	const double ButtonWidth = 46;
	MgWindowButton? _hot;
	MgWindowButton? _pressed;
	Color? _foreground;
	bool _isMaximized, _canMinimize = true, _canMaximize = true;

	public MgWindowButtons()
	{
		HandlesInput = true;
		// (a press on them leaves the keyboard where it is, as on the system's)
		KeepsFocus = true;
	}

	/// <summary>The width of the three buttons.</summary>
	public static double TotalWidth => 3 * ButtonWidth;

	/// <summary>A button was clicked.</summary>
	public event Action<MgWindowButton>? Clicked;

	/// <summary>The color of the glyphs (TitleBar.ForegroundColor); null for the theme's.</summary>
	public Color? Foreground { get => _foreground; set => SetRef(ref _foreground, value); }

	/// <summary>Whether the window is maximized: the middle button restores it.</summary>
	public bool IsMaximized { get => _isMaximized; set => Set(ref _isMaximized, value); }

	/// <summary>Window.IsMinimizable.</summary>
	public bool CanMinimize { get => _canMinimize; set => Set(ref _canMinimize, value); }

	/// <summary>Window.IsMaximizable.</summary>
	public bool CanMaximize { get => _canMaximize; set => Set(ref _canMaximize, value); }

	/// <summary>The button at a point of the view, or null.</summary>
	public MgWindowButton? ButtonAt(Point point)
		=> Bounds.Contains(point) ? (MgWindowButton)Math.Clamp((int)(point.X / ButtonWidth), 0, 2) : null;

	bool Enabled(MgWindowButton button) => button switch
	{
		MgWindowButton.Minimize => _canMinimize,
		MgWindowButton.Maximize => _canMaximize,
		_ => true,
	};

	protected internal override void AddVirtualSemantics(List<MgVirtualSemantic> items)
	{
		var origin = ToRoot(Point.Zero);
		foreach (var button in Enum.GetValues<MgWindowButton>())
		{
			var label = button == MgWindowButton.Maximize && _isMaximized ? "Restore" : button.ToString();
			items.Add(new MgVirtualSemantic(MgSemanticRole.Button, label, new Rect(origin.X + (int)button * ButtonWidth, origin.Y, ButtonWidth, Height), null) { Enabled = Enabled(button) });
		}
	}

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		e.Handled = true;
		_hot = _pressed = ButtonAt(e.Position);
		Invalidate();
	}

	protected override void OnPointerMoved(MgPointerEventArgs e)
	{
		var hot = ButtonAt(e.Position);
		if (hot == _hot)
			return;
		_hot = hot;
		Invalidate();
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		var pressed = _pressed;
		_pressed = null;
		Invalidate();
		if (pressed is { } button && ButtonAt(e.Position) == button && Enabled(button))
			Clicked?.Invoke(button);
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e) => Reset();

	protected override void OnPointerExited(MgPointerEventArgs e) => Reset();

	void Reset()
	{
		_hot = _pressed = null;
		Invalidate();
	}

	protected override void OnDraw(MgCanvas canvas)
	{
		var glyph = _foreground.ToRender(MgTheme.Current.OnSurface);
		foreach (var button in Enum.GetValues<MgWindowButton>())
		{
			var enabled = Enabled(button);
			var hot = enabled && _hot == button;
			var pressed = hot && _pressed == button;
			var left = (float)((int)button * ButtonWidth);
			var color = enabled ? glyph : glyph.WithOpacity(MgTheme.Current.DisabledOpacity);
			if (hot)
			{
				var close = button == MgWindowButton.Close;
				var back = close ? new RenderColor(pressed ? (byte)0xC4 : (byte)0xE8, pressed ? (byte)0x2B : (byte)0x11, pressed ? (byte)0x1C : (byte)0x23) : glyph.WithAlpha(pressed ? (byte)0x30 : (byte)0x18);
				canvas.DrawRect(left, 0, (float)ButtonWidth, (float)Height, new RenderPaint { Color = back });
				if (close)
					color = RenderColors.White;
			}

			var pen = new RenderPaint { Color = color, Style = RenderPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = true };
			var x = left + 18.5f;
			var y = (float)Math.Round((Height - 10) / 2) + 0.5f;
			switch (button)
			{
				case MgWindowButton.Minimize:
					canvas.DrawLine(x, y + 5, x + 10, y + 5, pen);
					break;
				case MgWindowButton.Maximize when _isMaximized:
					canvas.DrawRect(x, y + 2, 8, 8, pen);
					canvas.DrawLine(x + 2, y + 2, x + 2, y, pen);
					canvas.DrawLine(x + 2, y, x + 10, y, pen);
					canvas.DrawLine(x + 10, y, x + 10, y + 8, pen);
					canvas.DrawLine(x + 10, y + 8, x + 8, y + 8, pen);
					break;
				case MgWindowButton.Maximize:
					canvas.DrawRect(x, y, 10, 10, pen);
					break;
				default:
					canvas.DrawLine(x, y, x + 10, y + 10, pen);
					canvas.DrawLine(x + 10, y, x, y + 10, pen);
					break;
			}
		}
	}
}
