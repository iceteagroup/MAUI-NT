using MauiNt.Modern;

namespace MauiNtGallery.Pages;

/// <summary>Planning controls: InfoBar, KanbanBoard, GanttView, SchedulerView and OrgChart.</summary>
public sealed class PlanningPage : ContentView
{
	public PlanningPage()
	{
		var monday = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
		var status = new Label { AutomationId = "PlanningStatus", Text = "Drag a card to another column, drag a bar in the schedule, or click an appointment.", Opacity = 0.75 };

		var info = new VerticalStackLayout { Spacing = 10 };
		info.Add(new InfoBar { AutomationId = "SyncInfo", Severity = InfoBarSeverity.Informational, Title = "Sync scheduled", Message = "The plan syncs with the warehouse system every night at 02:00.", IsClosable = true });
		var warning = new InfoBar { AutomationId = "CapacityWarning", Severity = InfoBarSeverity.Warning, Title = "Review is over capacity", Message = "Four cards are in review and the limit is three. Move one back or finish a review.", ActionText = "Show review" };
		warning.ActionClicked += (_, _) => status.Text = "Show review clicked.";
		info.Add(warning);
		info.Add(new InfoBar { Severity = InfoBarSeverity.Success, Title = "Release 2.4 shipped", Message = "All 38 cards of the release are done.", IsClosable = true });

		var kanban = new KanbanBoard { AutomationId = "Kanban" };
		kanban.Columns.Add(new KanbanColumn { Key = "todo", Title = "To do", Tone = ModernTone.Neutral });
		kanban.Columns.Add(new KanbanColumn { Key = "doing", Title = "In progress", Limit = 3, Tone = ModernTone.Info });
		kanban.Columns.Add(new KanbanColumn { Key = "review", Title = "Review", Limit = 3, Tone = ModernTone.Warning });
		kanban.Columns.Add(new KanbanColumn { Key = "done", Title = "Done", Tone = ModernTone.Success });
		void Card(string column, string title, string text, string tag, ModernTone tone, string who) =>
			kanban.Cards.Add(new KanbanCard { Column = column, Title = title, Text = text, Tag = tag, Tone = tone, Assignee = who });
		Card("todo", "Barcode labels", "Print labels for inbound pallets", "Warehouse", ModernTone.Info, "Freya Lindqvist");
		Card("todo", "Carrier rates", "Compare Q3 carrier offers", "Finance", ModernTone.Neutral, "Casimir Al-Rashid");
		Card("doing", "Pick route", "Shortest route for wave picking", "Ops", ModernTone.Primary, "Teodor Costa");
		Card("doing", "Returns form", "New reasons and photos", "Support", ModernTone.Warning, "Jonas Berg");
		Card("review", "Cold chain alerts", "Alert when a reefer goes above 5 °C", "Quality", ModernTone.Danger, "Freya Lindqvist");
		Card("review", "Dock schedule", "Booking slots for carriers", "Ops", ModernTone.Primary, "Kai Watanabe");
		Card("review", "Cycle counts", "Weekly counts per zone", "Warehouse", ModernTone.Info, "Nadia Dubois");
		Card("review", "Invoice export", "Export to the ERP", "Finance", ModernTone.Neutral, "Casimir Al-Rashid");
		Card("done", "Login with SSO", "Azure AD and Google", "Platform", ModernTone.Success, "Teodor Costa");
		kanban.CardMoved += (_, e) => status.Text = $"Moved \"{e.Card.Title}\" from {e.From} to {e.To}.";

		var gantt = new GanttView { AutomationId = "Gantt", DayWidth = 26 };
		void Task(string key, string title, int start, int days, double progress, string who, ModernTone tone = ModernTone.Primary, params string[] after) =>
			gantt.Tasks.Add(new GanttTask { Key = key, Title = title, Start = monday.AddDays(start), End = monday.AddDays(start + days - 1), Progress = progress, Assignee = who, Tone = tone, DependsOn = after });
		Task("spec", "Specification", -4, 5, 1, "Freya Lindqvist");
		Task("design", "Design", 1, 4, 0.8, "Kai Watanabe", ModernTone.Info, "spec");
		Task("build", "Build", 4, 9, 0.35, "Teodor Costa", ModernTone.Primary, "design");
		Task("test", "Test", 11, 5, 0, "Nadia Dubois", ModernTone.Warning, "build");
		gantt.Tasks.Add(new GanttTask { Key = "go", Title = "Go live", Start = monday.AddDays(17), End = monday.AddDays(17), IsMilestone = true, Tone = ModernTone.Success, DependsOn = ["test"] });
		gantt.TaskMoved += (_, e) => status.Text = $"\"{e.Task.Title}\" now runs {e.Task.Start:d} to {e.Task.End:d}.";

		var scheduler = new SchedulerView { AutomationId = "Scheduler", Date = DateTime.Today, FirstHour = 8, LastHour = 17, HourHeight = 46 };
		void Meeting(int day, double hour, double hours, string subject, string where, ModernTone tone) =>
			scheduler.Events.Add(new SchedulerEvent { Subject = subject, Location = where, Start = monday.AddDays(day).AddHours(hour), End = monday.AddDays(day).AddHours(hour + hours), Tone = tone });
		Meeting(0, 9, 0.5, "Stand-up", "Ops room", ModernTone.Neutral);
		Meeting(0, 10, 1.5, "Carrier review", "Room 2", ModernTone.Primary);
		Meeting(1, 9, 0.5, "Stand-up", "Ops room", ModernTone.Neutral);
		Meeting(1, 13, 2, "Design workshop", "Studio", ModernTone.Info);
		Meeting(1, 14, 1, "Supplier call", "Teams", ModernTone.Warning);
		Meeting(2, 11, 1, "Cold chain audit", "Dock 4", ModernTone.Danger);
		Meeting(3, 15, 1.5, "Sprint review", "Room 1", ModernTone.Success);
		Meeting(4, 9, 0.5, "Stand-up", "Ops room", ModernTone.Neutral);
		scheduler.EventClicked += (_, e) => status.Text = $"{e.Event.Subject}, {e.Event.Start:t} in {e.Event.Location}.";
		scheduler.SlotClicked += (_, e) => status.Text = $"Free slot at {e.Time:ddd t}.";

		var org = new OrgChart { AutomationId = "OrgChart" };
		var ceo = new OrgNode { Name = "Freya Lindqvist", Title = "Head of operations" };
		var ops = new OrgNode { Name = "Teodor Costa", Title = "Warehouse lead", Tone = ModernTone.Info };
		ops.Children.Add(new OrgNode { Name = "Nadia Dubois", Title = "Inventory", Tone = ModernTone.Info });
		ops.Children.Add(new OrgNode { Name = "Jonas Berg", Title = "Maintenance", Tone = ModernTone.Info });
		var quality = new OrgNode { Name = "Kai Watanabe", Title = "Quality lead", Tone = ModernTone.Success };
		quality.Children.Add(new OrgNode { Name = "Omar Haddad", Title = "Cold chain", Tone = ModernTone.Success });
		var finance = new OrgNode { Name = "Casimir Al-Rashid", Title = "Finance", Tone = ModernTone.Warning };
		ceo.Children.Add(ops);
		ceo.Children.Add(quality);
		ceo.Children.Add(finance);
		org.Roots.Add(ceo);
		org.NodeClicked += (_, e) => status.Text = $"{e.Node.Name}, {e.Node.Title}.";

		View Section(string title, View content, bool scrolls = false) => new VerticalStackLayout
		{
			Spacing = 10,
			Children =
			{
				new Label { Text = title, Style = (Style)Application.Current!.Resources["SubtitleTextStyle"] },
				scrolls ? new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = content } : content,
			},
		};

		Content = new VerticalStackLayout
		{
			Spacing = 22,
			Children =
			{
				Section("Info bars", info),
				status,
				Section("Kanban board", kanban, scrolls: true),
				Section("Gantt chart", gantt, scrolls: true),
				Section("Scheduler", scheduler, scrolls: true),
				Section("Org chart", org, scrolls: true),
			},
		};
	}
}
