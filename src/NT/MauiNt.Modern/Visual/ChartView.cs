// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>Chart types.</summary>
public enum ChartType
{
	Line,
	Spline,
	Area,
	Column,
	Bar,
	StackedColumn,
	StackedBar,
	Pie,
	Donut,
	Scatter,
}

/// <summary>Where the legend of a <see cref="ChartView"/> goes.</summary>
public enum LegendPosition
{
	None,
	Top,
	Bottom,
	Right,
}

/// <summary>A series of a <see cref="ChartView"/>.</summary>
public class ChartSeries : BindableObject
{
	public static readonly BindableProperty NameProperty = BindableProperty.Create(nameof(Name), typeof(string), typeof(ChartSeries), "", propertyChanged: Changed);
	public static readonly BindableProperty ChartTypeProperty = BindableProperty.Create(nameof(ChartType), typeof(ChartType), typeof(ChartSeries), ChartType.Line, propertyChanged: Changed);
	public static readonly BindableProperty ValuesProperty = BindableProperty.Create(nameof(Values), typeof(IEnumerable), typeof(ChartSeries), null, propertyChanged: OnValuesChanged);
	public static readonly BindableProperty ColorProperty = BindableProperty.Create(nameof(Color), typeof(Color), typeof(ChartSeries), null, propertyChanged: Changed);
	public static readonly BindableProperty ShowMarkersProperty = BindableProperty.Create(nameof(ShowMarkers), typeof(bool), typeof(ChartSeries), true, propertyChanged: Changed);
	public static readonly BindableProperty IsDashedProperty = BindableProperty.Create(nameof(IsDashed), typeof(bool), typeof(ChartSeries), false, propertyChanged: Changed);

	/// <summary>Gets or sets the name (legend and tooltip).</summary>
	public string Name { get => (string)GetValue(NameProperty); set => SetValue(NameProperty, value); }

	/// <summary>Gets or sets how the series is drawn.</summary>
	public ChartType ChartType { get => (ChartType)GetValue(ChartTypeProperty); set => SetValue(ChartTypeProperty, value); }

	/// <summary>Gets or sets the values, one per category (numbers, or a comma-separated string in XAML).</summary>
	[System.ComponentModel.TypeConverter(typeof(ChartValuesConverter))]
	public IEnumerable? Values { get => (IEnumerable?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }

	/// <summary>Gets or sets the color (null: the palette's next).</summary>
	public Color? Color { get => (Color?)GetValue(ColorProperty); set => SetValue(ColorProperty, value); }

	/// <summary>Gets or sets whether lines show their points.</summary>
	public bool ShowMarkers { get => (bool)GetValue(ShowMarkersProperty); set => SetValue(ShowMarkersProperty, value); }

	/// <summary>Gets or sets whether the line is dashed (targets, forecasts).</summary>
	public bool IsDashed { get => (bool)GetValue(IsDashedProperty); set => SetValue(IsDashedProperty, value); }

	internal double[] Numbers => Sparkline.Numbers(Values);

	internal event EventHandler? Invalidated;

	static void Changed(BindableObject b, object o, object n) => ((ChartSeries)b).Invalidated?.Invoke(b, EventArgs.Empty);

	static void OnValuesChanged(BindableObject b, object o, object n)
	{
		var series = (ChartSeries)b;
		if (o is INotifyCollectionChanged old)
			old.CollectionChanged -= series.OnCollectionChanged;
		if (n is INotifyCollectionChanged now)
			now.CollectionChanged += series.OnCollectionChanged;
		Changed(b, o, n);
	}

	void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Invalidated?.Invoke(this, EventArgs.Empty);
}

/// <summary>Reads "1, 2, 3" as a list of numbers (XAML: <c>Values="12,18,15"</c>).</summary>
public sealed class ChartValuesConverter : System.ComponentModel.TypeConverter
{
	public override bool CanConvertFrom(System.ComponentModel.ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string);

	public override object? ConvertFrom(System.ComponentModel.ITypeDescriptorContext? context, CultureInfo? culture, object value) =>
		(value as string ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToList();
}

/// <summary>Reads "Jan, Feb, Mar" as a list of strings.</summary>
public sealed class ChartCategoriesConverter : System.ComponentModel.TypeConverter
{
	public override bool CanConvertFrom(System.ComponentModel.ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string);

	public override object? ConvertFrom(System.ComponentModel.ITypeDescriptorContext? context, CultureInfo? culture, object value) =>
		(value as string ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
}

/// <summary>
/// A chart: line, spline, area, column, bar, stacked column and bar, pie, donut and scatter series over shared
/// categories, with a title, a legend, value axis and grid, and a crosshair tooltip with every series' value.
/// Series colors come from the palette <c>ChartView.Series0</c>..<c>ChartView.Series7</c> (the first follows the
/// theme's accent); <c>ChartView.Grid</c>, <c>ChartView.Axis</c>, <c>ChartView.Text</c>.
/// </summary>
[ContentProperty(nameof(Series))]
[Category("Modern")]
[ToolboxItem(true)]
public partial class ChartView : ModernView
{
	public static readonly BindableProperty TitleProperty = Prop<ChartView, string?>(nameof(Title), null);
	public static readonly BindableProperty CategoriesProperty = Prop<ChartView, IList?>(nameof(Categories), null);
	public static readonly BindableProperty LegendProperty = Prop<ChartView, LegendPosition>(nameof(Legend), LegendPosition.Top);
	public static readonly BindableProperty ShowGridProperty = Prop<ChartView, bool>(nameof(ShowGrid), true);
	public static readonly BindableProperty ValueFormatProperty = Prop<ChartView, string?>(nameof(ValueFormat), null);
	public static readonly BindableProperty MinimumProperty = Prop<ChartView, double>(nameof(Minimum), double.NaN);
	public static readonly BindableProperty MaximumProperty = Prop<ChartView, double>(nameof(Maximum), double.NaN);
	public static readonly BindableProperty CenterTextProperty = Prop<ChartView, string?>(nameof(CenterText), null);

	int _hoverIndex = -1;

	// Where each category is drawn: its slot, its slice.
	readonly List<RectF> _slots = new();

	public ChartView()
	{
		Series.CollectionChanged += (_, e) =>
		{
			foreach (ChartSeries s in e.NewItems ?? Array.Empty<ChartSeries>())
				s.Invalidated += (_, _) => Invalidate();
			Invalidate();
		};
	}

	/// <summary>Gets the series.</summary>
	public ObservableCollection<ChartSeries> Series { get; } = new();

	/// <summary>Gets or sets the chart's title.</summary>
	public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

	/// <summary>Gets or sets the category labels (x axis, pie slices).</summary>
	[System.ComponentModel.TypeConverter(typeof(ChartCategoriesConverter))]
	public IList? Categories { get => (IList?)GetValue(CategoriesProperty); set => SetValue(CategoriesProperty, value); }

	/// <summary>Gets or sets where the legend goes.</summary>
	public LegendPosition Legend { get => (LegendPosition)GetValue(LegendProperty); set => SetValue(LegendProperty, value); }

	/// <summary>Gets or sets whether value grid lines show.</summary>
	public bool ShowGrid { get => (bool)GetValue(ShowGridProperty); set => SetValue(ShowGridProperty, value); }

	/// <summary>Gets or sets the value format (axis and tooltip), such as <c>N0</c> or <c>C0</c>.</summary>
	public string? ValueFormat { get => (string?)GetValue(ValueFormatProperty); set => SetValue(ValueFormatProperty, value); }

	/// <summary>Gets or sets the axis minimum (NaN: automatic).</summary>
	public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }

	/// <summary>Gets or sets the axis maximum (NaN: automatic).</summary>
	public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

	/// <summary>Gets or sets the text in a donut's hole (null: the total).</summary>
	public string? CenterText { get => (string?)GetValue(CenterTextProperty); set => SetValue(CenterTextProperty, value); }

	/// <summary>Raised on a click on a category (a column, a point's slot, a slice).</summary>
	public event EventHandler<ChartPointEventArgs>? PointClicked;

	protected override bool TracksPointer => true;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) => new(400, 260);

	static readonly (string Light, string Dark, string? Token)[] s_palette =
	[
		("#4F46E5", "#7C75FF", "Accent"), ("#00B85A", "#22C77F", null), ("#F59A23", "#F5A83F", null), ("#EF3340", "#F25C6A", null),
		("#0E9F9A", "#3CCFC9", null), ("#9F4099", "#E39ADB", null), ("#0EA5E9", "#38BDF8", null), ("#94A3B8", "#8A96AB", null),
	];

	/// <summary>The palette color of series (or slice) <paramref name="index"/>.</summary>
	public Color PaletteColor(int index)
	{
		var (light, dark, token) = s_palette[index % s_palette.Length];
		return Palette($"ChartView.Series{index % s_palette.Length}", light, dark, token);
	}

	Color SeriesColor(int index) => Series[index].Color ?? PaletteColor(index);

	string Format(double v) => ModernTheme.Format(v, ValueFormat);

	string CategoryAt(int i) => Categories is { } c && i < c.Count ? c[i]?.ToString() ?? "" : (i + 1).ToString(CultureInfo.CurrentCulture);

	protected override string? HitTest(PointF point) => "chart";

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		var text = Palette("ChartView.Text", "#14213A", "#E6EAF2", "WindowForeground");
		var muted = Palette("ChartView.Axis", "#8390A8", "#8D99AE", "MutedForeground");
		var area = bounds.Inflate(-4, -4);
		_slots.Clear();
		if (!string.IsNullOrEmpty(Title))
		{
			DrawText(canvas, Title, area.X, area.Y, 13, text, FontWeights.SemiBold, width: area.Width, height: 20);
			area = new RectF(area.X, area.Y + 26, area.Width, area.Height - 26);
		}
		if (Series.Count == 0)
			return;
		var circular = Series[0].ChartType is ChartType.Pie or ChartType.Donut;
		var legend = Legend;
		if (legend != LegendPosition.None)
		{
			var entries = circular
				? Enumerable.Range(0, Series[0].Numbers.Length).Select(i => (CategoryAt(i), PaletteColor(i))).ToList()
				: Series.Select((s, i) => (s.Name, SeriesColor(i))).ToList();
			if (legend == LegendPosition.Right || (circular && legend != LegendPosition.Bottom && legend != LegendPosition.Top))
			{
				var lw = Math.Min(area.Width * 0.4f, entries.Select(e => MeasureText(e.Item1, 11).Width).DefaultIfEmpty(0).Max() + 22);
				var y = area.Center.Y - entries.Count * 18 / 2f;
				foreach (var (name, color) in entries)
				{
					canvas.FillColor = color;
					canvas.FillRoundedRectangle(area.Right - lw, y + 5, 8, 8, 2);
					DrawText(canvas, name, area.Right - lw + 14, y, 11, muted, width: lw - 14, height: 18);
					y += 18;
				}
				area = new RectF(area.X, area.Y, area.Width - lw - 12, area.Height);
			}
			else
			{
				var y = legend == LegendPosition.Top ? area.Y : area.Bottom - 16;
				var x = area.X;
				foreach (var (name, color) in entries)
				{
					canvas.FillColor = color;
					canvas.FillRoundedRectangle(x, y + 4, 8, 8, 2);
					var w = MeasureText(name, 11).Width;
					DrawText(canvas, name, x + 12, y, 11, muted, height: 16);
					x += w + 28;
				}
				area = legend == LegendPosition.Top ? new RectF(area.X, area.Y + 24, area.Width, area.Height - 24) : new RectF(area.X, area.Y, area.Width, area.Height - 24);
			}
		}
		if (circular)
			DrawCircular(canvas, area, text, muted);
		else
			DrawCartesian(canvas, area, text, muted);
	}

	void DrawCircular(ICanvas canvas, RectF area, Color text, Color muted)
	{
		var series = Series[0];
		var values = series.Numbers.Select(v => double.IsFinite(v) ? Math.Max(0, v) : 0).ToArray();
		var total = values.Sum();
		if (total <= 0)
			return;
		var size = Math.Min(area.Width, area.Height) - 4;
		var cx = area.Center.X;
		var cy = area.Center.Y;
		var donut = series.ChartType == ChartType.Donut;
		var outer = size / 2;
		var inner = donut ? outer * 0.62f : 0;
		double angle = 0;
		var hover = -1;
		if (PointerPosition is { } p)
		{
			var dx = p.X - cx;
			var dy = p.Y - cy;
			var dist = Math.Sqrt(dx * dx + dy * dy);
			if (dist <= outer && dist >= inner)
			{
				var a = (Math.Atan2(dy, dx) * 180 / Math.PI + 90 + 360) % 360;
				double acc = 0;
				for (var i = 0; i < values.Length; i++)
				{
					acc += values[i] / total * 360;
					if (a <= acc)
					{
						hover = i;
						break;
					}
				}
			}
		}
		_hoverIndex = hover;
		for (var i = 0; i < values.Length; i++)
		{
			var sweep = values[i] / total * 360;
			if (sweep <= 0)
			{
				_slots.Add(RectF.Zero);
				continue;
			}
			var grow = i == hover ? 4f : 0f;
			var path = ArcPath(cx, cy, outer + grow, angle, sweep);
			if (donut)
			{
				var back = ArcPath(cx, cy, inner, angle + sweep, -sweep);
				foreach (var pt in back.Points)
					path.LineTo(pt);
			}
			else
			{
				path.LineTo(cx, cy);
			}
			path.Close();
			_slots.Add(path.Bounds);
			canvas.FillColor = PaletteColor(i);
			canvas.FillPath(path);
			canvas.StrokeColor = ModernTones.Background(this, "ChartView");
			canvas.StrokeSize = 2;
			canvas.DrawPath(path);
			angle += sweep;
		}
		if (donut)
		{
			var center = CenterText ?? Format(total);
			DrawText(canvas, center, cx - inner, cy - inner * 0.3f, Math.Max(12, inner * 0.32f), text, FontWeights.SemiBold, HorizontalAlignment.Center, inner * 2, inner * 0.6f);
		}
		if (hover >= 0)
			ToolTipProperties.SetText(this, $"{CategoryAt(hover)}: {Format(values[hover])} ({values[hover] / total:P0})");
	}

	void DrawCartesian(ICanvas canvas, RectF area, Color text, Color muted)
	{
		var all = Series.Select(s => s.Numbers).ToArray();
		var count = all.Max(a => a.Length);
		if (count == 0)
			return;
		var horizontal = Series.All(s => s.ChartType is ChartType.Bar or ChartType.StackedBar);
		var stackedColumns = Series.Where(s => s.ChartType is ChartType.StackedColumn or ChartType.StackedBar).ToList();
		var stackMax = Enumerable.Range(0, count).Select(i => stackedColumns.Sum(s => { var n = s.Numbers; return i < n.Length && double.IsFinite(n[i]) ? Math.Max(0, n[i]) : 0; })).DefaultIfEmpty(0).Max();
		var finite = all.SelectMany(a => a).Where(double.IsFinite).ToList();
		var hasBars = Series.Any(s => s.ChartType is ChartType.Column or ChartType.Bar or ChartType.StackedColumn or ChartType.StackedBar or ChartType.Area);
		var min = double.IsNaN(Minimum) ? (hasBars ? Math.Min(0, finite.DefaultIfEmpty(0).Min()) : finite.DefaultIfEmpty(0).Min()) : Minimum;
		var max = double.IsNaN(Maximum) ? Math.Max(finite.DefaultIfEmpty(1).Max(), stackMax) : Maximum;
		var (niceMin, niceMax, tick) = NiceScale(min, max, 5);
		if (double.IsNaN(Minimum))
			min = niceMin;
		if (double.IsNaN(Maximum))
			max = niceMax;
		if (max - min < 1e-9)
			max = min + 1;

		var labelWidth = Enumerable.Range(0, (int)Math.Round((max - min) / tick) + 1).Select(i => MeasureText(Format(min + i * tick), 10.5f).Width).DefaultIfEmpty(20).Max() + 8;
		var categoryWidth = horizontal ? Enumerable.Range(0, count).Select(i => MeasureText(CategoryAt(i), 10.5f).Width).Max() + 10 : 0;
		var plot = horizontal
			? new RectF(area.X + categoryWidth, area.Y + 4, area.Width - categoryWidth - 8, area.Height - 22)
			: new RectF(area.X + labelWidth, area.Y + 6, area.Width - labelWidth - 4, area.Height - 26);
		float V(double v) => horizontal
			? (float)(plot.X + (v - min) / (max - min) * plot.Width)
			: (float)(plot.Bottom - (v - min) / (max - min) * plot.Height);
		var slot = (horizontal ? plot.Height : plot.Width) / count;
		float C(int i) => horizontal ? plot.Y + slot * (i + 0.5f) : plot.X + slot * (i + 0.5f);

		// Grid and axes.
		var grid = Palette("ChartView.Grid", "#EDF0F5", "#2C313C", "Border");
		canvas.StrokeSize = 1;
		for (var v = min; v <= max + tick / 2; v += tick)
		{
			var p = V(v);
			if (ShowGrid)
			{
				canvas.StrokeColor = grid;
				if (horizontal)
					canvas.DrawLine(p, plot.Y, p, plot.Bottom);
				else
					canvas.DrawLine(plot.X, p, plot.Right, p);
			}
			if (horizontal)
				DrawText(canvas, Format(v), p - 30, plot.Bottom + 4, 10.5f, muted, align: HorizontalAlignment.Center, width: 60, height: 14);
			else
				DrawText(canvas, Format(v), area.X, p - 7, 10.5f, muted, align: HorizontalAlignment.Right, width: labelWidth - 8, height: 14);
		}
		var labelEvery = Math.Max(1, (int)Math.Ceiling(count / Math.Max(1, (horizontal ? plot.Height / 18 : plot.Width / 56))));
		for (var i = 0; i < count; i += labelEvery)
		{
			if (horizontal)
				DrawText(canvas, CategoryAt(i), area.X, C(i) - 7, 10.5f, muted, align: HorizontalAlignment.Right, width: categoryWidth - 8, height: 14);
			else
				DrawText(canvas, CategoryAt(i), C(i) - slot / 2 * labelEvery, plot.Bottom + 6, 10.5f, muted, align: HorizontalAlignment.Center, width: slot * labelEvery, height: 14);
		}

		for (var i = 0; i < count; i++)
			_slots.Add(horizontal ? new RectF(plot.X, plot.Y + slot * i, plot.Width, slot) : new RectF(plot.X + slot * i, plot.Y, slot, plot.Height));

		// Hover slot.
		_hoverIndex = -1;
		if (PointerPosition is { } pointer && plot.Contains(pointer))
		{
			_hoverIndex = Math.Clamp((int)((horizontal ? pointer.Y - plot.Y : pointer.X - plot.X) / slot), 0, count - 1);
			canvas.FillColor = ModernTheme.WithOpacity(text, 0.04);
			if (horizontal)
				canvas.FillRectangle(plot.X, plot.Y + slot * _hoverIndex, plot.Width, slot);
			else
				canvas.FillRectangle(plot.X + slot * _hoverIndex, plot.Y, slot, plot.Height);
		}

		// Bars.
		var groups = Series.Select((s, i) => (s, i)).Where(t => t.s.ChartType is ChartType.Column or ChartType.Bar).ToList();
		var groupWidth = slot * 0.7f;
		var barWidth = groups.Count == 0 ? 0 : groupWidth / groups.Count;
		for (var g = 0; g < groups.Count; g++)
		{
			var (s, index) = groups[g];
			var values = s.Numbers;
			canvas.FillColor = SeriesColor(index);
			for (var i = 0; i < values.Length; i++)
			{
				if (!double.IsFinite(values[i]))
					continue;
				var c0 = C(i) - groupWidth / 2 + barWidth * g + 1;
				var a = V(Math.Max(min, 0));
				var b = V(values[i]);
				var r = horizontal
					? new RectF(Math.Min(a, b), c0, Math.Abs(b - a), barWidth - 2)
					: new RectF(c0, Math.Min(a, b), barWidth - 2, Math.Abs(b - a));
				canvas.FillRoundedRectangle(r, horizontal ? 0 : Math.Min(3, r.Width / 2), horizontal ? Math.Min(3, r.Height / 2) : Math.Min(3, r.Width / 2), 0, horizontal ? Math.Min(3, r.Height / 2) : 0);
			}
		}
		if (stackedColumns.Count > 0)
		{
			var offsets = new double[count];
			foreach (var s in stackedColumns)
			{
				var index = Series.IndexOf(s);
				var values = s.Numbers;
				canvas.FillColor = SeriesColor(index);
				for (var i = 0; i < Math.Min(values.Length, count); i++)
				{
					if (!double.IsFinite(values[i]) || values[i] <= 0)
						continue;
					var a = V(offsets[i]);
					var b = V(offsets[i] + values[i]);
					offsets[i] += values[i];
					var r = horizontal
						? new RectF(Math.Min(a, b), C(i) - groupWidth / 2, Math.Abs(b - a), groupWidth)
						: new RectF(C(i) - groupWidth / 2, Math.Min(a, b), groupWidth, Math.Abs(b - a));
					canvas.FillRectangle(r);
				}
			}
		}

		// Lines, areas, scatter.
		for (var index = 0; index < Series.Count; index++)
		{
			var s = Series[index];
			if (s.ChartType is not (ChartType.Line or ChartType.Spline or ChartType.Area or ChartType.Scatter))
				continue;
			var values = s.Numbers;
			var color = SeriesColor(index);
			var points = Enumerable.Range(0, values.Length).Where(i => double.IsFinite(values[i])).Select(i => new PointF(C(i), V(values[i]))).ToList();
			if (points.Count == 0)
				continue;
			if (s.ChartType != ChartType.Scatter)
			{
				var path = s.ChartType == ChartType.Line ? Polyline(points) : Spline(points);
				if (s.ChartType == ChartType.Area)
				{
					var fill = new PathF(path);
					fill.LineTo(points[^1].X, V(Math.Max(min, 0)));
					fill.LineTo(points[0].X, V(Math.Max(min, 0)));
					fill.Close();
					canvas.SetFillPaint(new LinearGradientPaint(
						[new PaintGradientStop(0, ModernTheme.WithOpacity(color, 0.35)), new PaintGradientStop(1, ModernTheme.WithOpacity(color, 0.04))],
						new Point(0, 0), new Point(0, 1)), plot);
					canvas.FillPath(fill);
				}
				canvas.StrokeColor = color;
				canvas.StrokeSize = 2;
				canvas.StrokeLineJoin = LineJoin.Round;
				canvas.StrokeLineCap = LineCap.Round;
				canvas.StrokeDashPattern = s.IsDashed ? [5, 4] : null;
				canvas.DrawPath(path);
				canvas.StrokeDashPattern = null;
			}
			if (s.ShowMarkers || s.ChartType == ChartType.Scatter)
			{
				for (var i = 0; i < values.Length; i++)
				{
					if (!double.IsFinite(values[i]))
						continue;
					var big = i == _hoverIndex || s.ChartType == ChartType.Scatter;
					canvas.FillColor = ModernTones.Background(this, "ChartView");
					canvas.FillCircle(C(i), V(values[i]), big ? 5 : 3.5f);
					canvas.FillColor = color;
					canvas.FillCircle(C(i), V(values[i]), big ? 3.5f : 2.2f);
				}
			}
		}

		if (_hoverIndex >= 0)
		{
			var lines = new List<string> { CategoryAt(_hoverIndex) };
			foreach (var s in Series)
			{
				var n = s.Numbers;
				if (_hoverIndex < n.Length && double.IsFinite(n[_hoverIndex]))
					lines.Add($"{s.Name}: {Format(n[_hoverIndex])}");
			}
			ToolTipProperties.SetText(this, string.Join("\n", lines));
		}
	}

	static PathF Polyline(List<PointF> points)
	{
		var path = new PathF(points[0]);
		for (var i = 1; i < points.Count; i++)
			path.LineTo(points[i]);
		return path;
	}

	/// <summary>A monotone-ish Catmull-Rom spline through the points.</summary>
	static PathF Spline(List<PointF> points)
	{
		var path = new PathF(points[0]);
		for (var i = 0; i < points.Count - 1; i++)
		{
			var p0 = points[Math.Max(0, i - 1)];
			var p1 = points[i];
			var p2 = points[i + 1];
			var p3 = points[Math.Min(points.Count - 1, i + 2)];
			var c1 = new PointF(p1.X + (p2.X - p0.X) / 6, p1.Y + (p2.Y - p0.Y) / 6);
			var c2 = new PointF(p2.X - (p3.X - p1.X) / 6, p2.Y - (p3.Y - p1.Y) / 6);
			path.CurveTo(c1, c2, p2);
		}
		return path;
	}

	/// <summary>Round axis bounds and step for about <paramref name="ticks"/> ticks.</summary>
	internal static (double Min, double Max, double Step) NiceScale(double min, double max, int ticks)
	{
		if (max - min < 1e-12)
		{
			max = min + 1;
		}
		var range = Nice(max - min, false);
		var step = Nice(range / (ticks - 1), true);
		return (Math.Floor(min / step) * step, Math.Ceiling(max / step) * step, step);
	}

	static double Nice(double value, bool round)
	{
		var exponent = Math.Floor(Math.Log10(value));
		var fraction = value / Math.Pow(10, exponent);
		var nice = round
			? fraction < 1.5 ? 1 : fraction < 3 ? 2 : fraction < 7 ? 5 : 10
			: fraction <= 1 ? 1 : fraction <= 2 ? 2 : fraction <= 5 ? 5 : 10;
		return nice * Math.Pow(10, exponent);
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (_hoverIndex >= 0)
			PointClicked?.Invoke(this, new ChartPointEventArgs(_hoverIndex, CategoryAt(_hoverIndex)));
	}
}

/// <summary>A category of a <see cref="ChartView"/>.</summary>
public sealed class ChartPointEventArgs(int index, string category) : EventArgs
{
	public int Index { get; } = index;

	public string Category { get; } = category;
}
