// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>A FlyoutPage in a NavigationPage has a menu button (dotnet/maui#22116).</summary>
static class FlyoutMenuButtonChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var flyout = new FlyoutPage
		{
			FlyoutLayoutBehavior = FlyoutLayoutBehavior.Popover,
			Flyout = new ContentPage { Title = "Menu" },
			Detail = new ContentPage { Title = "Detail" },
		};
		var navigation = new NavigationPage(flyout);
		var window = app.Show(navigation);
		app.Screenshot(window);
		var button = ((NavigationPageHandler)navigation.Handler!).PlatformView.Bar.Leading;
		check("a FlyoutPage in a NavigationPage has a menu button", button.IsVisible);
		var bounds = button.BoundsInRoot();
		var at = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
		button.Root!.OnPointerPressed(7, at, Microsoft.Maui.Platform.MauiGraphics.MgPointerDevice.Mouse, Microsoft.Maui.Platform.MauiGraphics.MgPointerButtons.Primary, Microsoft.Maui.Platform.MauiGraphics.MgKeyModifiers.None);
		button.Root!.OnPointerReleased(7, at, Microsoft.Maui.Platform.MauiGraphics.MgPointerDevice.Mouse, Microsoft.Maui.Platform.MauiGraphics.MgPointerButtons.Primary, Microsoft.Maui.Platform.MauiGraphics.MgKeyModifiers.None);
		app.DoEvents();
		check("the menu button opens the flyout", flyout.IsPresented);

		flyout.IsPresented = false;
		flyout.Detail = new NavigationPage(new ContentPage { Title = "Detail" });
		app.Screenshot(window);
		check("a detail with its own bar has the menu button there", !button.IsVisible && ((NavigationPageHandler)flyout.Detail.Handler!).PlatformView.Bar.Leading.IsVisible);
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}
}
