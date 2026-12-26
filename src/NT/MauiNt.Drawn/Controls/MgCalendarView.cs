using System.Globalization;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

/// <summary>
/// A month calendar shown inline: the backend's own calendar control, for handlers of calendar views (the counterpart of
/// UICalendarView, CalendarView or GtkCalendar), navigated as the WinForms MonthCalendar: the chevrons, PageUp/PageDown and
/// the wheel page; the title zooms out to the year, decade and century views and a cell zooms back in; the today link
/// picks today; the arrows move the focused day (or month, year, decade), Enter or Space pick it (or zoom in). The
/// DatePicker's popup draws the same calendar.
/// </summary>
public class MgCalendarView : MgView
{
	// It draws its own focus indicator.
	protected internal override bool DrawsDefaultFocusRing => false;

	readonly MgMonthGrid _grid = new();

	public MgCalendarView()
	{
		IsFocusable = true;
		HandlesInput = true;
		Cursor = MgCursor.Hand;
		// A grid of day cells (virtual parts) with the month as its name, as native calendars read.
		Semantics.Role = MgSemanticRole.Grid;
	}

	protected internal override MgSemanticCollection? SemanticCollection => _grid.Collection;

	protected internal override void AddVirtualSemantics(List<MgVirtualSemantic> items)
		=> _grid.AddSemantics(items, Area, IsRightToLeft, ToRoot(Point.Zero));

	/// <summary>Raised when the user picks a day (not when <see cref="SelectedDate"/> is set in code).</summary>
	public event EventHandler<DateTime>? DateSelected;

	public DateTime SelectedDate
	{
		get => _grid.Selected;
		set
		{
			var date = value.Date;
			if (date == _grid.Selected)
				return;
			_grid.Selected = date;
			_grid.Focus = date;
			_grid.ShowMonth(date);
			Invalidate();
		}
	}

	public DateTime? MinimumDate
	{
		get => _grid.Minimum;
		set { _grid.Minimum = value?.Date; Invalidate(); }
	}

	public DateTime? MaximumDate
	{
		get => _grid.Maximum;
		set { _grid.Maximum = value?.Date; Invalidate(); }
	}

	/// <summary>The first day of the month on screen (of the year, decade or century in the wider views).</summary>
	public DateTime DisplayedMonth => _grid.Month;

	/// <summary>Shows the month that contains <paramref name="date"/>.</summary>
	public void ShowMonth(DateTime date)
	{
		_grid.ShowMonth(date);
		Invalidate();
	}

	public override Size Measure(double widthConstraint, double heightConstraint) => MgMonthGrid.Size;

	Rect Area => new((Width - MgMonthGrid.Size.Width) / 2, 0, MgMonthGrid.Size.Width, MgMonthGrid.Size.Height);

	protected internal override string? SemanticText => _grid.Title;

	protected internal override string? SemanticValue => _grid.Selected.ToString("D", CultureInfo.CurrentCulture);

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		if (!IsEffectivelyEnabled)
			return;
		var picked = _grid.Tap(Area, e.Position, IsRightToLeft);
		Invalidate();
		if (picked is { } day)
			Pick(day);
	}

	protected override void OnKeyDown(MgKeyEventArgs e)
	{
		if (!IsEffectivelyEnabled)
			return;
		var (handled, picked) = _grid.Key(e.Key, e.Command, IsRightToLeft);
		if (!handled)
			return;
		e.Handled = true;
		Invalidate();
		if (picked is { } day)
			Pick(day);
	}

	protected override void OnPointerMoved(MgPointerEventArgs e)
	{
		if (IsEffectivelyEnabled && _grid.Hover(Area, e.Position, IsRightToLeft))
			Invalidate();
	}

	protected override void OnPointerExited(MgPointerEventArgs e)
	{
		if (_grid.Hover(Area, null, IsRightToLeft))
			Invalidate();
	}

	internal override bool TakesScroll => true;

	protected override void OnPointerWheel(MgPointerEventArgs e)
	{
		if (!IsEffectivelyEnabled || e.WheelDelta.Y == 0)
			return;
		_grid.Scroll(e.WheelDelta.Y > 0 ? 1 : -1);
		e.Handled = true;
		Invalidate();
	}

	void Pick(DateTime day)
	{
		_grid.Selected = day;
		_grid.Focus = day;
		Invalidate();
		DateSelected?.Invoke(this, day);
	}

	protected override void OnDraw(MgCanvas canvas)
	{
		if (IsEffectivelyEnabled)
		{
			_grid.Draw(canvas, Area, IsRightToLeft, IsFocused);
			return;
		}
		// Disabled: the whole calendar faded.
		var layer = new RenderPaint { Color = RenderColors.White.WithAlpha(110) };
		canvas.SaveLayer(layer);
		_grid.Draw(canvas, Area, IsRightToLeft, false);
		canvas.Restore();
	}
}

/// <summary>The calendar's views, from the narrowest: days of a month, months of a year, years of a decade, decades of a century.</summary>
internal enum MgCalendarZoom
{
	Month,
	Year,
	Decade,
	Century,
}

/// <summary>
/// The calendar that <see cref="MgCalendarView"/> and the DatePicker's popup draw, as the WinForms MonthCalendar works:
/// a title, the chevrons, the month view (weekdays, 6 weeks) or the year, decade and century views (4 by 3 cells), and
/// the today link. Clicking the title zooms out (month, year, decade, century); clicking a cell of a wider view zooms in.
/// </summary>
internal sealed class MgMonthGrid
{
	public const double Cell = 36;
	const double HeaderHeight = 44;
	const double WeekdayHeight = 24;
	const double TodayHeight = 32;
	const double BodyHeight = WeekdayHeight + Cell * 6;

	/// <summary>The grid's size, padding included.</summary>
	public static Size Size => new(Cell * 7 + 24, HeaderHeight + BodyHeight + TodayHeight + 8);

	static readonly DateTime First = DateTime.MinValue.Date;
	static readonly DateTime Last = DateTime.MaxValue.Date;

	public DateTime Selected { get; set; } = DateTime.Today;

	/// <summary>The keyboard cursor: the focused day, or in the wider views the month, year or decade it falls in.</summary>
	public DateTime Focus { get; set; } = DateTime.Today;

	public DateTime? Minimum { get; set; }

	public DateTime? Maximum { get; set; }

	public MgCalendarZoom Zoom { get; private set; }

	/// <summary>The first day of the unit on screen: the month, or the year, decade or century of the wider views.</summary>
	public DateTime Month { get; private set; } = new(DateTime.Today.Year, DateTime.Today.Month, 1);

	enum Part { None, Previous, Next, Title, Today, Cell }

	(Part Part, int Cell) _hot;

	static DayOfWeek FirstDay => CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;

	public bool InRange(DateTime day) => (Minimum is null || day >= Minimum) && (Maximum is null || day <= Maximum);

	DateTime Clamp(DateTime day)
	{
		if (Maximum is { } max && day > max)
			day = max;
		if (Minimum is { } min && day < min)
			day = min;
		return day;
	}

	static DateTime AddMonths(DateTime date, int months)
	{
		var index = (date.Year - 1) * 12L + date.Month - 1 + months;
		if (index < 0)
			return First;
		if (index >= 9999 * 12)
			return Last;
		var year = (int)(index / 12) + 1;
		var month = (int)(index % 12) + 1;
		return new DateTime(year, month, Math.Min(date.Day, DateTime.DaysInMonth(year, month)));
	}

	static DateTime AddDays(DateTime date, int days)
		=> days < 0 && (date - First).TotalDays < -days ? First : days > 0 && (Last - date).TotalDays < days ? Last : date.AddDays(days);

	static int UnitYears(MgCalendarZoom zoom) => zoom switch
	{
		MgCalendarZoom.Year => 1,
		MgCalendarZoom.Decade => 10,
		_ => 100,
	};

	static DateTime UnitStart(DateTime date, MgCalendarZoom zoom) => zoom switch
	{
		MgCalendarZoom.Month => new DateTime(date.Year, date.Month, 1),
		MgCalendarZoom.Year => new DateTime(date.Year, 1, 1),
		_ => new DateTime(Math.Max(1, date.Year - date.Year % UnitYears(zoom)), 1, 1),
	};

	/// <summary>Shows the month that contains <paramref name="month"/>, in the month view.</summary>
	public void ShowMonth(DateTime month)
	{
		Zoom = MgCalendarZoom.Month;
		Month = UnitStart(month, MgCalendarZoom.Month);
	}

	void SetZoom(MgCalendarZoom zoom, DateTime show)
	{
		Zoom = zoom;
		Month = UnitStart(show, zoom);
		_hot = default;
	}

	/// <summary>The title: the month and year, the year, or the decade's or century's years.</summary>
	public string Title
	{
		get
		{
			var culture = CultureInfo.CurrentCulture;
			return Zoom switch
			{
				MgCalendarZoom.Month => Month.ToString(culture.DateTimeFormat.YearMonthPattern, culture),
				MgCalendarZoom.Year => Month.Year.ToString(culture),
				_ => $"{Month.Year.ToString(culture)}-{(Month.Year + UnitYears(Zoom) - 1).ToString(culture)}",
			};
		}
	}

	static string TodayText => $"Today: {DateTime.Today.ToString("d", CultureInfo.CurrentCulture)}";

	DateTime GridStart
	{
		get
		{
			var offset = ((int)Month.DayOfWeek - (int)FirstDay + 7) % 7;
			return AddDays(Month, -offset);
		}
	}

	static Rect DayRect(Rect area, int index, bool rtl)
	{
		var column = rtl ? 6 - index % 7 : index % 7;
		var row = index / 7;
		return new Rect(area.X + 12 + column * Cell, area.Y + HeaderHeight + WeekdayHeight + row * Cell, Cell, Cell);
	}

	/// <summary>A cell of the year, decade and century views: 4 columns of 3 rows over the weekdays and weeks.</summary>
	static Rect ZoomRect(Rect area, int index, bool rtl)
	{
		var width = Cell * 7 / 4;
		var height = BodyHeight / 3;
		var column = rtl ? 3 - index % 4 : index % 4;
		return new Rect(area.X + 12 + column * width, area.Y + HeaderHeight + index / 4 * height, width, height);
	}

	/// <summary>
	/// The value of a cell of the wider views: a month of the year; a year of the decade, with the years before and after
	/// it; a decade of the century, with the decades before and after it.
	/// </summary>
	DateTime? ZoomCell(int cell)
	{
		var year = Zoom switch
		{
			MgCalendarZoom.Year => Month.Year,
			MgCalendarZoom.Decade => Month.Year - 1 + cell,
			_ => Month.Year - 10 + cell * 10,
		};
		if (year < 1 || year > 9999)
			return null;
		return new DateTime(year, Zoom == MgCalendarZoom.Year ? cell + 1 : 1, 1);
	}

	/// <summary>Whether a cell of the wider views lies outside the unit on screen (the first and last of a decade or century).</summary>
	bool ZoomOutside(int cell) => Zoom != MgCalendarZoom.Year && (cell == 0 || cell == 11);

	/// <summary>Whether a cell's value (a month, year or decade) contains <paramref name="date"/>.</summary>
	bool ZoomContains(DateTime value, DateTime date) => Zoom switch
	{
		MgCalendarZoom.Year => value.Year == date.Year && value.Month == date.Month,
		MgCalendarZoom.Decade => value.Year == date.Year,
		_ => value.Year / 10 == date.Year / 10,
	};

	/// <summary>Whether a cell's value overlaps the range of dates that can be picked.</summary>
	bool ZoomInRange(DateTime value)
	{
		var end = Zoom switch
		{
			MgCalendarZoom.Year => AddDays(AddMonths(value, 1), -1),
			MgCalendarZoom.Decade => new DateTime(value.Year, 12, 31),
			_ => new DateTime(Math.Min(9999, value.Year + 9), 12, 31),
		};
		return (Minimum is null || end >= Minimum) && (Maximum is null || value <= Maximum);
	}

	/// <summary>The month view: six weeks of seven days (the month's days are the items); the wider views: 3 rows of 4.</summary>
	public MgSemanticCollection Collection => Zoom == MgCalendarZoom.Month
		? new(DateTime.DaysInMonth(Month.Year, Month.Month), 6, 7, MgSemanticSelectionMode.Single)
		: new(12, 3, 4, MgSemanticSelectionMode.Single);

	string ZoomLabel(DateTime value, bool full)
	{
		var culture = CultureInfo.CurrentCulture;
		return Zoom switch
		{
			MgCalendarZoom.Year => full ? value.ToString(culture.DateTimeFormat.YearMonthPattern, culture) : culture.DateTimeFormat.GetAbbreviatedMonthName(value.Month),
			MgCalendarZoom.Decade => value.Year.ToString(culture),
			_ => $"{value.Year.ToString(culture)}-{(full ? "" : "\n")}{(value.Year + 9).ToString(culture)}",
		};
	}

	/// <summary>
	/// The chevrons, the title and the today link as buttons, and the cells (the month's days with the full date as the
	/// name, or the months, years or decades) as grid cells, in window coordinates. Activating a part taps it.
	/// </summary>
	public void AddSemantics(List<MgVirtualSemantic> items, Rect area, bool rtl, Point origin)
	{
		Rect ToWindow(Rect r) => new(r.X + origin.X, r.Y + origin.Y, r.Width, r.Height);
		var culture = CultureInfo.CurrentCulture;
		var (previous, next) = Zoom switch
		{
			MgCalendarZoom.Month => ("Previous month", "Next month"),
			MgCalendarZoom.Year => ("Previous year", "Next year"),
			MgCalendarZoom.Decade => ("Previous decade", "Next decade"),
			_ => ("Previous century", "Next century"),
		};
		items.Add(new MgVirtualSemantic(MgSemanticRole.Button, previous, ToWindow(rtl ? EndChevron(area) : StartChevron(area)), null));
		items.Add(new MgVirtualSemantic(MgSemanticRole.Button, next, ToWindow(rtl ? StartChevron(area) : EndChevron(area)), null));
		items.Add(new MgVirtualSemantic(MgSemanticRole.Button, Title, ToWindow(TitleRect(area)), null)
		{
			Enabled = Zoom != MgCalendarZoom.Century,
			Hint = Zoom != MgCalendarZoom.Century ? "Zoom out" : null,
		});
		if (Zoom == MgCalendarZoom.Month)
		{
			var start = GridStart;
			var days = DateTime.DaysInMonth(Month.Year, Month.Month);
			items.AddRange(Enumerable.Range(0, 42)
				.Select(i => (Index: i, Day: AddDays(start, i)))
				.Where(x => x.Day.Month == Month.Month && x.Day.Year == Month.Year)
				.Select(x => new MgVirtualSemantic(MgSemanticRole.Cell, x.Day.ToString("D", culture), ToWindow(DayRect(area, x.Index, rtl)), x.Day == Selected)
				{
					Enabled = InRange(x.Day),
					CollectionItem = new MgSemanticCollectionItem(x.Day.Day - 1, days, x.Index / 7, x.Index % 7),
					Hint = x.Day == DateTime.Today ? "Today" : null,
				}));
		}
		else
		{
			for (var cell = 0; cell < 12; cell++)
			{
				if (ZoomCell(cell) is not { } value)
					continue;
				items.Add(new MgVirtualSemantic(MgSemanticRole.Cell, ZoomLabel(value, true), ToWindow(ZoomRect(area, cell, rtl)), ZoomContains(value, Selected))
				{
					Enabled = ZoomInRange(value),
					CollectionItem = new MgSemanticCollectionItem(cell, 12, cell / 4, cell % 4),
					Hint = ZoomContains(value, DateTime.Today) ? "Current" : null,
				});
			}
		}
		items.Add(new MgVirtualSemantic(MgSemanticRole.Button, TodayText, ToWindow(TodayRect(area)), null) { Enabled = InRange(DateTime.Today) });
	}

	static Rect StartChevron(Rect area) => new(area.X + 8, area.Y + 6, 32, 32);

	static Rect EndChevron(Rect area) => new(area.Right - 40, area.Y + 6, 32, 32);

	static Rect TitleRect(Rect area) => new(area.X + 44, area.Y + 6, area.Width - 88, 32);

	static Rect TodayRect(Rect area) => new(area.X + 12, area.Y + HeaderHeight + BodyHeight + 4, area.Width - 24, TodayHeight - 4);

	(Part Part, int Cell) HitTest(Rect area, Point position, bool rtl)
	{
		if (StartChevron(area).Contains(position))
			return (rtl ? Part.Next : Part.Previous, 0);
		if (EndChevron(area).Contains(position))
			return (rtl ? Part.Previous : Part.Next, 0);
		if (TitleRect(area).Contains(position))
			return (Part.Title, 0);
		if (TodayRect(area).Contains(position))
			return (Part.Today, 0);
		var count = Zoom == MgCalendarZoom.Month ? 42 : 12;
		var index = Enumerable.Range(0, count).FirstOrDefault(i => (Zoom == MgCalendarZoom.Month ? DayRect(area, i, rtl) : ZoomRect(area, i, rtl)).Contains(position), -1);
		return index < 0 ? (Part.None, 0) : (Part.Cell, index);
	}

	/// <summary>The pointer over <paramref name="area"/> (null when it left): returns whether the hovered part changed.</summary>
	public bool Hover(Rect area, Point? position, bool rtl)
	{
		var hot = position is { } p ? HitTest(area, p, rtl) : default;
		if (hot == _hot)
			return false;
		_hot = hot;
		return true;
	}

	/// <summary>Pages by one unit: a month, or a year, decade or century in the wider views.</summary>
	public void Scroll(int direction)
	{
		Month = Zoom == MgCalendarZoom.Month
			? UnitStart(AddMonths(Month, direction), Zoom)
			: UnitStart(AddMonths(Month, 12 * UnitYears(Zoom) * direction), Zoom);
		_hot = default;
	}

	/// <summary>The title: the next wider view, the cursor staying on the selected or focused day when it is on screen.</summary>
	void ZoomOut()
	{
		if (Zoom == MgCalendarZoom.Century)
			return;
		var show = Zoom == MgCalendarZoom.Month && UnitStart(Selected, Zoom) == Month ? Selected
			: UnitStart(Focus, Zoom) == Month ? Focus
			: Month;
		Focus = Clamp(show);
		SetZoom(Zoom + 1, show);
	}

	/// <summary>A cell of the wider views: the next narrower view on that month, year or decade, the cursor moving to it.</summary>
	void ZoomIn(DateTime value)
	{
		Focus = Clamp(Zoom switch
		{
			MgCalendarZoom.Year => WithYearMonth(Focus, value.Year, value.Month),
			MgCalendarZoom.Decade => WithYearMonth(Focus, value.Year, Focus.Month),
			_ => WithYearMonth(Focus, Math.Clamp(value.Year + Focus.Year % 10, 1, 9999), Focus.Month),
		});
		SetZoom(Zoom - 1, Zoom == MgCalendarZoom.Century ? value : Focus);
	}

	/// <summary>The same day in another month, or that month's last day.</summary>
	static DateTime WithYearMonth(DateTime date, int year, int month)
		=> new(year, month, Math.Min(date.Day, DateTime.DaysInMonth(year, month)));

	/// <summary>The today link: back to the month view; returns today (or the nearest day of the range) to pick.</summary>
	DateTime GoToToday()
	{
		var today = Clamp(DateTime.Today);
		Focus = today;
		SetZoom(MgCalendarZoom.Month, today);
		return today;
	}

	/// <summary>
	/// A click in <paramref name="area"/>: pages on the chevrons, zooms out on the title and in on a cell of the wider
	/// views; returns the day it picks (a day of the month view or the today link), if any.
	/// </summary>
	public DateTime? Tap(Rect area, Point position, bool rtl)
	{
		var (part, cell) = HitTest(area, position, rtl);
		switch (part)
		{
			case Part.Previous:
				Scroll(-1);
				return null;
			case Part.Next:
				Scroll(1);
				return null;
			case Part.Title:
				ZoomOut();
				return null;
			case Part.Today:
				return InRange(DateTime.Today) ? GoToToday() : null;
			case Part.Cell when Zoom == MgCalendarZoom.Month:
				var day = AddDays(GridStart, cell);
				return InRange(day) ? day : null;
			case Part.Cell:
				if (ZoomCell(cell) is { } value && ZoomInRange(value))
					ZoomIn(value);
				_hot = HitTest(area, position, rtl);
				return null;
			default:
				return null;
		}
	}

	/// <summary>
	/// A key, as the WinForms MonthCalendar takes it. The month view: the arrows move the focused day by a day or a week,
	/// PageUp/PageDown by a month (with Ctrl, ⌘ on Apple platforms, a year), Home/End to the month's first or last day,
	/// Enter/Space pick it. The wider views: the arrows move the cursor by a cell or a row, PageUp/PageDown page,
	/// Enter/Space zoom in.
	/// </summary>
	public (bool Handled, DateTime? Picked) Key(string key, bool command, bool rtl)
	{
		if (Zoom != MgCalendarZoom.Month)
			return (ZoomKey(key, rtl), null);
		if (key is "Enter" or " ")
			return (true, InRange(Focus) ? Focus : null);
		var next = key switch
		{
			"ArrowLeft" => AddDays(Focus, rtl ? 1 : -1),
			"ArrowRight" => AddDays(Focus, rtl ? -1 : 1),
			"ArrowUp" => AddDays(Focus, -7),
			"ArrowDown" => AddDays(Focus, 7),
			"PageUp" => AddMonths(Focus, command ? -12 : -1),
			"PageDown" => AddMonths(Focus, command ? 12 : 1),
			"Home" => new DateTime(Focus.Year, Focus.Month, 1),
			"End" => new DateTime(Focus.Year, Focus.Month, DateTime.DaysInMonth(Focus.Year, Focus.Month)),
			_ => (DateTime?)null,
		};
		if (next is not { } target)
			return (false, null);
		Focus = Clamp(target);
		if (Focus.Month != Month.Month || Focus.Year != Month.Year)
			ShowMonth(Focus);
		return (true, null);
	}

	bool ZoomKey(string key, bool rtl)
	{
		// A cell is a month, a year or a decade.
		var step = Zoom switch
		{
			MgCalendarZoom.Year => 1,
			MgCalendarZoom.Decade => 12,
			_ => 120,
		};
		var delta = key switch
		{
			"ArrowLeft" => rtl ? 1 : -1,
			"ArrowRight" => rtl ? -1 : 1,
			"ArrowUp" => -4,
			"ArrowDown" => 4,
			_ => 0,
		};
		if (delta != 0)
		{
			Focus = Clamp(AddMonths(Focus, delta * step));
			var unit = UnitStart(Focus, Zoom);
			if (unit != Month)
				Month = unit;
			return true;
		}
		switch (key)
		{
			case "PageUp":
			case "PageDown":
				Scroll(key == "PageUp" ? -1 : 1);
				return true;
			case "Enter":
			case " ":
				ZoomIn(Zoom switch
				{
					MgCalendarZoom.Year => new DateTime(Focus.Year, Focus.Month, 1),
					MgCalendarZoom.Decade => new DateTime(Focus.Year, 1, 1),
					_ => new DateTime(Math.Max(1, Focus.Year - Focus.Year % 10), 1, 1),
				});
				return true;
		}
		return false;
	}

	public void Draw(MgCanvas canvas, Rect area, bool rtl, bool showFocus)
	{
		var theme = MgTheme.Current;
		var culture = CultureInfo.CurrentCulture;
		var paint = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Fill };

		// The title: a button that zooms out, but in the century view. Hovered parts get a state wash, as buttons do.
		var title = new TextLayout(Title, new TextStyle { FontSize = 15, FontWeight = 600, Color = theme.OnSurface }, new TextLayoutOptions());
		var titleX = area.X + (area.Width - title.Size.Width) / 2;
		if (_hot.Part == Part.Title && Zoom != MgCalendarZoom.Century)
		{
			paint.Color = theme.OnSurface.WithOpacity(0.08);
			var pill = TitleRect(area);
			canvas.DrawRoundRect(MgPaints.RoundRect(new Rect(titleX - 10, pill.Y + 2, title.Size.Width + 20, pill.Height - 4), 8), paint);
		}
		title.Draw(canvas, (float)titleX, (float)(area.Y + (HeaderHeight - title.Size.Height) / 2), (float)title.Size.Width);

		// The left chevron always points left and the right one right; in a right-to-left layout the left one goes forward.
		foreach (var (rect, direction, part) in new[] { (StartChevron(area), -1, rtl ? Part.Next : Part.Previous), (EndChevron(area), 1, rtl ? Part.Previous : Part.Next) })
		{
			if (_hot.Part == part)
			{
				paint.Color = theme.OnSurface.WithOpacity(0.08);
				canvas.DrawCircle(new RenderPoint((float)rect.Center.X, (float)rect.Center.Y), 15, paint);
			}
			DrawChevron(canvas, rect, direction, new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = 1.8f, StrokeCap = RenderStrokeCap.Round, Color = theme.OnSurface });
		}

		if (Zoom == MgCalendarZoom.Month)
			DrawMonth(canvas, area, rtl, showFocus, theme, culture);
		else
			DrawZoom(canvas, area, rtl, showFocus, theme);

		// The today link.
		var todayEnabled = InRange(DateTime.Today);
		var hotToday = todayEnabled && _hot.Part == Part.Today;
		var link = new TextLayout(TodayText, new TextStyle { FontSize = 13, FontWeight = 600, Color = todayEnabled ? theme.Primary : theme.OnSurfaceMuted.WithOpacity(0.4) }, new TextLayoutOptions());
		var todayRect = TodayRect(area);
		var linkX = (float)(todayRect.X + (todayRect.Width - link.Size.Width) / 2);
		var linkY = (float)(todayRect.Y + (todayRect.Height - link.Size.Height) / 2);
		link.Draw(canvas, linkX, linkY, (float)link.Size.Width);
		if (hotToday)
		{
			var underline = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = 1, Color = theme.Primary };
			var y = linkY + (float)link.Size.Height - 1;
			canvas.DrawLine(linkX, y, linkX + (float)link.Size.Width, y, underline);
		}
	}

	void DrawMonth(MgCanvas canvas, Rect area, bool rtl, bool showFocus, MgTheme theme, CultureInfo culture)
	{
		var weekdayStyle = new TextStyle { FontSize = 11, FontWeight = 600, Color = theme.OnSurfaceMuted };
		for (var i = 0; i < 7; i++)
		{
			var name = culture.DateTimeFormat.GetShortestDayName((DayOfWeek)(((int)FirstDay + i) % 7));
			var layout = new TextLayout(name, weekdayStyle, new TextLayoutOptions());
			var rect = DayRect(area, i, rtl);
			layout.Draw(canvas, (float)(rect.X + (Cell - layout.Size.Width) / 2), (float)(area.Y + HeaderHeight + (WeekdayHeight - layout.Size.Height) / 2), (float)layout.Size.Width);
		}

		var start = GridStart;
		var paint = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Fill };
		for (var i = 0; i < 42; i++)
		{
			var day = AddDays(start, i);
			var rect = DayRect(area, i, rtl);
			var inMonth = day.Month == Month.Month && day.Year == Month.Year;
			var enabled = InRange(day);
			var selected = day == Selected;
			var circle = new RenderPoint((float)(rect.X + Cell / 2), (float)(rect.Y + Cell / 2));
			if (selected)
			{
				paint.Color = theme.Primary;
				canvas.DrawCircle(circle, 16, paint);
			}
			else if (showFocus && day == Focus)
			{
				paint.Color = theme.PrimaryContainer;
				canvas.DrawCircle(circle, 16, paint);
			}
			else if (enabled && _hot == (Part.Cell, i))
			{
				paint.Color = theme.OnSurface.WithOpacity(0.08);
				canvas.DrawCircle(circle, 16, paint);
			}
			if (day == DateTime.Today && !selected)
			{
				var ring = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = 1, Color = theme.Primary };
				canvas.DrawCircle(circle, 15.5f, ring);
			}
			var color = selected ? theme.OnPrimary : !enabled ? theme.OnSurfaceMuted.WithOpacity(0.4) : inMonth ? theme.OnSurface : theme.OnSurfaceMuted;
			var text = new TextLayout(day.Day.ToString(culture), new TextStyle { FontSize = 13, Color = color, FontWeight = selected ? 600 : 400 }, new TextLayoutOptions());
			text.Draw(canvas, (float)(circle.X - text.Size.Width / 2), (float)(circle.Y - text.Size.Height / 2), (float)text.Size.Width);
		}
	}

	void DrawZoom(MgCanvas canvas, Rect area, bool rtl, bool showFocus, MgTheme theme)
	{
		var paint = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Fill };
		for (var cell = 0; cell < 12; cell++)
		{
			if (ZoomCell(cell) is not { } value)
				continue;
			var rect = ZoomRect(area, cell, rtl).Inflate(-4, -12);
			var shape = MgPaints.RoundRect(rect, 10);
			var enabled = ZoomInRange(value);
			var selected = ZoomContains(value, Selected);
			var current = ZoomContains(value, DateTime.Today);
			if (selected)
			{
				paint.Color = theme.Primary;
				canvas.DrawRoundRect(shape, paint);
			}
			else if (showFocus && ZoomContains(value, Focus) && !ZoomOutside(cell))
			{
				paint.Color = theme.PrimaryContainer;
				canvas.DrawRoundRect(shape, paint);
			}
			else if (enabled && _hot == (Part.Cell, cell))
			{
				paint.Color = theme.OnSurface.WithOpacity(0.08);
				canvas.DrawRoundRect(shape, paint);
			}
			if (current && !selected)
			{
				var ring = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = 1, Color = theme.Primary };
				canvas.DrawRoundRect(MgPaints.RoundRect(rect.Inflate(-0.5, -0.5), 10), ring);
			}
			var color = selected ? theme.OnPrimary : !enabled ? theme.OnSurfaceMuted.WithOpacity(0.4) : ZoomOutside(cell) ? theme.OnSurfaceMuted : theme.OnSurface;
			var style = new TextStyle { FontSize = 13, Color = color, FontWeight = selected ? 600 : 400 };
			var lines = ZoomLabel(value, false).Split('\n');
			var layouts = lines.Select(l => new TextLayout(l, style, new TextLayoutOptions())).ToArray();
			var y = rect.Y + (rect.Height - layouts.Sum(l => l.Size.Height)) / 2;
			foreach (var layout in layouts)
			{
				layout.Draw(canvas, (float)(rect.X + (rect.Width - layout.Size.Width) / 2), (float)y, (float)layout.Size.Width);
				y += layout.Size.Height;
			}
		}
	}

	static void DrawChevron(MgCanvas canvas, Rect rect, int direction, RenderPaint paint)
	{
		var c = new RenderPoint((float)(rect.X + rect.Width / 2), (float)(rect.Y + rect.Height / 2));
		var path = new RenderPath();
		path.MoveTo(c.X - 3 * direction, c.Y - 6);
		path.LineTo(c.X + 3 * direction, c.Y);
		path.LineTo(c.X - 3 * direction, c.Y + 6);
		canvas.DrawPath(path, paint);
	}
}
