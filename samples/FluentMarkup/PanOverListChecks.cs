// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>A pan or swipe on the parent of a list works on the list too, across its scrolling direction (dotnet/maui#31408).</summary>
static class PanOverListChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var panned = 0;
		var swiped = 0;
		var list = new CollectionView { ItemsSource = Enumerable.Range(1, 50).Select(i => $"Item {i}").ToList() };
		var pan = new PanGestureRecognizer();
		pan.PanUpdated += (_, _) => panned++;
		var panel = new Grid { Children = { list }, GestureRecognizers = { pan } };
		var window = app.Show(new ContentPage { Content = panel });
		app.Screenshot(window);
		var scrolled = 0.0;
		list.Scrolled += (_, e) => scrolled = e.VerticalOffset;

		Drag(app, window, list, 100, 0);
		check("a horizontal drag on a vertical list reaches the parent's pan", panned > 1 && scrolled == 0);
		panned = 0;
		Drag(app, window, list, 0, -100);
		check("a vertical drag scrolls the list", panned == 0 && scrolled > 50);

		var swipe = new SwipeGestureRecognizer { Direction = SwipeDirection.Right };
		swipe.Swiped += (_, _) => swiped++;
		panel.GestureRecognizers.Clear();
		panel.GestureRecognizers.Add(swipe);
		Drag(app, window, list, 200, 0);
		check("a swipe on a vertical list reaches the parent", swiped == 1);

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static void Drag(HeadlessApp app, Window window, VisualElement view, double dx, double dy)
	{
		var node = (MgView)view.Handler!.PlatformView!;
		var root = node.Root!;
		var bounds = node.BoundsInRoot();
		var from = new Point(bounds.X + bounds.Width / 2, bounds.Y + Math.Min(bounds.Height, 300) / 2);
		root.OnPointerPressed(7, from, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		for (var i = 1; i <= 5; i++)
			root.OnPointerMoved(7, new Point(from.X + dx * i / 5, from.Y + dy * i / 5), MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerReleased(7, new Point(from.X + dx, from.Y + dy), MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		// A flick goes on for a while
		var end = DateTime.UtcNow.AddMilliseconds(300);
		while (DateTime.UtcNow < end)
		{
			app.Screenshot(window);
			app.DoEvents();
			Thread.Sleep(10);
		}
	}
}
