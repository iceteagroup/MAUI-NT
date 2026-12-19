// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>
/// Activity per day as a calendar heatmap (weeks as columns, weekdays as rows, five intensity levels), with month
/// and weekday labels and a legend. The day under the pointer shows its value; a click raises <see cref="DayClicked"/>.
/// Palette names <c>HeatmapCalendar.Empty</c>, <c>HeatmapCalendar.Level1</c>..<c>Level4</c> (derived from the tone
/// when not set), <c>HeatmapCalendar.Muted</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class HeatmapCalendar : ModernView
{
	public static readonly BindableProperty DataProperty = Prop<HeatmapCalendar, IDictionary<DateTime, double>?>(nameof(Data), null);
	public static readonly BindableProperty StartDateProperty = Prop<HeatmapCalendar, DateTime>(nameof(StartDate), DateTime.Today.AddDays(-7 * 25), measure: true);
	public static readonly BindableProperty EndDateProperty = Prop<HeatmapCalendar, DateTime>(nameof(EndDate), DateTime.Today, measure: true);
	public static readonly BindableProperty ToneProperty = Prop<HeatmapCalendar, ModernTone>(nameof(Tone), ModernTone.Success);
	public static readonly BindableProperty CellSizeProperty = Prop<HeatmapCalendar, double>(nameof(CellSize), 14.0, measure: true);
	public static readonly BindableProperty ShowLegendProperty = Prop<HeatmapCalendar, bool>(nameof(ShowLegend), true, measure: true);

	/// <summary>Gets or sets the value of each day.</summary>
	public IDictionary<DateTime, double>? Data { get => (IDictionary<DateTime, double>?)GetValue(DataProperty); set => SetValue(DataProperty, value); }

	/// <summary>Gets or sets the first day.</summary>
	public DateTime StartDate { get => (DateTime)GetValue(StartDateProperty); set => SetValue(StartDateProperty, value); }

	/// <summary>Gets or sets the last day.</summary>
	public DateTime EndDate { get => (DateTime)GetValue(EndDateProperty); set => SetValue(EndDateProperty, value); }

	/// <summary>Gets or sets the tone.</summary>
	public ModernTone Tone { get => (ModernTone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }

	/// <summary>Gets or sets the size of a day's cell.</summary>
	public double CellSize { get => (double)GetValue(CellSizeProperty); set => SetValue(CellSizeProperty, value); }

	/// <summary>Gets or sets whether the legend shows.</summary>
	public bool ShowLegend { get => (bool)GetValue(ShowLegendProperty); set => SetValue(ShowLegendProperty, value); }

	/// <summary>Raised on a click on a day.</summary>
	public event EventHandler<HeatmapDayEventArgs>? DayClicked;

	DateTime FirstWeek
	{
		get
		{
			var start = StartDate.Date;
			var first = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
			return start.AddDays(-(((int)start.DayOfWeek - (int)first + 7) % 7));
		}
	}

	int Weeks => (int)Math.Ceiling(((EndDate.Date - FirstWeek).TotalDays + 1) / 7.0);

	const float LabelWidth = 30;
	const float HeaderHeight = 18;

	float Gap => (float)Math.Max(2, CellSize * 0.2);

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) =>
		new(LabelWidth + Weeks * (CellSize + Gap), HeaderHeight + 7 * (CellSize + Gap) + (ShowLegend ? 26 : 0));

	Color[] Levels()
	{
		var strong = ModernTones.Strong(this, "HeatmapCalendar", Tone);
		var empty = Palette("HeatmapCalendar.Empty", "#EBEEF4", "#2A2F3A", "ViewAlternate");
		var bg = ModernTones.Background(this, "HeatmapCalendar");
		return
		[
			empty,
			ModernTheme.Find(this, "HeatmapCalendar.Level1") ?? ModernTheme.Mix(bg, strong, 0.3),
			ModernTheme.Find(this, "HeatmapCalendar.Level2") ?? ModernTheme.Mix(bg, strong, 0.55),
			ModernTheme.Find(this, "HeatmapCalendar.Level3") ?? ModernTheme.Mix(bg, strong, 0.8),
			ModernTheme.Find(this, "HeatmapCalendar.Level4") ?? strong,
		];
	}

	protected override string? HitTest(PointF point)
	{
		var step = (float)CellSize + Gap;
		var col = (int)Math.Floor((point.X - LabelWidth) / step);
		var row = (int)Math.Floor((point.Y - HeaderHeight) / step);
		if (col < 0 || row < 0 || row > 6 || col >= Weeks)
			return null;
		var day = FirstWeek.AddDays(col * 7 + row);
		return day < StartDate.Date || day > EndDate.Date ? null : day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		var levels = Levels();
		var muted = ModernTones.Muted(this, "HeatmapCalendar");
		var data = Data;
		var max = data is { Count: > 0 } ? data.Values.Max() : 1;
		if (max <= 0)
			max = 1;
		var cell = (float)CellSize;
		var step = cell + Gap;
		var first = FirstWeek;
		var culture = CultureInfo.CurrentCulture;
		for (var row = 1; row < 7; row += 2)
			DrawText(canvas, culture.DateTimeFormat.GetAbbreviatedDayName(first.AddDays(row).DayOfWeek), bounds.X, HeaderHeight + row * step, 9.5f, muted, width: LabelWidth - 4, height: cell);
		var lastMonth = -1;
		for (var col = 0; col < Weeks; col++)
		{
			var weekStart = first.AddDays(col * 7);
			var monthDay = Enumerable.Range(0, 7).Select(d => weekStart.AddDays(d)).FirstOrDefault(d => d.Day == 1);
			if ((monthDay != default || col == 0) && (monthDay != default ? monthDay.Month : weekStart.Month) != lastMonth && col < Weeks - 1)
			{
				var month = monthDay != default ? monthDay.Month : weekStart.Month;
				lastMonth = month;
				DrawText(canvas, culture.DateTimeFormat.GetAbbreviatedMonthName(month).ToUpperInvariant(), LabelWidth + col * step, bounds.Y, 9.5f, muted, height: 14, monospace: true);
			}
			for (var row = 0; row < 7; row++)
			{
				var day = weekStart.AddDays(row);
				if (day < StartDate.Date || day > EndDate.Date)
					continue;
				var value = data is not null && data.TryGetValue(day, out var v) ? v : 0;
				var level = value <= 0 ? 0 : Math.Clamp((int)Math.Ceiling(value / max * 4), 1, 4);
				var r = new RectF(LabelWidth + col * step, HeaderHeight + row * step, cell, cell);
				canvas.FillColor = levels[level];
				canvas.FillRoundedRectangle(r, Math.Max(2, cell * 0.2f));
				if (HoverPart == day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
				{
					canvas.StrokeColor = ModernTones.Text(this, "HeatmapCalendar");
					canvas.StrokeSize = 1.5f;
					canvas.DrawRoundedRectangle(r, Math.Max(2, cell * 0.2f));
					ToolTipProperties.SetText(this, $"{day.ToString("D", culture)}: {ModernTheme.Format(value, null)}");
				}
			}
		}
		if (ShowLegend)
		{
			var y = HeaderHeight + 7 * step + 8;
			var x = LabelWidth + Weeks * step - 5 * (cell + 3) - 74;
			DrawText(canvas, "Less", x, y, 10, muted, width: 34, height: cell);
			x += 34;
			foreach (var level in levels)
			{
				canvas.FillColor = level;
				canvas.FillRoundedRectangle(x, y, cell, cell, Math.Max(2, cell * 0.2f));
				x += cell + 3;
			}
			DrawText(canvas, "More", x + 3, y, 10, muted, width: 34, height: cell);
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part is not null && DateTime.TryParseExact(part, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
			DayClicked?.Invoke(this, new HeatmapDayEventArgs(day, Data is not null && Data.TryGetValue(day, out var v) ? v : 0));
	}
}

/// <summary>A day of a <see cref="HeatmapCalendar"/>.</summary>
public sealed class HeatmapDayEventArgs(DateTime day, double value) : EventArgs
{
	public DateTime Day { get; } = day;

	public double Value { get; } = value;
}
