namespace MauiNtGallery;

/// <summary>The gallery's MAUI app: the same on the desktop, in the browser, on Android and on iOS.</summary>
public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();
		return builder.Build();
	}
}
