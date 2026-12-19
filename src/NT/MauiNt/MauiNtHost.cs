// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;

namespace MauiNt;

/// <summary>
/// The entry point the MAUI-NT SDK generates for an app calls this: an app does not. It is what native MAUI's platform
/// heads are (<c>MauiApplication</c>, <c>MauiUIApplicationDelegate</c>...), for the NT backends.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class MauiNtHost
{
	/// <summary>
	/// Runs the app <paramref name="createMauiApp"/> builds (<c>MauiProgram.CreateMauiApp</c>): starts the platform and
	/// MAUI, and runs the UI loop on the calling thread until the last window closes.
	/// </summary>
	public static void Run(Func<MauiApp> createMauiApp, string[] args) => NtMauiApplication.Run(createMauiApp, args);

	/// <summary>
	/// Starts the app <paramref name="createMauiApp"/> builds without running the UI loop, and returns: for a host that
	/// drives the loop itself, a web page without JavaScript Promise Integration (the page's events and timers pump it,
	/// docs/WASM.md). The calling thread becomes the UI thread and keeps MAUI's synchronization context.
	/// </summary>
	public static void Start(Func<MauiApp> createMauiApp, string[] args) => NtMauiApplication.Start(createMauiApp, args);
}
