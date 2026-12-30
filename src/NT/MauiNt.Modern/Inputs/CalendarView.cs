// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

/// <summary>
/// A calendar on the page: one month or several side by side, in which the user selects a day, a range or any days
/// (<see cref="SelectionMode"/>). The title goes out to the months of the year and the years of the decade. Days can be out of
/// reach (<see cref="MinimumDate"/>, <see cref="MaximumDate"/>, <see cref="BlackoutDates"/>, <see cref="IsDateEnabled"/>) and
/// marked with a dot or a short text (<see cref="SpecialDates"/>). It follows the calendar of the culture. Palette names
/// <c>CalendarView.Selected</c>, <c>CalendarView.SelectedText</c>, <c>CalendarView.Range</c>, <c>CalendarView.Today</c>,
/// <c>CalendarView.Hover</c>, <c>CalendarView.Text</c>, <c>CalendarView.Muted</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
[DefaultProperty(nameof(SelectedDate))]
[DefaultEvent(nameof(SelectedDatesChanged))]
public partial class CalendarView : ModernView
{
	public static readonly BindableProperty SelectionModeProperty = Prop<CalendarView, CalendarSelectionMode>(nameof(SelectionMode), CalendarSelectionMode.SingleDate, changed: (v, _, _) => v.OnSelectionModeChanged());
	public static readonly BindableProperty SelectedDateProperty = Prop<CalendarView, DateTime?>(nameof(SelectedDate), null, mode: BindingMode.TwoWay, changed: (v, _, n) => v.OnSelected(CalendarSelectionMode.SingleDate, n));
	public static readonly BindableProperty SelectedRangeProperty = Prop<CalendarView, DateRange?>(nameof(SelectedRange), null, mode: BindingMode.TwoWay, changed: (v, _, n) => v.OnSelected(CalendarSelectionMode.SingleRange, n?.Start));
	public static readonly BindableProperty DisplayDateProperty = BindableProperty.Create(nameof(DisplayDate), typeof(DateTime), typeof(CalendarView), null, BindingMode.TwoWay,
		propertyChanged: (b, o, n) => ((CalendarView)b).OnDisplayDateChanged(), defaultValueCreator: _ => DateTime.Today);
	public static readonly BindableProperty DisplayModeProperty = Prop<CalendarView, CalendarMode>(nameof(DisplayMode), CalendarMode.Month, mode: BindingMode.TwoWay, changed: (v, _, _) => v.DisplayModeChanged?.Invoke(v, EventArgs.Empty));
	public static readonly BindableProperty MinimumDateProperty = Prop<CalendarView, DateTime?>(nameof(MinimumDate), null);
	public static readonly BindableProperty MaximumDateProperty = Prop<CalendarView, DateTime?>(nameof(MaximumDate), null);
	public static readonly BindableProperty BlackoutDatesProperty = Dates<ObservableCollection<DateRange>>(nameof(BlackoutDates), typeof(IList<DateRange>), v => v._blackoutWatch);
	public static readonly BindableProperty SpecialDatesProperty = Dates<ObservableCollection<CalendarSpecialDate>>(nameof(SpecialDates), typeof(IList<CalendarSpecialDate>), v => v._specialWatch);
	public static readonly BindableProperty IsDateEnabledProperty = Prop<CalendarView, Func<DateTime, bool>?>(nameof(IsDateEnabled), null);
	public static readonly BindableProperty MaxSelectionCountProperty = Prop<CalendarView, int>(nameof(MaxSelectionCount), 0);
	public static readonly BindableProperty MonthCountProperty = Prop<CalendarView, int>(nameof(MonthCount), 1, measure: true);
	public static readonly BindableProperty CellSizeProperty = Prop<CalendarView, double>(nameof(CellSize), 40.0, measure: true);
	public static readonly BindableProperty FirstDayOfWeekProperty = Prop<CalendarView, DayOfWeek?>(nameof(FirstDayOfWeek), null);
	public static readonly BindableProperty ShowWeekNumbersProperty = Prop<CalendarView, bool>(nameof(ShowWeekNumbers), false, measure: true);
	public static readonly BindableProperty ShowTodayProperty = Prop<CalendarView, bool>(nameof(ShowToday), true, measure: true);
	public static readonly BindableProperty IsTodayHighlightedProperty = Prop<CalendarView, bool>(nameof(IsTodayHighlighted), true);
	public static readonly BindableProperty CultureProperty = Prop<CalendarView, CultureInfo?>(nameof(Culture), null, changed: (v, _, _) => v._system = null);

	readonly WeakCollectionWatch _blackoutWatch;
	readonly WeakCollectionWatch _specialWatch;
	Dictionary<DateTime, List<CalendarSpecialDate>>? _special;
	List<DateRange>? _blackout;
	CalendarSystem? _system;
	DateTime? _focus;
	bool _displayFollows = true;

	public CalendarView()
	{
		_blackoutWatch = new WeakCollectionWatch(this, static v =>
		{
			((CalendarView)v)._blackout = null;
			v.Invalidate();
		});
		_specialWatch = new WeakCollectionWatch(this, static v =>
		{
			((CalendarView)v)._special = null;
			v.Invalidate();
		});
		SelectedDates.CollectionChanged += (_, _) =>
		{
			OnSelected(CalendarSelectionMode.MultipleRange, SelectedDates.Count > 0 ? SelectedDates[0] : null);
			Invalidate();
		};
		CancelInteraction += (_, _) => EndDrag();
	}

	static BindableProperty Dates<T>(string name, Type type, Func<CalendarView, WeakCollectionWatch> watch)
		where T : class, new()
		=> BindableProperty.Create(name, type, typeof(CalendarView), null, propertyChanged: (b, _, n) => ((CalendarView)b).OnDatesChanged(watch((CalendarView)b), n),
			defaultValueCreator: b =>
			{
				var dates = new T();
				watch((CalendarView)b).Follow(dates);
				return dates;
			});

	void OnDatesChanged(WeakCollectionWatch watch, object? dates)
	{
		watch.Follow(dates);
		_special = null;
		_blackout = null;
		Invalidate();
	}

	/// <summary>Gets or sets what the user can select. Each mode has its property: <see cref="SelectedDate"/>, <see cref="SelectedRange"/>, <see cref="SelectedDates"/>.</summary>
	[Category("Behavior"), Description("What the user can select: a day, a range, any days or nothing.")]
	public CalendarSelectionMode SelectionMode { get => (CalendarSelectionMode)GetValue(SelectionModeProperty); set => SetValue(SelectionModeProperty, value); }

	/// <summary>Gets or sets the selected day of the mode <see cref="CalendarSelectionMode.SingleDate"/>, or null.</summary>
	[Category("Data"), Description("The selected day in the mode SingleDate.")]
	public DateTime? SelectedDate { get => (DateTime?)GetValue(SelectedDateProperty); set => SetValue(SelectedDateProperty, value); }

	/// <summary>
	/// Gets or sets the selected days of the mode <see cref="CalendarSelectionMode.SingleRange"/>, or null. It changes when a range
	/// is complete: while the user has picked only the first day, it keeps the range before.
	/// </summary>
	[Category("Data"), Description("The selected days in the mode SingleRange.")]
	public DateRange? SelectedRange { get => (DateRange?)GetValue(SelectedRangeProperty); set => SetValue(SelectedRangeProperty, value); }

	/// <summary>Gets the selected days of the mode <see cref="CalendarSelectionMode.MultipleRange"/>.</summary>
	[Browsable(false)]
	public SelectedDatesCollection SelectedDates { get; } = [];

	/// <summary>Gets or sets a day of the month shown, the first one with several months.</summary>
	[Category("Data"), Description("A day of the month shown.")]
	public DateTime DisplayDate { get => (DateTime)GetValue(DisplayDateProperty); set => SetValue(DisplayDateProperty, value); }

	/// <summary>Gets or sets whether the days of a month, the months of a year or the years of a decade show.</summary>
	[Category("Appearance"), Description("The days of a month, the months of a year or the years of a decade.")]
	public CalendarMode DisplayMode { get => (CalendarMode)GetValue(DisplayModeProperty); set => SetValue(DisplayModeProperty, value); }

	/// <summary>Gets or sets the first day that the user can go to and select, or null.</summary>
	[Category("Behavior"), Description("The first day that can be selected.")]
	public DateTime? MinimumDate { get => (DateTime?)GetValue(MinimumDateProperty); set => SetValue(MinimumDateProperty, value); }

	/// <summary>Gets or sets the last day that the user can go to and select, or null.</summary>
	[Category("Behavior"), Description("The last day that can be selected.")]
	public DateTime? MaximumDate { get => (DateTime?)GetValue(MaximumDateProperty); set => SetValue(MaximumDateProperty, value); }

	/// <summary>
	/// Gets or sets days that are taken: they are crossed out, can't be selected, and a range can't go over them. An observable
	/// list is followed.
	/// </summary>
	[Category("Behavior"), Description("Days that are crossed out. A range can't go over them.")]
	public IList<DateRange> BlackoutDates { get => (IList<DateRange>)GetValue(BlackoutDatesProperty); set => SetValue(BlackoutDatesProperty, value); }

	/// <summary>Gets or sets days with a mark: a dot, or a short text under the number. An observable list is followed.</summary>
	[Category("Data"), Description("Days with a dot or a short text.")]
	public IList<CalendarSpecialDate> SpecialDates { get => (IList<CalendarSpecialDate>)GetValue(SpecialDatesProperty); set => SetValue(SpecialDatesProperty, value); }

	/// <summary>
	/// Gets or sets which days can be selected, null for all: <c>day => day.DayOfWeek != DayOfWeek.Sunday</c>. A range can't begin or
	/// end on another day, but it can go over it.
	/// </summary>
	[Browsable(false)]
	public Func<DateTime, bool>? IsDateEnabled { get => (Func<DateTime, bool>?)GetValue(IsDateEnabledProperty); set => SetValue(IsDateEnabledProperty, value); }

	/// <summary>Gets or sets the most days that can be selected in a range or in all, 0 for no limit.</summary>
	[Category("Behavior"), Description("The most days that can be selected, 0 for no limit.")]
	public int MaxSelectionCount { get => (int)GetValue(MaxSelectionCountProperty); set => SetValue(MaxSelectionCountProperty, value); }

	/// <summary>Gets or sets how many months show side by side. Where there is room for fewer, fewer show.</summary>
	[Category("Appearance"), Description("The months side by side, as many as there is room for.")]
	public int MonthCount { get => (int)GetValue(MonthCountProperty); set => SetValue(MonthCountProperty, value); }

	/// <summary>Gets or sets the size of a day.</summary>
	[Category("Appearance"), Description("The size of a day.")]
	public double CellSize { get => (double)GetValue(CellSizeProperty); set => SetValue(CellSizeProperty, value); }

	/// <summary>Gets or sets the day that weeks begin with, null for the culture's.</summary>
	[Category("Appearance"), Description("The day that weeks begin with. Empty: the culture's.")]
	public DayOfWeek? FirstDayOfWeek { get => (DayOfWeek?)GetValue(FirstDayOfWeekProperty); set => SetValue(FirstDayOfWeekProperty, value); }

	/// <summary>Gets or sets whether the numbers of the weeks show.</summary>
	[Category("Appearance"), Description("Whether the numbers of the weeks show.")]
	public bool ShowWeekNumbers { get => (bool)GetValue(ShowWeekNumbersProperty); set => SetValue(ShowWeekNumbersProperty, value); }

	/// <summary>Gets or sets whether a button under the days goes to today.</summary>
	[Category("Appearance"), Description("Whether a button goes to today.")]
	public bool ShowToday { get => (bool)GetValue(ShowTodayProperty); set => SetValue(ShowTodayProperty, value); }

	/// <summary>Gets or sets whether today has a ring.</summary>
	[Category("Appearance"), Description("Whether today has a ring.")]
	public bool IsTodayHighlighted { get => (bool)GetValue(IsTodayHighlightedProperty); set => SetValue(IsTodayHighlightedProperty, value); }

	/// <summary>Gets or sets the culture of the names, the week and the calendar (Gregorian, Hijri, Persian...), null for the current one.</summary>
	[Category("Appearance"), Description("The culture of the names, the week and the calendar. Empty: the current one.")]
	public CultureInfo? Culture { get => (CultureInfo?)GetValue(CultureProperty); set => SetValue(CultureProperty, value); }

	/// <summary>Raised when the selection of the current mode changes, by the user or in code.</summary>
	public event EventHandler? SelectedDatesChanged;

	/// <summary>Raised when the user clicks a day that can be selected, or picks it with the keyboard, in every mode.</summary>
	public event EventHandler<CalendarDayEventArgs>? DayClicked;

	/// <summary>Raised when another month shows.</summary>
	public event EventHandler? DisplayDateChanged;

	/// <summary>Raised when <see cref="DisplayMode"/> changes.</summary>
	public event EventHandler? DisplayModeChanged;

	/// <summary>The user completed a selection, also the same one as before (a <see cref="DateRangePicker"/> closes then).</summary>
	internal event Action? Picked;

	// The culture can change while the app runs.
	CalendarSystem Days
	{
		get
		{
			var culture = Culture ?? CultureInfo.CurrentCulture;
			if (_system is null || !ReferenceEquals(_culture, culture))
				(_system, _culture) = (new CalendarSystem(culture), culture);
			return _system;
		}
	}

	CultureInfo? _culture;

	DateTime FirstAllowed => MinimumDate is { } d ? Days.Clamp(d) : Days.First;

	DateTime LastAllowed => MaximumDate is { } d ? Days.Clamp(d) : Days.Last;

	/// <summary>The day the keyboard is on.</summary>
	DateTime FocusDay => Days.Clamp(_focus ?? SelectionStart ?? DateTime.Today);

	DateTime? SelectionStart => SelectionMode switch
	{
		CalendarSelectionMode.SingleDate => SelectedDate,
		CalendarSelectionMode.SingleRange => SelectedRange?.Start,
		CalendarSelectionMode.MultipleRange when SelectedDates.Count > 0 => SelectedDates[0],
		_ => null,
	};

	/// <summary>Whether a day can be selected.</summary>
	public bool IsSelectable(DateTime day)
	{
		day = day.Date;
		return (MinimumDate is not { } min || day >= min.Date) && (MaximumDate is not { } max || day <= max.Date) && !IsBlackout(day) && IsDateEnabled?.Invoke(day) != false;
	}

	/// <summary>Whether a day is selected.</summary>
	public bool IsSelected(DateTime day) => SelectionMode switch
	{
		CalendarSelectionMode.SingleDate => SelectedDate?.Date == day.Date,
		CalendarSelectionMode.SingleRange => SelectedRange?.Contains(day) == true,
		CalendarSelectionMode.MultipleRange => SelectedDates.Contains(day),
		_ => false,
	};

	/// <summary>Whether a day is taken. The ranges are sorted and joined once: every day that shows asks, in every frame.</summary>
	bool IsBlackout(DateTime day)
	{
		if (_blackout is null)
		{
			_blackout = [];
			foreach (var range in (BlackoutDates ?? []).OrderBy(b => b.Start))
			{
				if (_blackout.Count > 0 && _blackout[^1] is var before && range.Start <= before.End)
					_blackout[^1] = new DateRange(before.Start, range.End > before.End ? range.End : before.End);
				else
					_blackout.Add(range);
			}
		}
		var (low, high) = (0, _blackout.Count - 1);
		while (low <= high)
		{
			var middle = (low + high) / 2;
			if (_blackout[middle].Contains(day))
				return true;
			if (_blackout[middle].Start > day)
				high = middle - 1;
			else
				low = middle + 1;
		}
		return false;
	}

	IReadOnlyList<CalendarSpecialDate> SpecialOf(DateTime day)
	{
		if (_special is null)
		{
			_special = [];
			foreach (var special in SpecialDates ?? [])
			{
				if (special is null)
					continue;
				if (!_special.TryGetValue(special.Date.Date, out var list))
					_special[special.Date.Date] = list = [];
				list.Add(special);
			}
		}
		return _special.TryGetValue(day, out var found) ? found : [];
	}

	/// <summary>Takes the selection of the current mode away.</summary>
	public void ClearSelection()
	{
		CancelRange();
		switch (SelectionMode)
		{
			case CalendarSelectionMode.SingleDate:
				SelectedDate = null;
				break;
			case CalendarSelectionMode.SingleRange:
				SelectedRange = null;
				break;
			case CalendarSelectionMode.MultipleRange:
				SelectedDates.Clear();
				break;
		}
	}

	/// <summary>Shows the month of a day, when it isn't shown.</summary>
	public void ShowDate(DateTime day)
	{
		var month = Days.MonthStart(day);
		var first = Days.MonthStart(DisplayDate);
		if (month < first)
			DisplayDate = month;
		else if (month > Days.MonthStart(Days.AddMonths(first, MonthsShown - 1)))
			DisplayDate = Days.AddMonths(month, 1 - MonthsShown);
	}

	/// <summary>Shows the first day of a range, with the last one where there is room, and no month after <see cref="MaximumDate"/> when one before it fits.</summary>
	internal void ShowRange(DateRange range)
	{
		DisplayMode = CalendarMode.Month;
		ShowDate(range.End);
		ShowDate(range.Start);
		var latest = Days.MonthStart(Days.AddMonths(LastAllowed, 1 - MonthsShown));
		if (DisplayDate > latest && latest >= Days.MonthStart(FirstAllowed))
			DisplayDate = latest;
	}

	void OnSelectionModeChanged()
	{
		CancelRange();
		SelectedDatesChanged?.Invoke(this, EventArgs.Empty);
	}

	void OnSelected(CalendarSelectionMode mode, DateTime? first)
	{
		if (mode != SelectionMode && Handler is not null)
			return;
		if (!_picking)
		{
			_anchor = null;
			_focus = null;
			// Before the view shows, a month that the application set stays, in whatever order the properties come.
			if (first is { } day && (Handler is not null || _displayFollows))
			{
				ShowDate(day);
				_displayFollows = true;
			}
		}
		if (mode == SelectionMode)
			SelectedDatesChanged?.Invoke(this, EventArgs.Empty);
	}

	void OnDisplayDateChanged()
	{
		_displayFollows = false;
		Invalidate();
		DisplayDateChanged?.Invoke(this, EventArgs.Empty);
	}

	// ── The user's selection ─

	DateTime? _anchor;
	DateRange? _preview;
	DateTime? _dragFrom;
	DateTime? _multipleFrom;
	bool _picking;

	/// <summary>Gets whether the user has picked the first day of a range and not the last one.</summary>
	[Browsable(false)]
	public bool IsSelectingRange => _anchor is not null;

	bool CancelRange()
	{
		var had = _anchor is not null || _dragFrom is not null;
		_anchor = null;
		_preview = null;
		_dragFrom = null;
		Invalidate();
		return had;
	}

	void EndDrag()
	{
		_dragFrom = null;
		_preview = null;
		_swipe = null;
		Invalidate();
	}

	/// <summary>The last day toward <paramref name="to"/> that a range from <paramref name="from"/> can have.</summary>
	DateTime Reach(DateTime from, DateTime to)
	{
		var forward = to >= from;
		to = to < FirstAllowed ? FirstAllowed : to > LastAllowed ? LastAllowed : to;
		if (MaxSelectionCount > 0 && Math.Abs((to - from).Days) >= MaxSelectionCount)
			to = Days.AddDays(from, forward ? MaxSelectionCount - 1 : 1 - MaxSelectionCount);
		foreach (var range in BlackoutDates ?? [])
		{
			if (forward && range.Start > from && range.Start <= to)
				to = range.Start.AddDays(-1);
			else if (!forward && range.End < from && range.End >= to)
				to = range.End.AddDays(1);
		}
		// Not further back than a year: a filter that allows almost nothing isn't asked for every day there is.
		var step = forward ? -1 : 1;
		for (var i = 0; i < 366 && to != from && !IsSelectable(to); i++)
			to = to.AddDays(step);
		return to != from && !IsSelectable(to) ? from : to;
	}

	/// <summary>Whether a range is short enough and goes over no day that is taken.</summary>
	internal bool Allows(DateRange range) => (MaxSelectionCount <= 0 || range.Days <= MaxSelectionCount) && (BlackoutDates ?? []).All(b => b.End < range.Start || b.Start > range.End);

	void Pick(Action select)
	{
		_picking = true;
		try
		{
			select();
		}
		finally
		{
			_picking = false;
		}
		Invalidate();
	}

	/// <summary>A click or Enter on a day.</summary>
	void Choose(DateTime day, bool extend)
	{
		if (!IsSelectable(day))
			return;
		_focus = day;
		_preview = null;
		switch (SelectionMode)
		{
			case CalendarSelectionMode.SingleDate:
				Pick(() => SelectedDate = day);
				break;
			case CalendarSelectionMode.SingleRange:
				var from = _anchor ?? (extend ? SelectedRange?.Start : null);
				// Behind a day that is taken, or too far away, a new range begins.
				if (from is { } first && Reach(first, day) == day)
				{
					_anchor = null;
					Pick(() => SelectedRange = new DateRange(first, day));
				}
				else
				{
					_anchor = day;
					Invalidate();
					this.Announce(string.Format(Days.Culture, ModernText.RangeFrom, day.ToString("D", Days.Culture)));
				}
				break;
			case CalendarSelectionMode.MultipleRange:
				if (extend && _multipleFrom is { } begin)
					AddDays(begin, day);
				else if (!SelectedDates.Remove(day) && (MaxSelectionCount <= 0 || SelectedDates.Count < MaxSelectionCount))
					Pick(() => SelectedDates.Add(day));
				_multipleFrom = day;
				break;
		}
		ShowDate(day);
		DayClicked?.Invoke(this, new CalendarDayEventArgs(day, SpecialOf(day)));
		if (_anchor is null)
			Picked?.Invoke();
	}

	/// <summary>Selects the days of a range too, those that can be selected.</summary>
	void AddDays(DateTime from, DateTime to)
	{
		var range = new DateRange(from, to);
		var days = Enumerable.Range(0, range.Days).Select(i => range.Start.AddDays(i)).Where(d => IsSelectable(d) && !SelectedDates.Contains(d));
		if (MaxSelectionCount > 0)
			days = days.Take(Math.Max(0, MaxSelectionCount - SelectedDates.Count));
		var added = days.ToList();
		if (added.Count > 0)
			Pick(() => SelectedDates.ReplaceAll(SelectedDates.Concat(added)));
	}

	/// <summary>Goes a number of months, years or decades on, as the arrows beside the title do.</summary>
	void Page(int direction)
	{
		if (!CanPage(direction))
			return;
		DateTime Turn(DateTime day) => DisplayMode switch
		{
			CalendarMode.Month => Days.AddMonths(day, direction),
			CalendarMode.Year => Days.AddYears(day, direction),
			_ => Days.AddYears(day, 10 * direction),
		};
		var to = Turn(DisplayMode == CalendarMode.Month ? Days.MonthStart(DisplayDate) : DisplayDate);
		// The keyboard comes along: an arrow key goes on in what shows.
		var focus = Turn(FocusDay);
		DisplayDate = to < FirstAllowed ? FirstAllowed : to > LastAllowed ? LastAllowed : to;
		_focus = Shown is var (first, last) && focus >= first && focus <= last ? focus : DisplayDate;
		this.Announce(TitleOf(DisplayDate));
	}

	bool CanPage(int direction)
	{
		var (first, last) = Shown;
		return direction < 0 ? first > FirstAllowed : last < LastAllowed;
	}

	/// <summary>The first and the last day of what shows.</summary>
	(DateTime First, DateTime Last) Shown
	{
		get
		{
			var dates = Days;
			if (DisplayMode == CalendarMode.Month)
			{
				var first = dates.MonthStart(DisplayDate);
				return (first, dates.MonthEnd(dates.AddMonths(first, MonthsShown - 1)));
			}
			var year = dates.Year(DisplayDate);
			var (from, to) = DisplayMode == CalendarMode.Year ? (year, year) : (year - (year % 10), year - (year % 10) + 9);
			return (dates.FirstOf(from) ?? dates.First, dates.FirstOf(to + 1) is { } next ? next.AddDays(-1) : dates.Last);
		}
	}

	/// <summary>Goes to today, and selects it where one day can be selected.</summary>
	void GoToToday()
	{
		var today = DateTime.Today;
		DisplayMode = CalendarMode.Month;
		_focus = today;
		ShowDate(today);
		if (SelectionMode == CalendarSelectionMode.SingleDate)
			Choose(today, false);
		Invalidate();
	}

	bool TodayEnabled => DateTime.Today >= FirstAllowed && DateTime.Today <= LastAllowed && (SelectionMode != CalendarSelectionMode.SingleDate || IsSelectable(DateTime.Today));

	/// <summary>From the months of a year to one of them, or from the years of a decade to one.</summary>
	void ZoomIn(DateTime to)
	{
		var dates = Days;
		var day = to < FirstAllowed ? FirstAllowed : to > LastAllowed ? LastAllowed : to;
		_focus = day;
		DisplayDate = day;
		DisplayMode = DisplayMode == CalendarMode.Decade ? CalendarMode.Year : CalendarMode.Month;
	}

	void ZoomOut(DateTime month)
	{
		if (DisplayMode == CalendarMode.Decade)
			return;
		// The keyboard goes on from what showed.
		if (FocusDay < month || FocusDay > Days.MonthEnd(month))
			_focus = month;
		DisplayDate = month;
		DisplayMode = DisplayMode == CalendarMode.Month ? CalendarMode.Year : CalendarMode.Decade;
	}
}
