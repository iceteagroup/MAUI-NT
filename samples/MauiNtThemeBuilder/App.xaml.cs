namespace MauiNtThemeBuilder;

public partial class App : Application
{
	public App() => InitializeComponent();

	protected override Window CreateWindow(IActivationState? activationState) =>
		new(new BuilderPage()) { Title = "MAUI NT Theme Builder", Width = 1360, Height = 880 };
}
