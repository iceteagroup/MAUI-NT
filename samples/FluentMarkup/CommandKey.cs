using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>The key of the platform's shortcuts, as <see cref="MgKeyEventArgs.Command"/> has it: Command on Apple platforms, Ctrl elsewhere.</summary>
static class CommandKey
{
	static bool IsApple => OperatingSystem.IsMacOS() || MgPlatform.IsApple;

	/// <summary>Its name for <c>HeadlessApp.Press</c>.</summary>
	public static string Name => IsApple ? "Cmd" : "Ctrl";

	public static MgKeyModifiers Modifier => IsApple ? MgKeyModifiers.Meta : MgKeyModifiers.Control;
}
