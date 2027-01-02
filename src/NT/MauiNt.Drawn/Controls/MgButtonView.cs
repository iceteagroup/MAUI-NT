using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

/// <summary>
/// A push button: a filled rounded rectangle (the theme's primary color unless the app sets a background) with a
/// label and an optional image, hover/press/focus states, and Space/Enter activation.
/// </summary>
public class MgButtonView : MgView, IMgTextBaseline
{
	// It draws its own focus indicator.
	protected internal override bool DrawsDefaultFocusRing => false;

	string _text = "";
	TextStyle? _style;
	Color? _textColor;
	Font _font = Font.Default;
	double _characterSpacing;
	Thickness _padding = new(16, 8);
	double _cornerRadius = -1;
	Paint? _stroke;
	double _strokeThickness;
	RenderImage? _image;
	double _imageSpacing = DefaultImageSpacing;
	MgImagePosition _imagePosition;
	LineBreakMode _lineBreakMode = LineBreakMode.NoWrap;
	readonly TextLayoutCache _cache = new();

	public MgButtonView()
	{
		HandlesInput = true;
		IsFocusable = true;
		Cursor = MgCursor.Hand;
		Semantics.Role = MgSemanticRole.Button;
	}

	public event EventHandler? Pressed;
	public event EventHandler? Released;
	public event EventHandler? Clicked;

	public string Text { get => _text; set { if (_text != value) { _text = value ?? ""; TextChanged(); } } }

	protected internal override string? SemanticText => _text;
	public Color? TextColor { get => _textColor; set { _textColor = value; TextChanged(); } }
	public Font Font { get => _font; set { _font = value; TextChanged(); } }
	public double CharacterSpacing { get => _characterSpacing; set { _characterSpacing = value; TextChanged(); } }
	public LineBreakMode LineBreakMode { get => _lineBreakMode; set { _lineBreakMode = value; TextChanged(); } }
	public Thickness Padding { get => _padding; set { _padding = value; Invalidate(); } }

	/// <summary>Corner radius; negative for the theme's.</summary>
	public double CornerRadius { get => _cornerRadius; set => Set(ref _cornerRadius, value); }
	public Paint? Stroke { get => _stroke; set => SetRef(ref _stroke, value); }
	public double StrokeThickness { get => _strokeThickness; set => Set(ref _strokeThickness, value); }
	public RenderImage? Image { get => _image; set { _image = value; Invalidate(); InvalidateLayout(); } }

	/// <summary>The gap between the image and the text.</summary>
	public double ImageSpacing { get => _imageSpacing; set { _imageSpacing = value; Invalidate(); InvalidateLayout(); } }

	public const double DefaultImageSpacing = 8;

	/// <summary>The side of the text that the image is on.</summary>
	public MgImagePosition ImagePosition { get => _imagePosition; set { _imagePosition = value; Invalidate(); InvalidateLayout(); } }

	/// <summary>True when the app set a background: draw it instead of the theme's fill.</summary>
	bool HasCustomBackground => Background is not null && !Background.IsNullOrEmpty();

	protected override void OnThemeChanged()
	{
		base.OnThemeChanged();
		TextChanged();
	}

	void TextChanged()
	{
		_style = null;
		_cache.Clear();
		Invalidate();
	}

	RenderColor ForegroundColor => _textColor?.ToRender() ?? (HasCustomBackground ? MgTheme.Current.OnSurface : MgTheme.Current.OnPrimary);

	TextStyle Style => _style ??= TextStyle.From(_font, ForegroundColor, _characterSpacing);

	TextLayout Layout(double width)
		=> _cache.Get([new TextSpan(_text, Style)], Style, new TextLayoutOptions { LineBreakMode = _lineBreakMode, Alignment = TextAlignment.Center }, (float)width);

	/// <summary>The scale the image was rasterized at (font glyphs and SVGs are drawn larger than their size in points).</summary>
	public double ImageScale { get; set; } = 1;

	Size ImageSize => _image is null ? Size.Zero : new Size(_image.Width / ImageScale, _image.Height / ImageScale);

	/// <summary>The image and the text of a button with a content area this large, from the area's corner; and the size of both.</summary>
	(Rect Image, Point Text, TextLayout? Layout, Size Size) Arrange(Size content)
	{
		var image = ImageSize;
		var stacked = _imagePosition is MgImagePosition.Top or MgImagePosition.Bottom;
		var spacing = image.Width > 0 && _text.Length > 0 ? _imageSpacing : 0;
		var layout = _text.Length > 0 ? Layout(content.Width - (stacked ? 0 : image.Width + spacing)) : null;
		var text = layout?.Size ?? Size.Zero;
		var size = stacked
			? new Size(Math.Max(image.Width, text.Width), image.Height + spacing + text.Height)
			: new Size(image.Width + spacing + text.Width, Math.Max(image.Height, text.Height));
		// Centered as a whole along the direction they follow each other in, each by itself across it
		var x = (content.Width - size.Width) / 2;
		var y = (content.Height - size.Height) / 2;
		double Middle(double length) => (content.Width - length) / 2;
		double Center(double length) => (content.Height - length) / 2;
		var (at, start) = _imagePosition switch
		{
			MgImagePosition.Top => (new Point(Middle(image.Width), y), new Point(Middle(text.Width), y + image.Height + spacing)),
			MgImagePosition.Bottom => (new Point(Middle(image.Width), y + text.Height + spacing), new Point(Middle(text.Width), y)),
			MgImagePosition.Right => (new Point(x + text.Width + spacing, Center(image.Height)), new Point(x, Center(text.Height))),
			_ => (new Point(x, Center(image.Height)), new Point(x + image.Width + spacing, Center(text.Height))),
		};
		return (new Rect(at, image), start, layout, size);
	}

	public override Size Measure(double widthConstraint, double heightConstraint)
	{
		var size = Arrange(new Size(widthConstraint - _padding.HorizontalThickness, heightConstraint - _padding.VerticalThickness)).Size;
		return new Size(size.Width + _padding.HorizontalThickness, Math.Max(size.Height + _padding.VerticalThickness, MgTheme.Current.ControlHeight));
	}

	protected override void DrawBackground(MgCanvas canvas)
	{
		var theme = MgTheme.Current;
		var radius = _cornerRadius >= 0 ? _cornerRadius : theme.CornerRadius;
		var bounds = Bounds;
		var shape = MgPaints.RoundRect(bounds, radius);
		var opacity = IsEffectivelyEnabled ? 1 : theme.DisabledOpacity;

		if (!DrawMaterial(canvas, radius))
		{
			var fill = new RenderPaint { IsAntialias = true };
			if (HasCustomBackground)
				MgPaints.Apply(fill, Background, bounds);
			else
				fill.Color = theme.Primary;
			fill.Color = fill.Color.WithOpacity(opacity);
			canvas.DrawRoundRect(shape, fill);
		}

		// State layer: a translucent wash of the foreground color, as Material does.
		var state = !IsEffectivelyEnabled ? 0 : IsPressed ? 0.16 : IsPointerOver ? 0.08 : 0;
		if (state > 0)
		{
			var wash = new RenderPaint { IsAntialias = true, Color = ForegroundColor.WithOpacity(state) };
			canvas.DrawRoundRect(shape, wash);
		}

		if (_stroke is not null && _strokeThickness > 0)
		{
			var stroke = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = (float)_strokeThickness };
			if (MgPaints.Apply(stroke, _stroke, bounds))
			{
				var inset = (float)_strokeThickness / 2;
				var inner = MgPaints.RoundRect(bounds.Inflate(-inset, -inset), Math.Max(0, radius - inset));
				canvas.DrawRoundRect(inner, stroke);
			}
		}
	}

	protected override void OnDraw(MgCanvas canvas)
	{
		var opacity = IsEffectivelyEnabled ? 1f : MgTheme.Current.DisabledOpacity;
		var (image, text, layout, _) = Arrange(new Size(Width - _padding.HorizontalThickness, Height - _padding.VerticalThickness));
		if (_image is not null)
		{
			var paint = new RenderPaint { Color = RenderColors.White.WithOpacity(opacity) };
			canvas.DrawImage(_image, image.Offset(_padding.Left, _padding.Top).ToRenderRect(), new RenderSamplingOptions(RenderFilterMode.Linear, RenderMipmapMode.Linear), paint);
		}
		layout?.Draw(canvas, (float)(_padding.Left + text.X), (float)(_padding.Top + text.Y), (float)layout.Size.Width, opacity);
	}

	double? IMgTextBaseline.FirstBaseline
	{
		get
		{
			if (_text.Length == 0)
				return null;
			var (_, text, layout, _) = Arrange(new Size(Width - _padding.HorizontalThickness, Height - _padding.VerticalThickness));
			return MgTextBaselines.Of(layout!, _padding.Top + text.Y);
		}
	}

	protected override void OnDrawOverlay(MgCanvas canvas)
	{
		if (IsFocused && Root?.ShowFocusRings == true)
			MgControlChrome.DrawFocusRing(canvas, Bounds, _cornerRadius >= 0 ? _cornerRadius : MgTheme.Current.CornerRadius);
	}

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		if (e.Buttons != MgPointerButtons.Primary && e.Device == MgPointerDevice.Mouse)
			return;
		e.Handled = true;
		Pressed?.Invoke(this, EventArgs.Empty);
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		Released?.Invoke(this, EventArgs.Empty);
		var inside = e.Position.X >= 0 && e.Position.Y >= 0 && e.Position.X <= Width && e.Position.Y <= Height;
		if (inside && IsEffectivelyEnabled)
			Clicked?.Invoke(this, EventArgs.Empty);
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e) => Released?.Invoke(this, EventArgs.Empty);

	protected override void OnKeyDown(MgKeyEventArgs e)
	{
		if (e.Key is " " or "Enter" && !e.IsRepeat)
		{
			e.Handled = true;
			Pressed?.Invoke(this, EventArgs.Empty);
			Released?.Invoke(this, EventArgs.Empty);
			Clicked?.Invoke(this, EventArgs.Empty);
		}
	}
}

/// <summary>The side of a button's text that its image is on.</summary>
public enum MgImagePosition
{
	Left,
	Top,
	Right,
	Bottom,
}

/// <summary>Drawing shared by the controls.</summary>
public static class MgControlChrome
{
	public static void DrawFocusRing(MgCanvas canvas, Rect bounds, double radius)
	{
		var theme = MgTheme.Current;
		var width = theme.FocusRingWidth;
		var paint = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = width, Color = theme.Primary };
		var outset = width / 2 + 1.5;
		var ring = MgPaints.RoundRect(bounds.Inflate(outset, outset), radius + outset);
		canvas.DrawRoundRect(ring, paint);
	}
}
