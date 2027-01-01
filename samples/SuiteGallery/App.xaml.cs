namespace SuiteGallery;

public partial class App : Application
{
	public App() => InitializeComponent();

	protected override Window CreateWindow(IActivationState? activationState) =>
		new(new TabbedPage { Children = { new MainPage(), new TablePage(), new LookupPage() } }) { Title = "MAUI NT Suite", Width = 1100, Height = 620 };
}
