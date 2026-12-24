// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>A SwipeView opens from anywhere on its content, also without a background, and leaves the list its input.</summary>
static class SwipeRowChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var swipes = new List<SwipeView>();
		var taps = 0;
		var list = new CollectionView
		{
			SelectionMode = SelectionMode.Single,
			ItemsSource = Enumerable.Range(0, 60).Select(i => $"Row {i}").ToList(),
			ItemTemplate = new DataTemplate(() =>
			{
				var label = new Label { HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Center };
				label.SetBinding(Label.TextProperty, static (string item) => item);
				var swipe = new SwipeView
				{
					RightItems = new SwipeItems { new SwipeItem { Text = "Delete" } },
					Content = new Grid { HeightRequest = 50, Children = { label } },
				};
				swipes.Add(swipe);
				return swipe;
			}),
		};
		var window = app.Show(new ContentPage { Content = list });
		app.Screenshot(window);
		SwipeView Row(int i) => swipes.First(s => s.BindingContext as string == $"Row {i}");

		Drag(app, window, Row(1), -70, 0);
		check("a row without a background opens with a swipe on its empty part", ((ISwipeView)Row(1)).IsOpen && list.SelectedItem is null);
		Row(1).Close(false);
		Drag(app, window, Row(2), 0, 0);
		check("a tap on the empty part of a row selects it", Equals(list.SelectedItem, "Row 2"));
		var offset = 0.0;
		list.Scrolled += (_, e) => offset = e.VerticalOffset;
		Drag(app, window, Row(4), 0, -120);
		check("a vertical drag on the empty part of a row scrolls the list", offset > 50 && !swipes.Any(s => ((ISwipeView)s).IsOpen));
		Application.Current!.CloseWindow(window);

		var plain = new SwipeView { Content = new Grid { HeightRequest = 50 } };
		var card = new Grid { VerticalOptions = LayoutOptions.Start, Background = Colors.White, Children = { plain } };
		var tap = new TapGestureRecognizer();
		tap.Tapped += (_, _) => taps++;
		card.GestureRecognizers.Add(tap);
		window = app.Show(new ContentPage { Content = card });
		app.Screenshot(window);
		Drag(app, window, plain, 0, 0);
		plain.LeftItems = new SwipeItems { new SwipeItem { Text = "Pin" } };
		app.Screenshot(window);
		Drag(app, window, plain, 0, 0);
		check("a tap on the empty part of a row reaches the view around it", taps == 2);
		Drag(app, window, plain, 70, 0);
		check("a row that gets its items later opens too", ((ISwipeView)plain).IsOpen && taps == 2);
		Application.Current.CloseWindow(window);
		app.DoEvents();
	}

	/// <summary>Drags from the middle of the view; without a distance it is a tap.</summary>
	static void Drag(HeadlessApp app, Window window, VisualElement view, double dx, double dy)
	{
		var node = (MgView)view.Handler!.PlatformView!;
		var root = node.Root!;
		var from = node.BoundsInRoot().Center;
		root.OnPointerPressed(7, from, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		for (var i = 1; i <= 5 && (dx != 0 || dy != 0); i++)
			root.OnPointerMoved(7, new Point(from.X + dx * i / 5, from.Y + dy * i / 5), MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerReleased(7, new Point(from.X + dx, from.Y + dy), MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		// The items open and close with an animation
		var end = DateTime.UtcNow.AddMilliseconds(400);
		while (DateTime.UtcNow < end)
		{
			app.Screenshot(window);
			app.DoEvents();
			Thread.Sleep(10);
		}
	}
}
