namespace MauiNtGallery;

public partial class App : Application
{
	public App() => InitializeComponent();

	protected override Window CreateWindow(IActivationState? activationState) =>
		new(new MainPage()) { Title = "MAUI NT Gallery", Width = 1280, Height = 860 };
}
