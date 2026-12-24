// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform.Headless;
using MauiNt.Platform;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>The items of a SwipeView show only where the content has moved away, not through a transparent content (dotnet/maui#20939).</summary>
static class SwipeRevealChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		check("a drawn swipe item shows only where it is revealed", OnlyRevealed(app, new SwipeItem { Text = "", BackgroundColor = Colors.Red }));
		check("a swipe item view shows only where it is revealed", OnlyRevealed(app, new SwipeItemView { Content = new BoxView { Color = Colors.Red, WidthRequest = 100 } }));
	}

	static bool OnlyRevealed(HeadlessApp app, Microsoft.Maui.Controls.ISwipeItem item)
	{
		var swipe = new SwipeView
		{
			LeftItems = new SwipeItems { item },
			Content = new Grid { HeightRequest = 60, Background = Colors.White.WithAlpha(0.1f), Children = { new Label { Text = "Row" } } },
			VerticalOptions = LayoutOptions.Center,
		};
		var window = app.Show(new ContentPage { Background = Colors.White, Content = swipe });
		app.DoEvents();
		var root = ((MgView)swipe.Handler!.PlatformView!).Root!;
		var native = ((HeadlessWindowing)PlatformServices.Current.Windowing!).Windows.Last(w => w.Kind == PlatformWindowKind.TopLevel);
		var y = native.GetFrame()!.Value.Height / 2;
		var at = new Point(300, y / native.Scale);
		var closed = Red(native);
		root.OnPointerPressed(7, at, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerMoved(7, new Point(at.X + 20, at.Y), MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerMoved(7, new Point(at.X + 40, at.Y), MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		app.DoEvents();
		var dragged = Red(native);
		root.OnPointerMoved(7, at, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerReleased(7, at, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		app.DoEvents();
		var back = Red(native);
		Application.Current!.CloseWindow(window);
		app.DoEvents();
		return closed == 0 && dragged is > 30 and <= 42 && back == 0;
	}

	// How far the red item shows in the middle of the window, in units.
	static double Red(HeadlessWindow native)
	{
		((IPlatformWindowClient)native.Client).RenderNow();
		var frame = native.GetFrame()!.Value;
		var count = 0;
		for (var x = 0; x < frame.Width; x++)
		{
			var pixel = frame.Pixels.AsSpan((frame.Height / 2 * frame.Width + x) * 4, 4);
			if (pixel[1] < 40 && Math.Max(pixel[0], pixel[2]) > 200)
				count++;
		}
		return count / native.Scale;
	}
}
