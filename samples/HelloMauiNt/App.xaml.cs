namespace HelloMauiNt;

public partial class App : Application
{
	public App() => InitializeComponent();

	protected override Window CreateWindow(IActivationState? activationState) =>
		new(new MainPage()) { Title = "Hello, MAUI NT", Width = 900, Height = 640 };
}
