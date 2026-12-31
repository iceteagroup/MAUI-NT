namespace SuiteGallery;

public partial class App : Application
{
	public App() => InitializeComponent();

	protected override Window CreateWindow(IActivationState? activationState) =>
		new(new MainPage()) { Title = "MAUI NT Suite", Width = 1100, Height = 620 };
}
