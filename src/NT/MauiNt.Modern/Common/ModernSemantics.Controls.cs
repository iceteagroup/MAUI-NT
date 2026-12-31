// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

// What a screen reader reads of each self-drawn control: see ModernSemantics.cs.

public partial class SegmentedButton
{
	private protected override bool HasStops => Segments.Any(s => s.IsEnabled);

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.RadioGroup);

	private protected override void DescribeParts(ModernParts parts)
	{
		for (var i = 0; i < Segments.Count; i++)
			parts.Add(MgSemanticRole.RadioButton, Segments[i].Text, $"seg:{i}", isChecked: i == SelectedIndex, enabled: Segments[i].IsEnabled);
	}
}

public partial class RadialGauge
{
	private protected override ModernNodeInfo? Describe()
	{
		var range = Maximum - Minimum;
		var fraction = range <= 0 ? 0 : Math.Clamp((Value - Minimum) / range, 0, 1);
		return new(MgSemanticRole.ProgressBar, Label)
		{
			Value = ValueFormat is null ? fraction.ToString("P0", CultureInfo.CurrentCulture) : string.Format(CultureInfo.CurrentCulture, ValueFormat, Value, fraction * 100),
			Range = new MgSemanticRange(Minimum, Maximum, Value),
		};
	}
}

public partial class MeterBar
{
	private protected override ModernNodeInfo? Describe()
	{
		var max = Maximum <= 0 ? 1 : Maximum;
		var total = Segments.Count > 0 ? Segments.Sum(s => s.Value) : Value;
		var segments = Segments.Select(s => $"{s.Label} {ModernTheme.Format(s.Value, null)}".Trim());
		return new(MgSemanticRole.ProgressBar, Label)
		{
			Value = Said([ValueText ?? $"{Math.Round(total / max * 100)}%", .. segments]),
			Range = new MgSemanticRange(0, max, total),
		};
	}
}

public partial class ChipLabel
{
	private protected override bool HasStops => Closable || IsClickable;

	bool IsClickable => Clicked is not null || Command is not null;

	private protected override ModernNodeInfo? Describe()
		=> new(Closable ? MgSemanticRole.Group : IsClickable ? MgSemanticRole.Button : MgSemanticRole.Text, Closable ? null : Text) { Checked = !Closable && IsSelected ? true : null };

	private protected override void DescribeParts(ModernParts parts)
	{
		if (!Closable)
			return;
		parts.Add(IsClickable ? MgSemanticRole.Button : MgSemanticRole.Text, Text, "chip", isChecked: IsSelected ? true : null);
		parts.Add(MgSemanticRole.Button, string.Format(CultureInfo.CurrentCulture, ModernText.RemoveAttachment, Text), "close");
	}
}

public partial class ChipGroup
{
	private protected override bool HasStops => SelectionMode != ChipSelectionMode.None || Closable;

	private protected override ModernNodeInfo? Describe() => new(SelectionMode switch
	{
		ChipSelectionMode.Single => MgSemanticRole.RadioGroup,
		ChipSelectionMode.Multiple => MgSemanticRole.Group,
		_ => MgSemanticRole.List,
	});

	private protected override void DescribeParts(ModernParts parts)
	{
		var role = SelectionMode switch
		{
			ChipSelectionMode.Single => MgSemanticRole.RadioButton,
			ChipSelectionMode.Multiple => MgSemanticRole.CheckBox,
			_ => MgSemanticRole.Text,
		};
		for (var i = 0; i < _layout.Count; i++)
		{
			var (item, bounds, close) = _layout[i];
			var (text, chip, remove) = (item.ToString(), $"chip:{i}", $"close:{i}");
			parts.Add(role, text, bounds, () => Click(bounds, chip), isChecked: SelectionMode == ChipSelectionMode.None ? null : SelectedItems.Contains(item));
			if (Closable)
				parts.Add(MgSemanticRole.Button, string.Format(CultureInfo.CurrentCulture, ModernText.RemoveAttachment, text), close, () => Click(close, remove));
		}
	}
}

public partial class Avatar
{
	internal static string? PresenceText(AvatarPresence presence) => presence == AvatarPresence.None ? null : ModernText.Presence(presence);

	private protected override ModernNodeInfo? Describe()
		=> new(Clicked is null ? MgSemanticRole.Text : MgSemanticRole.Button,
			Said(string.IsNullOrEmpty(Name) ? string.IsNullOrEmpty(Label) ? Initials : null : Name, Label == Name ? null : Label, SubLabel, PresenceText(Presence)));
}

public partial class AvatarGroup
{
	private protected override bool HasStops => ItemClicked is not null;

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.List);

	private protected override void DescribeParts(ModernParts parts)
	{
		var role = ItemRole(ItemClicked is not null);
		for (var i = 0; i < Visible; i++)
			parts.Add(role, Said(string.IsNullOrEmpty(Items[i].Name) ? Items[i].Initials : Items[i].Name, Avatar.PresenceText(Items[i].Presence)), $"item:{i}");
		parts.Add(role, string.Format(CultureInfo.CurrentCulture, ModernText.More, Items.Count - Visible, string.Join(", ", Items.Skip(Visible).Select(i => i.Name))), "more");
	}
}

public partial class Sparkline
{
	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.Text, Summary(Numbers(Values), v => ModernTheme.Format(v, null)));

	/// <summary>A row of numbers in words: how many, from where to where, the lowest and the highest.</summary>
	internal static string? Summary(double[] values, Func<double, string> format)
	{
		var finite = values.Where(double.IsFinite).ToList();
		return finite.Count switch
		{
			0 => null,
			1 => format(finite[0]),
			_ => string.Format(CultureInfo.CurrentCulture, ModernText.SeriesSummary, finite.Count, format(finite[0]), format(finite[^1]), format(finite.Min()), format(finite.Max())),
		};
	}
}

public partial class EmptyState
{
	private protected override bool HasStops => !string.IsNullOrEmpty(ActionText) || !string.IsNullOrEmpty(SecondaryActionText);

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.Group, Said(Title, Description));

	private protected override void DescribeParts(ModernParts parts)
	{
		parts.Add(MgSemanticRole.Button, ActionText, "action");
		parts.Add(MgSemanticRole.Button, SecondaryActionText, "secondary");
	}
}

public partial class HeatmapCalendar
{
	private protected override bool HasStops => DayClicked is not null;

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.List, $"{StartDate.ToString("d", CultureInfo.CurrentCulture)} – {EndDate.ToString("d", CultureInfo.CurrentCulture)}");

	// More days than a listener goes through: a month is read as a whole instead, unless its days can be clicked.
	const int MostDaysRead = 31;

	// The days that have a value: a year of empty days says nothing.
	private protected override void DescribeParts(ModernParts parts)
	{
		var (first, size, step) = (FirstWeek, (float)CellSize, (float)CellSize + Gap);
		var days = (Data ?? new Dictionary<DateTime, double>()).Where(d => d.Value != 0 && d.Key.Date >= StartDate.Date && d.Key.Date <= EndDate.Date).OrderBy(d => d.Key).ToList();
		if (DayClicked is null && days.Count > MostDaysRead)
		{
			foreach (var month in days.GroupBy(d => (d.Key.Year, d.Key.Month)))
			{
				var (from, to) = ((month.First().Key.Date - first).Days / 7, (month.Last().Key.Date - first).Days / 7);
				parts.Add(MgSemanticRole.Text, string.Format(CultureInfo.CurrentCulture, ModernText.MonthSummary, month.First().Key.ToString("Y", CultureInfo.CurrentCulture), month.Count(),
					ModernTheme.Format(month.Sum(d => d.Value), null), ModernTheme.Format(month.Max(d => d.Value), null)), new RectF(LabelWidth + from * step, HeaderHeight, (to - from) * step + size, 6 * step + size));
			}
			return;
		}
		foreach (var (date, value) in days)
		{
			var day = (date.Date - first).Days;
			var bounds = new RectF(LabelWidth + day / 7 * step, HeaderHeight + day % 7 * step, size, size);
			parts.Add(ItemRole(DayClicked is not null), $"{date.ToString("D", CultureInfo.CurrentCulture)}: {ModernTheme.Format(value, null)}", bounds,
				() => Click(bounds, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
		}
	}
}

public partial class KpiPanel
{
	private protected override ModernNodeInfo? Describe()
		=> new(Clicked is null ? MgSemanticRole.Text : MgSemanticRole.Button,
			Said(Title, Value, double.IsNaN(Trend) ? null : TrendShown, Caption, Indicator is KpiIndicator.Progress or KpiIndicator.Gauge ? Progress.ToString("P0", CultureInfo.CurrentCulture) : null));
}

public partial class ChartView
{
	private protected override bool HasStops => PointClicked is not null;

	// More categories than a listener goes through: each series is read as a whole instead.
	const int MostCategoriesRead = 60;

	string? NameOf(ChartSeries series) => string.IsNullOrEmpty(series.Name) ? null : series.Name;

	private protected override ModernNodeInfo? Describe()
	{
		var names = string.Join(", ", Series.Select(NameOf).OfType<string>());
		return new(MgSemanticRole.List, !string.IsNullOrEmpty(Title) ? Title : names.Length > 0 ? names : ModernText.Chart);
	}

	private protected override void DescribeParts(ModernParts parts)
	{
		if (_slots.Count > MostCategoriesRead)
		{
			var plot = new RectF(0, 0, (float)Width, (float)Height);
			foreach (var series in Series)
				parts.Add(MgSemanticRole.Text, Said(NameOf(series), Sparkline.Summary(series.Numbers, Format)), plot);
			return;
		}
		var circular = Series.Count > 0 && Series[0].ChartType is ChartType.Pie or ChartType.Donut;
		var total = circular ? Series[0].Numbers.Where(v => double.IsFinite(v) && v > 0).Sum() : 0;
		for (var i = 0; i < _slots.Count; i++)
		{
			var index = i;
			var values = circular
				? $"{Format(Series[0].Numbers[i])} ({Series[0].Numbers[i] / total:P0})"
				: Said([.. Series.Where(s => i < s.Numbers.Length && double.IsFinite(s.Numbers[i])).Select(s => $"{(Series.Count > 1 ? NameOf(s) : null)} {Format(s.Numbers[i])}")]);
			parts.Add(ItemRole(PointClicked is not null), $"{CategoryAt(i)}: {values}", _slots[i], () => PointClicked?.Invoke(this, new ChartPointEventArgs(index, CategoryAt(index))));
		}
	}
}

public partial class MapView
{
	private protected override bool HasStops => true;

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.Group, ModernText.Map);

	private protected override void DescribeParts(ModernParts parts)
	{
		foreach (var (cluster, index) in Clusters().Select((c, i) => (c, i)))
		{
			if (cluster.Markers.Count > 1)
				parts.Add(MgSemanticRole.Button, string.Format(CultureInfo.CurrentCulture, ModernText.Places, cluster.Markers.Count, string.Join(", ", cluster.Markers)), $"cluster:{index}");
			else if (cluster.Markers[0] is var marker)
				parts.Add(MgSemanticRole.Button, Said(marker.ToString(), marker.Badge), $"marker:{Markers.IndexOf(marker)}", selected: marker == SelectedMarker);
		}
		parts.Add(MgSemanticRole.Button, ModernText.ZoomIn, "zoom_in");
		parts.Add(MgSemanticRole.Button, ModernText.ZoomOut, "zoom_out");
	}
}

public partial class OrgChart
{
	private protected override bool HasStops => Roots.Count > 0;

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.List) { Selection = MgSemanticSelectionMode.Single };

	// _drawn is in reading order: a manager, then the reports.
	private protected override void DescribeParts(ModernParts parts)
	{
		var managers = _drawn.SelectMany(n => n.Children.Select(c => (Report: c, Manager: n))).DistinctBy(p => p.Report).ToDictionary(p => p.Report, p => p.Manager);
		for (var i = 0; i < _drawn.Count; i++)
		{
			var node = _drawn[i];
			parts.Add(MgSemanticRole.ListItem, Said(node.Name, node.Title), $"node:{i}", selected: node == SelectedNode,
				hint: managers.TryGetValue(node, out var manager) ? string.Format(CultureInfo.CurrentCulture, ModernText.ReportsTo, manager.Name) : null);
			if (node.Children.Count > 0)
				parts.Add(MgSemanticRole.Button, string.Format(CultureInfo.CurrentCulture, ModernText.ReportsOf, node.Name, node.Children.Count), $"toggle:{i}", expanded: !node.IsCollapsed);
		}
	}
}

public partial class ColorPicker
{
	private protected override bool HasStops => true;

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.Group, $"{ModernText.Color} {Hex}");

	private protected override void DescribeParts(ModernParts parts)
	{
		// The square is two values: its upper half stands for the one across, its lower half for the one down.
		var half = _square.Height / 2;
		Percent(ModernText.Saturation, _saturation, new RectF(_square.X, _square.Y, _square.Width, half), v => _saturation = v);
		Percent(ModernText.Brightness, _value, new RectF(_square.X, _square.Y + half, _square.Width, half), v => _value = v);
		parts.AddSlider(ModernText.Hue, $"{_hue:0}°", new MgSemanticRange(0, 359, Math.Min(359, Math.Round(_hue)), 10), _hueBar, v =>
		{
			_hue = v;
			Apply();
		});
		if (ShowAlpha)
			parts.AddSlider(ModernText.Opacity, Color.Alpha.ToString("P0", CultureInfo.CurrentCulture), new MgSemanticRange(0, 100, Math.Round(Color.Alpha * 100), 5), _alphaBar, v => Apply(v / 100));
		for (var i = 0; i < Swatches.Count; i++)
			parts.Add(MgSemanticRole.Button, Swatches[i].ToRgbaHex(false), $"preset:{i}", selected: Swatches[i].Equals(Color));

		void Percent(string label, double value, RectF bounds, Action<double> set)
			=> parts.AddSlider(label, value.ToString("P0", CultureInfo.CurrentCulture), new MgSemanticRange(0, 100, Math.Round(value * 100), 5), bounds, v =>
			{
				set(Math.Clamp(v / 100, 0, 1));
				Apply();
			});

		void Apply(double? alpha = null)
		{
			SetFromHsv(alpha);
			Invalidate();
		}
	}
}

public partial class RatingControl
{
	private protected override ModernNodeInfo? Describe()
	{
		var value = string.Format(CultureInfo.CurrentCulture, ModernText.RatingValue, Value, MaxRating);
		return new(IsReadOnly ? MgSemanticRole.ProgressBar : MgSemanticRole.Slider, ModernText.Rating)
		{
			// The caption often says the value again.
			Value = Said(value, Caption == value ? null : Caption),
			Range = new MgSemanticRange(0, MaxRating, Value, AllowHalf ? 0.5 : 1),
			SetValue = IsReadOnly ? null : v => Value = AllowHalf ? Math.Round(v * 2) / 2 : Math.Round(v),
		};
	}
}

public partial class DropZone
{
	private protected override bool HasStops => true;

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.Group);

	private protected override void DescribeParts(ModernParts parts)
	{
		parts.Add(MgSemanticRole.Button, Said(Text, _message), "area", hint: HintText);
		for (var i = 0; i < Files.Count; i++)
		{
			if (PartBounds($"remove:{i}") is not { } remove)
				continue;
			parts.Add(MgSemanticRole.Text, Said(Files[i].Name, SizeText(Files[i].Size)), new RectF(1, remove.Y - 7, remove.X - 1, (float)FileRow));
			parts.Add(MgSemanticRole.Button, string.Format(CultureInfo.CurrentCulture, ModernText.RemoveAttachment, Files[i].Name), $"remove:{i}");
		}
	}
}

public partial class ActionCard
{
	bool IsClickable => IsSelectable || Command is not null || Clicked is not null;

	private protected override bool HasStops => IsClickable || Actions.Any(a => a.Enabled);

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.Group);

	private protected override void DescribeParts(ModernParts parts)
	{
		parts.Add(IsClickable ? MgSemanticRole.Button : MgSemanticRole.Text, Said(Title, Badge, Description, Meta), "card", isChecked: IsSelectable ? IsSelected : null);
		for (var i = 0; i < Math.Min(Actions.Count, _buttons.Count); i++)
		{
			var (bounds, part) = (_buttons[i], $"action:{i}");
			parts.Add(MgSemanticRole.Button, Actions[i].Text, bounds, () => Click(bounds, part), enabled: Actions[i].Enabled, hint: Title);
		}
	}
}

public partial class ActivityTimeline
{
	private protected override bool HasStops => ItemClicked is not null;

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.List);

	private protected override void DescribeParts(ModernParts parts)
	{
		foreach (var item in Rows().Select(r => r.Item).OfType<TimelineItem>())
			parts.Add(ItemRole(ItemClicked is not null), Said(item.Title, item.Tag, item.Author, item.Text, item.Time.ToString("g", CultureInfo.CurrentCulture)), $"item:{Items.IndexOf(item)}");
	}
}

public partial class ApprovalTrail
{
	private protected override bool HasStops => StepClicked is not null || (ShowActions && Pending is not null);

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.List);

	private protected override void DescribeParts(ModernParts parts)
	{
		for (var i = 0; i < Steps.Count; i++)
		{
			var step = Steps[i];
			parts.Add(ItemRole(StepClicked is not null), Said(step.Text, step.SubText, StateText(step.State), step.Date?.ToString("g", CultureInfo.CurrentCulture), ShowComments ? step.Comment : null), $"step:{i}");
			if (!ShowActions || step != Pending)
				continue;
			parts.Add(MgSemanticRole.Button, ApproveText, "approve", hint: step.Text);
			parts.Add(MgSemanticRole.Button, RejectText, "reject", hint: step.Text);
		}
	}
}

public partial class DiffViewer
{
	private protected override bool HasStops => true;

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.Group, Said(Caption, ChangesText(Compare().Count(r => r.Changed))));

	private protected override void DescribeParts(ModernParts parts)
	{
		var all = Compare();
		parts.Add(MgSemanticRole.Button, ToggleText(all.Count(r => !r.Changed)), "toggle");
		foreach (var row in all)
		{
			parts.Add(FieldClicked is null ? MgSemanticRole.Text : MgSemanticRole.Button,
				string.Format(CultureInfo.CurrentCulture, row.Changed ? ModernText.FieldChanged : ModernText.FieldUnchanged, row.Label, row.NewText, row.OldText), $"field:{row.Name}");
			if (row.CanRevert)
				parts.Add(MgSemanticRole.Button, string.Format(CultureInfo.CurrentCulture, ModernText.RevertField, row.Label), $"revert:{row.Name}");
		}
	}
}

public partial class GanttView
{
	private protected override bool HasStops => Tasks.Count > 0;

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.List) { Selection = MgSemanticSelectionMode.Single };

	private protected override void DescribeParts(ModernParts parts)
	{
		for (var i = 0; i < Tasks.Count; i++)
		{
			var task = Tasks[i];
			var (start, end) = (task.Start.ToString("d", CultureInfo.CurrentCulture), task.End.ToString("d", CultureInfo.CurrentCulture));
			var after = Tasks.Where(t => task.DependsOn.Contains(t.Id)).Select(t => t.Title).ToList();
			parts.Add(MgSemanticRole.ListItem,
				Said(task.Title, task.Assignee, task.IsMilestone ? $"{ModernText.Milestone} {start}" : $"{start} – {end}", task.IsMilestone ? null : task.Progress.ToString("P0", CultureInfo.CurrentCulture)),
				ListWidth > 0 ? $"row:{i}" : $"bar:{i}", selected: task == SelectedTask,
				hint: after.Count == 0 ? null : string.Format(CultureInfo.CurrentCulture, ModernText.After, string.Join(", ", after)),
				key: task, actions: !AllowDrag ? null :
				[
					new(ModernText.DayEarlier, () => MoveBy(-1), "ArrowLeft"),
					new(ModernText.DayLater, () => MoveBy(1), "ArrowRight"),
					new(ModernText.WeekEarlier, () => MoveBy(-7)),
					new(ModernText.WeekLater, () => MoveBy(7)),
				]);

			void MoveBy(int days)
			{
				MoveTask(task, days);
				SemanticScreenReader.Announce(Said(task.Title, task.Start.ToString("D", CultureInfo.CurrentCulture)));
			}
		}
	}
}

public partial class KanbanBoard
{
	private protected override bool HasStops => Cards.Count > 0 && (AllowDrag || CardClicked is not null);

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.Group);

	private protected override void DescribeParts(ModernParts parts)
	{
		for (var i = 0; i < Columns.Count; i++)
		{
			if (PartBounds($"column:{i}") is not { } bounds)
				continue;
			var cards = CardsIn(Columns[i]).ToList();
			var count = Columns[i].Limit > 0 ? $"{cards.Count}/{Columns[i].Limit}" : cards.Count.ToString(CultureInfo.CurrentCulture);
			parts.Add(MgSemanticRole.Header, Said(Columns[i].Title, count), new RectF(bounds.X, bounds.Y, bounds.Width, HeaderHeight));
			foreach (var card in cards)
				parts.Add(CardClicked is null ? MgSemanticRole.Text : MgSemanticRole.Button, Said(card.Title, card.Text, card.Tag, card.Assignee), $"card:{Cards.IndexOf(card)}", key: card, actions: AllowDrag ? Moves(card, i) : null);
		}
	}

	// What dragging does, for who doesn't drag: to every other column, with the arrow keys to those beside it.
	List<ModernPartAction> Moves(KanbanCard card, int from)
	{
		var moves = new List<ModernPartAction>();
		for (var i = 0; i < Columns.Count; i++)
		{
			var column = Columns[i];
			if (i != from)
				moves.Add(new(string.Format(CultureInfo.CurrentCulture, ModernText.MoveTo, column.Title), () =>
				{
					Move(card, column);
					SemanticScreenReader.Announce(Said(card.Title, column.Title));
				}, i == from - 1 ? "ArrowLeft" : i == from + 1 ? "ArrowRight" : null));
		}
		return moves;
	}
}

public partial class ProgressStepper
{
	private protected override bool HasStops => AllowJump || StepClicked is not null;

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.List);

	private protected override void DescribeParts(ModernParts parts)
	{
		for (var i = 0; i < Steps.Count; i++)
			parts.Add(ItemRole(AllowJump || StepClicked is not null), Said(Steps[i].Title, Steps[i].Description, ModernText.Step(StatusOf(i))), $"step:{i}", enabled: Steps[i].IsEnabled);
	}
}

public partial class SchedulerView
{
	private protected override bool HasStops => Events.Count > 0 || SlotClicked is not null;

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.Group);

	private protected override void DescribeParts(ModernParts parts)
	{
		var days = Days;
		for (var d = 0; d < days.Count; d++)
		{
			if (PartBounds($"slot:{d}") is not { } column)
				continue;
			parts.Add(MgSemanticRole.Header, Said(days[d].ToString("D", CultureInfo.CurrentCulture), days[d] == DateTime.Today ? ModernText.Today : null), new RectF(column.X, column.Y - HeaderHeight, column.Width, HeaderHeight));
			var events = Events.Where(e => e.Start.Date == days[d] && e.End > e.Start).OrderBy(e => e.Start).ToList();
			var free = SlotClicked is null ? [] : Enumerable.Range(0, Hours).Select(h => days[d].AddHours(FirstShown + h)).Where(h => !events.Exists(e => e.Start < h.AddHours(1) && e.End > h)).ToList();
			var hour = (float)HourHeight;
			foreach (var (start, item) in events.Select(e => (e.Start, Event: (SchedulerEvent?)e)).Concat(free.Select(h => (h, (SchedulerEvent?)null))).OrderBy(t => t.Item1))
			{
				if (item is not { } e)
				{
					var bounds = new RectF(column.X, column.Y + (float)(start - days[d]).TotalHours * hour - FirstShown * hour, column.Width, hour);
					parts.Add(MgSemanticRole.Button, string.Format(CultureInfo.CurrentCulture, ModernText.FreeHour, start.ToString("t", CultureInfo.CurrentCulture)), bounds, () =>
					{
						SelectedEvent = null;
						SlotClicked?.Invoke(this, new SchedulerSlotEventArgs(start));
					}, key: start);
					continue;
				}
				parts.Add(MgSemanticRole.Button, Said(e.Subject, $"{e.Start.ToString("t", CultureInfo.CurrentCulture)} – {e.End.ToString("t", CultureInfo.CurrentCulture)}", e.Location), $"event:{Events.IndexOf(e)}", selected: e == SelectedEvent, key: e);
			}
		}
	}
}

public partial class InfoBar
{
	private protected override bool HasStops => IsClosable || !string.IsNullOrEmpty(ActionText);

	/// <summary>What the bar says, with its severity.</summary>
	internal string Spoken => Said(ModernText.Severity(Severity), Title, Message);

	private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.Group, Spoken);

	private protected override void DescribeParts(ModernParts parts)
	{
		parts.Add(MgSemanticRole.Button, ActionText, "action");
		parts.Add(MgSemanticRole.Button, ModernText.Close, "close");
	}
}

public partial class SuggestionList
{
	private protected override ModernNodeInfo? Describe() => _rows.Count == 0
		? new(MgSemanticRole.Text, EmptyText)
		: new(MgSemanticRole.List, ModernText.Suggestions) { Selection = MgSemanticSelectionMode.Single };

	private protected override void DescribeParts(ModernParts parts)
	{
		for (var i = 0; i < Math.Min(_rows.Count, MaxRows); i++)
			parts.Add(MgSemanticRole.ListItem, Said(_rows[i].Text, _rows[i].Detail, _rows[i].Hint), $"row:{i}", selected: i == _highlighted);
	}
}
