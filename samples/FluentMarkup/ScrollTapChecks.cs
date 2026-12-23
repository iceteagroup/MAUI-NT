// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>A tap on a list that scrolls reaches a tap gesture around it, with touch as with a mouse (dotnet/maui#25758).</summary>
static class ScrollTapChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var taps = 0;
		var tap = new TapGestureRecognizer();
		tap.Tapped += (_, _) => taps++;
		var list = new CollectionView
		{
			ItemsSource = Enumerable.Range(0, 100).ToList(),
			ItemTemplate = new DataTemplate(() => new Label { HeightRequest = 40, Text = "Item" }),
		};
		var window = app.Show(new ContentPage { Content = new Grid { Children = { list }, GestureRecognizers = { tap } } });
		app.DoEvents();
		var root = ((MgView)list.Handler!.PlatformView!).Root!;

		app.Click(list);
		check("a click on a list reaches the gesture around it", taps == 1);

		Touch(app, root, 0);
		check("a touch on a list reaches the gesture around it", taps == 2);

		Touch(app, root, 60);
		check("a drag that scrolls the list isn't a tap", taps == 2);

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static void Touch(HeadlessApp app, MgRoot root, double drag)
	{
		var at = new Point(100, 200);
		root.OnPointerPressed(7, at, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		if (drag > 0)
			root.OnPointerMoved(7, new Point(at.X, at.Y - drag), MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerReleased(7, new Point(at.X, at.Y - drag), MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		app.DoEvents();
	}
}
