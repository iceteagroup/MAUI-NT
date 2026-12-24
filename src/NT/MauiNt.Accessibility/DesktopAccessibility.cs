// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Accessibility.AtSpi;
using MauiNt.Platform;
using Microsoft.Maui.Platform.MauiGraphics;

[assembly: MauiNtAccessibilityBridge(typeof(MauiNt.Accessibility.DesktopAccessibility))]

namespace MauiNt.Accessibility;

/// <summary>
/// Starts the accessibility bridge of this system (docs/ACCESSIBILITY.md) when a desktop backend creates its first
/// window (<see cref="PlatformAccessibility.EnsureDesktopBridge"/>): AT-SPI2 on Linux and other Unix desktops. Windows
/// (UI Automation) and macOS (NSAccessibility) have none yet.
/// </summary>
internal sealed class DesktopAccessibility : IDesktopAccessibilityBridgeFactory
{
	public IDisposable? Start()
	{
		if (!OperatingSystem.IsLinux() && !OperatingSystem.IsFreeBSD())
			return null;
		if (IPlatformApplication.Current is not MgMauiApplication application || Dispatcher.GetForCurrentThread() is not { } dispatcher)
			return null;
		var bridge = new AtSpiBridge(application, dispatcher);
		bridge.Start();
		return bridge;
	}
}
