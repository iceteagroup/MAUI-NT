// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>The controls look the same after the theme changed as in an app that started with it, toolbar items too (dotnet/maui#11849).</summary>
static class ToolbarThemeChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var theme = Application.Current!.UserAppTheme;
		Application.Current.UserAppTheme = AppTheme.Dark;
		var started = Shot(app, null);
		Application.Current.UserAppTheme = AppTheme.Light;
		var changed = Shot(app, AppTheme.Dark);
		check("the controls and toolbar items follow a change of the theme", started.SequenceEqual(changed));
		Application.Current.UserAppTheme = theme;
		app.DoEvents();
		ItemChanges(app, check);
	}

	/// <summary>Changes of a toolbar item while its page is shown (dotnet/maui#13257).</summary>
	static void ItemChanges(HeadlessApp app, Action<string, bool> check)
	{
		var item = new ToolbarItem { Text = "Save", IsEnabled = false };
		var other = new ToolbarItem { Text = "Open", Priority = 1 };
		var navigation = new NavigationPage(new ContentPage { ToolbarItems = { item, other } });
		var window = app.Show(navigation);
		app.Screenshot(window);
		var bar = ((NavigationPageHandler)navigation.Handler!).PlatformView.Bar;
		MgTextBarButton Button(ToolbarItem of) => (MgTextBarButton)bar.ToolbarItemView(of)!;
		var disabled = !Button(item).IsEnabled;
		item.IsEnabled = true;
		var enabled = Button(item).IsEnabled;
		item.Text = "Save all";
		app.Screenshot(window);
		check("a toolbar item can be enabled and renamed", disabled && enabled && Button(item).Text == "Save all" && Button(item).Bounds.Width > Button(other).Bounds.Width);
		var isFirst = Button(item).Frame.X < Button(other).Frame.X;
		item.Priority = 2;
		app.Screenshot(window);
		check("a toolbar item's Priority moves it", isFirst && Button(item).Frame.X > Button(other).Frame.X);
		item.Order = ToolbarItemOrder.Secondary;
		check("a toolbar item can move to the overflow menu", bar.ToolbarItemView(item) is MgIconButton);
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static byte[] Shot(HeadlessApp app, AppTheme? change)
	{
		var page = new ContentPage
		{
			Title = "Page",
			ToolbarItems = { new ToolbarItem { Text = "Save" }, new ToolbarItem { Text = "More", Order = ToolbarItemOrder.Secondary } },
			Content = new VerticalStackLayout
			{
				Children =
				{
					new SearchBar { Text = "Search" }, new RadioButton { Content = "Radio" }, new Picker { ItemsSource = new[] { "One" }, SelectedIndex = 0 },
					new CheckBox(), new Switch(), new Button { Text = "Enabled" }, new Button { Text = "Disabled", IsEnabled = false },
				},
			},
		};
		var window = app.Show(new NavigationPage(page));
		app.Screenshot(window);
		if (change is { } theme)
			Application.Current!.UserAppTheme = theme;
		// The controls fade to their new colors
		var end = DateTime.UtcNow.AddMilliseconds(500);
		while (DateTime.UtcNow < end)
		{
			app.DoEvents();
			app.Screenshot(window);
			Thread.Sleep(10);
		}
		var shot = app.Screenshot(window);
		Application.Current!.CloseWindow(window);
		app.DoEvents();
		return shot;
	}
}
