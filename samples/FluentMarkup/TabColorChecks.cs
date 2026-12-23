// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>BarTextColor colors all tabs, unless they have their own color (dotnet/maui#34605).</summary>
static class TabColorChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var plain = Tabs(app, new TabbedPage());
		check("without a BarTextColor the tabs have the theme's colors", plain.Selected is not null && plain.Unselected is not null && !plain.Selected.Equals(plain.Unselected));
		check("BarTextColor colors all tabs", Tabs(app, new TabbedPage { BarTextColor = Colors.Red }) == (Colors.Red, Colors.Red));
		check("the tabs' own colors come first", Tabs(app, new TabbedPage { BarTextColor = Colors.Red, SelectedTabColor = Colors.Green, UnselectedTabColor = Colors.Blue }) == (Colors.Green, Colors.Blue));
	}

	static (Color? Selected, Color? Unselected) Tabs(HeadlessApp app, TabbedPage page)
	{
		page.Children.Add(new ContentPage { Title = "One" });
		page.Children.Add(new ContentPage { Title = "Two" });
		var window = app.Show(page);
		app.Screenshot(window);
		var bar = ((TabbedPageHandler)page.Handler!).PlatformView.TabBar;
		var colors = (bar.SelectedColor, bar.UnselectedColor);
		Application.Current!.CloseWindow(window);
		app.DoEvents();
		return colors;
	}
}
