// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>What a <see cref="KpiPanel"/> shows under its value.</summary>
public enum KpiIndicator
{
	None,
	Sparkline,
	Area,
	Progress,
	Gauge,
}

/// <summary>
/// A key figure card: an upper-case title, the value, a trend arrow with its change, a caption, and a sparkline, an
/// area, a progress bar or a small gauge. The accent strip on top takes the tone. Palette names
/// <c>KpiPanel.Background</c>, <c>KpiPanel.Border</c>, <c>KpiPanel.Text</c>, <c>KpiPanel.Muted</c>,
/// <c>KpiPanel.&lt;Tone&gt;</c>, <c>KpiPanel.Track</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class KpiPanel : ModernView
{
	public static readonly BindableProperty TitleProperty = Prop<KpiPanel, string?>(nameof(Title), null);
	public static readonly BindableProperty ValueProperty = Prop<KpiPanel, string?>(nameof(Value), null);
	public static readonly BindableProperty TrendProperty = Prop<KpiPanel, double>(nameof(Trend), double.NaN);
	public static readonly BindableProperty TrendTextProperty = Prop<KpiPanel, string?>(nameof(TrendText), null);
	public static readonly BindableProperty InvertTrendProperty = Prop<KpiPanel, bool>(nameof(InvertTrend), false);
	public static readonly BindableProperty CaptionProperty = Prop<KpiPanel, string?>(nameof(Caption), null);
	public static readonly BindableProperty ToneProperty = Prop<KpiPanel, ModernTone>(nameof(Tone), ModernTone.Primary);
	public static readonly BindableProperty IndicatorProperty = Prop<KpiPanel, KpiIndicator>(nameof(Indicator), KpiIndicator.Sparkline);
	public static readonly BindableProperty ValuesProperty = Prop<KpiPanel, IEnumerable?>(nameof(Values), null);
	public static readonly BindableProperty ProgressProperty = Prop<KpiPanel, double>(nameof(Progress), 0.0);
	public static readonly BindableProperty AccentEdgeProperty = Prop<KpiPanel, bool>(nameof(AccentEdge), true);

	/// <summary>Gets or sets the title.</summary>
	public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

	/// <summary>Gets or sets the value text ("$284k").</summary>
	public string? Value { get => (string?)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

	/// <summary>Gets or sets the change (positive up, negative down; NaN hides the trend).</summary>
	public double Trend { get => (double)GetValue(TrendProperty); set => SetValue(TrendProperty, value); }

	/// <summary>Gets or sets the trend's text; null formats <see cref="Trend"/> as a percentage.</summary>
	public string? TrendText { get => (string?)GetValue(TrendTextProperty); set => SetValue(TrendTextProperty, value); }

	/// <summary>Gets or sets whether a decrease is good (incidents, costs).</summary>
	public bool InvertTrend { get => (bool)GetValue(InvertTrendProperty); set => SetValue(InvertTrendProperty, value); }

	/// <summary>Gets or sets the caption under the value.</summary>
	public string? Caption { get => (string?)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }

	/// <summary>Gets or sets the tone.</summary>
	public ModernTone Tone { get => (ModernTone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }

	/// <summary>Gets or sets what shows at the bottom.</summary>
	public KpiIndicator Indicator { get => (KpiIndicator)GetValue(IndicatorProperty); set => SetValue(IndicatorProperty, value); }

	/// <summary>Gets or sets the sparkline's values.</summary>
	public IEnumerable? Values { get => (IEnumerable?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }

	/// <summary>Gets or sets the progress (0 to 1) of the progress bar or gauge.</summary>
	public double Progress { get => (double)GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }

	/// <summary>Gets or sets whether the tone's strip runs along the top edge.</summary>
	public bool AccentEdge { get => (bool)GetValue(AccentEdgeProperty); set => SetValue(AccentEdgeProperty, value); }

	/// <summary>Raised on a click.</summary>
	public event EventHandler? Clicked;

	string TrendShown => TrendText ?? $"{(Trend > 0 ? "+" : "")}{Trend.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture)}%";

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) => new(240, 140);

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		SetPart("panel", bounds);
		var radius = 8f;
		var panel = bounds.Inflate(-0.5f, -0.5f);
		var tone = ModernTones.Strong(this, "KpiPanel", Tone);
		var text = ModernTones.Text(this, "KpiPanel");
		var muted = ModernTones.Muted(this, "KpiPanel");
		canvas.FillColor = ModernTones.Background(this, "KpiPanel");
		canvas.FillRoundedRectangle(panel, radius);
		canvas.StrokeColor = HoverPart is not null ? ModernTheme.Mix(ModernTones.Border(this, "KpiPanel"), tone, 0.35) : ModernTones.Border(this, "KpiPanel");
		canvas.StrokeSize = 1;
		canvas.DrawRoundedRectangle(panel, radius);
		if (AccentEdge)
		{
			canvas.SaveState();
			var clip = new PathF();
			clip.AppendRoundedRectangle(panel, radius);
			canvas.ClipPath(clip);
			canvas.FillColor = tone;
			canvas.FillRectangle(panel.X, panel.Y, panel.Width, 3);
			canvas.RestoreState();
		}

		var pad = 16f;
		var x = bounds.X + pad;
		var w = bounds.Width - pad * 2;
		var y = bounds.Y + pad;
		DrawText(canvas, Title?.ToUpperInvariant(), x, y, 10.5f, muted, width: w, height: 14, monospace: true);
		y += 22;
		var valueSize = 28f;
		var valueWidth = MeasureText(Value, valueSize).Width;
		DrawText(canvas, Value, x, y, valueSize, text, width: Math.Min(w, valueWidth + 2), height: valueSize * 1.2f);
		if (!double.IsNaN(Trend))
		{
			var good = InvertTrend ? Trend < 0 : Trend > 0;
			var trendColor = Trend == 0 ? ModernTones.Strong(this, "KpiPanel", ModernTone.Neutral) : good ? ModernTones.Strong(this, "KpiPanel", ModernTone.Success) : ModernTones.Strong(this, "KpiPanel", ModernTone.Danger);
			var tx = x + valueWidth + 10;
			var ty = y + valueSize * 0.6f;
			canvas.FillColor = trendColor;
			var tri = new PathF();
			if (Trend > 0)
			{
				tri.MoveTo(tx, ty + 3);
				tri.LineTo(tx + 8, ty + 3);
				tri.LineTo(tx + 4, ty - 4);
			}
			else if (Trend < 0)
			{
				tri.MoveTo(tx, ty - 3);
				tri.LineTo(tx + 8, ty - 3);
				tri.LineTo(tx + 4, ty + 4);
			}
			else
			{
				tri.AppendRectangle(tx, ty - 1, 8, 2);
			}
			tri.Close();
			canvas.FillPath(tri);
			DrawText(canvas, TrendShown, tx + 12, ty - 8, 12, trendColor, FontWeights.Medium, height: 16);
		}
		y += valueSize * 1.2f + 4;
		if (!string.IsNullOrEmpty(Caption))
		{
			DrawText(canvas, Caption, x, y, 12.5f, muted, width: w, height: 18);
			y += 22;
		}
		var bottom = bounds.Bottom - pad;
		var visualArea = new RectF(x, Math.Max(y + 2, bottom - 34), w, Math.Min(34, bottom - y - 2));
		if (visualArea.Height < 4)
			return;
		switch (Indicator)
		{
			case KpiIndicator.Sparkline or KpiIndicator.Area:
				DrawSpark(canvas, visualArea, Sparkline.Numbers(Values), tone, Indicator == KpiIndicator.Area);
				break;
			case KpiIndicator.Progress:
			{
				var bar = new RectF(x, visualArea.Bottom - 6, w * 0.8f, 6);
				canvas.FillColor = ModernTones.Track(this, "KpiPanel");
				canvas.FillRoundedRectangle(bar, 3);
				canvas.FillColor = tone;
				canvas.FillRoundedRectangle(bar.X, bar.Y, (float)(bar.Width * Math.Clamp(Progress, 0, 1)), 6, 3);
				break;
			}
			case KpiIndicator.Gauge:
			{
				var r = Math.Min(visualArea.Height, 40);
				var cx = bounds.Right - pad - r - 4;
				var cy = bounds.Bottom - pad - 4;
				canvas.StrokeSize = 6;
				canvas.StrokeLineCap = LineCap.Round;
				canvas.StrokeColor = ModernTones.Track(this, "KpiPanel");
				canvas.DrawPath(ArcPath(cx, cy, r - 3, 270, 180));
				canvas.StrokeColor = tone;
				canvas.DrawPath(ArcPath(cx, cy, r - 3, 270, 180 * Math.Clamp(Progress, 0, 1)));
				break;
			}
		}
	}

	static void DrawSpark(ICanvas canvas, RectF area, double[] values, Color tone, bool fill)
	{
		values = values.Where(double.IsFinite).ToArray();
		if (values.Length < 2)
			return;
		double min = values.Min(), max = values.Max();
		if (max - min < 1e-9)
			max = min + 1;
		var path = new PathF();
		for (var i = 0; i < values.Length; i++)
		{
			var p = new PointF(area.X + area.Width * i / (values.Length - 1), (float)(area.Bottom - 2 - (values[i] - min) / (max - min) * (area.Height - 4)));
			if (i == 0)
				path.MoveTo(p);
			else
				path.LineTo(p);
		}
		if (fill)
		{
			var f = new PathF(path);
			f.LineTo(area.Right, area.Bottom);
			f.LineTo(area.X, area.Bottom);
			f.Close();
			canvas.FillColor = ModernTheme.WithOpacity(tone, 0.18);
			canvas.FillPath(f);
		}
		canvas.StrokeColor = tone;
		canvas.StrokeSize = 2;
		canvas.StrokeLineJoin = LineJoin.Round;
		canvas.StrokeLineCap = LineCap.Round;
		canvas.DrawPath(path);
		var last = path.LastPoint;
		canvas.FillColor = tone;
		canvas.FillCircle(last, 3.5f);
	}

	protected override void OnClicked(PointF point, string? part) => Clicked?.Invoke(this, EventArgs.Empty);
}
