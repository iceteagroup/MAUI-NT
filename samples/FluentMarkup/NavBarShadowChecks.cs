// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform.Headless;
using MauiNt.Platform;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>Shell.NavBarHasShadow draws a shadow below the navigation bar (dotnet/maui#6399).</summary>
static class NavBarShadowChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var page = new ContentPage { Title = "Page", Background = Colors.White };
		var shell = new Shell { Items = { new ShellContent { Content = page } } };
		var window = app.Show(shell);
		app.DoEvents();
		var plain = app.Screenshot(window);

		Shell.SetNavBarHasShadow(page, true);
		var shadow = app.Screenshot(window);
		check("NavBarHasShadow draws a shadow", !shadow.SequenceEqual(plain));

		Shell.SetNavBarHasShadow(page, false);
		check("without NavBarHasShadow there is no shadow", app.Screenshot(window).SequenceEqual(plain));

		Shell.SetNavBarHasShadow(page, true);
		check("the shadow is drawn over the top of the page only", Shaded(window) is > 2 and <= 8);

		Shell.SetNavBarIsVisible(page, false);
		check("a hidden navigation bar has no shadow", Shaded(window) == 0);

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	// How many units of the white page are darkened by a gradient, in a column in the middle.
	static double Shaded(Window window)
	{
		var native = ((HeadlessWindowing)PlatformServices.Current.Windowing!).Windows.Last(w => w.Kind == PlatformWindowKind.TopLevel);
		((IPlatformWindowClient)native.Client).RenderNow();
		var frame = native.GetFrame()!.Value;
		int At(int y) => frame.Pixels[(y * frame.Width + frame.Width / 2) * 4 + 1];
		// From inside the page up to where the bar begins.
		var white = frame.Height / 2;
		while (white > 0 && At(white - 1) == 255)
			white--;
		var y = white;
		while (y > 0 && At(y - 1) < At(y))
			y--;
		return (white - y) / native.Scale;
	}
}
