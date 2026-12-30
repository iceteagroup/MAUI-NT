// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

public partial class CalendarView
{
	const double Side = 8;
	const double MonthGap = 20;
	const double HeaderHeight = 44;
	const double WeekdayHeight = 24;
	const double FooterHeight = 40;
	const int Weeks = 6;

	enum PartKind
	{
		Previous,
		Next,
		Title,
		Day,
		Month,
		Year,
		Today,
	}

	/// <summary>Something that can be clicked, and its place in the grid.</summary>
	readonly record struct Part(PartKind Kind, DateTime Date, Rect Bounds, int Row = 0, int Column = 0, bool Outside = false)
	{
		// The whole date: two months or years of another calendar can begin in the same Gregorian one.
		internal string Name => Kind switch
		{
			PartKind.Title => "title:" + Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
			PartKind.Day => "day:" + Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
			PartKind.Month => "month:" + Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
			PartKind.Year => "year:" + Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
			PartKind.Previous => "previous",
			PartKind.Next => "next",
			_ => "today",
		};
	}

	bool IsRightToLeft => ((IVisualElementController)this).EffectiveFlowDirection.HasFlag(EffectiveFlowDirection.RightToLeft);

	double Cell => Math.Clamp(double.IsNaN(CellSize) ? 40 : CellSize, 16, 200);

	int Columns => ShowWeekNumbers ? 8 : 7;

	double MonthWidth => Columns * Cell;

	int MaxMonths => Math.Clamp(MonthCount, 1, 12);

	double Chrome => HeaderHeight + WeekdayHeight + Side + (ShowToday ? FooterHeight : 0);

	/// <summary>The months that show side by side: as many as asked for, where there is room.</summary>
	int MonthsShown => Width <= 0 ? MaxMonths : MonthsIn(Width);

	int MonthsIn(double width) => double.IsInfinity(width) ? MaxMonths : Math.Clamp((int)((width - (2 * Side) + MonthGap + 0.5) / (MonthWidth + MonthGap)), 1, MaxMonths);

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) => new(WidthIn(widthConstraint), Chrome + (Weeks * Cell));

	/// <summary>The width of the months that there is room for, and of one month at least.</summary>
	internal double WidthIn(double available)
	{
		var months = MonthsIn(available);
		return (2 * Side) + (months * MonthWidth) + ((months - 1) * MonthGap);
	}

	// Everything is laid out from left to right, and mirrored in the end.
	readonly record struct MonthFrame(Rect Content, int Months, double MonthWidth, double CellWidth, double CellHeight)
	{
		internal Rect Month(int index) => new(Content.X + (index * (MonthWidth + MonthGap)), Content.Y, MonthWidth, Content.Height);
	}

	MonthFrame Measure()
	{
		double width = Math.Max(0, Width), height = Math.Max(0, Height);
		var months = MonthsIn(width);
		var room = Math.Max(1, (width - (2 * Side) - ((months - 1) * MonthGap)) / months);
		var cellWidth = Math.Min(room / Columns, Cell * 1.35);
		var cellHeight = Math.Clamp((height - Chrome) / Weeks, 1, Cell * 1.35);
		var month = cellWidth * Columns;
		var total = (months * month) + ((months - 1) * MonthGap);
		return new MonthFrame(new Rect((width - total) / 2, 0, total, height), months, month, cellWidth, cellHeight);
	}

	Rect Mirror(Rect r, bool rightToLeft) => rightToLeft ? new Rect(Width - r.Right, r.Y, r.Width, r.Height) : r;

	DayOfWeek FirstDay => FirstDayOfWeek is { } day && Enum.IsDefined(day) ? day : Days.Culture.DateTimeFormat.FirstDayOfWeek;

	IEnumerable<Part> Parts()
	{
		if (Width <= 0 || Height <= 0)
			yield break;
		var (dates, frame, rtl) = (Days, Measure(), IsRightToLeft);
		var content = frame.Content;
		yield return new Part(PartKind.Previous, default, Mirror(new Rect(content.X, 6, 32, 32), rtl));
		yield return new Part(PartKind.Next, default, Mirror(new Rect(content.Right - 32, 6, 32, 32), rtl));
		var top = HeaderHeight + WeekdayHeight;
		if (DisplayMode == CalendarMode.Month)
		{
			var first = dates.MonthStart(DisplayDate);
			var numbers = ShowWeekNumbers ? frame.CellWidth : 0;
			for (var m = 0; m < frame.Months; m++)
			{
				var start = dates.MonthStart(dates.AddMonths(first, m));
				if (m > 0 && start <= dates.AddMonths(first, m - 1))
					break;
				var month = frame.Month(m);
				yield return new Part(PartKind.Title, start, Mirror(new Rect(month.X + 36, 6, Math.Max(0, month.Width - 72), 32), rtl));
				var end = dates.MonthEnd(start);
				var offset = OffsetOf(start);
				for (var i = 0; i < Weeks * 7; i++)
				{
					if (dates.Offset(start, i - offset) is not { } day)
						continue;
					var outside = day < start || day > end;
					// Side by side, a day would show twice.
					if (outside && frame.Months > 1)
						continue;
					var bounds = new Rect(month.X + numbers + (i % 7 * frame.CellWidth), top + (i / 7 * frame.CellHeight), frame.CellWidth, frame.CellHeight);
					yield return new Part(PartKind.Day, day, Mirror(bounds, rtl), i / 7, i % 7, outside);
				}
			}
		}
		else
		{
			yield return new Part(PartKind.Title, dates.MonthStart(DisplayDate), Mirror(new Rect(content.X + 36, 6, Math.Max(0, content.Width - 72), 32), rtl));
			var cells = Cells().ToList();
			var rows = Math.Max(3, (cells.Count + 3) / 4);
			double width = content.Width / 4, height = ((frame.CellHeight * Weeks) + WeekdayHeight) / rows;
			for (var i = 0; i < cells.Count; i++)
			{
				if (cells[i] is not { } date)
					continue;
				var outside = DisplayMode == CalendarMode.Decade && (i == 0 || i == 11);
				yield return new Part(DisplayMode == CalendarMode.Year ? PartKind.Month : PartKind.Year, date,
					Mirror(new Rect(content.X + (i % 4 * width), HeaderHeight + (i / 4 * height), width, height), rtl), i / 4, i % 4, outside);
			}
		}
		if (ShowToday)
			yield return new Part(PartKind.Today, DateTime.Today, new Rect((Width - 120) / 2, top + (Weeks * frame.CellHeight) + 6, 120, 30));
	}

	/// <summary>The months of the year, or the years of the decade with the one before and the one after.</summary>
	IEnumerable<DateTime?> Cells()
	{
		var dates = Days;
		var year = dates.Year(DisplayDate);
		return DisplayMode == CalendarMode.Year
			? Enumerable.Range(1, dates.MonthsInYear(year)).Select(m => dates.FirstOf(year, m))
			: Enumerable.Range(year - (year % 10) - 1, 12).Select(y => dates.FirstOf(y));
	}

	/// <summary>The days that the first week shows before a month.</summary>
	int OffsetOf(DateTime start) => ((int)start.DayOfWeek - (int)FirstDay + 7) % 7;

	DateTime EndOf(Part part) => part.Kind switch
	{
		PartKind.Month => Days.MonthEnd(part.Date),
		PartKind.Year => Days.FirstOf(Days.Year(part.Date) + 1) is { } next ? next.AddDays(-1) : Days.Last,
		_ => part.Date,
	};

	bool IsEnabledPart(Part part) => part.Kind switch
	{
		PartKind.Previous => CanPage(-1),
		PartKind.Next => CanPage(1),
		PartKind.Title => DisplayMode != CalendarMode.Decade,
		PartKind.Day => IsSelectable(part.Date),
		PartKind.Today => TodayEnabled,
		_ => EndOf(part) >= FirstAllowed && part.Date <= LastAllowed,
	};

	string TitleOf(DateTime date)
	{
		var (dates, culture) = (Days, Days.Culture);
		var year = dates.Year(date);
		return DisplayMode switch
		{
			CalendarMode.Month => dates.Clamp(date).ToString(culture.DateTimeFormat.YearMonthPattern, culture),
			CalendarMode.Year => year.ToString(culture),
			_ => $"{Math.Max(dates.Year(dates.First), year - (year % 10)).ToString(culture)} – {(year - (year % 10) + 9).ToString(culture)}",
		};
	}

	string LabelOf(Part part) => part.Kind switch
	{
		PartKind.Previous => ModernText.Previous(DisplayMode),
		PartKind.Next => ModernText.Next(DisplayMode),
		PartKind.Title => TitleOf(part.Date),
		PartKind.Day => part.Date.ToString("D", Days.Culture),
		PartKind.Month => part.Date.ToString(Days.Culture.DateTimeFormat.YearMonthPattern, Days.Culture),
		PartKind.Year => Days.Year(part.Date).ToString(Days.Culture),
		_ => ModernText.Today,
	};

	protected override string? HitTest(PointF point) => PartAt(point)?.Name;

	Part? PartAt(Point point)
	{
		foreach (var part in Parts())
		{
			if (part.Bounds.Contains(point))
				return part;
		}
		return null;
	}

	/// <summary>The range to draw: the selected one, or while one is picked the days up to the pointer or the keyboard.</summary>
	DateRange? RangeToDraw => _preview ?? (_anchor is { } from ? new DateRange(from) : SelectionMode == CalendarSelectionMode.SingleRange ? SelectedRange : null);

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var (dates, frame, rtl) = (Days, Measure(), IsRightToLeft);
		var look = new Look(this);
		var node = Handler?.PlatformView as MgView;
		var showFocus = node is { IsFocused: true };
		var ring = _byKeyboard || node is { Root.ShowFocusRings: true };
		var focused = FocusDay;
		if (DisplayMode == CalendarMode.Month)
		{
			var first = dates.MonthStart(DisplayDate);
			for (var m = 0; m < frame.Months; m++)
				DrawWeekdays(canvas, frame, frame.Month(m), dates.MonthStart(dates.AddMonths(first, m)), look, rtl);
		}
		var range = RangeToDraw;
		var hover = HoverPart;
		string? toolTip = null;
		var parts = Parts().ToList();
		if (range is { Days: > 1 } band)
			DrawBand(canvas, parts, band, look.Range, rtl);
		foreach (var part in parts)
		{
			var name = part.Name;
			SetPart(name, ModernPaint.F(part.Bounds));
			var isHover = hover == name && IsEnabledPart(part);
			switch (part.Kind)
			{
				case PartKind.Previous or PartKind.Next:
					if (isHover)
						ModernPaint.Fill(canvas, look.Hover, part.Bounds, 16);
					DrawChevron(canvas, part.Bounds, (part.Kind == PartKind.Next) != rtl, IsEnabledPart(part) ? look.Text : ModernTheme.WithOpacity(look.Muted, 0.45));
					break;
				case PartKind.Title:
					var title = TitleOf(part.Date);
					var width = Math.Min(part.Bounds.Width, ModernPaint.Measure(title, null, 15, FontWeights.SemiBold).Width + 20);
					if (isHover)
						ModernPaint.Fill(canvas, look.Hover, new Rect(part.Bounds.Center.X - (width / 2), part.Bounds.Y + 2, width, part.Bounds.Height - 4), 8);
					ModernPaint.Text(canvas, title, null, 15, part.Bounds, look.Text, FontWeights.SemiBold, HorizontalAlignment.Center);
					break;
				case PartKind.Today:
					ModernPaint.Text(canvas, ModernText.Today, null, 13, part.Bounds, IsEnabledPart(part) ? look.Accent : ModernTheme.WithOpacity(look.Muted, 0.45), FontWeights.SemiBold, HorizontalAlignment.Center);
					if (isHover)
						ModernPaint.Stroke(canvas, ModernTheme.WithOpacity(look.Accent, 0.5), part.Bounds, 8);
					break;
				case PartKind.Day:
					var special = SpecialOf(part.Date);
					if (hover == name && special.Count > 0)
						toolTip = string.Join("\n", special.Select(s => s.Text).Where(t => !string.IsNullOrEmpty(t)));
					DrawDay(canvas, part, look, range, special, isHover, showFocus && part.Date == focused && !part.Outside, ring);
					break;
				default:
					DrawCell(canvas, part, look, isHover, showFocus && focused >= part.Date && focused <= EndOf(part) && !part.Outside, ring);
					break;
			}
		}
		toolTip = string.IsNullOrEmpty(toolTip) ? null : toolTip;
		if (toolTip != _toolTip)
		{
			// The application's own tooltip comes back.
			if (_toolTip is null)
				_ownToolTip = ToolTipProperties.GetText(this);
			_toolTip = toolTip;
			ToolTipProperties.SetText(this, (toolTip ?? _ownToolTip)!);
		}
	}

	string? _toolTip;
	object? _ownToolTip;

	/// <summary>The colors of a frame, each looked up once.</summary>
	sealed class Look(CalendarView view)
	{
		internal readonly Color Text = ModernTones.Text(view, "CalendarView");
		internal readonly Color Muted = ModernTones.Muted(view, "CalendarView");
		internal readonly Color Accent = view.Palette("CalendarView.Today", "#4F46E5", "#7C75FF", "Accent");
		internal readonly Color Selected = view.Palette("CalendarView.Selected", "#4F46E5", "#7C75FF", "Accent");
		internal readonly Color Range = view.Palette("CalendarView.Range", "#ECEBFF", "#2D2A5A", "AccentSoft");
		internal readonly Color Hover = ModernTheme.Find(view, "CalendarView.Hover") ?? ModernTheme.WithOpacity(ModernTones.Text(view, "CalendarView"), 0.08);

		// White on a light accent can't be read, whatever the theme says.
		internal readonly Color SelectedText = ModernTheme.Find(view, "CalendarView.SelectedText") ?? ModernTheme.OnColor(view.Palette("CalendarView.Selected", "#4F46E5", "#7C75FF", "Accent"));
	}

	void DrawWeekdays(ICanvas canvas, MonthFrame frame, Rect month, DateTime start, Look look, bool rtl)
	{
		var (dates, culture) = (Days, Days.Culture);
		var column = ShowWeekNumbers ? 1 : 0;
		for (var i = 0; i < 7; i++)
		{
			var name = culture.DateTimeFormat.GetShortestDayName((DayOfWeek)(((int)FirstDay + i) % 7));
			ModernPaint.Text(canvas, name, null, 11, Mirror(new Rect(month.X + ((i + column) * frame.CellWidth), HeaderHeight, frame.CellWidth, WeekdayHeight), rtl), look.Muted, FontWeights.SemiBold, HorizontalAlignment.Center);
		}
		if (!ShowWeekNumbers)
			return;
		var (top, offset, end) = (HeaderHeight + WeekdayHeight, OffsetOf(start), dates.MonthEnd(start));
		for (var week = 0; week < Weeks; week++)
		{
			var first = dates.AddDays(start, (week * 7) - offset);
			// Side by side, the rows after the month are empty.
			if (first > end && frame.Months > 1)
				break;
			ModernPaint.Text(canvas, dates.WeekOf(first).ToString(culture), null, 10.5, Mirror(new Rect(month.X, top + (week * frame.CellHeight), frame.CellWidth, frame.CellHeight), rtl), ModernTheme.WithOpacity(look.Muted, 0.8), align: HorizontalAlignment.Center);
		}
		var x = rtl ? Width - month.X - frame.CellWidth : month.X + frame.CellWidth;
		ModernPaint.Line(canvas, ModernTheme.WithOpacity(look.Muted, 0.25), new Point(x, top + 4), new Point(x, top + (Weeks * frame.CellHeight) - 4));
	}

	/// <summary>The band behind a range, from the middle of its first day to the middle of its last: a piece for each week, so that no seam shows between days.</summary>
	static void DrawBand(ICanvas canvas, List<Part> parts, DateRange range, Color color, bool rtl)
	{
		Rect? piece = null;
		var (row, last) = (-1, default(DateTime));
		void End()
		{
			if (piece is { } r)
				ModernPaint.Fill(canvas, color, r);
			piece = null;
		}
		foreach (var part in parts)
		{
			if (part.Kind != PartKind.Day || part.Outside || !range.Contains(part.Date))
				continue;
			var r = part.Bounds;
			var size = Math.Min(r.Width, r.Height) - 4;
			var (left, right) = (r.X, r.Right);
			if (part.Date == range.Start)
				(left, right) = rtl ? (left, r.Center.X) : (r.Center.X, right);
			else if (part.Date == range.End)
				(left, right) = rtl ? (r.Center.X, right) : (left, r.Center.X);
			var next = new Rect(left, r.Center.Y - (size / 2), right - left, size);
			if (piece is { } before && part.Row == row && part.Date == last.AddDays(1) && r.X >= before.X - r.Width - 1 && r.X <= before.Right + 1)
				piece = before.Union(next);
			else
			{
				End();
				piece = next;
			}
			(row, last) = (part.Row, part.Date);
		}
		End();
	}

	void DrawDay(ICanvas canvas, Part part, Look look, DateRange? range, IReadOnlyList<CalendarSpecialDate> special, bool hover, bool focused, bool ring)
	{
		var (r, day) = (part.Bounds, part.Date);
		var size = Math.Min(r.Width, r.Height) - 4;
		var disc = new Rect(r.Center.X - (size / 2), r.Center.Y - (size / 2), size, size);
		var enabled = IsSelectable(day);
		var inRange = !part.Outside && range?.Contains(day) == true;
		var isEnd = inRange && (day == range!.Value.Start || day == range.Value.End);
		var selected = isEnd || (!part.Outside && SelectionMode != CalendarSelectionMode.SingleRange && IsSelected(day));
		if (selected)
			ModernPaint.Fill(canvas, look.Selected, disc, size / 2);
		else if (hover)
			ModernPaint.Fill(canvas, look.Hover, disc, size / 2);
		if (IsTodayHighlighted && day == DateTime.Today && !selected)
			ModernPaint.Stroke(canvas, look.Accent, disc, size / 2);
		if (focused && ring)
			ModernPaint.Stroke(canvas, selected ? look.Text : look.Accent, disc.Inflate(2, 2), (size / 2) + 2, 2);

		var color = selected ? look.SelectedText : part.Outside ? look.Muted : look.Text;
		if (!enabled && !selected)
			color = ModernTheme.WithOpacity(look.Muted, 0.5);
		else if (part.Outside)
			color = ModernTheme.WithOpacity(color, 0.75);
		var caption = special.Select(s => s.Caption).FirstOrDefault(c => !string.IsNullOrEmpty(c));
		var number = caption is null ? r : new Rect(r.X, r.Center.Y - 15, r.Width, 17);
		var text = Days.DayOfMonth(day).ToString(Days.Culture);
		ModernPaint.Text(canvas, text, null, 13, number, color, selected ? FontWeights.SemiBold : FontWeights.Regular, HorizontalAlignment.Center);
		if (IsBlackout(day))
		{
			var half = (ModernPaint.Measure(text, null, 13).Width / 2) + 3;
			ModernPaint.Line(canvas, color, new Point(number.Center.X - half, number.Center.Y), new Point(number.Center.X + half, number.Center.Y));
		}
		if (special.Count == 0 || part.Outside)
			return;
		if (caption is not null)
		{
			var tone = special.First(s => !string.IsNullOrEmpty(s.Caption)).Tone;
			ModernPaint.Text(canvas, caption, null, 9.5, new Rect(r.X, r.Center.Y + 1, r.Width, 12),
				// The tones are made for the page: on the band of a range some can't be read.
				selected || !enabled ? color : inRange ? ModernTheme.WithOpacity(look.Text, 0.85) : ModernTones.Strong(this, "CalendarView", tone), align: HorizontalAlignment.Center);
			return;
		}
		// Dots in the middle, up to three.
		var dots = Math.Min(3, special.Count);
		var x = r.Center.X - ((dots - 1) * 3);
		for (var i = 0; i < dots; i++, x += 6)
			ModernPaint.Fill(canvas, selected ? look.SelectedText : ModernTheme.WithOpacity(ModernTones.Strong(this, "CalendarView", special[i].Tone), enabled ? 1 : 0.5), new Rect(x - 2, disc.Bottom - 8, 4, 4), 2);
	}

	/// <summary>A month of the year or a year of the decade.</summary>
	void DrawCell(ICanvas canvas, Part part, Look look, bool hover, bool focused, bool ring)
	{
		var r = new Rect(part.Bounds.X + 4, part.Bounds.Center.Y - Math.Min(20, part.Bounds.Height / 2), Math.Max(0, part.Bounds.Width - 8), Math.Min(40, part.Bounds.Height));
		var last = EndOf(part);
		var selected = !part.Outside && SelectionStart is { } day && day >= part.Date && day <= last;
		if (selected)
			ModernPaint.Fill(canvas, look.Selected, r, 10);
		else if (hover)
			ModernPaint.Fill(canvas, look.Hover, r, 10);
		if (IsTodayHighlighted && !selected && DateTime.Today >= part.Date && DateTime.Today <= last)
			ModernPaint.Stroke(canvas, look.Accent, r, 10);
		if (focused && ring)
			ModernPaint.Stroke(canvas, selected ? look.Text : look.Accent, r.Inflate(2, 2), 12, 2);
		var culture = Days.Culture;
		var text = part.Kind == PartKind.Month ? culture.DateTimeFormat.GetAbbreviatedMonthName(Days.Month(part.Date)) : Days.Year(part.Date).ToString(culture);
		var color = selected ? look.SelectedText : !IsEnabledPart(part) ? ModernTheme.WithOpacity(look.Muted, 0.5) : part.Outside ? look.Muted : look.Text;
		ModernPaint.Text(canvas, text, null, 13, r, color, selected ? FontWeights.SemiBold : FontWeights.Regular, HorizontalAlignment.Center);
	}

	static void DrawChevron(ICanvas canvas, Rect r, bool right, Color color)
	{
		var d = right ? 1 : -1;
		var (x, y) = ((float)r.Center.X, (float)r.Center.Y);
		var path = new PathF();
		path.MoveTo(x - (2.5f * d), y - 5);
		path.LineTo(x + (2.5f * d), y);
		path.LineTo(x - (2.5f * d), y + 5);
		canvas.StrokeColor = color;
		canvas.StrokeSize = 1.7f;
		canvas.StrokeLineCap = LineCap.Round;
		canvas.StrokeLineJoin = LineJoin.Round;
		canvas.DrawPath(path);
	}
}
