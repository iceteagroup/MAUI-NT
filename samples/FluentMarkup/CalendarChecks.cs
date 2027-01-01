// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using System.Globalization;
using MauiNt.Automation;
using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>CalendarView and DateRangePicker: selecting with the mouse, a finger, the keyboard and an agent, limits, cultures, right to left.</summary>
static class CalendarChecks
{
	static readonly DateTime s_march = new(2026, 3, 1);

	static DateTime March(int day) => new(2026, 3, day);

	static DateRange Range(int from, int to) => new(March(from), March(to));

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var culture = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
		try
		{
			Types(check);
			Days(app, check);
			Ranges(app, check);
			Limits(app, check);
			Multiple(app, check);
			Keyboard(app, check);
			Zoom(app, check);
			Fingers(app, check);
			Months(app, check);
			Cultures(app, check);
			OtherMonths(app, check);
			WeekendsOff(app, check);
			CloseOrder(app, check);
			Order(app, check);
			Semantics(app, check);
			Automation(app, check);
			Picker(app, check);
			Sizes(app, check);
			Many(app, check);
			Memory(app, check);
		}
		finally
		{
			CultureInfo.CurrentCulture = culture;
		}
	}

	// Two months or years of another calendar can begin in one month or year of the Gregorian one: a click opens the one it is on.
	static void OtherMonths(HeadlessApp app, Action<string, bool> check)
	{
		foreach (var name in new[] { "ar-SA", "he-IL", "fa-IR", "en-US" })
		{
			var culture = (CultureInfo)CultureInfo.GetCultureInfo(name).Clone();
			if (name == "he-IL")
				culture.DateTimeFormat.Calendar = new HebrewCalendar();
			var dates = culture.DateTimeFormat.Calendar;
			var calendar = Show(app, CalendarSelectionMode.SingleDate, c => c.Culture = culture);
			var wrong = new List<string>();
			var clicks = 0;
			for (var y = 2022; y <= 2027; y++)
			{
				var year = dates.GetYear(new DateTime(y, 6, 15));
				for (var m = 1; m <= dates.GetMonthsInYear(year); m++)
				{
					var first = dates.ToDateTime(year, m, 1, 0, 0, 0, 0);
					(calendar.DisplayDate, calendar.DisplayMode) = (new DateTime(y, 6, 15), CalendarMode.Year);
					app.Screenshot();
					Click(app, calendar, first.ToString(culture.DateTimeFormat.YearMonthPattern, culture));
					clicks++;
					if (calendar.DisplayMode != CalendarMode.Month || calendar.DisplayDate != first)
						wrong.Add($"{year}-{m}");
				}
			}
			for (var y = 1965; y <= 2045; y++)
			{
				var year = dates.GetYear(new DateTime(y, 6, 15));
				(calendar.DisplayDate, calendar.DisplayMode) = (new DateTime(y, 6, 15), CalendarMode.Decade);
				app.Screenshot();
				Click(app, calendar, year.ToString(culture));
				clicks++;
				if (calendar.DisplayMode != CalendarMode.Year || dates.GetYear(calendar.DisplayDate) != year)
					wrong.Add($"{year}");
			}
			if (wrong.Count > 0)
				Console.WriteLine($"{name}: {wrong.Count} of {clicks} wrong: {string.Join(' ', wrong)}");
			check($"{name}: a click on a month or a year opens that one", wrong.Count == 0);
		}
	}

	// Shift and an arrow go over days that are only refused as an end, and not over ones that are taken. March 14 and 15 are a weekend.
	static void WeekendsOff(HeadlessApp app, Action<string, bool> check)
	{
		var calendar = Show(app, CalendarSelectionMode.SingleRange, c =>
		{
			c.IsDateEnabled = d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
			c.SelectedRange = Range(12, 12);
		});
		calendar.Focus();
		void Press(string key, int times)
		{
			for (var i = 0; i < times; i++)
				app.Press(key);
		}
		Press("Shift+Right", 1);
		check("Shift+Right goes to the last day before a weekend that is off", calendar.SelectedRange == Range(12, 13));
		Press("Shift+Right", 1);
		check("and then over the weekend", calendar.SelectedRange == Range(12, 16));
		Press("Shift+Left", 1);
		check("Shift+Left comes back over it", calendar.SelectedRange == Range(12, 13));
		Press("Shift+Left", 5);
		check("and goes on before the first day", calendar.SelectedRange == Range(6, 12));
		calendar.SelectedRange = Range(12, 12);
		calendar.BlackoutDates.Add(Range(16, 16));
		Press("Shift+Right", 3);
		check("a day that is taken still ends the range", calendar.SelectedRange == Range(12, 13));
		calendar.BlackoutDates.Clear();
		calendar.MaxSelectionCount = 4;
		calendar.SelectedRange = Range(12, 12);
		Press("Shift+Right", 3);
		check("and so does the most days allowed", calendar.SelectedRange == Range(12, 13));
		calendar.MaxSelectionCount = 0;
		calendar.MaximumDate = March(15);
		calendar.SelectedRange = Range(12, 12);
		Press("Shift+Right", 3);
		check("and the last day allowed, when it is off", calendar.SelectedRange == Range(12, 13));
	}

	static void CloseOrder(HeadlessApp app, Action<string, bool> check)
	{
		var picker = new DateRangePicker { SelectedRange = Range(3, 5), HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start };
		var log = new List<string>();
		picker.SelectedRangeChanged += (_, _) => log.Add($"changed {picker.SelectedRange} {picker.IsDropDownOpen}");
		picker.DropDownClosed += (_, _) => log.Add($"closed {picker.SelectedRange} {picker.IsDropDownOpen}");
		app.Show(new ContentPage { Content = new Grid { Children = { picker } } });
		picker.Open();
		app.Screenshot();
		Click(app, picker.Calendar, March(10));
		Click(app, picker.Calendar, March(12));
		check("DropDownClosed comes once, with the new dates there", log.SequenceEqual([$"changed {Range(10, 12)} False", $"closed {Range(10, 12)} False"]));
		log.Clear();
		picker.Open();
		app.Press("Escape");
		check("and once with the old ones after Escape", log.SequenceEqual([$"closed {Range(10, 12)} False"]));
	}

	// A field as wide as its text needs: also when the dates come later.
	static void Sizes(HeadlessApp app, Action<string, bool> check)
	{
		var (late, early) = (new DateRangePicker { ShowClearButton = false, Format = "D", HorizontalOptions = LayoutOptions.Start }, new DateRangePicker { ShowClearButton = false, Format = "D", SelectedRange = Range(3, 5), HorizontalOptions = LayoutOptions.Start });
		app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { late, early } } });
		app.Screenshot();
		var before = late.Width;
		late.SelectedRange = Range(3, 5);
		app.Screenshot();
		check("the field grows with its dates", late.Width > before && late.Width == early.Width);
	}

	// Bookings overlap and come in any order; a hundred thousand of them are no reason to wait.
	static void Many(HeadlessApp app, Action<string, bool> check)
	{
		var taken = new ObservableCollection<DateRange> { Range(20, 22), Range(5, 9), Range(6, 7), Range(9, 11) };
		var calendar = Show(app, CalendarSelectionMode.SingleRange, c => c.BlackoutDates = taken);
		var free = Enumerable.Range(1, 31).Where(d => calendar.IsSelectable(March(d)));
		check("taken ranges that overlap", free.SequenceEqual([1, 2, 3, 4, 12, 13, 14, 15, 16, 17, 18, 19, 23, 24, 25, 26, 27, 28, 29, 30, 31]));
		taken.RemoveAt(0);
		check("a day is free again when its range leaves the list", calendar.IsSelectable(March(21)) && !calendar.IsSelectable(March(11)));
		calendar.BlackoutDates = Enumerable.Range(0, 100_000).Select(i => new DateRange(new DateTime(1800, 1, 1).AddDays(i * 2))).ToList();
		calendar.SpecialDates = Enumerable.Range(0, 100_000).Select(i => new CalendarSpecialDate { Date = new DateTime(1900, 1, 1).AddDays(i), Caption = "95" }).ToList();
		app.Screenshot();
		var clock = System.Diagnostics.Stopwatch.StartNew();
		for (var i = 0; i < 100_000; i++)
			calendar.IsSelectable(March(1).AddDays(i % 400));
		check("100,000 taken and 100,000 marked days don't slow a day down", clock.ElapsedMilliseconds < 1000);
	}

	static CalendarView Show(HeadlessApp app, CalendarSelectionMode mode, Action<CalendarView>? set = null, double width = 300)
	{
		var calendar = new CalendarView { SelectionMode = mode, DisplayDate = s_march, WidthRequest = width, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start };
		set?.Invoke(calendar);
		app.Show(new ContentPage { Content = new Grid { Children = { calendar } } });
		app.Screenshot();
		return calendar;
	}

	// The middle of a part in the calendar's own coordinates, as a screen reader finds it.
	static Point At(VisualElement view, string label)
	{
		var node = (MgView)view.Handler!.PlatformView!;
		var bounds = Parts(view).First(p => p.Label == label && p.Role != MgSemanticRole.Grid).Bounds;
		return node.FromRoot(bounds.Center);
	}

	static List<MgSemanticNode> Parts(VisualElement view)
	{
		var node = (MgView)view.Handler!.PlatformView!;
		return [.. MgAccessibility.Collect(node.Root!)];
	}

	static string Label(DateTime day) => day.ToString("D", CultureInfo.CurrentCulture);

	static void Click(HeadlessApp app, CalendarView calendar, DateTime day) => Click(app, calendar, Label(day));

	static void Click(HeadlessApp app, CalendarView calendar, string label)
	{
		var at = At(calendar, label);
		app.Click(calendar, at.X, at.Y);
		app.Screenshot();
	}

	static HeadlessWindow Newest() => ((HeadlessWindowing)PlatformServices.Current.Windowing!).Windows.Last(w => w.Kind == PlatformWindowKind.TopLevel);

	static void Drag(HeadlessApp app, CalendarView calendar, DateTime from, DateTime to)
	{
		var node = (MgView)calendar.Handler!.PlatformView!;
		Point a = node.ToRoot(At(calendar, Label(from))), b = node.ToRoot(At(calendar, Label(to)));
		Newest().Drag(a.X, a.Y, b.X, b.Y, 6);
		app.DoEvents();
	}

	static void Types(Action<string, bool> check)
	{
		check("a DateRange puts its days in order and leaves the times out", new DateRange(March(6).AddHours(5), March(2).AddHours(9)) == Range(2, 6) && Range(2, 6).Days == 5);
		check("a DateRange reads what it writes", DateRange.Parse(Range(2, 6).ToString()) == Range(2, 6) && DateRange.Parse("2026-03-02") == Range(2, 2) && !DateRange.TryParse("2026-03-02/x", out _) && !DateRange.TryParse(null, out _));
		var dates = new SelectedDatesCollection { March(5).AddHours(3), March(2), March(5) };
		var changes = 0;
		dates.CollectionChanged += (_, _) => changes++;
		dates.AddRange(March(7), March(4));
		check("SelectedDates are in order, each once, and a range is one change", dates.SequenceEqual([March(2), March(4), March(5), March(6), March(7)]) && changes == 1);
		dates[0] = March(9);
		dates.RemoveAt(0);
		check("SelectedDates stay in order when one is replaced", dates.SequenceEqual([March(5), March(6), March(7), March(9)]) && !dates.Contains(March(4)));
	}

	static void Days(HeadlessApp app, Action<string, bool> check)
	{
		var (changed, clicked) = (0, new List<DateTime>());
		var calendar = Show(app, CalendarSelectionMode.SingleDate, c =>
		{
			c.SelectedDatesChanged += (_, _) => changed++;
			c.DayClicked += (_, e) => clicked.Add(e.Day);
		});
		Click(app, calendar, March(10));
		check("a click selects a day", calendar.SelectedDate == March(10) && changed == 1 && clicked.SequenceEqual([March(10)]));
		Click(app, calendar, "Next month");
		check("the arrow shows the next month and keeps the selection", calendar.DisplayDate.Month == 4 && calendar.SelectedDate == March(10));
		Click(app, calendar, "Today");
		check("Today is shown and selected", calendar.SelectedDate == DateTime.Today && calendar.DisplayDate.Month == DateTime.Today.Month && calendar.DisplayDate.Year == DateTime.Today.Year);
		calendar.SelectedDate = new DateTime(2031, 7, 4, 15, 0, 0);
		check("a day selected in code is shown", calendar.DisplayDate is { Year: 2031, Month: 7 } && calendar.IsSelected(new DateTime(2031, 7, 4)));

		clicked.Clear();
		calendar = Show(app, CalendarSelectionMode.None, c => c.DayClicked += (_, e) => clicked.Add(e.Day));
		Click(app, calendar, March(10));
		check("without selection a click is still a click", clicked.SequenceEqual([March(10)]) && calendar.SelectedDate is null);
	}

	static void Ranges(HeadlessApp app, Action<string, bool> check)
	{
		var changed = 0;
		var calendar = Show(app, CalendarSelectionMode.SingleRange, c => c.SelectedDatesChanged += (_, _) => changed++);
		Click(app, calendar, March(10));
		check("the first day of a range is not a range yet", calendar.SelectedRange is null && calendar.IsSelectingRange && changed == 0);
		Click(app, calendar, March(6));
		check("the second one completes it, in any order", calendar.SelectedRange == Range(6, 10) && !calendar.IsSelectingRange && changed == 1);
		Click(app, calendar, March(17));
		app.Press("Escape");
		check("Escape gives up the first day and keeps the range before", calendar.SelectedRange == Range(6, 10) && !calendar.IsSelectingRange);
		Click(app, calendar, March(17));
		Click(app, calendar, March(17));
		check("two clicks on a day are a range of one day", calendar.SelectedRange == Range(17, 17));
		Drag(app, calendar, March(24), March(12));
		check("the mouse drags a range", calendar.SelectedRange == Range(12, 24) && !calendar.IsSelectingRange);
		calendar.ClearSelection();
		check("ClearSelection takes it away", calendar.SelectedRange is null);
	}

	static void Limits(HeadlessApp app, Action<string, bool> check)
	{
		var taken = new ObservableCollection<DateRange> { Range(17, 18) };
		var calendar = Show(app, CalendarSelectionMode.SingleRange, c =>
		{
			c.MinimumDate = March(3);
			c.MaximumDate = March(27);
			c.BlackoutDates = taken;
			c.IsDateEnabled = d => d.DayOfWeek != DayOfWeek.Sunday;
		});
		Click(app, calendar, March(2));
		Click(app, calendar, March(17));
		Click(app, calendar, March(8));
		check("a day out of reach can't be picked", !calendar.IsSelectingRange && calendar.SelectedRange is null);
		Click(app, calendar, March(5));
		Click(app, calendar, March(10));
		check("a range goes over a day that is only disabled", calendar.SelectedRange == Range(5, 10));
		Click(app, calendar, March(13));
		Click(app, calendar, March(20));
		check("and not over one that is taken: a new range begins", calendar.SelectedRange == Range(5, 10) && calendar.IsSelectingRange);
		Click(app, calendar, March(24));
		check("which the next click completes", calendar.SelectedRange == Range(20, 24));
		Drag(app, calendar, March(12), March(25));
		check("a drag ends before a day that is taken", calendar.SelectedRange == Range(12, 16));
		taken.Clear();
		check("the list of taken days is followed", calendar.IsSelectable(March(17)));
		calendar.MaxSelectionCount = 4;
		Drag(app, calendar, March(9), March(20));
		check("a drag ends at the most days allowed", calendar.SelectedRange == Range(9, 12));
		Click(app, calendar, "Next month");
		check("there is no month after the last day", calendar.DisplayDate.Month == 3);
		calendar.BlackoutDates = null!;
		calendar.SpecialDates = null!;
		app.Screenshot();
		check("the lists can be null", calendar.IsSelectable(March(17)));
	}

	static void Multiple(HeadlessApp app, Action<string, bool> check)
	{
		var calendar = Show(app, CalendarSelectionMode.MultipleRange, c => c.IsDateEnabled = d => d.DayOfWeek != DayOfWeek.Sunday);
		Click(app, calendar, March(10));
		Click(app, calendar, March(3));
		Click(app, calendar, March(10));
		check("clicks select days and deselect them", calendar.SelectedDates.SequenceEqual([March(3)]));
		Drag(app, calendar, March(13), March(17));
		check("a drag adds the days that can be selected", calendar.SelectedDates.SequenceEqual([March(3), March(13), March(14), March(16), March(17)]));
		calendar.MaxSelectionCount = 6;
		Click(app, calendar, March(24));
		Click(app, calendar, March(25));
		check("no more than the limit", calendar.SelectedDates.Count == 6 && !calendar.IsSelected(March(25)));
	}

	static void Keyboard(HeadlessApp app, Action<string, bool> check)
	{
		var calendar = Show(app, CalendarSelectionMode.SingleDate, c => c.SelectedDate = March(10));
		calendar.Focus();
		foreach (var key in new[] { "Right", "Down", "Enter" })
			app.Press(key);
		check("arrows and Enter select a day", calendar.SelectedDate == March(18));
		app.Press("PageDown");
		app.Press("Home");
		app.Press("Space");
		check("PageDown and Home go to the first of the next month", calendar.SelectedDate == new DateTime(2026, 4, 1) && calendar.DisplayDate.Month == 4);
		app.Press(CommandKey.Name + "+PageUp");
		app.Press("End");
		app.Press("Enter");
		check("Ctrl+PageUp goes a year back, End to the last day", calendar.SelectedDate == new DateTime(2025, 4, 30));
		Click(app, calendar, "Next month");
		app.Press("Left");
		app.Press("Enter");
		check("the keyboard goes on in the month that shows", calendar.SelectedDate == new DateTime(2025, 5, 29));

		calendar = Show(app, CalendarSelectionMode.SingleRange, c => c.SelectedRange = Range(10, 10));
		calendar.Focus();
		app.Press("Shift+Right");
		app.Press("Shift+Down");
		check("Shift and an arrow make the range longer", calendar.SelectedRange == Range(10, 18));
		app.Press("Shift+Up");
		app.Press("Shift+Up");
		check("and turn it around", calendar.SelectedRange == Range(4, 10));
		app.Press("Down");
		app.Press("Enter");
		app.Press("Right");
		app.Press("Enter");
		check("Enter picks the first and the last day", calendar.SelectedRange == Range(11, 12));

		calendar = Show(app, CalendarSelectionMode.SingleDate, c => (c.SelectedDate, c.FlowDirection) = (March(10), FlowDirection.RightToLeft));
		calendar.Focus();
		app.Press("Left");
		app.Press("Enter");
		check("right to left, the left arrow goes to the next day", calendar.SelectedDate == March(11));
		check("and the next day is on the left", At(calendar, Label(March(12))).X < At(calendar, Label(March(11))).X && At(calendar, "Next month").X < At(calendar, "Previous month").X);
		calendar.SelectedDate = DateTime.MaxValue;
		app.Press("Right");
		app.Press("PageDown");
		app.Press("Down");
		app.Screenshot();
		calendar.SelectedDate = DateTime.MinValue;
		app.Press("PageUp");
		app.Press(CommandKey.Name + "+PageUp");
		app.Press("Up");
		app.Screenshot();
		check("the first and the last day there are don't fail", calendar.DisplayDate.Year == 1);
	}

	static void Zoom(HeadlessApp app, Action<string, bool> check)
	{
		var calendar = Show(app, CalendarSelectionMode.SingleDate);
		Click(app, calendar, "March 2026");
		check("the title shows the months of the year", calendar.DisplayMode == CalendarMode.Year);
		Click(app, calendar, "2026");
		check("and then the years of the decade", calendar.DisplayMode == CalendarMode.Decade);
		Click(app, calendar, "2024");
		Click(app, calendar, "February 2024");
		check("a year and a month go back to the days", calendar.DisplayMode == CalendarMode.Month && calendar.DisplayDate is { Year: 2024, Month: 2 });
		calendar.Focus();
		app.Press(CommandKey.Name + "+Up");
		app.Press("Right");
		app.Press("Enter");
		check("the same with the keyboard", calendar.DisplayMode == CalendarMode.Month && calendar.DisplayDate is { Year: 2024, Month: 3 });
	}

	static void Fingers(HeadlessApp app, Action<string, bool> check)
	{
		var calendar = Show(app, CalendarSelectionMode.SingleRange);
		var window = Newest();
		void Swipe(double fromX, double toX, double fromY, double toY)
		{
			window.Touch(TouchEventKind.Down, 1, fromX, fromY);
			for (var i = 1; i <= 6; i++)
				window.Touch(TouchEventKind.Move, 1, fromX + (toX - fromX) * i / 6, fromY + (toY - fromY) * i / 6);
			window.Touch(TouchEventKind.Up, 1, toX, toY);
			app.DoEvents();
		}
		Swipe(220, 80, 180, 190);
		check("a swipe to the left shows the next month and selects nothing", calendar.DisplayDate.Month == 4 && !calendar.IsSelectingRange && calendar.SelectedRange is null);
		Swipe(80, 220, 180, 170);
		check("and to the right the one before", calendar.DisplayDate.Month == 3);
		var node = (MgView)calendar.Handler!.PlatformView!;
		foreach (var day in new[] { 10, 12 })
		{
			var at = node.ToRoot(At(calendar, Label(March(day))));
			window.Tap(at.X, at.Y);
			app.DoEvents();
		}
		check("two taps select a range", calendar.SelectedRange == Range(10, 12));

		calendar = new CalendarView { SelectionMode = CalendarSelectionMode.SingleRange, DisplayDate = s_march };
		var scroll = new ScrollView { Content = new VerticalStackLayout { Children = { calendar, new BoxView { HeightRequest = 4000 } } } };
		app.Show(new ContentPage { Content = scroll });
		window = Newest();
		Swipe(150, 155, 260, 60);
		check("a finger scrolls the page over a calendar", scroll.ScrollY > 100 && !calendar.IsSelectingRange && calendar.DisplayDate.Month == 3);
	}

	static void Months(HeadlessApp app, Action<string, bool> check)
	{
		var calendar = Show(app, CalendarSelectionMode.SingleRange, c => c.MonthCount = 3, 700);
		var labels = Parts(calendar).Select(p => p.Label).ToList();
		check("only as many months as there is room for", labels.Contains("March 2026") && labels.Contains("April 2026") && !labels.Contains("May 2026"));
		check("a day shows once", labels.Count(l => l == Label(new DateTime(2026, 4, 1))) == 1);
		Click(app, calendar, March(30));
		Click(app, calendar, new DateTime(2026, 4, 2));
		check("a range goes over two months, which stay", calendar.SelectedRange == new DateRange(March(30), new DateTime(2026, 4, 2)) && calendar.DisplayDate.Month == 3);
		calendar.WidthRequest = 300;
		app.Screenshot();
		check("a narrow view shows one month", !Parts(calendar).Any(p => p.Label == "April 2026"));
	}

	static void Cultures(HeadlessApp app, Action<string, bool> check)
	{
		var calendar = Show(app, CalendarSelectionMode.SingleDate, c => (c.ShowWeekNumbers, c.Culture, c.DisplayDate) = (true, CultureInfo.GetCultureInfo("de-DE"), new DateTime(2025, 1, 1)));
		app.Screenshot();
		var system = calendar.Culture!;
		check("another culture's names and week", Parts(calendar).Any(p => p.Label == "Januar 2025") && At(calendar, new DateTime(2025, 1, 5).ToString("D", system)).X > At(calendar, new DateTime(2025, 1, 4).ToString("D", system)).X);
		calendar.Culture = CultureInfo.GetCultureInfo("th-TH");
		check("the Thai calendar counts its own years", Parts(calendar).Any(p => p.Label == "มกราคม 2568"));
		// Cultures whose calendar begins, ends or has its months elsewhere: every view of them, there and at the ends.
		foreach (var name in new[] { "fa-IR", "ar-SA", "th-TH", "he-IL", "ja-JP", "en-US" })
		{
			var culture = CultureInfo.GetCultureInfo(name);
			foreach (var optional in culture.OptionalCalendars)
			{
				var own = (CultureInfo)culture.Clone();
				own.DateTimeFormat.Calendar = optional;
				calendar.Culture = own;
				foreach (var day in new[] { DateTime.MinValue, optional.MinSupportedDateTime, new DateTime(2026, 3, 10), optional.MaxSupportedDateTime, DateTime.MaxValue })
				{
					foreach (var mode in Enum.GetValues<CalendarMode>())
					{
						(calendar.DisplayDate, calendar.DisplayMode) = (day, mode);
						app.Screenshot();
						_ = Parts(calendar);
					}
				}
				(calendar.DisplayDate, calendar.DisplayMode) = (new DateTime(2026, 3, 10), CalendarMode.Month);
				if (Parts(calendar).Count(p => p.Label.Length > 0) < 30)
					check($"{name} with {optional.GetType().Name} shows its days", false);
			}
		}
		check("every calendar of six cultures shows its first and last days", true);
	}

	static void Order(HeadlessApp app, Action<string, bool> check)
	{
		// The properties of a page come in any order.
		CalendarView First() => new() { SelectedRange = Range(3, 5), SelectionMode = CalendarSelectionMode.SingleRange, DisplayDate = new DateTime(2026, 1, 1) };
		CalendarView Last() => new() { DisplayDate = new DateTime(2026, 1, 1), SelectionMode = CalendarSelectionMode.SingleRange, SelectedRange = Range(3, 5) };
		check("DisplayDate and the selection come in any order", new[] { First(), Last() }.All(c => c.SelectedRange == Range(3, 5) && c.DisplayDate.Month == 1));
		check("without a DisplayDate the selection shows", new CalendarView { SelectedDate = March(4) }.DisplayDate.Month == 3);
		var model = new CalendarView { SelectionMode = CalendarSelectionMode.SingleRange };
		var bound = Show(app, CalendarSelectionMode.SingleRange, c => c.SetBinding(CalendarView.SelectedRangeProperty, new Binding(nameof(CalendarView.SelectedRange), source: model)));
		Click(app, bound, March(3));
		Click(app, bound, March(5));
		check("a binding gets the range", model.SelectedRange == Range(3, 5));
	}

	static void Semantics(HeadlessApp app, Action<string, bool> check)
	{
		var calendar = Show(app, CalendarSelectionMode.SingleDate, c =>
		{
			c.SelectedDate = March(10);
			c.MaximumDate = March(20);
			c.SpecialDates.Add(new CalendarSpecialDate { Date = March(12), Text = "Stocktaking" });
		});
		calendar.Focus();
		app.Press("Right");
		var parts = Parts(calendar);
		MgSemanticNode Day(int day) => parts.First(p => p.Label == Label(March(day)));
		check("a screen reader gets the days", Day(10) is { Role: MgSemanticRole.Cell, Selected: true } && !Day(21).Enabled && Day(12).Hint == "Stocktaking");
		check("and the day that the keyboard is on", Day(11).IsFocused && !Day(10).IsFocused);
		check("and the month and the selection", parts.Any(p => p.Role == MgSemanticRole.Grid && p.Label == "March 2026" && p.Value == Label(March(10))));
	}

	static void Automation(HeadlessApp app, Action<string, bool> check)
	{
		var calendar = Show(app, CalendarSelectionMode.SingleRange, c => c.BlackoutDates.Add(Range(17, 18)));
		var actions = (IAutomationActions)calendar;
		actions.Invoke("select_range", new Dictionary<string, object?> { ["start"] = March(3), ["end"] = March(5) });
		check("an agent selects a range", calendar.SelectedRange == Range(3, 5));
		var refused = false;
		try
		{
			actions.Invoke("select_range", new Dictionary<string, object?> { ["start"] = March(13), ["end"] = March(20) });
		}
		catch (AutomationException)
		{
			refused = true;
		}
		check("and is told why it can't", refused && calendar.SelectedRange == Range(3, 5));
		var data = ((IAutomationData)calendar).GetData(0, 100);
		check("and reads the days", data.Rows.Count == 31 && data.Rows[2][2] is true && data.Rows[16][1] is false);
	}

	static void Picker(HeadlessApp app, Action<string, bool> check)
	{
		var changed = 0;
		var picker = new DateRangePicker { SelectedRange = Range(3, 5), HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start };
		picker.SelectedRangeChanged += (_, _) => changed++;
		var other = new Entry { VerticalOptions = LayoutOptions.End };
		app.Show(new ContentPage { Content = new Grid { Children = { picker, other } } });
		app.Click(picker, 30, 15);
		app.Screenshot();
		check("a click opens the calendar with the range", picker.IsDropDownOpen && picker.Calendar.SelectedRange == Range(3, 5) && Parts(picker).Any(p => p.Label == "March 2026"));
		Click(app, picker.Calendar, March(10));
		check("it stays open for the last day", picker.IsDropDownOpen && picker.SelectedRange == Range(3, 5));
		Click(app, picker.Calendar, March(12));
		check("and closes with it", !picker.IsDropDownOpen && picker.SelectedRange == Range(10, 12) && changed == 1);

		picker.Focus();
		app.Press("Alt+Down");
		app.Screenshot();
		foreach (var key in new[] { "Enter", "Right", "Escape" })
			app.Press(key);
		check("Escape gives up the first day", picker.IsDropDownOpen && !picker.Calendar.IsSelectingRange);
		app.Press("Escape");
		check("and then closes and changes nothing", !picker.IsDropDownOpen && picker.SelectedRange == Range(10, 12) && changed == 1);
		check("the field has the focus again", picker.IsFocused);
		app.Press("F4");
		app.Press("Enter");
		app.Press("Enter");
		check("the same range twice closes too", !picker.IsDropDownOpen && picker.SelectedRange == Range(10, 10));

		app.Press("Enter");
		app.Screenshot();
		var preset = Parts(picker).First(p => p.Label == "Last 7 days").Bounds.Center;
		Newest().Click(preset.X, preset.Y);
		app.DoEvents();
		check("a preset is a click", !picker.IsDropDownOpen && picker.SelectedRange == new DateRange(DateTime.Today.AddDays(-6), DateTime.Today));
		app.Press("Delete");
		check("Delete takes the range away", picker.SelectedRange is null);
		app.Press("Enter");
		app.Screenshot();
		Newest().Click(5, 500);
		app.DoEvents();
		check("a click outside closes it", !picker.IsDropDownOpen && picker.SelectedRange is null);

		var actions = (IAutomationActions)picker;
		actions.Invoke("choose_preset", new Dictionary<string, object?> { ["value"] = "Yesterday" });
		check("an agent chooses a preset", picker.SelectedRange == new DateRange(DateTime.Today.AddDays(-1)));
		picker.MaximumDate = DateTime.Today.AddDays(-3);
		picker.Open();
		app.Screenshot();
		var labels = Parts(picker).Select(p => p.Label).ToList();
		check("a preset without a day that can be selected isn't offered", !labels.Contains("Yesterday") && labels.Contains("Last 7 days"));
		picker.IsVisible = false;
		app.Screenshot();
		((Grid)picker.Parent).Remove(picker);
		app.Screenshot();
		check("a picker that leaves the page takes its calendar along", !picker.IsDropDownOpen);
	}

	static void Memory(HeadlessApp app, Action<string, bool> check)
	{
		// A list of a view model that lives on.
		var holidays = new ObservableCollection<CalendarSpecialDate>();
		var taken = new ObservableCollection<DateRange>();
		var closed = Enumerable.Range(0, 3).Select(_ => Close(holidays, taken)).ToArray();
		for (var i = 0; i < 10 && closed.Count(r => r.IsAlive) > 1; i++)
		{
			var watch = System.Diagnostics.Stopwatch.StartNew();
			app.WaitUntil(() => watch.ElapsedMilliseconds > 100);
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();
		}
		check("closing a window frees its calendars and lists don't keep them", closed.Count(r => r.IsAlive) <= 1);
	}

	[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
	static WeakReference Close(IList<CalendarSpecialDate> holidays, IList<DateRange> taken)
	{
		var picker = new DateRangePicker();
		(picker.Calendar.SpecialDates, picker.Calendar.BlackoutDates) = (holidays, taken);
		using var app = HeadlessApp.Start(Program.CreateMauiApp);
		app.Show(new ContentPage { Content = new Grid { Children = { picker } } });
		picker.Open();
		app.Screenshot();
		app.Press("Escape");
		app.Screenshot();
		return new WeakReference(picker.Calendar);
	}
}
