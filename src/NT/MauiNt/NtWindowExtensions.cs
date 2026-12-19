// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Essentials;
using MauiWindow = Microsoft.Maui.Controls.Window;

namespace MauiNt;

/// <summary>The native window of a MAUI window.</summary>
public static class NtWindowExtensions
{
	/// <summary>
	/// The native handle of a shown window: the HWND on Windows, the NSWindow on macOS, the X11 window id on X11; zero
	/// when the window is not shown or its platform has no such handle.
	/// </summary>
	public static IntPtr GetNativeHandle(this MauiWindow window)
	{
		ArgumentNullException.ThrowIfNull(window);
		return NtEssentials.Application?.WindowHosts.FirstOrDefault(h => !h.IsClosed && h.Root?.VirtualWindow == window)?.PlatformWindow.Handle ?? IntPtr.Zero;
	}
}
