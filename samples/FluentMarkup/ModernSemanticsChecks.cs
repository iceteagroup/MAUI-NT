// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>What a screen reader reads of the self-drawn modern controls, and what it can do with their parts (docs/ACCESSIBILITY.md).</summary>
static class ModernSemanticsChecks
{
	static readonly DateTime s_day = new(2026, 3, 4);

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var culture = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
		try
		{
			RunAll(app, check);
			RunKeyboard(app, check);
		}
		finally
		{
			CultureInfo.CurrentCulture = culture;
		}
	}

	/// <summary>The keyboard inside the drawn controls, and what a drag does without one.</summary>
	static void RunKeyboard(HeadlessApp app, Action<string, bool> check)
	{
		var before = new Entry();
		var segmented = new SegmentedButton { Segments = { new Segment { Text = "Day" }, new Segment { Text = "Week" }, new Segment { Text = "Month" } }, SelectedIndex = 1 };
		var plain = new ChipLabel { Text = "Beta" };
		var chips = new ChipGroup { ItemsSource = new List<string> { "Red", "Green" }, SelectionMode = ChipSelectionMode.Multiple };
		var rating = new RatingControl { Value = 3 };
		var color = new ColorPicker { Color = Colors.Red };
		var clicked = 0;
		var kpi = new KpiPanel { Title = "Revenue" };
		kpi.Clicked += (_, _) => clicked++;
		var card = new KanbanCard { Title = "Docs", Column = "todo" };
		var kanban = new KanbanBoard
		{
			HeightRequest = 260,
			Columns = { new KanbanColumn { Key = "todo", Title = "To do" }, new KanbanColumn { Key = "doing", Title = "Doing" }, new KanbanColumn { Key = "done", Title = "Done" } },
			Cards = { card, new KanbanCard { Title = "Tests", Column = "todo" }, new KanbanCard { Title = "Plan", Column = "doing" } },
		};
		var task = new GanttTask { Title = "Design", Start = s_day, End = s_day.AddDays(2) };
		var gantt = new GanttView { Tasks = { task, new GanttTask { Title = "Build", Start = s_day, End = s_day } } };
		DateTime? slot = null;
		var scheduler = new SchedulerView { Date = s_day, Mode = SchedulerViewMode.Day, FirstHour = 9, LastHour = 12, Events = { new SchedulerEvent { Subject = "Review", Start = s_day.AddHours(10), End = s_day.AddHours(11) } } };
		scheduler.SlotClicked += (_, e) => slot = e.Time;
		var stack = new VerticalStackLayout { Spacing = 8, Padding = 8 };
		foreach (var view in new View[] { before, segmented, plain, chips, rating, color, kpi, kanban, gantt, scheduler })
			stack.Add(view);
		var scrollView = new ScrollView { Content = stack };
		var window = app.Show(new ContentPage { Content = scrollView });
		app.DoEvents();
		var root = ((MgView)segmented.Handler!.PlatformView!).Root!;
		root.Focus((MgView)before.Handler!.PlatformView!);

		void Press(params string[] keys)
		{
			foreach (var key in keys)
				app.Press(key);
			app.DoEvents();
		}

		var command = OperatingSystem.IsMacOS() ? "Cmd" : "Ctrl";

		// Where the keyboard is, as a screen reader hears it.
		string Focus() => MgAccessibility.Collect(root, new MgSemanticsOptions()).LastOrDefault(n => n.IsFocused)?.Label ?? "";

		Press("Tab");
		check("Tab goes to the selected segment", Focus() == "Week");
		Press("Right");
		check("an arrow key selects the next segment", segmented.SelectedIndex == 2 && Focus() == "Month");
		Press("Left", "Left");
		check("and back", segmented.SelectedIndex == 0);
		Press("Tab");
		check("Tab passes a chip that only informs", Focus() == "Red");
		Press("Right", "Space");
		check("Space checks a chip", chips.SelectedItems is ["Green"] && Focus() == "Green");
		Press("Tab", "Right");
		check("the arrow keys set a rating", rating.Value == 4 && rating.IsFocused);
		Press("Tab", "Down", "Down", "Right");
		check("the arrow keys reach the hue and set it", Focus() == "Hue" && color.Hex != "#FF0000");
		Press("Tab", "Enter");
		check("Enter clicks a key figure", clicked == 1);

		Press("Tab");
		check("Tab reaches a card of a board", Focus() == "Docs");
		check("and brings it into view", scrollView.ScrollY > 0);
		Press("Down");
		check("Down goes to the card below", Focus() == "Tests");
		Press("Right");
		check("Right goes to the next column", Focus() == "Plan");
		Press("Home", command + "+Right");
		check("Ctrl+Right moves a card to the next column", card.Column == "doing" && Focus() == "Docs");
		Press(command + "+Right", command + "+Right");
		check("and stops at the last one", card.Column == "done" && Focus() == "Docs");
		Press(command + "+Left");
		check("Ctrl+Left moves it back", card.Column == "doing");

		MgSemanticNode Node(string label) => MgAccessibility.Collect(root, new MgSemanticsOptions()).First(n => n.Label.StartsWith(label, StringComparison.Ordinal));
		var said = new List<string?>();
		root.SemanticRequested += (_, e) => said.Add(e.Text);
		using (var monitor = new MgSemanticsMonitor(root, new MgSemanticsOptions()) { IsActive = true })
		{
			// A bridge that read the tree between two changes hears of the second, though it undoes the first.
			monitor.Flush();
			var moved = new List<string?>();
			monitor.Changed += (_, e) => moved.AddRange(e.ValueChanged.Select(n => n.Label));
			segmented.SelectedIndex = 1;
			monitor.Invalidate();
			_ = monitor.Nodes;
			segmented.SelectedIndex = 0;
			monitor.Flush();
			check("a change that undoes one that was read is reported", moved.Contains("Day") && moved.Contains("Week"));
			moved.Clear();
			monitor.Flush();
			check("and only once", moved.Count == 0);
		}
		check("a screen reader offers to move a card", Node("Docs").CustomActions.Select(a => a.Label).SequenceEqual(["Move to To do", "Move to Done"]));
		check("and moves it", MgAccessibility.PerformCustomAction(root, Node("Docs").Id, 1) && card.Column == "done" && said.Contains("Docs, Done"));

		Press("Tab", command + "+Right");
		check("Ctrl+Right moves a task a day later", task.Start == s_day.AddDays(1) && task.End == s_day.AddDays(3) && Focus().StartsWith("Design", StringComparison.Ordinal));
		check("a screen reader moves it a week", MgAccessibility.PerformCustomAction(root, Node("Design").Id, 2) && task.Start == s_day.AddDays(-6));
		Press("Down", "Enter");
		check("Enter selects a task", gantt.SelectedTask?.Title == "Build");
		kanban.AllowDrag = false;
		app.DoEvents();
		check("a board without dragging has no moves", Node("Docs").CustomActions.Count == 0);

		Press("Tab", "Down", "Down", "Enter");
		check("the keyboard makes an appointment in a free hour", slot == s_day.AddHours(11) && Focus() == $"{s_day.AddHours(11):t}, free");
		check("a screen reader too", MgAccessibility.Perform(root, Node($"{s_day.AddHours(9):t}, free").Id, MgSemanticAction.Activate) && slot == s_day.AddHours(9));
		app.Click(scheduler, scheduler.Width / 2, ((MgView)scheduler.Handler!.PlatformView!).FromRoot(Node("Review").Bounds.Center).Y);
		check("the keyboard goes on from a click", Focus().StartsWith("Review", StringComparison.Ordinal));

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static void RunAll(HeadlessApp app, Action<string, bool> check)
	{
		var segmented = new SegmentedButton { Segments = { new Segment { Text = "System" }, new Segment { Text = "Light" }, new Segment { Text = "Dark", IsEnabled = false } } };
		var gauge = new RadialGauge { Label = "CPU", Value = 40, Maximum = 80, ValueFormat = "{1:0}%" };
		var meter = new MeterBar { Label = "Disk", Value = 30, Maximum = 120 };
		var split = new MeterBar { Label = "Storage", Segments = { new MeterSegment(30, ModernTone.Primary, "Photos"), new MeterSegment(20, ModernTone.Info, "Mail") } };
		var plainChip = new ChipLabel { Text = "Beta" };
		var closed = 0;
		var chip = new ChipLabel { Text = "Draft", Closable = true };
		chip.Closed += (_, _) => closed++;
		var chips = new ChipGroup { ItemsSource = new List<string> { "Red", "Green" }, SelectionMode = ChipSelectionMode.Multiple };
		var avatar = new Avatar { Name = "Freya Lindqvist", Presence = AvatarPresence.Online };
		var avatars = new AvatarGroup { MaxVisible = 2, Items = { new("Ann"), new("Ben", AvatarPresence.Busy), new("Cid"), new("Dora") } };
		var spark = new Sparkline { Values = new[] { 3.0, 2, 12, 9 } };
		var retried = 0;
		var empty = new EmptyState { Title = "No orders", Description = "Try another filter", ActionText = "Retry" };
		empty.ActionClicked += (_, _) => retried++;
		var heat = new HeatmapCalendar { StartDate = s_day.AddDays(-30), EndDate = s_day.AddDays(30), Data = new Dictionary<DateTime, double> { [s_day] = 5, [s_day.AddDays(1)] = 0 } };
		var kpi = new KpiPanel { Title = "Revenue", Value = "$284k", Trend = 12.5, Caption = "vs last month" };
		var chart = new ChartView { Title = "Sales", Categories = new[] { "Jan", "Feb" }, Series = { new ChartSeries { Name = "North", Values = new[] { 4.0, 6 } }, new ChartSeries { Name = "South", Values = new[] { 1.0, 2 } } } };
		var pie = new ChartView { Title = "Share", Categories = new[] { "A", "B" }, Series = { new ChartSeries { ChartType = ChartType.Pie, Values = new[] { 1.0, 3 } } } };
		var long1 = new ChartView { Title = "Year", Series = { new ChartSeries { Name = "Load", Values = Enumerable.Range(1, 365).Select(i => (double)i).ToArray() } } };
		var clickedPoint = "";
		pie.PointClicked += (_, e) => clickedPoint = e.Category;
		var map = new MapView { HeightRequest = 200, Center = new(45, 9), Zoom = 5, Markers = { new MapMarker { Location = new(45, 9), Text = "Milan" } } };
		var boss = new OrgNode { Name = "Maya", Title = "CEO" };
		boss.Children.Add(new OrgNode { Name = "Tom", Title = "CTO" });
		var org = new OrgChart { Roots = { boss } };
		var color = new ColorPicker { Color = Colors.Red, ShowAlpha = true };
		var rating = new RatingControl { Value = 3, Caption = "Service", AllowHalf = true };
		var fixedRating = new RatingControl { Value = 4, Caption = "4 of 5", IsReadOnly = true };
		var drop = new DropZone { Accept = [".pdf"], Files = { new DropZoneFile("/tmp/a.pdf", 2048) } };
		var number = new NumericUpDown { Value = 5, Maximum = 6 };
		SemanticProperties.SetDescription(number, "Quantity");
		var card = new ActionCard { Title = "Invoice 12", Description = "Due Friday", IsSelectable = true, Actions = { new CardAction { Text = "Pay" }, new CardAction { Text = "Hold", Enabled = false } } };
		var paid = 0;
		card.ActionClicked += (_, e) => paid += e.Index == 0 ? 1 : 0;
		var timeline = new ActivityTimeline { Items = { new TimelineItem { Title = "Deployed", Author = "Ann", Time = s_day } } };
		var trail = new ApprovalTrail { Steps = { new ApprovalStep { Text = "Maya Chen", SubText = "Finance", State = ApprovalState.Pending } } };
		var diff = new DiffViewer { Caption = "Order", AllowRevert = true, OldValue = new Dictionary<string, object?> { ["Price"] = 10, ["Name"] = "Pen" }, NewValue = new Dictionary<string, object?> { ["Price"] = 12, ["Name"] = "Pen" } };
		var gantt = new GanttView { Tasks = { new GanttTask { Key = "a", Title = "Design", Assignee = "Ann", Start = s_day, End = s_day.AddDays(2), Progress = 0.5 }, new GanttTask { Title = "Launch", Start = s_day.AddDays(3), End = s_day.AddDays(3), IsMilestone = true, DependsOn = ["a"] } } };
		var kanban = new KanbanBoard { HeightRequest = 260, Columns = { new KanbanColumn { Key = "todo", Title = "To do", Limit = 3 } }, Cards = { new KanbanCard { Title = "Write docs", Column = "todo", Tag = "Docs" } } };
		var stepper = new ProgressStepper { CurrentIndex = 1, Steps = { new Step { Title = "Cart" }, new Step { Title = "Payment" }, new Step { Title = "Done" } } };
		var scheduler = new SchedulerView { Date = s_day, Mode = SchedulerViewMode.Day, Events = { new SchedulerEvent { Subject = "Review", Start = s_day.AddHours(9), End = s_day.AddHours(10), Location = "Room 1" } } };
		var bar = new InfoBar { Severity = InfoBarSeverity.Warning, Title = "Offline", Message = "Changes are kept", ActionText = "Retry" };
		var described = new RadialGauge { Label = "CPU", Value = 1 };
		SemanticProperties.SetDescription(described, "Processor load");
		var tapped = 0;
		var tappable = new Avatar { Name = "Gus" };
		tappable.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => tapped++) });

		var stack = new VerticalStackLayout { Spacing = 8, Padding = 8 };
		foreach (var view in new View[] { segmented, gauge, meter, split, plainChip, chip, chips, avatar, avatars, spark, empty, heat, kpi, chart, pie, long1, map, org, color, rating, fixedRating, drop, number, card, timeline, trail, diff, gantt, kanban, stepper, scheduler, bar, described, tappable })
			stack.Add(view);
		var window = app.Show(new ContentPage { Content = new ScrollView { Content = stack } });
		app.DoEvents();

		var root = ((MgView)segmented.Handler!.PlatformView!).Root!;
		IReadOnlyList<MgSemanticNode> Tree() => MgAccessibility.Collect(root, new MgSemanticsOptions());

		// The nodes of a control: its own (when it reads as one) and its parts, also scrolled out of view and never drawn.
		List<MgSemanticNode> Of(View view)
		{
			var id = MgAccessibility.IdOf((MgView)view.Handler!.PlatformView!);
			return [.. Tree().Where(n => n.Id == id || n.Id.StartsWith(id + ".", StringComparison.Ordinal))];
		}

		string Read(View view) => string.Join(" | ", Of(view).Select(n => $"{n.Role} {n.Label}{(n.Value is null ? "" : $" = {n.Value}")}{(n.Checked is { } c ? c ? " [x]" : " [ ]" : "")}{(n.Selected == true ? " [selected]" : "")}{(n.Expanded is { } x ? x ? " [open]" : " [closed]" : "")}{(n.Enabled ? "" : " [disabled]")}{(n.Hint is null ? "" : $" ({n.Hint})")}"));

		void Reads(string name, View view, string expected)
		{
			var read = Read(view);
			check($"a screen reader reads {name}", read == expected);
			if (read != expected)
				Console.WriteLine($"  expected {expected}{Environment.NewLine}  read     {read}");
		}

		bool Do(View view, string label, MgSemanticAction action = MgSemanticAction.Activate)
		{
			var done = Of(view).FirstOrDefault(n => n.Label == label) is { } node && MgAccessibility.Perform(root, node.Id, action);
			app.DoEvents();
			return done;
		}

		Reads("a segmented button", segmented, "RadioGroup  | RadioButton System [x] | RadioButton Light [ ] | RadioButton Dark [ ] [disabled]");
		check("a screen reader selects a segment", Do(segmented, "Light") && segmented.SelectedIndex == 1);
		check("a disabled segment stays", !Do(segmented, "Dark") && segmented.SelectedIndex == 1);
		Reads("a gauge", gauge, "ProgressBar CPU = 50%");
		check("a gauge has its range", Of(gauge)[0].Range == new MgSemanticRange(0, 80, 40));
		Reads("a gauge with the application's description", described, "ProgressBar Processor load = 1%");
		Reads("a meter", meter, "ProgressBar Disk = 25%");
		Reads("a meter's segments", split, "ProgressBar Storage = 50%, Photos 30, Mail 20");
		Reads("a chip", plainChip, "Text Beta");
		Reads("a chip that closes", chip, "Text Draft | Button Remove Draft");
		check("a screen reader closes a chip", Do(chip, "Remove Draft") && closed == 1);
		check("a screen reader checks a chip of a group", Do(chips, "Green") && chips.SelectedItems is ["Green"]);
		Reads("a chip group", chips, "CheckBox Red [ ] | CheckBox Green [x]");
		Reads("an avatar", avatar, "Text Freya Lindqvist, online");
		Reads("avatars", avatars, "List  | Text Ann | Text Ben, busy | Text 2 more: Cid, Dora");
		Reads("an avatar with a tap gesture", tappable, "Button Gus");
		check("a screen reader taps it", Do(tappable, "Gus") && tapped == 1);
		Reads("a sparkline", spark, "Text 4 values from 3 to 9, lowest 2, highest 12");
		Reads("an empty state", empty, "Group No orders, Try another filter | Button Retry");
		check("a screen reader clicks its action", Do(empty, "Retry") && retried == 1);
		Reads("a heatmap", heat, "List 2/2/2026 – 4/3/2026 | Text Wednesday, March 4, 2026: 5");
		heat.EndDate = s_day.AddDays(60);
		heat.Data = Enumerable.Range(0, 40).ToDictionary(i => s_day.AddDays(i), i => (double)(i % 4 + 1));
		app.DoEvents();
		Reads("a heatmap with many days by month", heat, "List 2/2/2026 – 5/3/2026 | Text March 2026: 28 days, total 70, highest 4 | Text April 2026: 12 days, total 30, highest 4");
		Reads("a key figure", kpi, "Text Revenue, $284k, +12.5%, vs last month");
		Reads("a chart", chart, "List Sales | Text Jan: North 4, South 1 | Text Feb: North 6, South 2");
		Reads("a pie", pie, "List Share | ListItem A: 1 (25%) | ListItem B: 3 (75%)");
		check("a screen reader clicks a slice", Do(pie, "B: 3 (75%)") && clickedPoint == "B");
		Reads("a chart with many values", long1, "List Year | Text Load, 365 values from 1 to 365, lowest 1, highest 365");
		Reads("a map", map, "Group Map | Button Milan | Button Zoom in | Button Zoom out");
		check("a screen reader zooms and picks a marker", Do(map, "Zoom in") && map.Zoom == 6 && Do(map, "Milan") && map.SelectedMarker?.Text == "Milan");
		Reads("an org chart", org, "List  | ListItem Maya, CEO | Button Reports of Maya (1) [open] | ListItem Tom, CTO (Reports to Maya)");
		check("a screen reader closes a branch", Do(org, "Reports of Maya (1)", MgSemanticAction.Collapse) && boss.IsCollapsed && Of(org).Count == 3 && !Do(org, "Reports of Maya (1)", MgSemanticAction.Collapse));
		check("a color picker has a slider for each value", Of(color).Where(n => n.Role == MgSemanticRole.Slider).Select(n => $"{n.Label} {n.Value}").SequenceEqual(["Saturation 100%", "Brightness 100%", "Hue 0°", "Opacity 100%"]));
		check("a screen reader steps the hue and picks a preset", Do(color, "Hue", MgSemanticAction.Increment) && color.Hex != "#FF0000" && Do(color, "#22C55E") && color.Hex == "#22C55E" && Of(color)[0].Label == "Color #22C55E");
		check("a screen reader sets the opacity", MgSemanticActions.SetValue(Of(color).First(n => n.Label == "Opacity"), 50) && Math.Abs(color.Color.Alpha - 0.5) < 0.01);
		Reads("a rating", rating, "Slider Rating = 3 of 5, Service");
		check("a screen reader steps a rating", Do(rating, "Rating", MgSemanticAction.Increment) && rating.Value == 3.5);
		Reads("a rating that is only shown", fixedRating, "ProgressBar Rating = 4 of 5");
		Reads("a drop zone", drop, "Button Drop files here or browse (PDF) | Text a.pdf, 2 KB | Button Remove a.pdf");
		check("a screen reader removes a file", Do(drop, "Remove a.pdf") && drop.Files.Count == 0);
		var buttons = number.GetVisualTreeDescendants().OfType<ModernView>().Single();
		Reads("a number with the application's name", number.Entry, "TextField Quantity = 5");
		Reads("the buttons of a number", buttons, "Button Decrease | Button Increase");
		check("a screen reader steps a number", Do(buttons, "Increase") && number.Value == 6 && Read(buttons) == "Button Decrease | Button Increase [disabled]");
		Reads("a card", card, "Button Invoice 12, Due Friday [ ] | Button Pay (Invoice 12) | Button Hold [disabled] (Invoice 12)");
		check("a screen reader selects a card and clicks its button", Do(card, "Invoice 12, Due Friday") && card.IsSelected && Do(card, "Pay") && paid == 1 && !Do(card, "Hold"));
		Reads("a timeline", timeline, $"List  | Text Deployed, Ann, {s_day:g}");
		Reads("an approval", trail, "List  | Text Maya Chen, Finance, Pending | Button Approve (Maya Chen) | Button Reject (Maya Chen)");
		check("a screen reader approves", Do(trail, "Approve") && trail.Steps[0].State == ApprovalState.Approved);
		Reads("a comparison", diff, "Group Order, 1 change | Button Show 1 unchanged | Text Price: 12, was 10 | Button Revert Price");
		check("a screen reader reverts a field", Do(diff, "Revert Price") && Of(diff)[0].Label == "Order, 0 changes");
		Reads("a Gantt chart", gantt, "List  | ListItem Design, Ann, 3/4/2026 – 3/6/2026, 50% | ListItem Launch, Milestone 3/7/2026 (After Design)");
		check("a screen reader selects a task", Do(gantt, "Launch, Milestone 3/7/2026") && gantt.SelectedTask?.Title == "Launch");
		Reads("a board", kanban, "Header To do, 1/3 | Text Write docs, Docs");
		Reads("steps", stepper, "List  | ListItem Cart, completed | ListItem Payment, current step | ListItem Done");
		check("a list says how many items it has", Of(stepper) is [{ Collection.ItemCount: 3 }, _, { CollectionItem: { Index: 1, SetSize: 3 } }, _]);
		Reads("a schedule", scheduler, $"Header Wednesday, March 4, 2026 | Button Review, {s_day.AddHours(9):t} – {s_day.AddHours(10):t}, Room 1");
		Reads("an info bar", bar, "Group Warning, Offline, Changes are kept | Button Retry | Button Close");
		check("a change of an info bar's text is spoken", Of(bar)[0].LiveSetting == MgLiveSetting.Polite);
		check("a screen reader closes an info bar", Do(bar, "Close") && !bar.IsOpen && Of(bar).Count == 0);

		var said = new List<string?>();
		root.SemanticRequested += (_, e) => said.Add(e.Text);
		var toast = Notifications.Show(segmented, "Saved", "Order 12", InfoBarSeverity.Success);
		app.DoEvents();
		check("a toast is spoken as it appears", said.SequenceEqual(["Success, Saved, Order 12"]));
		Notifications.Close(toast);

		// Each part lies where it is drawn: a click there does the same.
		var light = Of(segmented).First(n => n.Label == "System").Bounds;
		check("a part has the bounds of its drawing", ((MgView)segmented.Handler!.PlatformView!).BoundsInRoot().Contains(light.Center) && light.Width < segmented.Width / 2);

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}
}
