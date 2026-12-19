namespace Company.MauiApp1;

/// <summary>
/// The main page, written in fluent markup: the layout, the bindings and the event handlers in one expression.
/// Build() runs again after a code change under hot reload (dotnet watch).
/// </summary>
public sealed class MainPage : ContentPage, IMarkupView
{
	int _count;

	public MainPage()
	{
		Build();
	}

	public void Build()
	{
		Label status = new Label().Text("Not clicked yet").CenterVertical();
		this.Content(
			new VerticalStackLayout()
				.Padding(24)
				.Spacing(16)
				.Children(
					new Label().Text("Hello, MAUI NT").Font(size: 28, bold: true),
					new Label().Text("Drawn MAUI controls on Windows, macOS, Linux, phones and the browser."),
					new HorizontalStackLayout()
						.Spacing(12)
						.Children(
							new Button().Text("Click me")
								.OnClicked(_ => status.Text = $"Clicked {++_count} time{(_count == 1 ? "" : "s")}"),
							status)));
	}
}
