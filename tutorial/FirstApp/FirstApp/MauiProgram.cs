namespace FirstApp;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
#if DEBUG
		// MCP: an AI agent (maui-nt mcp) can inspect and drive the running app (desktop platforms).
		if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
			Application.EnableMcp();
#endif
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();
		return builder.Build();
	}
}
