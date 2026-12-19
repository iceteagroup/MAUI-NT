namespace MauiNtThemeBuilder;

public static class MauiProgram
{
	/// <summary>The command line's arguments (a theme file to open).</summary>
	internal static string[] Arguments { get; } = Environment.GetCommandLineArgs().Skip(1).ToArray();

	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();
		return builder.Build();
	}
}
