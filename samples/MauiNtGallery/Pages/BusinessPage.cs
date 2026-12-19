using MauiNt.Modern;

namespace MauiNtGallery.Pages;

/// <summary>Business controls: ActionCard, ApprovalTrail, DiffViewer, DropZone, QueryBuilder and MapView.</summary>
public sealed class BusinessPage : ContentView
{
	sealed class Order
	{
		public string Customer { get; set; } = "";
		public string Status { get; set; } = "";
		public decimal Amount { get; set; }
		public DateTime Due { get; set; }
		public string Carrier { get; set; } = "";
		public bool Express { get; set; }
	}

	static readonly Order[] s_orders =
	[
		new() { Customer = "Northwind", Status = "Open", Amount = 1280, Due = DateTime.Today.AddDays(2), Carrier = "DHL", Express = true },
		new() { Customer = "Contoso", Status = "Shipped", Amount = 640, Due = DateTime.Today.AddDays(-1), Carrier = "UPS" },
		new() { Customer = "Fabrikam", Status = "Open", Amount = 98, Due = DateTime.Today.AddDays(5), Carrier = "DPD" },
		new() { Customer = "Tailspin", Status = "On hold", Amount = 2210, Due = DateTime.Today.AddDays(1), Carrier = "DHL", Express = true },
		new() { Customer = "Litware", Status = "Open", Amount = 455, Due = DateTime.Today.AddDays(9), Carrier = "GLS" },
		new() { Customer = "Adventure Works", Status = "Shipped", Amount = 3120, Due = DateTime.Today.AddDays(-3), Carrier = "UPS", Express = true },
	];

	public BusinessPage()
	{
		var status = new Label { AutomationId = "BusinessStatus", Text = "Approve a request, revert a change, drop files or filter the orders.", Opacity = 0.75 };

		// Action cards.
		var cards = new WrapLayout { Spacing = 12, LineSpacing = 12 };
		ActionCard Card(string id, string icon, ModernTone tone, string title, string text, string meta, string? badge, ModernTone badgeTone, params (string Text, bool Primary)[] actions)
		{
			var card = new ActionCard { AutomationId = id, Icon = icon, IconTone = tone, Title = title, Description = text, Meta = meta, Badge = badge, BadgeTone = badgeTone, WidthRequest = 340, IsRaised = true };
			foreach (var (t, primary) in actions)
				card.Actions.Add(new CardAction { Text = t, Primary = primary });
			card.ActionClicked += (_, e) => status.Text = $"{e.Action.Text}: {title}.";
			cards.Add(card);
			return card;
		}
		Card("ReviewCard", "📄", ModernTone.Primary, "Review the carrier contract", "DHL sent the 2027 rate card. Legal has flagged two clauses on liability caps.", "Due Friday · 3 files", "Legal", ModernTone.Info, ("Review", true), ("Later", false));
		Card("StockCard", "⚠", ModernTone.Warning, "Reorder SKU 4471", "Only 3 pallets left; at the current pick rate the stock runs out on Tuesday.", "Warehouse 2 · zone B", "Low stock", ModernTone.Warning, ("Reorder", true), ("Dismiss", false));
		var selectable = Card("ApproverCard", "Freya Lindqvist", ModernTone.Success, "Freya Lindqvist", "Head of operations. Approves orders above 2,000 €.", "Selectable card", null, ModernTone.Neutral);
		selectable.IsSelectable = true;
		selectable.SelectedChanged += (_, _) => status.Text = selectable.IsSelected ? "Freya selected." : "Freya deselected.";

		// Approval trail.
		var trail = new ApprovalTrail { AutomationId = "Approvals", WidthRequest = 520, HorizontalOptions = LayoutOptions.Start };
		trail.Steps.Add(new ApprovalStep { Text = "Kai Watanabe", SubText = "Requester", State = ApprovalState.Approved, Date = DateTime.Today.AddDays(-2).AddHours(9.5), Comment = "Purchase of two reach trucks for zone B." });
		trail.Steps.Add(new ApprovalStep { Text = "Nadia Dubois", SubText = "Finance", State = ApprovalState.Approved, Date = DateTime.Today.AddDays(-1).AddHours(14) });
		trail.Steps.Add(new ApprovalStep { Text = "Freya Lindqvist", SubText = "Head of operations", State = ApprovalState.Pending });
		trail.Steps.Add(new ApprovalStep { Text = "Casimir Al-Rashid", SubText = "CFO", State = ApprovalState.Waiting });
		trail.Approved += (_, e) => status.Text = $"{e.Step.Text} approved.";
		trail.Rejected += (_, e) => status.Text = $"{e.Step.Text} rejected.";

		// Diff viewer.
		var before = new Dictionary<string, object?> { ["Customer"] = "Northwind", ["Status"] = "Open", ["Amount"] = 1180m, ["DueDate"] = DateTime.Today.AddDays(4), ["Carrier"] = "UPS", ["Express"] = false, ["Notes"] = "Gate 4" };
		var after = new Dictionary<string, object?> { ["Customer"] = "Northwind", ["Status"] = "Open", ["Amount"] = 1280m, ["DueDate"] = DateTime.Today.AddDays(2), ["Carrier"] = "DHL", ["Express"] = true, ["Notes"] = "Gate 4" };
		var diff = new DiffViewer { AutomationId = "Diff", Caption = "Order 10482", OldValue = before, NewValue = after, AllowRevert = true };
		diff.Fields.Add(new DiffField { Name = "Customer" });
		diff.Fields.Add(new DiffField { Name = "Status" });
		diff.Fields.Add(new DiffField { Name = "Amount", Format = "0.00 €" });
		diff.Fields.Add(new DiffField { Name = "DueDate", Text = "Due date" });
		diff.Fields.Add(new DiffField { Name = "Carrier" });
		diff.Fields.Add(new DiffField { Name = "Express" });
		diff.Fields.Add(new DiffField { Name = "Notes", AllowRevert = false });
		diff.Reverted += (_, e) => status.Text = $"Reverted {e.Row.Label} to {e.Row.OldText}.";

		// Drop zone.
		var drop = new DropZone { AutomationId = "Drop", Accept = [".pdf", ".png", ".jpg", ".xlsx", ".csv"], MaxFileSize = 10 * 1024 * 1024, MaxFiles = 5 };
		drop.FilesAdded += (_, files) => status.Text = $"Added {string.Join(", ", files.Select(f => f.Name))}.";
		drop.FileRejected += (_, e) => status.Text = $"{Path.GetFileName(e.Path)} refused: {e.Reason}.";

		// Query builder over the orders.
		var results = new Label { AutomationId = "QueryResults", FontFamily = "monospace", FontSize = 12 };
		var query = new QueryBuilder { AutomationId = "Query" };
		query.Fields.Add(new FilterField { Name = "Customer" });
		query.Fields.Add(new FilterField { Name = "Status", Type = FilterFieldType.Choice, Choices = ["Open", "Shipped", "On hold"] });
		query.Fields.Add(new FilterField { Name = "Amount", Type = FilterFieldType.Number });
		query.Fields.Add(new FilterField { Name = "Due", Text = "Due date", Type = FilterFieldType.Date });
		query.Fields.Add(new FilterField { Name = "Carrier" });
		query.Fields.Add(new FilterField { Name = "Express", Type = FilterFieldType.Boolean });
		void ShowResults()
		{
			var rows = query.Filter(s_orders).ToList();
			results.Text = $"{rows.Count} of {s_orders.Length} orders\n" + string.Join("\n", rows.Select(o => $"{o.Customer,-16} {o.Status,-8} {o.Amount,8:0.00} €  {o.Due:dd MMM}  {o.Carrier}{(o.Express ? "  express" : "")}"));
		}
		query.QueryChanged += (_, _) => ShowResults();
		query.AddCondition("Status", "=", "Open");
		query.AddCondition("Amount", ">", "100");
		ShowResults();

		// Map.
		var map = new MapView { AutomationId = "Map", HeightRequest = 380, Center = new GeoPoint(50.5, 9), Zoom = 4.6 };
		void Depot(string name, double lat, double lon, string badge, ModernTone tone) => map.Markers.Add(new MapMarker { Text = name, Location = new GeoPoint(lat, lon), Badge = badge, Tone = tone });
		Depot("Hamburg depot", 53.55, 9.99, "12", ModernTone.Primary);
		Depot("Berlin hub", 52.52, 13.40, "8", ModernTone.Primary);
		Depot("Munich depot", 48.14, 11.58, "5", ModernTone.Success);
		Depot("Milan depot", 45.46, 9.19, "9", ModernTone.Primary);
		Depot("Turin depot", 45.07, 7.69, "3", ModernTone.Warning);
		Depot("Paris hub", 48.86, 2.35, "14", ModernTone.Primary);
		Depot("Lyon depot", 45.76, 4.84, "4", ModernTone.Danger);
		Depot("Rotterdam port", 51.92, 4.48, "21", ModernTone.Info);
		map.MarkerClicked += (_, e) => status.Text = $"{e.Marker.Text}: {e.Marker.Badge} trucks.";

		View Section(string title, View content) => new VerticalStackLayout
		{
			Spacing = 10,
			Children = { new Label { Text = title, Style = (Style)Application.Current!.Resources["SubtitleTextStyle"] }, content },
		};

		Content = new VerticalStackLayout
		{
			Spacing = 22,
			Children =
			{
				status,
				Section("Action cards", cards),
				Section("Approval trail", trail),
				Section("Changes", diff),
				Section("Drop zone", drop),
				Section("Query builder", new VerticalStackLayout { Spacing = 10, Children = { query, results } }),
				Section("Map", map),
			},
		};
	}
}
