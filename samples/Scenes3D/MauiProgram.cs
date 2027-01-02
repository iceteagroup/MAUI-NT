namespace Scenes3D;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();
		return builder.Build();
	}
}

public sealed class App : Application
{
	protected override Window CreateWindow(IActivationState? activationState) => new(new MainPage()) { Title = "Scenes", Width = 900, Height = 640 };
}
