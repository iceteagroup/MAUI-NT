using MauiNt.Modern;

namespace MauiNtGallery.Pages;

/// <summary>Input controls: RatingControl, ColorPicker, NumericUpDown, AutoSuggestBox, toasts and the CommandPalette.</summary>
public sealed class InputsPage : ContentView
{
	static readonly string[] s_cities =
	[
		"Amsterdam", "Athens", "Barcelona", "Berlin", "Bologna", "Bordeaux", "Brussels", "Copenhagen", "Dublin", "Florence",
		"Geneva", "Hamburg", "Helsinki", "Lisbon", "London", "Lyon", "Madrid", "Milan", "Munich", "Naples", "Oslo", "Paris",
		"Porto", "Prague", "Rome", "Rotterdam", "Seville", "Stockholm", "Turin", "Valencia", "Venice", "Vienna", "Zurich",
	];

	public InputsPage()
	{
		var status = new Label { AutomationId = "InputsStatus", Text = "Rate, pick a color, type a city or open the command palette.", Opacity = 0.75 };

		var rating = new RatingControl { AutomationId = "Rating", Value = 4, Caption = "4 of 5" };
		rating.ValueChanged += (_, e) =>
		{
			rating.Caption = $"{e.NewValue:0.#} of 5";
			status.Text = $"Rated {e.NewValue:0.#} stars.";
		};
		var halves = new RatingControl { AutomationId = "HalfRating", AllowHalf = true, Value = 3.5, StarSize = 18, Caption = "4.6 · 128 reviews" };
		var readOnly = new RatingControl { IsReadOnly = true, Value = 4.5, AllowHalf = true, StarSize = 16, Caption = "Read-only" };

		var swatch = new Border { WidthRequest = 56, HeightRequest = 56, StrokeThickness = 0, StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 } };
		var picker = new ColorPicker { AutomationId = "ColorPicker", Color = Color.FromArgb("#2F6FED"), WidthRequest = 300 };
		swatch.BackgroundColor = picker.Color;
		picker.ColorChanged += (_, e) =>
		{
			swatch.BackgroundColor = e.NewColor;
			status.Text = $"Color {e.NewColor.ToArgbHex()}.";
		};

		var quantity = new NumericUpDown { AutomationId = "Quantity", Minimum = 1, Maximum = 99, Value = 3, WidthRequest = 200 };
		var price = new NumericUpDown { AutomationId = "Price", Minimum = 0, Maximum = 10000, Increment = 0.5, DecimalPlaces = 2, Value = 24.5, Format = "0.00 €", WidthRequest = 200 };
		quantity.ValueChanged += (_, e) => status.Text = $"Quantity {e.NewValue}, total {e.NewValue * price.Value:0.00} €.";
		price.ValueChanged += (_, e) => status.Text = $"Price {e.NewValue:0.00} €, total {e.NewValue * quantity.Value:0.00} €.";

		var city = new AutoSuggestBox { AutomationId = "City", Placeholder = "Type a city", ItemsSource = s_cities, WidthRequest = 300, HorizontalOptions = LayoutOptions.Start };
		city.QuerySubmitted += (_, q) => status.Text = q.ChosenSuggestion is null ? $"Searched for \"{q.QueryText}\"." : $"Chose {q.QueryText}.";

		Button Toast(string text, InfoBarSeverity severity, string title, string message) =>
			new Button { Text = text, Command = new Command(() => Notifications.Show(this, title, message, severity)) };
		var toasts = new HorizontalStackLayout
		{
			Spacing = 10,
			Children =
			{
				Toast("Info toast", InfoBarSeverity.Informational, "Export started", "You will get the file in a minute."),
				Toast("Success toast", InfoBarSeverity.Success, "Order saved", "Order 10482 was saved."),
				Toast("Warning toast", InfoBarSeverity.Warning, "Low stock", "Only 3 pallets of SKU 4471 are left."),
				Toast("Error toast", InfoBarSeverity.Error, "Sync failed", "The warehouse system did not answer."),
			},
		};

		var palette = new CommandPalette();
		palette.Add("New order", () => status.Text = "New order.", "Orders", "Ctrl+N", "create add")
			.Add("Open order", () => status.Text = "Open order.", "Orders", "Ctrl+O")
			.Add("Export orders to Excel", () => status.Text = "Export orders.", "Orders", null, "xlsx download")
			.Add("Print pick list", () => status.Text = "Print pick list.", "Warehouse", "Ctrl+P")
			.Add("Book dock slot", () => status.Text = "Book dock slot.", "Warehouse")
			.Add("Switch to dark theme", () => Application.Current!.UserAppTheme = AppTheme.Dark, "Appearance", null, "night")
			.Add("Switch to light theme", () => Application.Current!.UserAppTheme = AppTheme.Light, "Appearance", null, "day")
			.Add("Show a toast", () => Notifications.Show(this, "Hello from the palette", null, InfoBarSeverity.Success), "Help")
			.Add("Keyboard shortcuts", () => status.Text = "Keyboard shortcuts.", "Help", "F1");
		palette.CommandExecuted += (_, c) => status.Text = $"Ran \"{c.Title}\". " + status.Text;
		var openPalette = new Button { AutomationId = "OpenPalette", Text = "Open command palette", HorizontalOptions = LayoutOptions.Start, Command = new Command(() => palette.Open(this)) };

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
				Section("Rating", new VerticalStackLayout { Spacing = 8, Children = { rating, halves, readOnly } }),
				Section("Color picker", new HorizontalStackLayout { Spacing = 16, Children = { picker, swatch } }),
				Section("Number boxes", new HorizontalStackLayout { Spacing = 16, Children = { quantity, price } }),
				Section("Auto-suggest box", city),
				Section("Toasts", toasts),
				Section("Command palette", openPalette),
			},
		};
	}
}
