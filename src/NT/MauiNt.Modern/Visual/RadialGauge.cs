// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>
/// A value on an arc (a full ring by default, or a gauge with <see cref="SweepAngle"/> 240 or 180), with the value
/// and a label in the middle. Palette names <c>RadialGauge.&lt;Tone&gt;</c>, <c>RadialGauge.Track</c>,
/// <c>RadialGauge.Value</c>, <c>RadialGauge.Label</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class RadialGauge : ModernView
{
	public static readonly BindableProperty ValueProperty = Prop<RadialGauge, double>(nameof(Value), 0.0);
	public static readonly BindableProperty MinimumProperty = Prop<RadialGauge, double>(nameof(Minimum), 0.0);
	public static readonly BindableProperty MaximumProperty = Prop<RadialGauge, double>(nameof(Maximum), 100.0);
	public static readonly BindableProperty ToneProperty = Prop<RadialGauge, ModernTone>(nameof(Tone), ModernTone.Primary);
	public static readonly BindableProperty LabelProperty = Prop<RadialGauge, string?>(nameof(Label), null);
	public static readonly BindableProperty ValueFormatProperty = Prop<RadialGauge, string?>(nameof(ValueFormat), "{0:0}%");
	public static readonly BindableProperty SweepAngleProperty = Prop<RadialGauge, double>(nameof(SweepAngle), 360.0);
	public static readonly BindableProperty ThicknessProperty = Prop<RadialGauge, double>(nameof(Thickness), 0.0);
	public static readonly BindableProperty ShowKnobProperty = Prop<RadialGauge, bool>(nameof(ShowKnob), false);

	/// <summary>Gets or sets the value.</summary>
	public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

	/// <summary>Gets or sets the minimum.</summary>
	public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }

	/// <summary>Gets or sets the maximum.</summary>
	public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

	/// <summary>Gets or sets the tone.</summary>
	public ModernTone Tone { get => (ModernTone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }

	/// <summary>Gets or sets the label under the value.</summary>
	public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

	/// <summary>Gets or sets the value's format (<c>{0}</c> is the value, <c>{1}</c> the percentage); null hides it.</summary>
	public string? ValueFormat { get => (string?)GetValue(ValueFormatProperty); set => SetValue(ValueFormatProperty, value); }

	/// <summary>Gets or sets the arc's sweep in degrees (360: a ring; 240 or 180: a gauge open at the bottom).</summary>
	public double SweepAngle { get => (double)GetValue(SweepAngleProperty); set => SetValue(SweepAngleProperty, value); }

	/// <summary>Gets or sets the arc's thickness; 0 for 9% of the size.</summary>
	public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

	/// <summary>Gets or sets whether a knob marks the value's end.</summary>
	public bool ShowKnob { get => (bool)GetValue(ShowKnobProperty); set => SetValue(ShowKnobProperty, value); }

	protected override bool TracksHover => false;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var size = Math.Min(120, double.IsInfinity(widthConstraint) ? 120 : widthConstraint);
		return new Size(size, SweepAngle <= 180 ? size * 0.62 : size);
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		var sweep = Math.Clamp(SweepAngle, 10, 360);
		var half = sweep <= 180;
		var size = half ? Math.Min(bounds.Width, bounds.Height * 2 / 1.24f) : Math.Min(bounds.Width, bounds.Height);
		var thickness = (float)(Thickness > 0 ? Thickness : Math.Max(4, size * 0.09));
		var radius = size / 2 - thickness / 2 - 1;
		var cx = bounds.Center.X;
		var cy = half ? bounds.Y + size / 2 + 1 : bounds.Center.Y;
		var start = 360 - sweep / 2;
		var range = Maximum - Minimum;
		var fraction = range <= 0 ? 0 : Math.Clamp((Value - Minimum) / range, 0, 1);
		var tone = ModernTones.Strong(this, "RadialGauge", Tone);

		canvas.StrokeSize = thickness;
		canvas.StrokeLineCap = LineCap.Round;
		canvas.StrokeColor = ModernTones.Track(this, "RadialGauge");
		canvas.DrawPath(ArcPath(cx, cy, radius, start, sweep));
		if (fraction > 0)
		{
			canvas.StrokeColor = tone;
			canvas.DrawPath(ArcPath(cx, cy, radius, start, sweep * fraction));
		}
		if (ShowKnob)
		{
			var p = OnCircle(cx, cy, radius, start + sweep * fraction);
			canvas.FillColor = Palette("RadialGauge.Knob", "#FFFFFF", "#1E222A", "ViewBackground");
			canvas.FillCircle(p, thickness * 0.32f);
		}

		var valueText = ValueFormat is null ? null : string.Format(System.Globalization.CultureInfo.CurrentCulture, ValueFormat, Value, fraction * 100);
		var valueSize = Math.Max(11, size * (half ? 0.2f : 0.18f));
		var labelSize = Math.Max(9, size * 0.075f);
		var hasLabel = !string.IsNullOrEmpty(Label);
		var centerY = half ? cy - valueSize * 0.55f : cy;
		if (valueText is not null)
		{
			var top = hasLabel ? centerY - valueSize * 0.75f : centerY - valueSize * 0.65f;
			DrawText(canvas, valueText, cx - size / 2, top, valueSize, Palette("RadialGauge.Value", "#14223B", "#E6EAF2", "WindowForeground"), FontWeights.Medium, HorizontalAlignment.Center, size, valueSize * 1.3f);
		}
		if (hasLabel)
		{
			var top = valueText is null ? centerY - labelSize * 0.65f : centerY + valueSize * 0.5f;
			DrawText(canvas, Label!.ToUpperInvariant(), cx - size / 2, top, labelSize, Palette("RadialGauge.Label", "#8491AA", "#8D99AE", "MutedForeground"), align: HorizontalAlignment.Center, width: size, height: labelSize * 1.4f, monospace: true);
		}
	}
}
