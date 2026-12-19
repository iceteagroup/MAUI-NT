namespace Company.MauiApp1;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
#if (mcp == "debug")
//-:cnd:noEmit
#if DEBUG
		// MCP: an AI agent (maui-nt mcp) can inspect and drive the running app (desktop platforms).
		if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
			Application.EnableMcp();
#endif
//+:cnd:noEmit
#elseif (mcp == "always")
		// MCP: an AI agent (maui-nt mcp) can inspect and drive the running app (desktop platforms).
		if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
			Application.EnableMcp();
#endif
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();
		return builder.Build();
	}
}
