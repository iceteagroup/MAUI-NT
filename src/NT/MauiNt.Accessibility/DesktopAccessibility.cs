// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Accessibility.AtSpi;
using MauiNt.Accessibility.Browser;
using MauiNt.Accessibility.MacOS;
using MauiNt.Accessibility.Mobile;
using MauiNt.Accessibility.UiAutomation;
using MauiNt.Platform;
using Microsoft.Maui.Platform.MauiGraphics;

[assembly: MauiNtAccessibilityBridge(typeof(MauiNt.Accessibility.DesktopAccessibility))]

namespace MauiNt.Accessibility;

/// <summary>
/// Starts the accessibility bridge of this system (docs/ACCESSIBILITY.md) when a backend creates its first window
/// (<see cref="PlatformAccessibility.EnsureDesktopBridge"/>): UI Automation on Windows, AT-SPI2 on Linux and other Unix
/// desktops, NSAccessibility on macOS, ARIA elements in a web page, and the tree for TalkBack and VoiceOver on
/// Android and iOS.
/// </summary>
internal sealed class DesktopAccessibility : IDesktopAccessibilityBridgeFactory
{
	public IDisposable? Start()
	{
		if (IPlatformApplication.Current is not MgMauiApplication application || Dispatcher.GetForCurrentThread() is not { } dispatcher)
			return null;
		if (PlatformAccessibility.Page is { } page)
			return new AriaBridge(application, dispatcher, page);
		if (OperatingSystem.IsWindows())
		{
			var bridge = new UiaBridge(application, dispatcher);
			bridge.Start();
			return bridge;
		}
		if (OperatingSystem.IsLinux() || OperatingSystem.IsFreeBSD())
		{
			var bridge = new AtSpiBridge(application, dispatcher);
			bridge.Start();
			return bridge;
		}
		if (OperatingSystem.IsMacOS())
		{
			var bridge = new MacBridge(application, dispatcher);
			bridge.Start();
			return bridge;
		}
		if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
		{
			var bridge = new MobileBridge(application, dispatcher, flat: OperatingSystem.IsIOS());
			bridge.Start();
			return bridge;
		}
		return null;
	}
}
