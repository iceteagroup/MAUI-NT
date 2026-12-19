// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections;
using System.Collections.Specialized;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>Sparkline kinds.</summary>
public enum SparklineChartType
{
	Line,
	Area,
	Bar,
	WinLoss,
}

/// <summary>
/// A word-sized chart of a series of numbers: a line, an area, bars or win/loss bars, with the last point marked,
/// an optional highlighted maximum (<see cref="HighlightMax"/>) and a threshold band. The value under the pointer shows
/// as a tooltip. Palette names <c>Sparkline.&lt;Tone&gt;</c>, <c>Sparkline.Muted</c>, <c>Sparkline.Threshold</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class Sparkline : ModernView
{
	public static readonly BindableProperty ValuesProperty = Prop<Sparkline, IEnumerable?>(nameof(Values), null, changed: (s, o, n) => s.OnValuesChanged(o, n));
	public static readonly BindableProperty ChartTypeProperty = Prop<Sparkline, SparklineChartType>(nameof(ChartType), SparklineChartType.Line);
	public static readonly BindableProperty ToneProperty = Prop<Sparkline, ModernTone>(nameof(Tone), ModernTone.Primary);
	public static readonly BindableProperty ShowLastPointProperty = Prop<Sparkline, bool>(nameof(ShowLastPoint), true);
	public static readonly BindableProperty HighlightMaxProperty = Prop<Sparkline, bool>(nameof(HighlightMax), false);
	public static readonly BindableProperty ThresholdProperty = Prop<Sparkline, double>(nameof(Threshold), double.NaN);
	public static readonly BindableProperty LineWidthProperty = Prop<Sparkline, double>(nameof(LineWidth), 2.0);

	/// <summary>Gets or sets the values (numbers).</summary>
	public IEnumerable? Values { get => (IEnumerable?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }

	/// <summary>Gets or sets the kind.</summary>
	public SparklineChartType ChartType { get => (SparklineChartType)GetValue(ChartTypeProperty); set => SetValue(ChartTypeProperty, value); }

	/// <summary>Gets or sets the tone.</summary>
	public ModernTone Tone { get => (ModernTone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }

	/// <summary>Gets or sets whether the last point is marked.</summary>
	public bool ShowLastPoint { get => (bool)GetValue(ShowLastPointProperty); set => SetValue(ShowLastPointProperty, value); }

	/// <summary>Gets or sets whether the maximum bar takes the warning tone and the others are muted (bar charts).</summary>
	public bool HighlightMax { get => (bool)GetValue(HighlightMaxProperty); set => SetValue(HighlightMaxProperty, value); }

	/// <summary>Gets or sets a threshold drawn as a band (NaN for none).</summary>
	public double Threshold { get => (double)GetValue(ThresholdProperty); set => SetValue(ThresholdProperty, value); }

	/// <summary>Gets or sets the line width.</summary>
	public double LineWidth { get => (double)GetValue(LineWidthProperty); set => SetValue(LineWidthProperty, value); }

	protected override bool TracksPointer => true;

	void OnValuesChanged(IEnumerable? oldValue, IEnumerable? newValue)
	{
		if (oldValue is INotifyCollectionChanged o)
			o.CollectionChanged -= OnCollectionChanged;
		if (newValue is INotifyCollectionChanged n)
			n.CollectionChanged += OnCollectionChanged;
	}

	void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Invalidate();

	internal static double[] Numbers(IEnumerable? values) =>
		values?.Cast<object?>().Select(v => v is null ? double.NaN : Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray() ?? [];

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) => new(120, 32);

	protected override string? HitTest(PointF point) => "chart";

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		var values = Numbers(Values);
		if (values.Length == 0)
			return;
		var tone = ModernTones.Strong(this, "Sparkline", Tone);
		var pad = (float)Math.Max(3, LineWidth + 1);
		var area = bounds.Inflate(-pad, -pad);
		var finite = values.Where(double.IsFinite).ToArray();
		if (finite.Length == 0)
			return;
		var min = ChartType is SparklineChartType.Bar ? Math.Min(0, finite.Min()) : finite.Min();
		var max = finite.Max();
		if (!double.IsNaN(Threshold))
		{
			min = Math.Min(min, Threshold);
			max = Math.Max(max, Threshold);
		}
		if (max - min < 1e-9)
		{
			max += 1;
			min -= 1;
		}
		float X(int i) => values.Length == 1 ? area.Center.X : area.X + area.Width * i / (values.Length - 1);
		float Y(double v) => (float)(area.Bottom - (v - min) / (max - min) * area.Height);

		if (!double.IsNaN(Threshold))
		{
			var band = Palette("Sparkline.Threshold", "#F59A23", "#F5A83F", "Warning");
			canvas.FillColor = ModernTheme.WithOpacity(band, 0.12);
			var ty = Y(Threshold);
			canvas.FillRectangle(bounds.X, bounds.Y, bounds.Width, ty - bounds.Y);
			canvas.StrokeColor = ModernTheme.WithOpacity(band, 0.6);
			canvas.StrokeSize = 1;
			canvas.StrokeDashPattern = [3, 3];
			canvas.DrawLine(bounds.X, ty, bounds.Right, ty);
			canvas.StrokeDashPattern = null;
		}

		int? hover = PointerPosition is { } p ? Math.Clamp((int)Math.Round((p.X - area.X) / Math.Max(1, area.Width) * (values.Length - 1)), 0, values.Length - 1) : null;
		switch (ChartType)
		{
			case SparklineChartType.Bar:
			case SparklineChartType.WinLoss:
			{
				var slot = bounds.Width / values.Length;
				var bar = Math.Max(1, slot * 0.7f);
				var maxIndex = Array.IndexOf(values, finite.Max());
				var muted = Palette("Sparkline.Muted", "#CBD0DF", "#4A5163", "TrackBackground");
				var success = ModernTones.Strong(this, "Sparkline", ModernTone.Success);
				var danger = ModernTones.Strong(this, "Sparkline", ModernTone.Danger);
				for (var i = 0; i < values.Length; i++)
				{
					if (!double.IsFinite(values[i]))
						continue;
					var x = bounds.X + slot * i + (slot - bar) / 2;
					RectF r;
					if (ChartType == SparklineChartType.WinLoss)
					{
						var mid = bounds.Center.Y;
						r = values[i] >= 0 ? new RectF(x, bounds.Y + 2, bar, mid - bounds.Y - 3) : new RectF(x, mid + 1, bar, bounds.Bottom - mid - 3);
						canvas.FillColor = values[i] >= 0 ? success : danger;
					}
					else
					{
						var y0 = Y(Math.Max(0, min));
						var y1 = Y(values[i]);
						r = new RectF(x, Math.Min(y0, y1), bar, Math.Max(1, Math.Abs(y0 - y1)));
						canvas.FillColor = HighlightMax ? (i == maxIndex ? ModernTones.Strong(this, "Sparkline", ModernTone.Warning) : muted) : tone;
					}
					if (hover == i)
						canvas.FillColor = ModernTheme.Mix(tone, Colors.Black, 0.15);
					canvas.FillRoundedRectangle(r, Math.Min(2, bar / 2));
				}
				break;
			}
			default:
			{
				var line = new PathF();
				var first = true;
				for (var i = 0; i < values.Length; i++)
				{
					if (!double.IsFinite(values[i]))
						continue;
					var pt = new PointF(X(i), Y(values[i]));
					if (first)
						line.MoveTo(pt);
					else
						line.LineTo(pt);
					first = false;
				}
				if (ChartType == SparklineChartType.Area)
				{
					var fill = new PathF(line);
					fill.LineTo(X(values.Length - 1), area.Bottom + pad);
					fill.LineTo(X(0), area.Bottom + pad);
					fill.Close();
					canvas.SetFillPaint(new LinearGradientPaint(
						[new PaintGradientStop(0, ModernTheme.WithOpacity(tone, 0.32)), new PaintGradientStop(1, ModernTheme.WithOpacity(tone, 0.04))],
						new Point(0, 0), new Point(0, 1)), bounds);
					canvas.FillPath(fill);
				}
				canvas.StrokeColor = tone;
				canvas.StrokeSize = (float)LineWidth;
				canvas.StrokeLineJoin = LineJoin.Round;
				canvas.StrokeLineCap = LineCap.Round;
				canvas.DrawPath(line);
				var mark = hover ?? (ShowLastPoint ? values.Length - 1 : -1);
				if (mark >= 0 && double.IsFinite(values[mark]))
				{
					canvas.FillColor = tone;
					canvas.FillCircle(X(mark), Y(values[mark]), (float)LineWidth + 1.5f);
				}
				break;
			}
		}
		if (hover is int h && double.IsFinite(values[h]))
			ToolTipProperties.SetText(this, ModernTheme.Format(values[h], null));
	}
}
