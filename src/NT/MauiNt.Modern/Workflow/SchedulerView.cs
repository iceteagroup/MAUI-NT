// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>An appointment of a <see cref="SchedulerView"/>.</summary>
public class SchedulerEvent
{
	/// <summary>Gets or sets the subject.</summary>
	public string Subject { get; set; } = "";

	/// <summary>Gets or sets where.</summary>
	public string? Location { get; set; }

	/// <summary>Gets or sets when it starts.</summary>
	public DateTime Start { get; set; }

	/// <summary>Gets or sets when it ends.</summary>
	public DateTime End { get; set; }

	/// <summary>Gets or sets the tone of the block.</summary>
	public ModernTone Tone { get; set; } = ModernTone.Primary;

	/// <summary>Gets or sets an application value.</summary>
	public object? Data { get; set; }

	public override string ToString() => Subject;
}

/// <summary>What a <see cref="SchedulerView"/> shows.</summary>
public enum SchedulerViewMode
{
	Day,
	WorkWeek,
	Week,
}

/// <summary>
/// A calendar of appointments by the hour: day columns with headers (today
/// highlighted), hour rows from <see cref="FirstHour"/> to <see cref="LastHour"/>, appointments as tinted blocks with
/// the subject, time and place, side by side where they overlap, and a now line. Clicking an appointment selects it
/// (<see cref="SelectedEvent"/>, <see cref="EventClicked"/>); clicking an empty slot raises <see cref="SlotClicked"/>
/// with its time (half hours). <see cref="Date"/> and <see cref="Mode"/> choose the days. Palette names
/// <c>Scheduler.Grid</c>, <c>Scheduler.Today</c>, <c>Scheduler.Now</c>, <c>Scheduler.Text</c>, <c>Scheduler.Muted</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class SchedulerView : ModernView
{
	public static readonly BindableProperty DateProperty = Prop<SchedulerView, DateTime>(nameof(Date), DateTime.Today, measure: true);
	public static readonly BindableProperty ModeProperty = Prop<SchedulerView, SchedulerViewMode>(nameof(Mode), SchedulerViewMode.WorkWeek, measure: true);
	public static readonly BindableProperty FirstHourProperty = Prop<SchedulerView, int>(nameof(FirstHour), 8, measure: true);
	public static readonly BindableProperty LastHourProperty = Prop<SchedulerView, int>(nameof(LastHour), 18, measure: true);
	public static readonly BindableProperty HourHeightProperty = Prop<SchedulerView, double>(nameof(HourHeight), 52.0, measure: true);
	public static readonly BindableProperty SelectedEventProperty = Prop<SchedulerView, SchedulerEvent?>(nameof(SelectedEvent), null, mode: BindingMode.TwoWay);

	public SchedulerView()
	{
		Events.CollectionChanged += (_, _) => Refresh();
	}

	/// <summary>Gets the appointments.</summary>
	public ObservableCollection<SchedulerEvent> Events { get; } = new();

	/// <summary>Gets or sets a day of the range shown.</summary>
	public DateTime Date { get => (DateTime)GetValue(DateProperty); set => SetValue(DateProperty, value); }

	/// <summary>Gets or sets the days shown.</summary>
	public SchedulerViewMode Mode { get => (SchedulerViewMode)GetValue(ModeProperty); set => SetValue(ModeProperty, value); }

	/// <summary>Gets or sets the first hour shown, from 0 to 23. The view begins at the nearest one for any other value.</summary>
	public int FirstHour { get => (int)GetValue(FirstHourProperty); set => SetValue(FirstHourProperty, value); }

	/// <summary>Gets or sets the hour the view ends at, up to 24. At least one hour is shown.</summary>
	public int LastHour { get => (int)GetValue(LastHourProperty); set => SetValue(LastHourProperty, value); }

	/// <summary>Gets or sets the height of an hour.</summary>
	public double HourHeight { get => (double)GetValue(HourHeightProperty); set => SetValue(HourHeightProperty, value); }

	/// <summary>Gets or sets the selected appointment.</summary>
	public SchedulerEvent? SelectedEvent { get => (SchedulerEvent?)GetValue(SelectedEventProperty); set => SetValue(SelectedEventProperty, value); }

	/// <summary>Raised on a click on an appointment.</summary>
	public event EventHandler<SchedulerEventEventArgs>? EventClicked;

	/// <summary>Raised on a click on an empty slot (its start time, on the half hour).</summary>
	public event EventHandler<SchedulerSlotEventArgs>? SlotClicked;

	const float HeaderHeight = 48;
	const float GutterWidth = 52;

	/// <summary>Gets the days shown.</summary>
	public IReadOnlyList<DateTime> Days
	{
		get
		{
			var date = Date.Date;
			if (Mode == SchedulerViewMode.Day)
				return [date];
			var monday = date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
			return Enumerable.Range(0, Mode == SchedulerViewMode.Week ? 7 : 5).Select(i => monday.AddDays(i)).ToList();
		}
	}

	// The hours shown: those the day has. The two properties keep what they were set to, so their order doesn't matter.
	int FirstShown => Math.Clamp(FirstHour, 0, 23);

	int Hours => Math.Clamp(LastHour, FirstShown + 1, 24) - FirstShown;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) =>
		new(Math.Max(GutterWidth + Days.Count * 120, double.IsInfinity(widthConstraint) ? 0 : widthConstraint), HeaderHeight + Hours * HourHeight + 1);

	// The appointments of a day with their lane and the number of lanes of their overlap group.
	static List<(SchedulerEvent Event, int Lane, int Lanes)> Lay(IEnumerable<SchedulerEvent> events)
	{
		var result = new List<(SchedulerEvent, int, int)>();
		var group = new List<(SchedulerEvent Event, int Lane)>();
		var lanesEnd = new List<DateTime>();
		DateTime groupEnd = DateTime.MinValue;
		void Flush()
		{
			var lanes = Math.Max(1, lanesEnd.Count);
			result.AddRange(group.Select(g => (g.Event, g.Lane, lanes)));
			group.Clear();
			lanesEnd.Clear();
		}
		foreach (var e in events.OrderBy(e => e.Start).ThenByDescending(e => e.End))
		{
			if (group.Count > 0 && e.Start >= groupEnd)
				Flush();
			var lane = lanesEnd.FindIndex(end => end <= e.Start);
			if (lane < 0)
			{
				lane = lanesEnd.Count;
				lanesEnd.Add(e.End);
			}
			else
			{
				lanesEnd[lane] = e.End;
			}
			group.Add((e, lane));
			groupEnd = group.Count == 1 ? e.End : (e.End > groupEnd ? e.End : groupEnd);
		}
		Flush();
		return result;
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var days = Days;
		var text = ModernTones.Text(this, "Scheduler");
		var muted = ModernTones.Muted(this, "Scheduler");
		var grid = Palette("Scheduler.Grid", "#E6E9F0", "#323844", "Border");
		var accent = Palette("Scheduler.Today", "#4F46E5", "#7C75FF", "Accent");
		var hour = (float)HourHeight;
		var columnWidth = (bounds.Width - GutterWidth) / days.Count;
		var top = bounds.Y + HeaderHeight;

		// Hours.
		for (var h = 0; h <= Hours; h++)
		{
			var y = top + h * hour;
			canvas.StrokeColor = grid;
			canvas.StrokeSize = 1;
			canvas.DrawLine(bounds.X + GutterWidth - 6, y, bounds.Right, y);
			if (h < Hours)
			{
				canvas.StrokeColor = ModernTheme.WithOpacity(grid, 0.5);
				canvas.StrokeDashPattern = [2, 3];
				canvas.DrawLine(bounds.X + GutterWidth, y + hour / 2, bounds.Right, y + hour / 2);
				canvas.StrokeDashPattern = null;
				var label = new DateTime(2000, 1, 1, FirstShown + h, 0, 0).ToString("t", CultureInfo.CurrentCulture);
				DrawText(canvas, label, bounds.X, y - 7, 10.5f, muted, align: HorizontalAlignment.Right, width: GutterWidth - 10, height: 14, monospace: true);
			}
		}

		for (var d = 0; d < days.Count; d++)
		{
			var day = days[d];
			var x = bounds.X + GutterWidth + d * columnWidth;
			canvas.StrokeColor = grid;
			canvas.DrawLine(x, bounds.Y + 6, x, bounds.Bottom);
			var isToday = day == DateTime.Today;
			DrawText(canvas, day.ToString("ddd", CultureInfo.CurrentCulture).ToUpperInvariant(), x, bounds.Y + 4, 10.5f, isToday ? accent : muted, FontWeights.SemiBold, HorizontalAlignment.Center, columnWidth, 14, true);
			var number = day.Day.ToString(CultureInfo.CurrentCulture);
			if (isToday)
			{
				canvas.FillColor = accent;
				canvas.FillCircle(x + columnWidth / 2, bounds.Y + 31, 13);
			}
			DrawText(canvas, number, x, bounds.Y + 20, 15, isToday ? Colors.White : text, FontWeights.SemiBold, HorizontalAlignment.Center, columnWidth, 22);
			SetPart($"slot:{d}", new RectF(x, top, columnWidth, Hours * hour));

			// The day's appointments, side by side where they overlap.
			var dayEvents = Events.Where(e => e.Start.Date == day && e.End > e.Start);
			foreach (var (e, lane, lanes) in Lay(dayEvents))
			{
				var startHours = Math.Max(0, (e.Start - day).TotalHours - FirstShown);
				var endHours = Math.Min(Hours, (e.End - day).TotalHours - FirstShown);
				if (endHours <= 0 || startHours >= Hours)
					continue;
				var laneWidth = (columnWidth - 6) / lanes;
				var block = new RectF(x + 3 + lane * laneWidth, top + (float)(startHours * hour) + 1, laneWidth - 2, Math.Max(18, (float)((endHours - startHours) * hour) - 2));
				var index = Events.IndexOf(e);
				var part = $"event:{index}";
				SetPart(part, block);
				var tone = ModernTones.Strong(this, "Scheduler", e.Tone);
				canvas.FillColor = ModernTones.Soft(this, "Scheduler", e.Tone);
				canvas.FillRoundedRectangle(block, 5);
				canvas.FillColor = tone;
				canvas.FillRoundedRectangle(new RectF(block.X, block.Y, 3, block.Height), 1.5f);
				if (e == SelectedEvent || HoverPart == part)
				{
					canvas.StrokeColor = tone;
					canvas.StrokeSize = e == SelectedEvent ? 1.5f : 1;
					canvas.DrawRoundedRectangle(block, 5);
				}
				DrawText(canvas, e.Subject, block.X + 8, block.Y + 3, 12, text, FontWeights.SemiBold, width: block.Width - 10, height: 16);
				if (block.Height > 34)
				{
					var when = $"{e.Start.ToString("t", CultureInfo.CurrentCulture)} – {e.End.ToString("t", CultureInfo.CurrentCulture)}";
					DrawText(canvas, when, block.X + 8, block.Y + 19, 10.5f, muted, width: block.Width - 10, height: 14);
				}
				if (block.Height > 50 && !string.IsNullOrEmpty(e.Location))
					DrawText(canvas, e.Location, block.X + 8, block.Y + 34, 10.5f, muted, width: block.Width - 10, height: 14);
			}

			// Now.
			if (isToday)
			{
				var nowHours = (DateTime.Now - day).TotalHours - FirstShown;
				if (nowHours >= 0 && nowHours <= Hours)
				{
					var y = top + (float)(nowHours * hour);
					var red = Palette("Scheduler.Now", "#EF3340", "#F25C6A", "Danger");
					canvas.StrokeColor = red;
					canvas.StrokeSize = 1.5f;
					canvas.DrawLine(x, y, x + columnWidth, y);
					canvas.FillColor = red;
					canvas.FillCircle(x, y, 3.5f);
				}
			}
		}
	}

	static int Index(string? part, string prefix) => part is not null && part.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(part.AsSpan(prefix.Length), out var index) ? index : -1;

	protected override void OnClicked(PointF point, string? part)
	{
		var index = Index(part, "event:");
		if (index >= 0 && index < Events.Count)
		{
			SelectedEvent = Events[index];
			EventClicked?.Invoke(this, new SchedulerEventEventArgs(Events[index]));
			return;
		}
		var day = Index(part, "slot:");
		var days = Days;
		if (day >= 0 && day < days.Count)
		{
			var halfHours = Math.Floor((point.Y - HeaderHeight) / (HourHeight / 2));
			var time = days[day].AddHours(FirstShown).AddMinutes(Math.Max(0, halfHours) * 30);
			SelectedEvent = null;
			SlotClicked?.Invoke(this, new SchedulerSlotEventArgs(time));
		}
	}
}

public partial class SchedulerView : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("select_event", "Selects an appointment (EventClicked).", Param("event", typeof(object), "The subject or index."));
		yield return Action("go_to", "Shows the days around a date.", Param("date", typeof(string), "The date (yyyy-MM-dd), or today, next, previous."));
		yield return Action("set_mode", "Shows a day, the work week or the week.", Param("mode", typeof(string), "Day, WorkWeek or Week."));
		yield return Action("add_event", "Adds an appointment.", Param("subject", typeof(string), "The subject."), Param("start", typeof(string), "When it starts (yyyy-MM-dd HH:mm)."), Param("minutes", typeof(int), "How long.", false));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "select_event":
			{
				var e = Events[IndexOf(Events, arguments.GetValueOrDefault("event"), x => x.Subject)];
				SelectedEvent = e;
				EventClicked?.Invoke(this, new SchedulerEventEventArgs(e));
				return Report(("selected", e.Subject));
			}
			case "go_to":
			{
				var value = Convert.ToString(arguments.GetValueOrDefault("date"), CultureInfo.InvariantCulture) ?? "today";
				var step = Mode == SchedulerViewMode.Day ? 1 : 7;
				Date = value.ToLowerInvariant() switch
				{
					"today" => DateTime.Today,
					"next" => Date.AddDays(step),
					"previous" or "prev" => Date.AddDays(-step),
					_ => DateTime.Parse(value, CultureInfo.InvariantCulture),
				};
				return Report(("first", Days[0].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("last", Days[^1].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
			}
			case "set_mode":
				Mode = Enum.Parse<SchedulerViewMode>(Convert.ToString(arguments.GetValueOrDefault("mode"), CultureInfo.InvariantCulture) ?? "WorkWeek", true);
				return Report(("mode", Mode.ToString()));
			case "add_event":
			{
				var start = DateTime.Parse(Convert.ToString(arguments.GetValueOrDefault("start"), CultureInfo.InvariantCulture) ?? "", CultureInfo.InvariantCulture);
				var minutes = Convert.ToInt32(arguments.GetValueOrDefault("minutes") ?? 60, CultureInfo.InvariantCulture);
				var e = new SchedulerEvent { Subject = Convert.ToString(arguments.GetValueOrDefault("subject"), CultureInfo.InvariantCulture) ?? "", Start = start, End = start.AddMinutes(minutes) };
				Events.Add(e);
				return Report(("added", e.Subject), ("index", Events.Count - 1));
			}
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var rows = Events.OrderBy(e => e.Start).Select(e => (IReadOnlyList<object?>)[e.Subject, e.Start.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), e.End.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), e.Location]).ToList();
		var days = Days;
		return Page("scheduler", ["Subject", "Start", "End", "Location"], rows, offset, limit, new()
		{
			["mode"] = Mode.ToString(),
			["first"] = days[0].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
			["last"] = days[^1].ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
			["selected"] = SelectedEvent?.Subject,
		});
	}
}

/// <summary>An appointment of a <see cref="SchedulerView"/>.</summary>
public sealed class SchedulerEventEventArgs(SchedulerEvent e) : EventArgs
{
	public SchedulerEvent Event { get; } = e;
}

/// <summary>An empty slot of a <see cref="SchedulerView"/> was clicked.</summary>
public sealed class SchedulerSlotEventArgs(DateTime time) : EventArgs
{
	public DateTime Time { get; } = time;
}
