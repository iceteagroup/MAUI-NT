using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace Microsoft.Maui.Platform.MauiGraphics.Handlers;

/// <summary>IndicatorView's dots: tap one to move the position.</summary>
public class MgIndicatorView : MgView
{
	public MgIndicatorView()
	{
		HandlesInput = true;
		Cursor = MgCursor.Hand;
	}

	public event EventHandler<int>? PositionTapped;

	public int Count { get; set; }
	public int Position { get; set; }
	public int MaximumVisible { get; set; } = int.MaxValue;
	public bool HideSingle { get; set; } = true;
	public double IndicatorSize { get; set; } = 6;
	public Paint? IndicatorColor { get; set; }
	public Paint? SelectedIndicatorColor { get; set; }
	public bool Square { get; set; }

	const double Spacing = 8;

	int Visible => Math.Min(Count, Math.Max(0, MaximumVisible));

	public override Size Measure(double widthConstraint, double heightConstraint)
	{
		if (Count == 0 || (Count == 1 && HideSingle))
			return Size.Zero;
		var size = Math.Max(IndicatorSize, 1);
		return new Size(Visible * size + (Visible - 1) * Spacing + 8, size + 8);
	}

	double StartX(double size) => (Width - (Visible * size + (Visible - 1) * Spacing)) / 2;

	protected override void OnDraw(MgCanvas canvas)
	{
		if (Count == 0 || (Count == 1 && HideSingle))
			return;
		var theme = MgTheme.Current;
		var size = Math.Max(IndicatorSize, 1);
		var x = StartX(size);
		var y = (Height - size) / 2;
		var paint = new RenderPaint { IsAntialias = true };
		for (var i = 0; i < Visible; i++)
		{
			var rect = new Rect(x + i * (size + Spacing), y, size, size);
			var selected = i == Position;
			var fill = selected ? SelectedIndicatorColor : IndicatorColor;
			if (!MgPaints.Apply(paint, fill, rect))
				paint.Color = selected ? theme.Primary : theme.OnSurfaceMuted.WithOpacity(0.4);
			if (Square)
				canvas.DrawRect(rect.ToRenderRect(), paint);
			else
				canvas.DrawOval(rect.ToRenderRect(), paint);
		}
	}

	protected override void OnPointerPressed(MgPointerEventArgs e) => e.Handled = true;

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		var size = Math.Max(IndicatorSize, 1);
		var index = (int)Math.Floor((e.Position.X - StartX(size) + Spacing / 2) / (size + Spacing));
		if (index >= 0 && index < Visible)
			PositionTapped?.Invoke(this, index);
	}
}

public class IndicatorViewHandler : MgViewHandler<IIndicatorView, MgIndicatorView>
{
	public static IPropertyMapper<IIndicatorView, IndicatorViewHandler> Mapper =
		new PropertyMapper<IIndicatorView, IndicatorViewHandler>(MgViewHandler.ViewMapper)
		{
			[nameof(IIndicatorView.Count)] = MapAll,
			[nameof(IIndicatorView.Position)] = MapAll,
			[nameof(IIndicatorView.HideSingle)] = MapAll,
			[nameof(IIndicatorView.MaximumVisible)] = MapAll,
			[nameof(IIndicatorView.IndicatorSize)] = MapAll,
			[nameof(IIndicatorView.IndicatorColor)] = MapAll,
			[nameof(IIndicatorView.SelectedIndicatorColor)] = MapAll,
			[nameof(IIndicatorView.IndicatorsShape)] = MapAll,
		};

	public IndicatorViewHandler() : base(Mapper)
	{
	}

	protected override MgIndicatorView CreatePlatformView() => new();

	protected override void ConnectHandler(MgIndicatorView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.PositionTapped += OnTapped;
	}

	protected override void DisconnectHandler(MgIndicatorView platformView)
	{
		platformView.PositionTapped -= OnTapped;
		base.DisconnectHandler(platformView);
	}

	void OnTapped(object? sender, int position)
	{
		if (CurrentView is { } view)
			view.Position = position;
	}

	static void MapAll(IndicatorViewHandler handler, IIndicatorView view)
	{
		var node = handler.PlatformView;
		node.Count = view.Count;
		node.Position = view.Position;
		node.HideSingle = view.HideSingle;
		node.MaximumVisible = view.MaximumVisible;
		node.IndicatorSize = view.IndicatorSize;
		node.IndicatorColor = view.IndicatorColor;
		node.SelectedIndicatorColor = view.SelectedIndicatorColor;
		node.Square = view.IndicatorsShape is Microsoft.Maui.Controls.Shapes.Rectangle or Microsoft.Maui.Controls.Shapes.RoundRectangle;
		handler.InvalidateNativeMeasure();
		node.InvalidateLayout();
		node.Invalidate();
	}
}

/// <summary>A radio button: a ring with a dot and its content, a text or a view; or the view of a ControlTemplate instead.</summary>
public class MgRadioButtonView : MgToggleBase
{
	bool _isChecked;
	string _text = "";
	TextLayout? _layout;

	public MgRadioButtonView()
	{
		Semantics.Role = MgSemanticRole.RadioButton;
	}

	public event EventHandler? Checked;

	protected internal override string? SemanticText => _content is null ? _text : null;

	protected internal override bool SemanticMergesDescendants => _content is not null;

	protected internal override bool? SemanticChecked => _isChecked;

	public Color? TextColor { get; set; }
	public Font Font { get; set; } = Font.Default;
	public double CharacterSpacing { get; set; }

	/// <summary>The color of the border around the control when it has a <see cref="BorderWidth"/>; else the ring's.</summary>
	public Color? BorderColor { get; set; }
	public double BorderWidth { get; set; }
	public double CornerRadius { get; set; }

	/// <summary>Where the content is, past the ring.</summary>
	public const double ContentX = 36;

	MgView? _content;

	/// <summary>The view shown instead of a text.</summary>
	public MgView? Content
	{
		get => _content;
		set
		{
			if (_content == value)
				return;
			if (_content is not null)
				Remove(_content);
			_content = value;
			if (value is not null)
				Add(value);
			InvalidateLayout();
		}
	}

	/// <summary><see cref="Content"/> is the whole control, from its ControlTemplate: it has no ring of its own.</summary>
	public bool IsTemplated { get; set; }

	public string Text
	{
		get => _text;
		set
		{
			_text = value ?? "";
			_layout = null;
			Invalidate();
		}
	}

	public bool IsChecked
	{
		get => _isChecked;
		set
		{
			if (_isChecked == value)
				return;
			_isChecked = value;
			AnimateTo(value ? 1 : 0, Root is not null);
		}
	}

	protected override void OnThemeChanged()
	{
		_layout = null;
		base.OnThemeChanged();
	}

	TextLayout Layout => _layout ??= new TextLayout(_text, TextStyle.From(Font, TextColor?.ToRender() ?? MgTheme.Current.OnSurface, CharacterSpacing), new TextLayoutOptions());

	protected override void Activate()
	{
		if (_isChecked)
			return;
		IsChecked = true;
		Checked?.Invoke(this, EventArgs.Empty);
	}

	public override Size Measure(double widthConstraint, double heightConstraint)
	{
		var text = _text.Length > 0 ? Layout.Size : Size.Zero;
		return new Size(32 + (text.Width > 0 ? text.Width + 4 : 0), Math.Max(32, text.Height));
	}

	protected override void DrawBackground(MgCanvas canvas)
	{
		if (CornerRadius <= 0 && BorderWidth <= 0)
		{
			base.DrawBackground(canvas);
			return;
		}
		var fill = new RenderPaint { IsAntialias = true };
		if (MgPaints.Apply(fill, Background, Bounds))
			canvas.DrawRoundRect(MgPaints.RoundRect(Bounds, Math.Max(0, CornerRadius)), fill);
		if (BorderWidth <= 0 || BorderColor is null || IsTemplated)
			return;
		var inset = BorderWidth / 2;
		var stroke = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = (float)BorderWidth, Color = BorderColor.ToRender().WithOpacity(EnabledOpacity(this)) };
		canvas.DrawRoundRect(MgPaints.RoundRect(Bounds.Inflate(-inset, -inset), Math.Max(0, CornerRadius - inset)), stroke);
	}

	protected override void OnDraw(MgCanvas canvas)
	{
		if (IsTemplated)
			return;
		var theme = MgTheme.Current;
		var opacity = EnabledOpacity(this);
		var center = new RenderPoint(16, (float)Height / 2);
		DrawHalo(canvas, center, 18, theme.Primary);
		var paint = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = 2 };
		var p = (float)Progress;
		paint.Color = ((BorderWidth > 0 ? null : BorderColor?.ToRender()) ?? (p > 0.5 ? theme.Primary : theme.OnSurfaceMuted)).WithOpacity(opacity);
		canvas.DrawCircle(center, 9, paint);
		if (p > 0)
		{
			paint.Style = RenderPaintStyle.Fill;
			paint.Color = theme.Primary.WithOpacity(opacity);
			canvas.DrawCircle(center, 5 * p, paint);
		}
		if (_text.Length > 0 && _content is null)
			Layout.Draw(canvas, (float)ContentX, (float)(Height - Layout.Size.Height) / 2, (float)Layout.Size.Width, opacity);
	}

	protected override void OnDrawOverlay(MgCanvas canvas)
	{
		if (IsFocused && Root?.ShowFocusRings == true)
			MgControlChrome.DrawFocusRing(canvas, IsTemplated ? Bounds : new Rect(7, Height / 2 - 9, 18, 18), IsTemplated ? Math.Max(0, CornerRadius) : 9);
	}
}

/// <summary>
/// RadioButton. With a ControlTemplate it shows the template's view; without one, a drawn ring and its content, a text or a
/// view. Checking unchecks the group through MAUI.
/// </summary>
public class RadioButtonHandler : MgViewHandler<IRadioButton, MgRadioButtonView>
{
	public static IPropertyMapper<IRadioButton, RadioButtonHandler> Mapper =
		new PropertyMapper<IRadioButton, RadioButtonHandler>(MgViewHandler.ViewMapper)
		{
			[nameof(IRadioButton.IsChecked)] = (h, v) => h.PlatformView.IsChecked = v.IsChecked,
			[nameof(IContentView.Content)] = MapContent,
			[nameof(TemplatedView.ControlTemplate)] = MapContent,
			[nameof(ITextStyle.TextColor)] = MapContent,
			[nameof(ITextStyle.Font)] = MapContent,
			[nameof(ITextStyle.CharacterSpacing)] = MapContent,
			[nameof(RadioButton.TextTransform)] = MapContent,
			[nameof(IButtonStroke.StrokeColor)] = MapBorder,
			[nameof(IButtonStroke.StrokeThickness)] = MapBorder,
			[nameof(IButtonStroke.CornerRadius)] = MapBorder,
		};

	public RadioButtonHandler() : base(Mapper)
	{
	}

	protected override MgRadioButtonView CreatePlatformView() => new();

	protected override void ConnectHandler(MgRadioButtonView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.Checked += OnChecked;
	}

	protected override void DisconnectHandler(MgRadioButtonView platformView)
	{
		platformView.Checked -= OnChecked;
		base.DisconnectHandler(platformView);
	}

	void OnChecked(object? sender, EventArgs e)
	{
		if (CurrentView is { } view)
			view.IsChecked = true;
	}

	static void MapBorder(RadioButtonHandler handler, IRadioButton view)
	{
		handler.PlatformView.BorderColor = view.StrokeColor;
		handler.PlatformView.BorderWidth = view.StrokeThickness;
		handler.PlatformView.CornerRadius = view.CornerRadius;
		handler.PlatformView.Invalidate();
	}

	// The view that is the content without a template, which the radio button has as its child then.
	View? _contentView;
	Size _measuredConstraints = new(-1, -1);

	/// <summary>The view that is shown: its content's, or its template's.</summary>
	IView? Shown => VirtualView.PresentedContent;

	void SetContentView(View? content)
	{
		if (_contentView == content)
			return;
		if (_contentView is not null && _contentView.Parent == VirtualView)
			(VirtualView as Element)?.RemoveLogicalChild(_contentView);
		_contentView = content;
		if (content is { Parent: null })
			(VirtualView as Element)?.AddLogicalChild(content);
	}

	public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
	{
		if (Shown is not { } shown)
			return base.GetDesiredSize(widthConstraint, heightConstraint);
		var (wc, hc) = MgViewHandler.ConstrainToView(VirtualView, widthConstraint, heightConstraint);
		var size = MeasureShown(shown, wc, hc);
		return MgViewHandler.ApplySizeRequests(VirtualView, widthConstraint, heightConstraint, size);
	}

	Size MeasureShown(IView shown, double width, double height)
	{
		_measuredConstraints = new Size(width, height);
		if (PlatformView.IsTemplated)
			return VirtualView.CrossPlatformMeasure(width, height);
		var size = shown.Measure(Math.Max(0, width - MgRadioButtonView.ContentX), height);
		return new Size(size.Width + MgRadioButtonView.ContentX, Math.Max(32, size.Height));
	}

	public override void PlatformArrange(Rect frame)
	{
		base.PlatformArrange(frame);
		if (Shown is not { } shown)
			return;
		if (_measuredConstraints != frame.Size)
			MeasureShown(shown, frame.Width, frame.Height);
		if (PlatformView.IsTemplated)
			VirtualView.CrossPlatformArrange(new Rect(Point.Zero, frame.Size));
		else
			shown.Arrange(new Rect(MgRadioButtonView.ContentX, 0, Math.Max(0, frame.Width - MgRadioButtonView.ContentX), frame.Height));
	}

	static void MapContent(RadioButtonHandler handler, IRadioButton view)
	{
		var shown = view.PresentedContent;
		handler.PlatformView.IsTemplated = shown is not null && !ReferenceEquals(shown, view.Content);
		handler.SetContentView(handler.PlatformView.IsTemplated ? null : shown as View);
		handler.PlatformView.Content = shown is null ? null : handler.ToPlatform(shown);
		if (shown is null)
		{
			var text = (view is RadioButton button ? button.ContentAsString() : view.Content?.ToString()) ?? "";
			handler.PlatformView.Text = view is RadioButton { TextTransform: var transform } ? Microsoft.Maui.Controls.Internals.TextTransformUtilities.GetTransformedText(text, transform) : text;
		}
		if (view is ITextStyle style)
		{
			handler.PlatformView.TextColor = style.TextColor;
			handler.PlatformView.Font = style.Font;
			handler.PlatformView.CharacterSpacing = style.CharacterSpacing;
		}
		handler.InvalidateNativeMeasure();
		handler.PlatformView.InvalidateLayout();
	}
}

/// <summary>A stepper: a pill with − and + halves.</summary>
public class MgStepperView : MgView
{
	// It draws its own focus indicator.
	protected internal override bool DrawsDefaultFocusRing => false;

	int _pressedHalf;

	public MgStepperView()
	{
		HandlesInput = true;
		IsFocusable = true;
		Cursor = MgCursor.Hand;
		Semantics.Role = MgSemanticRole.Stepper;
	}

	/// <summary>Steps up, or down when negative.</summary>
	public event EventHandler<int>? Stepped;

	/// <summary>The stepper's value as assistive technology reads it (the handler keeps it current).</summary>
	public string? ValueText { get; set; }

	/// <summary>The stepper's range, value and interval as assistive technology sees them (the handler keeps it current).</summary>
	public MgSemanticRange? Range { get; set; }

	protected internal override string? SemanticValue => ValueText;

	protected internal override MgSemanticRange? SemanticRange => Range;

	/// <summary>A screen reader's adjustment: the whole steps that come closest to the asked value, at least one toward it.</summary>
	protected internal override bool SemanticSetValue(double value)
	{
		if (Range is not { } range || value.Equals(range.Current))
			return false;
		var direction = value > range.Current ? 1 : -1;
		if (direction > 0 ? !CanIncrement : !CanDecrement)
			return false;
		var steps = range.Step > 0 ? Math.Abs(value - range.Current) / range.Step : 1;
		// The last step to an end of the range can be a shorter one.
		var toEnd = direction > 0 ? value >= range.Maximum : value <= range.Minimum;
		steps = Math.Clamp(toEnd ? Math.Ceiling(steps) : Math.Round(steps, MidpointRounding.AwayFromZero), 1, int.MaxValue);
		Stepped?.Invoke(this, direction * (int)steps);
		return true;
	}

	public bool CanDecrement { get; set; } = true;
	public bool CanIncrement { get; set; } = true;

	public override Size Measure(double widthConstraint, double heightConstraint) => new(104, MgTheme.Current.ControlHeight);

	const double NaturalWidth = 104;

	/// <summary>The control draws at its natural width (start-aligned) when its frame is wider.</summary>
	Rect Control
	{
		get
		{
			var width = Math.Min(Width, NaturalWidth);
			return new Rect(IsRightToLeft ? Width - width : 0, 0, width, Height);
		}
	}

	protected override bool HitTestSelf(Point point) => Control.Contains(point);

	protected override void OnDraw(MgCanvas canvas)
	{
		var theme = MgTheme.Current;
		var opacity = IsEffectivelyEnabled ? 1 : theme.DisabledOpacity;
		var control = Control;
		var rect = control.Inflate(-0.5, -0.5);
		var shape = MgPaints.RoundRect(rect, theme.CornerRadius);
		var paint = new RenderPaint { IsAntialias = true, Color = theme.Surface };
		canvas.DrawRoundRect(shape, paint);
		var mid = (float)(control.X + control.Width / 2);
		if (_pressedHalf != 0)
		{
			var save = canvas.Save();
			canvas.ClipRoundRect(shape, antialias: true);
			paint.Color = theme.OnSurface.WithOpacity(0.08);
			canvas.DrawRect(_pressedHalf < 0 ? (float)control.X : mid, 0, (float)control.Width / 2, (float)Height, paint);
			canvas.RestoreToCount(save);
		}
		paint.Style = RenderPaintStyle.Stroke;
		paint.StrokeWidth = 1;
		paint.Color = theme.Outline;
		canvas.DrawRoundRect(shape, paint);
		canvas.DrawLine(mid, 6, mid, (float)Height - 6, paint);

		paint.StrokeWidth = 2;
		paint.StrokeCap = RenderStrokeCap.Round;
		var cy = (float)Height / 2;
		var left = (float)(control.X + control.Width / 4);
		var right = (float)(control.X + control.Width * 3 / 4);
		paint.Color = theme.OnSurface.WithOpacity(opacity * (CanDecrement ? 1 : 0.38));
		canvas.DrawLine(left - 6, cy, left + 6, cy, paint);
		paint.Color = theme.OnSurface.WithOpacity(opacity * (CanIncrement ? 1 : 0.38));
		canvas.DrawLine(right - 6, cy, right + 6, cy, paint);
		canvas.DrawLine(right, cy - 6, right, cy + 6, paint);
		if (IsFocused && Root?.ShowFocusRings == true)
			MgControlChrome.DrawFocusRing(canvas, control, theme.CornerRadius);
	}

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		e.Handled = true;
		_pressedHalf = e.Position.X < Control.X + Control.Width / 2 ? -1 : 1;
		Invalidate();
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		var half = _pressedHalf;
		_pressedHalf = 0;
		Invalidate();
		var inside = e.Position.X >= 0 && e.Position.Y >= 0 && e.Position.X <= Width && e.Position.Y <= Height;
		if (inside && half != 0)
			Stepped?.Invoke(this, half);
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e)
	{
		_pressedHalf = 0;
		Invalidate();
	}

	protected override void OnKeyDown(MgKeyEventArgs e)
	{
		var direction = e.Key switch { "ArrowUp" or "ArrowRight" or "+" => 1, "ArrowDown" or "ArrowLeft" or "-" => -1, _ => 0 };
		if (direction != 0)
		{
			e.Handled = true;
			Stepped?.Invoke(this, direction);
		}
	}
}

public class StepperHandler : MgViewHandler<IStepper, MgStepperView>
{
	public static IPropertyMapper<IStepper, StepperHandler> Mapper =
		new PropertyMapper<IStepper, StepperHandler>(MgViewHandler.ViewMapper)
		{
			[nameof(IStepper.Value)] = MapLimits,
			[nameof(IStepper.Minimum)] = MapLimits,
			[nameof(IStepper.Maximum)] = MapLimits,
		};

	public StepperHandler() : base(Mapper)
	{
	}

	protected override MgStepperView CreatePlatformView() => new();

	protected override void ConnectHandler(MgStepperView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.Stepped += OnStepped;
	}

	protected override void DisconnectHandler(MgStepperView platformView)
	{
		platformView.Stepped -= OnStepped;
		base.DisconnectHandler(platformView);
	}

	void OnStepped(object? sender, int steps)
	{
		if (CurrentView is not { } view)
			return;
		view.Value = Math.Clamp(view.Value + steps * view.Interval, view.Minimum, view.Maximum);
	}

	static void MapLimits(StepperHandler handler, IStepper view)
	{
		handler.PlatformView.CanDecrement = view.Value > view.Minimum;
		handler.PlatformView.CanIncrement = view.Value < view.Maximum;
		handler.PlatformView.ValueText = view.Value.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);
		handler.PlatformView.Range = new MgSemanticRange(view.Minimum, view.Maximum, view.Value, view.Interval);
		handler.PlatformView.Invalidate();
	}
}

/// <summary>ImageButton: an image with the button's press feedback, stroke, corner radius and padding.</summary>
public class MgImageButtonView : MgImageView
{
	// It draws its own focus indicator.
	protected internal override bool DrawsDefaultFocusRing => false;

	public MgImageButtonView()
	{
		HandlesInput = true;
		IsFocusable = true;
		Cursor = MgCursor.Hand;
		Semantics.Role = MgSemanticRole.Button;
	}

	public event EventHandler? Pressed;
	public event EventHandler? Released;
	public event EventHandler? Clicked;

	public double CornerRadius { get; set; }
	public Color? StrokeColor { get; set; }
	public double StrokeThickness { get; set; }
	public Thickness Padding { get; set; }

	public override Size Measure(double widthConstraint, double heightConstraint)
	{
		var padding = ContentInsets;
		var image = base.Measure(widthConstraint - padding.HorizontalThickness, heightConstraint - padding.VerticalThickness);
		return new Size(image.Width + padding.HorizontalThickness, image.Height + padding.VerticalThickness);
	}

	/// <summary>The padding, inside the border: the image is drawn within both.</summary>
	Thickness ContentInsets
	{
		get
		{
			var border = StrokeColor is not null && StrokeThickness > 0 ? StrokeThickness : 0;
			return new Thickness(Padding.Left + border, Padding.Top + border, Padding.Right + border, Padding.Bottom + border);
		}
	}

	protected override void ClipChildren(MgCanvas canvas)
	{
	}

	protected override Rect? ChildClipBounds => null;

	/// <summary>The corner radius drawn: ImageButton's default is -1 (square corners).</summary>
	double Radius => Math.Max(0, CornerRadius);

	/// <summary>The background fills the rounded rectangle, not the whole bounds.</summary>
	protected override void DrawBackground(MgCanvas canvas)
	{
		if (Background is null || Background.IsNullOrEmpty())
			return;
		var paint = MgPaints.Fill(Background, Bounds);
		if (paint is null)
			return;
		paint.IsAntialias = true;
		canvas.DrawRoundRect(MgPaints.RoundRect(Bounds, Radius), paint);
	}

	protected override void OnDraw(MgCanvas canvas)
	{
		var save = canvas.Save();
		var shape = MgPaints.RoundRect(Bounds, Radius);
		// The image is clipped to the rounded rectangle (inside the border, which is drawn over it).
		if (Radius > 0)
			canvas.ClipRoundRect(shape, antialias: true);
		var padding = ContentInsets;
		canvas.Translate((float)padding.Left, (float)padding.Top);
		DrawImageIn(canvas, new Rect(0, 0, Math.Max(0, Width - padding.HorizontalThickness), Math.Max(0, Height - padding.VerticalThickness)));
		canvas.RestoreToCount(save);

		var state = !IsEffectivelyEnabled ? 0 : IsPressed ? 0.16 : IsPointerOver ? 0.08 : 0;
		if (state > 0)
		{
			var wash = new RenderPaint { IsAntialias = true, Color = MgTheme.Current.OnSurface.WithOpacity(state) };
			canvas.DrawRoundRect(shape, wash);
		}
		if (StrokeColor is not null && StrokeThickness > 0)
		{
			var stroke = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = (float)StrokeThickness, Color = StrokeColor.ToRender() };
			var inset = StrokeThickness / 2;
			var inner = MgPaints.RoundRect(Bounds.Inflate(-inset, -inset), Math.Max(0, Radius - inset));
			canvas.DrawRoundRect(inner, stroke);
		}
		if (IsFocused && Root?.ShowFocusRings == true)
			MgControlChrome.DrawFocusRing(canvas, Bounds, Radius);
	}

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		e.Handled = true;
		Pressed?.Invoke(this, EventArgs.Empty);
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		Released?.Invoke(this, EventArgs.Empty);
		if (e.Position.X >= 0 && e.Position.Y >= 0 && e.Position.X <= Width && e.Position.Y <= Height && IsEffectivelyEnabled)
			Clicked?.Invoke(this, EventArgs.Empty);
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e) => Released?.Invoke(this, EventArgs.Empty);

	protected override void OnKeyDown(MgKeyEventArgs e)
	{
		if (e.Key is " " or "Enter")
		{
			e.Handled = true;
			Pressed?.Invoke(this, EventArgs.Empty);
			Released?.Invoke(this, EventArgs.Empty);
			Clicked?.Invoke(this, EventArgs.Empty);
		}
	}
}

public class ImageButtonHandler : MgViewHandler<IImageButton, MgImageButtonView>
{
	public static IPropertyMapper<IImageButton, ImageButtonHandler> Mapper =
		new PropertyMapper<IImageButton, ImageButtonHandler>(MgViewHandler.ViewMapper)
		{
			[nameof(IImage.Aspect)] = (h, v) => h.PlatformView.Aspect = v.Aspect,
			[nameof(IImageSourcePart.Source)] = MapSource,
			[nameof(IButtonStroke.CornerRadius)] = MapStroke,
			[nameof(IButtonStroke.StrokeColor)] = MapStroke,
			[nameof(IButtonStroke.StrokeThickness)] = MapStroke,
			// Controls' ImageButton raises its own names for the stroke (IBorderElement's), not IButtonStroke's.
			["BorderColor"] = MapStroke,
			["BorderWidth"] = MapStroke,
			[nameof(IPadding.Padding)] = (h, v) => { h.PlatformView.Padding = v.Padding; h.InvalidateNativeMeasure(); h.PlatformView.InvalidateLayout(); },
		};

	public ImageButtonHandler() : base(Mapper)
	{
	}

	CancellationTokenSource? _load;

	protected override MgImageButtonView CreatePlatformView() => new();

	protected override void ConnectHandler(MgImageButtonView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.Pressed += OnPressed;
		platformView.Released += OnReleased;
		platformView.Clicked += OnClicked;
	}

	protected override void DisconnectHandler(MgImageButtonView platformView)
	{
		platformView.Pressed -= OnPressed;
		platformView.Released -= OnReleased;
		platformView.Clicked -= OnClicked;
		_load?.Cancel();
		base.DisconnectHandler(platformView);
	}

	void OnPressed(object? sender, EventArgs e) => CurrentView?.Pressed();
	void OnReleased(object? sender, EventArgs e) => CurrentView?.Released();
	void OnClicked(object? sender, EventArgs e) => CurrentView?.Clicked();

	static void MapStroke(ImageButtonHandler handler, IImageButton view)
	{
		handler.PlatformView.CornerRadius = view.CornerRadius;
		handler.PlatformView.StrokeColor = view.StrokeColor;
		handler.PlatformView.StrokeThickness = view.StrokeThickness;
		handler.PlatformView.Invalidate();
		// The border is inside the measured size.
		handler.InvalidateNativeMeasure();
		handler.PlatformView.InvalidateLayout();
	}

	static void MapSource(ImageButtonHandler handler, IImageButton view)
	{
		handler._load?.Cancel();
		var cts = handler._load = new CancellationTokenSource();
		view.UpdateIsLoading(true);
		_ = LoadAsync();

		async Task LoadAsync()
		{
			var (bitmap, scale) = await MgImages.LoadAsync(view.Source, null, cts.Token);
			if (cts.IsCancellationRequested)
				return;
			handler.PlatformView.ImageScale = scale;
			handler.PlatformView.Image = bitmap;
			handler.InvalidateNativeMeasure();
			handler.PlatformView.InvalidateLayout();
			view.UpdateIsLoading(false);
		}
	}
}
