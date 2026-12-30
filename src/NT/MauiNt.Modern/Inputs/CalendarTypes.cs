// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;

namespace MauiNt.Modern;

/// <summary>Days from <see cref="Start"/> to <see cref="End"/>, both included. In XAML: <c>2026-03-02/2026-03-06</c>, or one day.</summary>
[TypeConverter(typeof(DateRangeTypeConverter))]
public readonly record struct DateRange
{
	/// <summary>The days between two dates, in any order. The times are left out.</summary>
	public DateRange(DateTime start, DateTime end) => (Start, End) = start <= end ? (start.Date, end.Date) : (end.Date, start.Date);

	/// <summary>One day.</summary>
	public DateRange(DateTime day) : this(day, day)
	{
	}

	/// <summary>Gets the first day.</summary>
	public DateTime Start { get; }

	/// <summary>Gets the last day.</summary>
	public DateTime End { get; }

	/// <summary>Gets the number of days, at least 1.</summary>
	public int Days => (End - Start).Days + 1;

	/// <summary>Whether a day is one of the range.</summary>
	public bool Contains(DateTime day) => day.Date >= Start && day.Date <= End;

	/// <summary>The dates as ISO 8601 writes an interval: <c>2026-03-02/2026-03-06</c>.</summary>
	public override string ToString() => $"{Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}/{End.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

	/// <summary>Reads <c>2026-03-02/2026-03-06</c> or one date.</summary>
	public static DateRange Parse(string text) => TryParse(text, out var range) ? range : throw new FormatException($"'{text}' is not a range of dates (2026-03-02/2026-03-06).");

	/// <summary>Reads <c>2026-03-02/2026-03-06</c> or one date.</summary>
	public static bool TryParse(string? text, out DateRange range)
	{
		range = default;
		var parts = (text ?? "").Split('/', StringSplitOptions.TrimEntries);
		if (parts.Length > 2 || !Read(parts[0], out var start))
			return false;
		var end = start;
		if (parts.Length == 2 && !Read(parts[1], out end))
			return false;
		range = new DateRange(start, end);
		return true;

		static bool Read(string part, out DateTime day) => DateTime.TryParseExact(part, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day);
	}
}

/// <summary>Reads a <see cref="DateRange"/> from XAML.</summary>
public sealed class DateRangeTypeConverter : TypeConverter
{
	public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string);

	public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) => destinationType == typeof(string);

	public override object ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) => DateRange.Parse((string)value);

	public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) => value?.ToString();
}

/// <summary>What a user can select in a <see cref="CalendarView"/>.</summary>
public enum CalendarSelectionMode
{
	/// <summary>One day: <see cref="CalendarView.SelectedDate"/>.</summary>
	SingleDate,

	/// <summary>Days in a row: <see cref="CalendarView.SelectedRange"/>.</summary>
	SingleRange,

	/// <summary>Any days: <see cref="CalendarView.SelectedDates"/>.</summary>
	MultipleRange,

	/// <summary>Nothing. A click still raises <see cref="CalendarView.DayClicked"/>.</summary>
	None,
}

/// <summary>What a <see cref="CalendarView"/> shows.</summary>
public enum CalendarMode
{
	/// <summary>The days of a month.</summary>
	Month,

	/// <summary>The months of a year.</summary>
	Year,

	/// <summary>The years of a decade.</summary>
	Decade,
}

/// <summary>A day that a <see cref="CalendarView"/> marks: a holiday, a deadline, a price.</summary>
public class CalendarSpecialDate
{
	/// <summary>Gets or sets the day.</summary>
	public DateTime Date { get; set; }

	/// <summary>Gets or sets what the day is. The tooltip shows it and a screen reader reads it.</summary>
	public string? Text { get; set; }

	/// <summary>Gets or sets a short text under the day's number, such as a price. Without one the day gets a dot.</summary>
	public string? Caption { get; set; }

	/// <summary>Gets or sets the tone of the dot or the caption.</summary>
	public ModernTone Tone { get; set; } = ModernTone.Primary;

	/// <summary>Gets or sets an application value.</summary>
	public object? Data { get; set; }

	public override string ToString() => Text ?? Caption ?? Date.ToString("d", CultureInfo.CurrentCulture);
}

/// <summary>A day that was clicked in a <see cref="CalendarView"/>.</summary>
public sealed class CalendarDayEventArgs(DateTime day, IReadOnlyList<CalendarSpecialDate> specialDates) : EventArgs
{
	/// <summary>Gets the day.</summary>
	public DateTime Day { get; } = day;

	/// <summary>Gets what <see cref="CalendarView.SpecialDates"/> has for the day.</summary>
	public IReadOnlyList<CalendarSpecialDate> SpecialDates { get; } = specialDates;
}

/// <summary>The days selected in a <see cref="CalendarView"/>: in order, each once, without a time.</summary>
public sealed class SelectedDatesCollection : ObservableCollection<DateTime>
{
	readonly HashSet<DateTime> _days = [];

	/// <summary>Adds the days of a range that are not there yet. <see cref="INotifyCollectionChanged.CollectionChanged"/> occurs once.</summary>
	public void AddRange(DateTime start, DateTime end)
	{
		var range = new DateRange(start, end);
		Change(Enumerable.Range(0, range.Days).Select(i => range.Start.AddDays(i)), replace: false);
	}

	/// <summary>Whether a day is selected.</summary>
	public new bool Contains(DateTime day) => _days.Contains(day.Date);

	/// <summary>Selects these days and no others. <see cref="INotifyCollectionChanged.CollectionChanged"/> occurs once.</summary>
	public void ReplaceAll(IEnumerable<DateTime> days) => Change(days.ToList(), replace: true);

	void Change(IEnumerable<DateTime> days, bool replace)
	{
		CheckReentrancy();
		var before = _days.ToHashSet();
		if (replace)
			_days.Clear();
		foreach (var day in days)
			_days.Add(day.Date);
		if (before.SetEquals(_days))
			return;
		Items.Clear();
		foreach (var day in _days.Order())
			Items.Add(day);
		OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
		OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
		OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
	}

	protected override void InsertItem(int index, DateTime item)
	{
		if (!_days.Add(item.Date))
			return;
		var at = ((List<DateTime>)Items).BinarySearch(item.Date);
		base.InsertItem(~at, item.Date);
	}

	protected override void RemoveItem(int index)
	{
		_days.Remove(this[index]);
		base.RemoveItem(index);
	}

	protected override void SetItem(int index, DateTime item)
	{
		if (this[index] == item.Date)
			return;
		RemoveItem(index);
		InsertItem(index, item);
	}

	protected override void MoveItem(int oldIndex, int newIndex)
	{
		// They stay in order.
	}

	protected override void ClearItems()
	{
		_days.Clear();
		base.ClearItems();
	}
}

/// <summary>
/// The arithmetic of a culture's calendar: Gregorian, Buddhist, Persian, Hijri, Hebrew. Nothing here throws at the first or last
/// day that a calendar has. A calendar with several eras counts its years anew in each, which a grid of years can't show: the
/// Gregorian one takes its place.
/// </summary>
internal sealed class CalendarSystem
{
	readonly Calendar _calendar;

	internal CalendarSystem(CultureInfo culture)
	{
		if (culture.DateTimeFormat.Calendar.Eras.Length > 1)
		{
			var gregorian = culture.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault();
			culture = gregorian is null ? CultureInfo.InvariantCulture : (CultureInfo)culture.Clone();
			if (gregorian is not null)
				culture.DateTimeFormat.Calendar = gregorian;
		}
		Culture = culture;
		_calendar = culture.DateTimeFormat.Calendar;
		First = Ceiling(_calendar.MinSupportedDateTime);
		Last = _calendar.MaxSupportedDateTime.Date;
	}

	internal CultureInfo Culture { get; }

	internal DateTime First { get; }

	internal DateTime Last { get; }

	static DateTime Ceiling(DateTime time) => time.TimeOfDay == TimeSpan.Zero ? time : time.Date.AddDays(1);

	internal DateTime Clamp(DateTime day) => day.Date < First ? First : day.Date > Last ? Last : day.Date;

	internal DateTime AddDays(DateTime day, long days) =>
		days < (First - day).Days ? First : days > (Last - day).Days ? Last : day.AddDays(days);

	/// <summary>The day so many days later, or null when the calendar has none.</summary>
	internal DateTime? Offset(DateTime day, int days) => days < (First - day).Days || days > (Last - day).Days ? null : day.AddDays(days);

	internal int DayOfMonth(DateTime day) => _calendar.GetDayOfMonth(Clamp(day));

	internal int Year(DateTime day) => _calendar.GetYear(Clamp(day));

	internal int Month(DateTime day) => _calendar.GetMonth(Clamp(day));

	internal DateTime MonthStart(DateTime day)
	{
		day = Clamp(day);
		return AddDays(day, 1 - _calendar.GetDayOfMonth(day));
	}

	internal DateTime MonthEnd(DateTime day)
	{
		var start = MonthStart(day);
		var next = MonthStart(AddMonths(start, 1));
		return next > start ? next.AddDays(-1) : Last;
	}

	internal DateTime AddMonths(DateTime day, int months)
	{
		try
		{
			return Clamp(_calendar.AddMonths(Clamp(day), months));
		}
		catch (ArgumentException)
		{
			return months < 0 ? First : Last;
		}
	}

	internal DateTime AddYears(DateTime day, int years)
	{
		try
		{
			return Clamp(_calendar.AddYears(Clamp(day), years));
		}
		catch (ArgumentException)
		{
			return years < 0 ? First : Last;
		}
	}

	internal int MonthsInYear(int year) => _calendar.GetMonthsInYear(year);

	/// <summary>The first day of a month that the calendar has, or null.</summary>
	internal DateTime? FirstOf(int year, int month = 1)
	{
		if (year < Year(First) || year > Year(Last) || month > MonthsInYear(year))
			return null;
		// The calendar can begin and end within a year.
		if ((year == Year(First) && month < Month(First)) || (year == Year(Last) && month > Month(Last)))
			return month == 1 ? First : null;
		return year == Year(First) && month == Month(First) ? First : _calendar.ToDateTime(year, month, 1, 0, 0, 0, 0);
	}

	/// <summary>The number of the week of seven days that begins with <paramref name="first"/>, as the culture counts.</summary>
	internal int WeekOf(DateTime first)
	{
		// The day of the week that says which year it belongs to: GetWeekOfYear has a 53rd week for one that is the next year's first.
		var rule = Culture.DateTimeFormat.CalendarWeekRule;
		var day = AddDays(first, rule switch { CalendarWeekRule.FirstDay => 6, CalendarWeekRule.FirstFourDayWeek => 3, _ => 0 });
		return _calendar.GetWeekOfYear(day, rule, first.DayOfWeek);
	}
}
