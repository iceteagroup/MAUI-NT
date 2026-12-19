// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>
/// A color picker: a saturation and value square for the hue, a hue bar, an optional
/// alpha bar, the color as a swatch with its hex code, and a row of preset swatches. Drag in the square or the bars, or
/// click a swatch. <see cref="Color"/> is two-way. Palette names <c>ColorPicker.Border</c>, <c>ColorPicker.Text</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class ColorPicker : ModernView
{
	public static readonly BindableProperty ColorProperty = Prop<ColorPicker, Color>(nameof(Color), Colors.DodgerBlue, mode: BindingMode.TwoWay,
		changed: (p, o, n) => p.OnColorChanged(o, n));
	public static readonly BindableProperty ShowAlphaProperty = Prop<ColorPicker, bool>(nameof(ShowAlpha), false, measure: true);
	public static readonly BindableProperty PresetsProperty = Prop<ColorPicker, IList<Color>?>(nameof(Presets), null, measure: true);

	// HSV kept apart from the color so the hue survives grays and black.
	double _hue, _saturation, _value;
	bool _updating;

	public ColorPicker()
	{
		SyncFromColor(Color);
	}

	/// <summary>Gets or sets the color.</summary>
	public Color Color { get => (Color)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

	/// <summary>Gets or sets whether an alpha bar shows.</summary>
	public bool ShowAlpha { get => (bool)GetValue(ShowAlphaProperty); set => SetValue(ShowAlphaProperty, value); }

	/// <summary>Gets or sets the preset swatches; null: a default palette.</summary>
	public IList<Color>? Presets { get => (IList<Color>?)GetValue(PresetsProperty); set => SetValue(PresetsProperty, value); }

	/// <summary>Raised when the color changed.</summary>
	public event EventHandler<ColorChangedEventArgs>? ColorChanged;

	static readonly Color[] s_defaults =
	[
		Color.FromArgb("#EF4444"), Color.FromArgb("#F97316"), Color.FromArgb("#F59E0B"), Color.FromArgb("#22C55E"), Color.FromArgb("#14B8A6"),
		Color.FromArgb("#0EA5E9"), Color.FromArgb("#4F46E5"), Color.FromArgb("#A855F7"), Color.FromArgb("#EC4899"), Color.FromArgb("#64748B"),
		Colors.Black, Colors.White,
	];

	const float SquareHeight = 150;
	const float BarHeight = 14;
	const float SwatchSize = 22;

	IList<Color> Swatches => Presets ?? s_defaults;

	void OnColorChanged(Color old, Color color)
	{
		if (!_updating)
			SyncFromColor(color);
		ColorChanged?.Invoke(this, new ColorChangedEventArgs(old, color));
	}

	void SyncFromColor(Color color)
	{
		var (r, g, b) = (color.Red, color.Green, color.Blue);
		var max = Math.Max(r, Math.Max(g, b));
		var min = Math.Min(r, Math.Min(g, b));
		var delta = max - min;
		if (delta > 0.0001)
		{
			double h = max == r ? (g - b) / delta % 6 : max == g ? (b - r) / delta + 2 : (r - g) / delta + 4;
			_hue = (h * 60 + 360) % 360;
		}
		_saturation = max <= 0 ? 0 : delta / max;
		_value = max;
	}

	void SetFromHsv(double? alpha = null)
	{
		_updating = true;
		try
		{
			var c = Color.FromHsva((float)(_hue / 360), (float)_saturation, (float)_value, (float)(alpha ?? Color.Alpha));
			Color = c;
		}
		finally
		{
			_updating = false;
		}
	}

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var width = Math.Min(320, double.IsInfinity(widthConstraint) ? 320 : widthConstraint);
		var perRow = Math.Max(1, (int)((width + 6) / (SwatchSize + 6)));
		var rows = (Swatches.Count + perRow - 1) / perRow;
		return new Size(width,
			SquareHeight + 12 + BarHeight + (ShowAlpha ? 12 + BarHeight : 0) + 14 + 30 + 12 + rows * (SwatchSize + 6));
	}

	RectF _square, _hueBar, _alphaBar;

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var border = Palette("ColorPicker.Border", "#D5DAE4", "#3D4452", "Border");
		var text = ModernTones.Text(this, "ColorPicker");

		// The square: white to the hue across, black down.
		_square = new RectF(bounds.X, bounds.Y, bounds.Width, SquareHeight);
		SetPart("square", _square);
		var hueColor = Color.FromHsv((float)(_hue / 360), 1, 1);
		canvas.SetFillPaint(new LinearGradientPaint([new PaintGradientStop(0, Colors.White), new PaintGradientStop(1, hueColor)], new Point(0, 0.5), new Point(1, 0.5)), _square);
		canvas.FillRoundedRectangle(_square, 6);
		canvas.SetFillPaint(new LinearGradientPaint([new PaintGradientStop(0, Colors.Transparent), new PaintGradientStop(1, Colors.Black)], new Point(0.5, 0), new Point(0.5, 1)), _square);
		canvas.FillRoundedRectangle(_square, 6);
		var knob = new PointF(_square.X + (float)(_saturation * _square.Width), _square.Y + (float)((1 - _value) * _square.Height));
		canvas.StrokeColor = Colors.White;
		canvas.StrokeSize = 2.5f;
		canvas.DrawCircle(knob, 7);
		canvas.StrokeColor = Color.FromRgba(0, 0, 0, 90);
		canvas.StrokeSize = 1;
		canvas.DrawCircle(knob, 8.5f);

		// The hue bar.
		var y = _square.Bottom + 12;
		_hueBar = new RectF(bounds.X, y, bounds.Width, BarHeight);
		SetPart("hue", _hueBar);
		var stops = Enumerable.Range(0, 7).Select(i => new PaintGradientStop(i / 6f, Color.FromHsv(i / 6f % 1, 1, 1))).ToArray();
		canvas.SetFillPaint(new LinearGradientPaint(stops, new Point(0, 0.5), new Point(1, 0.5)), _hueBar);
		canvas.FillRoundedRectangle(_hueBar, BarHeight / 2);
		DrawThumb(canvas, _hueBar.X + (float)(_hue / 360 * _hueBar.Width), _hueBar.Center.Y, hueColor);
		y = _hueBar.Bottom;

		if (ShowAlpha)
		{
			y += 12;
			_alphaBar = new RectF(bounds.X, y, bounds.Width, BarHeight);
			SetPart("alpha", _alphaBar);
			canvas.FillColor = Color.FromArgb("#E5E7EB");
			canvas.FillRoundedRectangle(_alphaBar, BarHeight / 2);
			var opaque = Color.WithAlpha(1);
			canvas.SetFillPaint(new LinearGradientPaint([new PaintGradientStop(0, opaque.WithAlpha(0)), new PaintGradientStop(1, opaque)], new Point(0, 0.5), new Point(1, 0.5)), _alphaBar);
			canvas.FillRoundedRectangle(_alphaBar, BarHeight / 2);
			DrawThumb(canvas, _alphaBar.X + Color.Alpha * _alphaBar.Width, _alphaBar.Center.Y, Color);
			y = _alphaBar.Bottom;
		}

		// The color and its hex code.
		y += 14;
		var swatch = new RectF(bounds.X, y, 30, 30);
		canvas.FillColor = Color;
		canvas.FillRoundedRectangle(swatch, 6);
		canvas.StrokeColor = border;
		canvas.StrokeSize = 1;
		canvas.DrawRoundedRectangle(swatch, 6);
		DrawText(canvas, Hex, swatch.Right + 10, y, 14, text, FontWeights.SemiBold, height: 30, monospace: true);
		var rgb = $"RGB {(int)(Color.Red * 255)}, {(int)(Color.Green * 255)}, {(int)(Color.Blue * 255)}";
		DrawText(canvas, rgb, swatch.Right + 110, y, 12, ModernTones.Muted(this, "ColorPicker"), height: 30, width: bounds.Right - swatch.Right - 110);
		y += 30 + 12;

		// The presets.
		var perRow = Math.Max(1, (int)((bounds.Width + 6) / (SwatchSize + 6)));
		for (var i = 0; i < Swatches.Count; i++)
		{
			var rect = new RectF(bounds.X + i % perRow * (SwatchSize + 6), y + i / perRow * (SwatchSize + 6), SwatchSize, SwatchSize);
			SetPart($"preset:{i}", rect);
			canvas.FillColor = Swatches[i];
			canvas.FillRoundedRectangle(rect, 5);
			canvas.StrokeColor = HoverPart == $"preset:{i}" ? text : border;
			canvas.StrokeSize = 1;
			canvas.DrawRoundedRectangle(rect, 5);
		}
	}

	static void DrawThumb(ICanvas canvas, float x, float y, Color color)
	{
		canvas.FillColor = color.WithAlpha(1);
		canvas.FillCircle(x, y, 8);
		canvas.StrokeColor = Colors.White;
		canvas.StrokeSize = 2.5f;
		canvas.DrawCircle(x, y, 8);
		canvas.StrokeColor = Color.FromRgba(0, 0, 0, 80);
		canvas.StrokeSize = 1;
		canvas.DrawCircle(x, y, 9.5f);
	}

	/// <summary>Gets the color as #RRGGBB (or #AARRGGBB when it is not opaque).</summary>
	public string Hex => Color.Alpha < 1 ? Color.ToArgbHex(true) : Color.ToRgbaHex(false);

	void Pick(PointF point, string? part)
	{
		switch (part)
		{
			case "square":
				_saturation = Math.Clamp((point.X - _square.X) / _square.Width, 0, 1);
				_value = 1 - Math.Clamp((point.Y - _square.Y) / _square.Height, 0, 1);
				SetFromHsv();
				break;
			case "hue":
				_hue = Math.Clamp((point.X - _hueBar.X) / _hueBar.Width, 0, 1) * 359.9;
				SetFromHsv();
				break;
			case "alpha":
				SetFromHsv(Math.Clamp((point.X - _alphaBar.X) / _alphaBar.Width, 0, 1));
				break;
		}
		Invalidate();
	}

	protected override void OnPressed(PointF point, string? part) => Pick(point, part);

	protected override void OnDragged(PointF point, string? pressedPart) => Pick(point, pressedPart);

	protected override void OnClicked(PointF point, string? part)
	{
		if (part is not null && part.StartsWith("preset:", StringComparison.Ordinal) && int.TryParse(part.AsSpan(7), out var index) && index < Swatches.Count)
			Color = Swatches[index];
	}

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("set_color", "Sets the color.", Param("value", typeof(string), "A color: #RRGGBB, #AARRGGBB or a name (Red)."));
		yield return Action("set_hsv", "Sets the color by hue (0-360), saturation and value (0-1).",
			Param("hue", typeof(double), "Hue."), Param("saturation", typeof(double), "Saturation."), Param("value", typeof(double), "Value."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "set_color":
			{
				var text = Convert.ToString(arguments.GetValueOrDefault("value"), CultureInfo.InvariantCulture) ?? "";
				Color = text.StartsWith('#') ? Color.FromArgb(text) : (Color?)typeof(Colors).GetField(text, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.IgnoreCase)?.GetValue(null)
					?? throw new AutomationException($"not a color: '{text}'");
				return Report(("color", Hex));
			}
			case "set_hsv":
				_hue = Convert.ToDouble(arguments.GetValueOrDefault("hue") ?? 0, CultureInfo.InvariantCulture) % 360;
				_saturation = Math.Clamp(Convert.ToDouble(arguments.GetValueOrDefault("saturation") ?? 1, CultureInfo.InvariantCulture), 0, 1);
				_value = Math.Clamp(Convert.ToDouble(arguments.GetValueOrDefault("value") ?? 1, CultureInfo.InvariantCulture), 0, 1);
				SetFromHsv();
				return Report(("color", Hex));
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}
}

/// <summary>The color of a <see cref="ColorPicker"/> changed.</summary>
public sealed class ColorChangedEventArgs(Color oldColor, Color newColor) : EventArgs
{
	public Color OldColor { get; } = oldColor;

	public Color NewColor { get; } = newColor;
}
