// The headless platform is one per process: run the UI tests one at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Company.ClassLibrary1;

public class UITests
{
	// The app under test goes here (MauiProgram.CreateMauiApp of a referenced app); this one is built in place.
	static MauiApp CreateApp() => MauiApp.CreateBuilder().UseMauiApp<TestApp>().Build();

	[Fact]
	public void ClickUpdatesTheLabel()
	{
		using var app = HeadlessApp.Start(CreateApp);  // starts the app once, later calls join it

		var status = new Label { AutomationId = "Status", Text = "Waiting" };
		var button = new Button { AutomationId = "OkButton", Text = "OK" };
		button.Clicked += (_, _) => status.Text = "Clicked";
		app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { button, status } } });

		app.Click("OkButton");                         // x:Name or AutomationId

		Assert.Equal("Clicked", app.Find<Label>("Status").Text);
		File.WriteAllBytes(Path.Combine(AppContext.BaseDirectory, "ui-test.png"), app.Screenshot());
	}

	sealed class TestApp : Application
	{
		protected override Window CreateWindow(IActivationState? activationState) => new(new ContentPage());
	}
}
