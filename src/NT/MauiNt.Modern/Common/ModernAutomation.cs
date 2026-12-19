// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Globalization;
using MauiNt.Automation;

namespace MauiNt.Modern;

/// <summary>
/// The automation of the modern controls (docs/MCP.md, "Actions" and "Reading data"), as the other NT frameworks'
/// modern controls have it: every control lists and runs its actions (<see cref="IAutomationActions"/>), and the
/// controls that show rows of data give them (<see cref="IAutomationData"/>). An AI agent through MCP, scripts and UI
/// tests use them; an application's subclass can add its own with [AutomationAction].
/// </summary>
public abstract partial class ModernView : IAutomationActions
{
	IEnumerable<AutomationActionInfo> IAutomationActions.GetActions()
	{
		foreach (var action in GetAutomationActions())
			yield return action;
		if (_parts.Count > 0)
			yield return new("click_part", "Clicks a drawn part of the control by its name (the parts: " + string.Join(", ", _parts.Keys.Take(24)) + ").", [new("part", typeof(string), "The part's name.")]);
	}

	object? IAutomationActions.Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (!IsEnabled)
			throw new AutomationException($"the {GetType().Name} is disabled");
		if (action == "click_part")
			return ClickPart(Arg<string>(arguments, "part") ?? throw new AutomationException("a part is needed"));
		return InvokeAutomation(action, arguments);
	}

	/// <summary>The control's own actions (besides click_part).</summary>
	protected virtual IEnumerable<AutomationActionInfo> GetAutomationActions() => [];

	/// <summary>Runs one of <see cref="GetAutomationActions"/>.</summary>
	protected virtual object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
		=> throw new AutomationException($"unknown action '{action}'");

	/// <summary>A click on a drawn part, as the pointer gives it (OnClicked with the part's middle).</summary>
	protected object ClickPart(string part)
	{
		if (!_parts.TryGetValue(part, out var bounds))
			throw new AutomationException($"no part '{part}' is drawn (parts: {string.Join(", ", _parts.Keys)})");
		OnClicked(new PointF(bounds.Center.X, bounds.Center.Y), part);
		return Report(("clicked", part));
	}

	/// <summary>An argument of an action, or the default.</summary>
	protected static T? Arg<T>(IReadOnlyDictionary<string, object?> arguments, string name, T? fallback = default)
		=> arguments.TryGetValue(name, out var value) && value is T typed ? typed : fallback;

	/// <summary>What an action reports: its fields.</summary>
	protected static Dictionary<string, object?> Report(params (string Key, object? Value)[] fields)
		=> fields.ToDictionary(f => f.Key, f => f.Value);

	/// <summary>An action's description.</summary>
	protected static AutomationActionInfo Action(string name, string description, params AutomationActionParameter[] parameters) => new(name, description, parameters);

	/// <summary>An argument's description.</summary>
	protected static AutomationActionParameter Param(string name, Type type, string description, bool required = true) => new(name, type, description, required);

	/// <summary>An item by its index (a number) or its text (exact, then in any case, then contained).</summary>
	protected static int IndexOf<T>(IReadOnlyList<T> items, object? value, Func<T, string> text)
	{
		if (value is int index || (value is string digits && int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out index)))
			return index >= 0 && index < items.Count ? index : throw new AutomationException($"index {index} is out of range ({items.Count} items)");
		var wanted = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
		for (var pass = 0; pass < 3; pass++)
		{
			for (var i = 0; i < items.Count; i++)
			{
				var shown = text(items[i]);
				if (pass == 0 ? shown == wanted : pass == 1 ? string.Equals(shown, wanted, StringComparison.OrdinalIgnoreCase) : shown.Contains(wanted, StringComparison.OrdinalIgnoreCase))
					return i;
			}
		}
		throw new AutomationException($"no item '{wanted}' (items: {string.Join(", ", items.Take(20).Select(text))})");
	}

	/// <summary>A page of rows.</summary>
	protected static AutomationDataPage Page(string kind, IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyList<object?>> all, int offset, int limit, Dictionary<string, object?>? details = null)
	{
		details ??= [];
		details["kind"] = kind;
		return new AutomationDataPage(columns, all.Skip(offset).Take(limit).ToList(), all.Count) { Details = details };
	}
}

public partial class ChipLabel
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("click", "Clicks the chip (Clicked, Command).");
		if (Closable)
			yield return Action("close", "Clicks its close button (Closed).");
		yield return Action("set_selected", "Selects or deselects it (IsSelected).", Param("selected", typeof(bool), "Selected."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "click":
				OnClicked(default, "chip");
				return Report(("clicked", Text));
			case "close" when Closable:
				OnClicked(default, "close");
				return Report(("closed", Text));
			case "set_selected":
				IsSelected = Arg(arguments, "selected", true);
				return Report(("selected", IsSelected));
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}
}

public partial class ChipGroup : IAutomationData
{
	List<object> AllItems => ItemsSource?.Cast<object>().ToList() ?? [];

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		if (SelectionMode != ChipSelectionMode.None)
		{
			yield return Action("select", "Selects a chip by its text or index (one more, with multiple selection).", Param("value", typeof(object), "The chip's text or index."));
			yield return Action("deselect", "Deselects a chip.", Param("value", typeof(object), "The chip's text or index."));
			yield return Action("clear_selection", "Deselects every chip.");
		}
		if (Closable)
			yield return Action("close_item", "Clicks a chip's close button (ItemClosed; it is removed from a list that can change).", Param("value", typeof(object), "The chip's text or index."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		var items = AllItems;
		switch (action)
		{
			case "select":
			{
				var item = items[IndexOf(items, arguments.GetValueOrDefault("value"), i => i.ToString() ?? "")];
				if (SelectionMode == ChipSelectionMode.Single)
					SelectedItems.Clear();
				if (!SelectedItems.Contains(item))
					SelectedItems.Add(item);
				return Report(("selected", SelectedItems.Select(i => i.ToString()).ToList()));
			}
			case "deselect":
				SelectedItems.Remove(items[IndexOf(items, arguments.GetValueOrDefault("value"), i => i.ToString() ?? "")]);
				return Report(("selected", SelectedItems.Select(i => i.ToString()).ToList()));
			case "clear_selection":
				SelectedItems.Clear();
				return Report(("selected", new List<string>()));
			case "close_item" when Closable:
			{
				var item = items[IndexOf(items, arguments.GetValueOrDefault("value"), i => i.ToString() ?? "")];
				SelectedItems.Remove(item);
				ItemClosed?.Invoke(this, new ChipGroupItemEventArgs(item));
				if (ItemsSource is IList { IsReadOnly: false, IsFixedSize: false } list)
					list.Remove(item);
				return Report(("closed", item.ToString()));
			}
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
		=> Page("chips", ["Text", "Selected"], AllItems.Select(i => (IReadOnlyList<object?>)[i.ToString(), SelectedItems.Contains(i)]).ToList(), offset, limit,
			new() { ["selection_mode"] = SelectionMode.ToString() });
}

public partial class Avatar
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("click", "Clicks the avatar (Clicked).");
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (action != "click")
			return base.InvokeAutomation(action, arguments);
		OnClicked(default, null);
		return Report(("clicked", Name));
	}
}

public partial class AvatarGroup : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("click_item", "Clicks a person's avatar by name or index (ItemClicked).", Param("value", typeof(object), "The name or index."));
		yield return Action("click_more", "Clicks the \"+N\" disc (ItemClicked with no item).");
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "click_item":
			{
				var index = IndexOf(Items, arguments.GetValueOrDefault("value"), i => i.Name);
				ItemClicked?.Invoke(this, new AvatarGroupClickedEventArgs(Items[index]));
				return Report(("clicked", Items[index].Name));
			}
			case "click_more":
				ItemClicked?.Invoke(this, new AvatarGroupClickedEventArgs(null));
				return Report(("clicked", "more"));
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
		=> Page("avatars", ["Name", "Initials", "Presence", "Shown"], Items.Select((i, n) => (IReadOnlyList<object?>)[i.Name, i.Initials, i.Presence.ToString(), n < MaxVisible || MaxVisible <= 0]).ToList(), offset, limit);
}

public partial class KpiPanel : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("click", "Clicks the panel (Clicked).");
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (action != "click")
			return base.InvokeAutomation(action, arguments);
		OnClicked(default, "panel");
		return Report(("clicked", Title));
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var values = Sparkline.Numbers(Values);
		return Page("kpi", ["Index", "Value"], values.Select((v, i) => (IReadOnlyList<object?>)[i, v]).ToList(), offset, limit, new()
		{
			["title"] = Title,
			["value"] = Value,
			["trend"] = Trend,
			["trend_text"] = TrendText,
			["caption"] = Caption,
			["progress"] = Progress,
		});
	}
}

public partial class MeterBar : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("set_value", "Sets the value (between 0 and Maximum).", Param("value", typeof(double), "The value."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (action != "set_value")
			return base.InvokeAutomation(action, arguments);
		Value = Math.Clamp(Arg(arguments, "value", Value), 0, Maximum);
		return Report(("value", Value));
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var rows = Segments.Count > 0
			? Segments.Select(s => (IReadOnlyList<object?>)[s.Label, s.Value, s.Tone.ToString()]).ToList()
			: [(IReadOnlyList<object?>)[Label, Value, Tone.ToString()]];
		return Page("meter", ["Label", "Value", "Tone"], rows, offset, limit, new() { ["maximum"] = Maximum, ["thresholds"] = Thresholds.Select(t => t.Value).ToList() });
	}
}

public partial class RadialGauge
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("set_value", "Sets the value (between Minimum and Maximum).", Param("value", typeof(double), "The value."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (action != "set_value")
			return base.InvokeAutomation(action, arguments);
		Value = Math.Clamp(Arg(arguments, "value", Value), Minimum, Maximum);
		return Report(("value", Value));
	}
}

public partial class Sparkline : IAutomationData
{
	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var values = Numbers(Values);
		return Page("series", ["Index", "Value"], values.Select((v, i) => (IReadOnlyList<object?>)[i, v]).ToList(), offset, limit, new()
		{
			["chart_type"] = this.ChartType.ToString(),
			["minimum"] = values.Length > 0 ? values.Min() : null,
			["maximum"] = values.Length > 0 ? values.Max() : null,
			["last"] = values.Length > 0 ? values[^1] : null,
		});
	}
}

public partial class SegmentedButton : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("select", "Selects an option by its text or index (SelectedIndexChanged, Command).", Param("value", typeof(object), "The option's text or index."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (action != "select")
			return base.InvokeAutomation(action, arguments);
		var index = IndexOf(Segments, arguments.GetValueOrDefault("value"), s => s.Text);
		if (!Segments[index].IsEnabled)
			throw new AutomationException($"the option '{Segments[index].Text}' is disabled");
		SelectedIndex = index;
		return Report(("selected", Segments[index].Text), ("index", index));
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
		=> Page("segments", ["Index", "Text", "Enabled", "Selected"], Segments.Select((s, i) => (IReadOnlyList<object?>)[i, s.Text, s.IsEnabled, i == SelectedIndex]).ToList(), offset, limit);
}

public partial class EmptyState
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		if (!string.IsNullOrEmpty(ActionText))
			yield return Action("action", $"Clicks the main action ({ActionText}): ActionClicked, ActionCommand.");
		if (!string.IsNullOrEmpty(SecondaryActionText))
			yield return Action("secondary_action", $"Clicks the second action ({SecondaryActionText}): SecondaryActionClicked.");
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "action" when !string.IsNullOrEmpty(ActionText):
				OnClicked(default, "action");
				return Report(("clicked", ActionText));
			case "secondary_action" when !string.IsNullOrEmpty(SecondaryActionText):
				OnClicked(default, "secondary");
				return Report(("clicked", SecondaryActionText));
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}
}

public partial class HeatmapCalendar : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("click_day", "Clicks a day (DayClicked).", Param("date", typeof(DateTime), "The day: 2025-03-14."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (action != "click_day")
			return base.InvokeAutomation(action, arguments);
		var day = Arg(arguments, "date", DateTime.Today).Date;
		OnClicked(default, day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
		return Report(("clicked", day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("value", Data is not null && Data.TryGetValue(day, out var v) ? v : 0));
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var rows = (Data ?? new Dictionary<DateTime, double>()).OrderBy(p => p.Key)
			.Select(p => (IReadOnlyList<object?>)[p.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), p.Value]).ToList();
		return Page("days", ["Date", "Value"], rows, offset, limit);
	}
}

public partial class ChartView : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("click_point", "Clicks a category: a column, a point's slot, a slice (PointClicked).", Param("value", typeof(object), "The category's text or index."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (action != "click_point")
			return base.InvokeAutomation(action, arguments);
		var count = Series.Count == 0 ? 0 : Series.Max(s => s.Numbers.Length);
		var categories = Enumerable.Range(0, count).Select(CategoryAt).ToList();
		var index = IndexOf(categories, arguments.GetValueOrDefault("value"), c => c);
		PointClicked?.Invoke(this, new ChartPointEventArgs(index, categories[index]));
		return Report(("clicked", categories[index]), ("index", index));
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var count = Series.Count == 0 ? 0 : Series.Max(s => s.Numbers.Length);
		var columns = new List<string> { "Category" };
		columns.AddRange(Series.Select((s, i) => string.IsNullOrEmpty(s.Name) ? $"Series {i + 1}" : s.Name));
		var rows = Enumerable.Range(0, count).Select(i =>
		{
			var row = new List<object?> { CategoryAt(i) };
			row.AddRange(Series.Select(s => i < s.Numbers.Length ? (object?)s.Numbers[i] : null));
			return (IReadOnlyList<object?>)row;
		}).ToList();
		return Page("chart", columns, rows, offset, limit, new() { ["title"] = Title, ["chart_types"] = Series.Select(s => s.ChartType.ToString()).Distinct().ToList() });
	}
}

public partial class ProgressStepper : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("next", "Moves to the next step.");
		yield return Action("previous", "Moves to the previous step.");
		yield return Action("click_step", "Clicks a step by its title or index (StepClicked; it becomes current when AllowJump).", Param("value", typeof(object), "The step's title or index."));
		yield return Action("set_current", "Makes a step the current one (CurrentIndex).", Param("value", typeof(object), "The step's title or index."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "next":
				Next();
				break;
			case "previous":
				Previous();
				break;
			case "click_step":
				OnClicked(default, "step:" + IndexOf(Steps, arguments.GetValueOrDefault("value"), s => s.Title).ToString(CultureInfo.InvariantCulture));
				break;
			case "set_current":
				CurrentIndex = IndexOf(Steps, arguments.GetValueOrDefault("value"), s => s.Title);
				break;
			default:
				return base.InvokeAutomation(action, arguments);
		}
		return Report(("current", CurrentIndex), ("step", CurrentIndex >= 0 && CurrentIndex < Steps.Count ? Steps[CurrentIndex].Title : null));
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
		=> Page("steps", ["Index", "Title", "Description", "Status", "Current"],
			Steps.Select((s, i) => (IReadOnlyList<object?>)[i, s.Title, s.Description, s.Status.ToString(), i == CurrentIndex]).ToList(), offset, limit);
}

public partial class ActivityTimeline : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("click_item", "Clicks an event by its title or index (ItemClicked).", Param("value", typeof(object), "The event's title or index."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (action != "click_item")
			return base.InvokeAutomation(action, arguments);
		var index = IndexOf(Items, arguments.GetValueOrDefault("value"), i => i.Title);
		ItemClicked?.Invoke(this, new TimelineItemEventArgs(Items[index]));
		return Report(("clicked", Items[index].Title));
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
		=> Page("events", ["Time", "Title", "Text", "Author", "Tag", "Tone"],
			Items.Select(i => (IReadOnlyList<object?>)[i.Time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), i.Title, i.Text, i.Author, i.Tag, i.Tone.ToString()]).ToList(), offset, limit);
}
