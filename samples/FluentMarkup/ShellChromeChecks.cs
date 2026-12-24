// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>
/// What a Shell sets for all its pages (part of <c>--headless-test</c>): tab bar colors, title view, and changes while it is shown; and a
/// page's background image.
/// </summary>
static class ShellChromeChecks
{
	// A red pixel.
	const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8DwHwAFBQIAX8jx0gAAAABJRU5ErkJggg==";

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		Tabs(app, check);
		Menu(app, check);
		BackgroundImage(app, check);
	}

	static void Tabs(HeadlessApp app, Action<string, bool> check)
	{
		var page = new ContentPage { Title = "One", Content = new Label { Text = "1" } };
		var shell = new Shell
		{
			Items = { new TabBar { Items = { new ShellContent { Title = "One", Content = page }, new ShellContent { Title = "Two", Content = new ContentPage { Title = "Two" } } } } },
			Style = new Style(typeof(Shell)) { Setters = { new Setter { Property = Shell.TabBarBackgroundColorProperty, Value = Colors.Lime }, new Setter { Property = Shell.TabBarUnselectedColorProperty, Value = Colors.Gray } } },
		};
		Shell.SetTabBarTitleColor(shell, Colors.Red);
		var title = new Label { Text = "Title view" };
		Shell.SetTitleView(shell, title);
		var window = app.Show(shell);
		var view = (MgShellView)shell.Handler!.PlatformView!;
		var bar = view.BottomTabs;
		check("the Shell's tab bar colors reach the bar, from a style too", bar.IsVisible && Equals(bar.BarBackgroundColor, Colors.Lime) && Equals(bar.SelectedColor, Colors.Red) && Equals(bar.UnselectedColor, Colors.Gray));
		check("the Shell's title view shows", view.Bar.TitleView == title);

		app.DoEvents();
		var before = app.Screenshot(window);
		Shell.SetTabBarBackgroundColor(page, Colors.Blue);
		app.DoEvents();
		check("the bar is drawn again with a color that changes", !before.AsSpan().SequenceEqual(app.Screenshot(window)));
		check("a page's tab bar color wins, while it is shown", Equals(bar.BarBackgroundColor, Colors.Blue));
		page.ClearValue(Shell.TabBarBackgroundColorProperty);
		Shell.SetTabBarBackgroundColor(shell, Colors.Yellow);
		check("the Shell's tab bar color changes while it is shown", Equals(bar.BarBackgroundColor, Colors.Yellow));

		Shell.SetBackgroundColor(shell, Colors.Navy);
		Shell.SetForegroundColor(shell, Colors.White);
		check("the Shell's bar colors change while it is shown", Equals(view.Bar.BarBackgroundColor, Colors.Navy) && Equals(view.Bar.BarTextColor, Colors.White));
		Shell.SetNavBarIsVisible(shell, false);
		Shell.SetTabBarIsVisible(shell, false);
		app.DoEvents();
		check("the Shell hides its bars while it is shown", !view.Bar.IsVisible && !bar.IsVisible);
	}

	static void Menu(HeadlessApp app, Action<string, bool> check)
	{
		var other = new FlyoutItem { Title = "Other", Items = { new ShellContent { Content = new ContentPage() } } };
		var action = new MenuItem { Text = "Action" };
		var shell = new Shell { FlyoutIsPresented = true, Items = { new FlyoutItem { Title = "Home", Items = { new ShellContent { Content = new ContentPage() } } }, other, action } };
		app.Show(shell);
		var before = app.Screenshot();
		other.Title = "Renamed";
		app.DoEvents();
		var renamed = app.Screenshot();
		check("a flyout item's new title shows", !before.AsSpan().SequenceEqual(renamed));
		action.Text = "Also renamed";
		app.DoEvents();
		check("a menu item's new text shows", !renamed.AsSpan().SequenceEqual(app.Screenshot()));
	}

	static void BackgroundImage(HeadlessApp app, Action<string, bool> check)
	{
		var page = new ContentPage { BackgroundImageSource = ImageSource.FromStream(() => new MemoryStream(Convert.FromBase64String(Png))) };
		app.Show(page);
		var node = (MgView)page.Handler!.PlatformView!;
		app.WaitUntil(() => node.BackgroundImage is not null);
		check("a page shows its BackgroundImageSource", node.BackgroundImage is { Width: 1 });
		page.BackgroundImageSource = null;
		app.DoEvents();
		check("a page's background image goes away", node.BackgroundImage is null);
	}
}
