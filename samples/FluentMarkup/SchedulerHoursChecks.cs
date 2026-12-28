// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>A SchedulerView draws the hours there are, whatever FirstHour and LastHour ask for.</summary>
static class SchedulerHoursChecks
{
	const double HeaderHeight = 48;

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		check("the slots begin at FirstHour", Slot(app, 9, 17, 0) == 9);
		check("a FirstHour before midnight begins at midnight", Slot(app, -1, 18, 0) == 0);
		check("a LastHour after the day ends at midnight", Slot(app, 20, 100, 3) == 23 && Slot(app, 20, 100, 4) is null);
		check("a FirstHour after the day shows its last hour", Slot(app, 100, 18, 0) == 23);
		check("a LastHour before FirstHour shows one hour", Slot(app, 10, 5, 0) == 10 && Slot(app, 10, 5, 1) is null);
	}

	// The hour of the slot that a click in a row gives, or null when there is none.
	static double? Slot(HeadlessApp app, int first, int last, int row)
	{
		double? hour = null;
		var scheduler = new SchedulerView
		{
			Mode = SchedulerViewMode.Day, Date = new DateTime(2026, 6, 1), FirstHour = first, LastHour = last, HourHeight = 20,
			WidthRequest = 400, HeightRequest = 560, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start,
		};
		scheduler.SlotClicked += (_, e) => hour = (e.Time - scheduler.Date).TotalHours;
		Window? window = null;
		try
		{
			window = app.Show(new ContentPage { Content = scheduler });
			app.Click(scheduler, 200, HeaderHeight + row * scheduler.HourHeight + 5);
			return hour;
		}
		catch (ArgumentOutOfRangeException e)
		{
			Console.WriteLine($"  {e.Message}");
			return -1;
		}
		finally
		{
			(scheduler.FirstHour, scheduler.LastHour) = (8, 18);
			if (window is not null)
				Application.Current!.CloseWindow(window);
		}
	}
}
