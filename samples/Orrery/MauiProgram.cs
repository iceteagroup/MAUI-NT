namespace Orrery;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>().ConfigureFonts(fonts =>
		{
			fonts.AddFont("Inter-Regular.otf", "Text");
			fonts.AddFont("Inter-SemiBold.otf", "TextBold");
			fonts.AddFont("InterDisplay-SemiBold.otf", "Display");
		});
		return builder.Build();
	}
}

sealed class App : Application
{
	public App() => ThemeMode = "iOS.Dark";

	protected override Window CreateWindow(IActivationState? state) =>
		new(new OrreryPage()) { Title = "Orrery", Width = 1440, Height = 900, MinimumWidth = 360, MinimumHeight = 640 };
}
