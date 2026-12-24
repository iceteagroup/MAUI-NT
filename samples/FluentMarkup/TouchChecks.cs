// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>
/// A desktop's touch screen (part of <c>--headless-test</c>): fingers scroll, tap, pan and pinch, where they used to be the left mouse button.
/// </summary>
static class TouchChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		Scroll(app, check);
		Pinch(app, check);
		Pans(app, check);
	}

	static HeadlessWindow Newest() => ((HeadlessWindowing)PlatformServices.Current.Windowing!).Windows.Last(w => w.Kind == PlatformWindowKind.TopLevel);

	static void Drag(HeadlessApp app, HeadlessWindow window, double fromY, double toY)
	{
		window.Touch(TouchEventKind.Down, 1, 100, fromY);
		for (var i = 1; i <= 8; i++)
			window.Touch(TouchEventKind.Move, 1, 100, fromY + (toY - fromY) * i / 8);
		window.Touch(TouchEventKind.Up, 1, 100, toY);
		app.DoEvents();
	}

	static void Scroll(HeadlessApp app, Action<string, bool> check)
	{
		var pressed = 0;
		var button = new Button { Text = "Press", HeightRequest = 50, WidthRequest = 200, HorizontalOptions = LayoutOptions.Start };
		button.Clicked += (_, _) => pressed++;
		var scroll = new ScrollView { Content = new VerticalStackLayout { Children = { button, new BoxView { HeightRequest = 4000 } } } };
		app.Show(new ContentPage { Content = scroll });
		var native = Newest();
		native.Tap(100, 25);
		app.DoEvents();
		check("a finger taps a button", pressed == 1);
		Drag(app, native, 400, 100);
		check("a finger scrolls a ScrollView", scroll.ScrollY >= 280);

		var offset = 0.0;
		var list = new CollectionView { ItemsSource = Enumerable.Range(0, 200).ToList(), SelectionMode = SelectionMode.Single };
		list.Scrolled += (_, e) => offset = e.VerticalOffset;
		app.Show(new ContentPage { Content = list });
		native = Newest();
		Drag(app, native, 400, 100);
		check("a finger scrolls a CollectionView and selects nothing", offset >= 280 && list.SelectedItem is null);
	}

	static void Pinch(HeadlessApp app, Action<string, bool> check)
	{
		var (scale, states) = (1.0, new List<GestureStatus>());
		var pinch = new PinchGestureRecognizer();
		pinch.PinchUpdated += (_, e) =>
		{
			states.Add(e.Status);
			if (e.Status == GestureStatus.Running)
				scale *= e.Scale;
		};
		var box = new BoxView { HeightRequest = 1500, GestureRecognizers = { pinch } };
		app.Show(new ContentPage { Content = new ScrollView { Content = box } });
		var native = Newest();
		native.Touch(TouchEventKind.Down, 1, 200, 200);
		native.Touch(TouchEventKind.Down, 2, 300, 200, primary: false);
		for (var i = 1; i <= 5; i++)
		{
			native.Touch(TouchEventKind.Move, 1, 200 - i * 10, 200);
			native.Touch(TouchEventKind.Move, 2, 300 + i * 10, 200, primary: false);
		}
		native.Touch(TouchEventKind.Up, 2, 350, 200, primary: false);
		native.Touch(TouchEventKind.Up, 1, 150, 200);
		app.DoEvents();
		check("two fingers pinch, inside a ScrollView too", Math.Abs(scale - 2) < 0.01 && states[0] == GestureStatus.Started && states[^1] == GestureStatus.Completed);
	}

	static void Pans(HeadlessApp app, Action<string, bool> check)
	{
		var (one, two) = (0, 0);
		var single = new PanGestureRecognizer();
		single.PanUpdated += (_, _) => one++;
		var pair = new PanGestureRecognizer { TouchPoints = 2 };
		pair.PanUpdated += (_, _) => two++;
		app.Show(new ContentPage { Content = new BoxView { GestureRecognizers = { single, pair } } });
		var native = Newest();
		Drag(app, native, 100, 200);
		check("one finger pans a recognizer of one TouchPoint only", one > 2 && two == 0);
		one = 0;
		native.Touch(TouchEventKind.Down, 1, 200, 200);
		native.Touch(TouchEventKind.Down, 2, 300, 200, primary: false);
		for (var i = 1; i <= 5; i++)
		{
			native.Touch(TouchEventKind.Move, 1, 200, 200 + i * 10);
			native.Touch(TouchEventKind.Move, 2, 300, 200 + i * 10, primary: false);
		}
		native.Touch(TouchEventKind.Up, 1, 200, 250);
		native.Touch(TouchEventKind.Up, 2, 300, 250, primary: false);
		app.DoEvents();
		check("two fingers pan a recognizer of two TouchPoints only", one == 0 && two > 2);
	}
}
