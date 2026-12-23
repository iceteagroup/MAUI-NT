// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>A SwipeView tells when it is swiped, and knows that it is open (dotnet/maui#30949, dotnet/maui#27638).</summary>
static class SwipeEventChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var log = new List<string>();
		var invoked = 0;
		var item = new SwipeItem { Text = "Delete" };
		item.Invoked += (_, _) => invoked++;
		var swipe = new SwipeView
		{
			LeftItems = new SwipeItems { item },
			Content = new Grid { HeightRequest = 60, Background = Colors.White },
			VerticalOptions = LayoutOptions.Start,
		};
		swipe.SwipeStarted += (_, e) => log.Add($"started {e.SwipeDirection}");
		swipe.SwipeChanging += (_, e) => log.Add($"changing {e.SwipeDirection} {e.Offset > 0}");
		swipe.SwipeEnded += (_, e) => log.Add($"ended {e.SwipeDirection} {e.IsOpen}");
		var window = app.Show(new ContentPage { Content = swipe });
		app.Screenshot(window);

		Drag(app, window, swipe, 70, 0);
		check("a swipe raises the SwipeView's events", string.Join(", ", log.Distinct()) == "started Right, changing Right True, ended Right True");
		check("a SwipeView opened by a swipe is open", ((ISwipeView)swipe).IsOpen);

		swipe.Close(false);
		log.Clear();
		Drag(app, window, swipe, 20, 0);
		check("a swipe that is too short ends closed", log.LastOrDefault() == "ended Right False" && !((ISwipeView)swipe).IsOpen);

		swipe.LeftItems.Mode = SwipeMode.Execute;
		swipe.Handler!.UpdateValue(nameof(SwipeView.LeftItems));
		log.Clear();
		Drag(app, window, swipe, 450, 0);
		check("a swipe that runs its item raises the events", invoked == 1 && log.FirstOrDefault() == "started Right" && log.LastOrDefault() == "ended Right True" && !((ISwipeView)swipe).IsOpen);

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
		// The items open and close with an animation
		var end = DateTime.UtcNow.AddMilliseconds(300);
		while (DateTime.UtcNow < end)
		{
			app.Screenshot(window);
			app.DoEvents();
			Thread.Sleep(10);
		}
	}
}
