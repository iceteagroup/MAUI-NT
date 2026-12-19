// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>A task of a <see cref="GanttView"/>.</summary>
public class GanttTask
{
	/// <summary>Gets or sets the key other tasks depend on; the title when empty.</summary>
	public string Key { get; set; } = "";

	/// <summary>Gets or sets the name.</summary>
	public string Title { get; set; } = "";

	/// <summary>Gets or sets the first day.</summary>
	public DateTime Start { get; set; } = DateTime.Today;

	/// <summary>Gets or sets the last day (inclusive); the start day for a milestone.</summary>
	public DateTime End { get; set; } = DateTime.Today;

	/// <summary>Gets or sets how much is done, 0 to 1.</summary>
	public double Progress { get; set; }

	/// <summary>Gets or sets whether it is a milestone (a diamond on its day).</summary>
	public bool IsMilestone { get; set; }

	/// <summary>Gets or sets the tone of the bar.</summary>
	public ModernTone Tone { get; set; } = ModernTone.Primary;

	/// <summary>Gets or sets who works on it.</summary>
	public string? Assignee { get; set; }

	/// <summary>Gets or sets the keys of the tasks that must end before this one starts (arrows from their ends).</summary>
	public IList<string> DependsOn { get; set; } = new List<string>();

	internal string Id => string.IsNullOrEmpty(Key) ? Title : Key;

	public override string ToString() => Title;
}

/// <summary>
/// A project schedule: a task list on the left (name, assignee) and bars on a day scale
/// with week headers, weekends shaded, a today line, progress filled into the bars, milestones as diamonds and
/// dependency arrows from a task's end to the dependent's start. Clicking a task selects it (<see cref="SelectedTask"/>,
/// <see cref="TaskClicked"/>); dragging a bar moves it by whole days (<see cref="TaskMoved"/>; <see cref="AllowDrag"/>).
/// The range spans the tasks with a margin, or <see cref="RangeStart"/>/<see cref="RangeEnd"/>. Palette names
/// <c>Gantt.Grid</c>, <c>Gantt.Weekend</c>, <c>Gantt.Today</c>, <c>Gantt.Text</c>, <c>Gantt.Muted</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class GanttView : ModernView
{
	public static readonly BindableProperty DayWidthProperty = Prop<GanttView, double>(nameof(DayWidth), 28.0, measure: true);
	public static readonly BindableProperty ListWidthProperty = Prop<GanttView, double>(nameof(ListWidth), 200.0, measure: true);
	public static readonly BindableProperty RangeStartProperty = Prop<GanttView, DateTime?>(nameof(RangeStart), null, measure: true);
	public static readonly BindableProperty RangeEndProperty = Prop<GanttView, DateTime?>(nameof(RangeEnd), null, measure: true);
	public static readonly BindableProperty SelectedTaskProperty = Prop<GanttView, GanttTask?>(nameof(SelectedTask), null, mode: BindingMode.TwoWay);
	public static readonly BindableProperty AllowDragProperty = Prop<GanttView, bool>(nameof(AllowDrag), true);

	public GanttView()
	{
		Tasks.CollectionChanged += (_, _) => Refresh();
	}

	/// <summary>Gets the tasks, in the order of the rows.</summary>
	public ObservableCollection<GanttTask> Tasks { get; } = new();

	/// <summary>Gets or sets the width of a day.</summary>
	public double DayWidth { get => (double)GetValue(DayWidthProperty); set => SetValue(DayWidthProperty, value); }

	/// <summary>Gets or sets the width of the task list; 0 hides it.</summary>
	public double ListWidth { get => (double)GetValue(ListWidthProperty); set => SetValue(ListWidthProperty, value); }

	/// <summary>Gets or sets the first day shown; null: a few days before the first task.</summary>
	public DateTime? RangeStart { get => (DateTime?)GetValue(RangeStartProperty); set => SetValue(RangeStartProperty, value); }

	/// <summary>Gets or sets the last day shown; null: a few days after the last task.</summary>
	public DateTime? RangeEnd { get => (DateTime?)GetValue(RangeEndProperty); set => SetValue(RangeEndProperty, value); }

	/// <summary>Gets or sets the selected task.</summary>
	public GanttTask? SelectedTask { get => (GanttTask?)GetValue(SelectedTaskProperty); set => SetValue(SelectedTaskProperty, value); }

	/// <summary>Gets or sets whether bars can be dragged to other days.</summary>
	public bool AllowDrag { get => (bool)GetValue(AllowDragProperty); set => SetValue(AllowDragProperty, value); }

	/// <summary>Raised on a click on a task (its row or its bar).</summary>
	public event EventHandler<GanttTaskEventArgs>? TaskClicked;

	/// <summary>Raised after a drag moved a task (by whole days).</summary>
	public event EventHandler<GanttTaskEventArgs>? TaskMoved;

	const float HeaderHeight = 44;
	const float RowHeight = 36;

	GanttTask? _dragged;
	float _dragStartX = float.NaN;
	int _dragDays;

	(DateTime First, DateTime Last) Range()
	{
		var first = RangeStart?.Date ?? (Tasks.Count == 0 ? DateTime.Today.AddDays(-3) : Tasks.Min(t => t.Start.Date).AddDays(-2));
		var last = RangeEnd?.Date ?? (Tasks.Count == 0 ? DateTime.Today.AddDays(24) : Tasks.Max(t => t.End.Date).AddDays(3));
		// Whole weeks, from Monday.
		first = first.AddDays(-(((int)first.DayOfWeek + 6) % 7));
		return (first, last < first ? first : last);
	}

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var (first, last) = Range();
		var days = (last - first).Days + 1;
		return new Size(ListWidth + days * DayWidth, HeaderHeight + Math.Max(1, Tasks.Count) * RowHeight + 1);
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var (first, last) = Range();
		var days = (last - first).Days + 1;
		var text = ModernTones.Text(this, "Gantt");
		var muted = ModernTones.Muted(this, "Gantt");
		var grid = Palette("Gantt.Grid", "#E6E9F0", "#323844", "Border");
		var weekend = Palette("Gantt.Weekend", "#F5F6FA", "#1F232B", "ViewAlternate");
		var accent = ModernTones.Strong(this, "Gantt", ModernTone.Primary);
		var list = (float)ListWidth;
		var day = (float)DayWidth;
		var chartX = bounds.X + list;

		// Weekends, the week headers and the day numbers.
		for (var d = 0; d < days; d++)
		{
			var date = first.AddDays(d);
			var x = chartX + d * day;
			if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
			{
				canvas.FillColor = weekend;
				canvas.FillRectangle(x, bounds.Y + HeaderHeight, day, bounds.Height - HeaderHeight);
			}
			if (date.DayOfWeek == DayOfWeek.Monday)
			{
				canvas.StrokeColor = grid;
				canvas.StrokeSize = 1;
				canvas.DrawLine(x, bounds.Y, x, bounds.Bottom);
				DrawText(canvas, date.ToString("d MMM", CultureInfo.CurrentCulture), x + 6, bounds.Y + 4, 11.5f, text, FontWeights.SemiBold, width: day * 7 - 8, height: 16);
			}
			DrawText(canvas, date.Day.ToString(CultureInfo.CurrentCulture), x, bounds.Y + 22, 10.5f, muted, align: HorizontalAlignment.Center, width: day, height: 16, monospace: true);
		}
		canvas.StrokeColor = grid;
		canvas.DrawLine(bounds.X, bounds.Y + HeaderHeight, bounds.Right, bounds.Y + HeaderHeight);
		if (list > 0)
			canvas.DrawLine(chartX, bounds.Y, chartX, bounds.Bottom);

		// Rows: the list and the bars.
		var barRects = new Dictionary<string, RectF>(StringComparer.Ordinal);
		for (var i = 0; i < Tasks.Count; i++)
		{
			var task = Tasks[i];
			var y = bounds.Y + HeaderHeight + i * RowHeight;
			var row = new RectF(bounds.X, y, bounds.Width, RowHeight);
			var selected = task == SelectedTask;
			if (selected || HoverPart == $"row:{i}" || HoverPart == $"bar:{i}")
			{
				canvas.FillColor = ModernTheme.WithOpacity(accent, selected ? 0.10 : 0.05);
				canvas.FillRectangle(row);
			}
			canvas.StrokeColor = ModernTheme.WithOpacity(grid, 0.6);
			canvas.DrawLine(row.X, row.Bottom, row.Right, row.Bottom);
			if (list > 0)
			{
				SetPart($"row:{i}", new RectF(row.X, row.Y, list, row.Height));
				DrawText(canvas, task.Title, row.X + 10, y + 3, 13, text, task.IsMilestone ? FontWeights.SemiBold : FontWeights.Regular, width: list - 20, height: 17);
				DrawText(canvas, task.Assignee, row.X + 10, y + 19, 11, muted, width: list - 20, height: 14);
			}
			var offset = task == _dragged ? _dragDays : 0;
			var start = chartX + ((task.Start.Date - first).Days + offset) * day;
			var tone = ModernTones.Strong(this, "Gantt", task.Tone);
			if (task.IsMilestone)
			{
				var cx = start + day / 2;
				var cy = y + RowHeight / 2;
				var diamond = new PathF();
				diamond.MoveTo(cx, cy - 8);
				diamond.LineTo(cx + 8, cy);
				diamond.LineTo(cx, cy + 8);
				diamond.LineTo(cx - 8, cy);
				diamond.Close();
				canvas.FillColor = tone;
				canvas.FillPath(diamond);
				var rect = new RectF(cx - 9, cy - 9, 18, 18);
				SetPart($"bar:{i}", rect);
				barRects[task.Id] = rect;
				continue;
			}
			var width = Math.Max(day, ((task.End.Date - task.Start.Date).Days + 1) * day) - 4;
			var bar = new RectF(start + 2, y + 8, width, RowHeight - 16);
			SetPart($"bar:{i}", bar);
			barRects[task.Id] = bar;
			canvas.FillColor = ModernTones.Soft(this, "Gantt", task.Tone);
			canvas.FillRoundedRectangle(bar, 5);
			if (task.Progress > 0)
			{
				canvas.FillColor = tone;
				canvas.FillRoundedRectangle(new RectF(bar.X, bar.Y, (float)(bar.Width * Math.Clamp(task.Progress, 0, 1)), bar.Height), 5);
			}
			if (selected)
			{
				canvas.StrokeColor = tone;
				canvas.StrokeSize = 1.5f;
				canvas.DrawRoundedRectangle(bar, 5);
			}
			var label = $"{task.Progress:P0}";
			if (MeasureText(label, 10.5f, FontWeights.SemiBold).Width + 8 < bar.Width)
				DrawText(canvas, label, bar.X + 6, bar.Y, 10.5f, task.Progress > 0.15 ? Colors.White : tone, FontWeights.SemiBold, width: bar.Width - 8, height: bar.Height);
		}

		// Dependencies: from the end of the task to the start of the dependent, with a step and an arrow.
		canvas.StrokeColor = muted;
		canvas.StrokeSize = 1.2f;
		foreach (var task in Tasks)
		{
			if (!barRects.TryGetValue(task.Id, out var to))
				continue;
			foreach (var key in task.DependsOn)
			{
				if (!barRects.TryGetValue(key, out var from))
					continue;
				var sx = from.Right;
				var sy = from.Center.Y;
				var ex = to.X;
				var ey = to.Center.Y;
				var path = new PathF();
				path.MoveTo(sx, sy);
				if (ex - sx >= 16)
				{
					// Room between the bars: one elbow.
					path.LineTo(sx + 8, sy);
					path.LineTo(sx + 8, ey);
				}
				else
				{
					// The dependent starts at or before the end: around, through the gap between the rows.
					var gapY = ey > sy ? to.Y - 5 : to.Bottom + 5;
					path.LineTo(sx + 8, sy);
					path.LineTo(sx + 8, gapY);
					path.LineTo(ex - 10, gapY);
					path.LineTo(ex - 10, ey);
				}
				path.LineTo(ex - 1, ey);
				canvas.DrawPath(path);
				canvas.FillColor = muted;
				var arrow = new PathF();
				arrow.MoveTo(ex, ey);
				arrow.LineTo(ex - 5, ey - 3.5f);
				arrow.LineTo(ex - 5, ey + 3.5f);
				arrow.Close();
				canvas.FillPath(arrow);
			}
		}

		// Today.
		var today = (DateTime.Today - first).Days;
		if (today >= 0 && today < days)
		{
			var x = chartX + today * day + day / 2;
			var red = Palette("Gantt.Today", "#EF3340", "#F25C6A", "Danger");
			canvas.StrokeColor = red;
			canvas.StrokeSize = 1.5f;
			canvas.DrawLine(x, bounds.Y + HeaderHeight - 4, x, bounds.Bottom);
			canvas.FillColor = red;
			canvas.FillCircle(x, bounds.Y + HeaderHeight - 4, 3);
		}
	}

	static int Index(string? part, string prefix) => part is not null && part.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(part.AsSpan(prefix.Length), out var index) ? index : -1;

	protected override void OnDragged(PointF point, string? pressedPart)
	{
		var index = Index(pressedPart, "bar:");
		if (!AllowDrag || index < 0 || index >= Tasks.Count)
			return;
		if (_dragged is null)
		{
			_dragged = Tasks[index];
			_dragStartX = point.X;
		}
		_dragDays = (int)Math.Round((point.X - _dragStartX) / DayWidth);
		Invalidate();
	}

	protected override bool OnReleased(PointF point, string? pressedPart, string? part)
	{
		if (_dragged is not { } task)
			return false;
		var days = _dragDays;
		_dragged = null;
		_dragDays = 0;
		if (days != 0)
			MoveTask(task, days);
		Invalidate();
		return days != 0;
	}

	/// <summary>Moves a task by whole days, raising <see cref="TaskMoved"/>.</summary>
	public void MoveTask(GanttTask task, int days)
	{
		task.Start = task.Start.AddDays(days);
		task.End = task.End.AddDays(days);
		TaskMoved?.Invoke(this, new GanttTaskEventArgs(task));
		Refresh();
	}

	protected override void OnClicked(PointF point, string? part)
	{
		var index = Math.Max(Index(part, "row:"), Index(part, "bar:"));
		if (index < 0 || index >= Tasks.Count)
			return;
		SelectedTask = Tasks[index];
		TaskClicked?.Invoke(this, new GanttTaskEventArgs(Tasks[index]));
	}
}

public partial class GanttView : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("select_task", "Selects a task (TaskClicked).", Param("task", typeof(object), "The task's title or index."));
		yield return Action("move_task", "Moves a task by whole days (TaskMoved).", Param("task", typeof(object), "The task's title or index."), Param("days", typeof(int), "Days, negative for earlier."));
		yield return Action("set_progress", "Sets how much of a task is done.", Param("task", typeof(object), "The task's title or index."), Param("progress", typeof(double), "0 to 1."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		GanttTask Task() => Tasks[IndexOf(Tasks, arguments.GetValueOrDefault("task"), t => t.Title)];
		switch (action)
		{
			case "select_task":
			{
				var task = Task();
				SelectedTask = task;
				TaskClicked?.Invoke(this, new GanttTaskEventArgs(task));
				return Report(("selected", task.Title));
			}
			case "move_task":
			{
				var task = Task();
				MoveTask(task, Convert.ToInt32(arguments.GetValueOrDefault("days") ?? 0, CultureInfo.InvariantCulture));
				return Report(("task", task.Title), ("start", task.Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("end", task.End.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
			}
			case "set_progress":
			{
				var task = Task();
				task.Progress = Math.Clamp(Convert.ToDouble(arguments.GetValueOrDefault("progress") ?? 0, CultureInfo.InvariantCulture), 0, 1);
				Refresh();
				return Report(("task", task.Title), ("progress", task.Progress));
			}
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var rows = Tasks.Select(t => (IReadOnlyList<object?>)[t.Title, t.Start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), t.End.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), t.Progress, t.Assignee, t.IsMilestone, string.Join(",", t.DependsOn)]).ToList();
		return Page("gantt", ["Title", "Start", "End", "Progress", "Assignee", "Milestone", "DependsOn"], rows, offset, limit, new() { ["selected"] = SelectedTask?.Title });
	}
}

/// <summary>A task of a <see cref="GanttView"/>.</summary>
public sealed class GanttTaskEventArgs(GanttTask task) : EventArgs
{
	public GanttTask Task { get; } = task;
}
