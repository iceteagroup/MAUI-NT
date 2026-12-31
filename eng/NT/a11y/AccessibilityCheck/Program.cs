// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.
//
// Checks the accessibility bridges for macOS, Android and iOS inside samples/HelloMauiNt, as a .NET startup hook.
//
// Usage: AccessibilityCheck <HelloMauiNt>: the bridge for phones, on any system (Mobile.cs). It checks what the Android and
//        iOS backends get; TalkBack and VoiceOver themselves are only on a device.
//        AccessibilityCheck --mac <HelloMauiNt>: the NSAccessibility elements, on macOS (Mac.cs). It needs no permission.

using System.Diagnostics;

var start = new ProcessStartInfo(args[^1]) { UseShellExecute = false };
start.Environment["DOTNET_STARTUP_HOOKS"] = Path.Combine(AppContext.BaseDirectory, "AccessibilityCheck.dll");
start.Environment["ACCESSIBILITYCHECK"] = args[0] == "--mac" ? "mac" : "mobile";
if (args[0] != "--mac")
	start.Environment["MAUINT_PLATFORM"] = "Headless";
else
	start.Environment["MAUINT_DIALOGS"] = "Nt"; // (the system's own alert has its own accessibility)
using var process = Process.Start(start)!;
if (!process.WaitForExit(90_000))
{
	process.Kill();
	Console.WriteLine("RESULT: FAIL: the check did not end");
	return 1;
}
return process.ExitCode;
