// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>A CarouselView loops, lists its visible views and sets their visual states.</summary>
static class CarouselLoopChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var items = new ObservableCollection<string> { "A", "B", "C" };
		var changes = new List<string>();
		var carousel = Create(items);
		carousel.PositionChanged += (_, e) => changes.Add($"{e.CurrentPosition}");
		var window = app.Show(new ContentPage { Content = carousel });
		Settle(app, window);
		check("a looping carousel starts at its first item", carousel.Position == 0 && Shown(carousel) == "A" && changes.Count == 0);

		Drag(app, window, carousel, 0.6);
		check("a looping carousel goes back from the first item to the last", carousel.Position == 2 && Equals(carousel.CurrentItem, "C") && Shown(carousel) == "C" && changes.SequenceEqual(["2"]));
		changes.Clear();
		Drag(app, window, carousel, -0.6);
		check("a looping carousel goes on from the last item to the first", carousel.Position == 0 && Equals(carousel.CurrentItem, "A") && Shown(carousel) == "A" && changes.SequenceEqual(["0"]));

		changes.Clear();
		for (var i = 0; i < 7; i++)
			Drag(app, window, carousel, -0.6);
		check("a looping carousel goes round and round", changes.SequenceEqual(["1", "2", "0", "1", "2", "0", "1"]) && Shown(carousel) == "B");

		var offsets = new List<double>();
		carousel.Scrolled += (_, e) => offsets.Add(e.HorizontalOffset);
		carousel.Position = 0;
		Settle(app, window);
		check("Position scrolls a looping carousel", Shown(carousel) == "A" && offsets.Count > 0 && Math.Abs(offsets[^1]) < 1);

		items.Insert(0, "New");
		Settle(app, window);
		check("a looping carousel keeps its item when one is inserted", carousel.Position == 1 && Shown(carousel) == "A");
		while (items.Count > 1)
			items.RemoveAt(0);
		Settle(app, window);
		Drag(app, window, carousel, -0.6);
		check("a carousel with one item doesn't loop", carousel.Position == 0 && Shown(carousel) == "C");
		items.Clear();
		Settle(app, window);
		check("a carousel without items has no visible views", carousel.VisibleViews.Count == 0);
		Application.Current!.CloseWindow(window);

		var fixedCarousel = Create(["A", "B", "C"]);
		fixedCarousel.Loop = false;
		window = app.Show(new ContentPage { Content = fixedCarousel });
		Settle(app, window);
		Drag(app, window, fixedCarousel, 0.6);
		var atStart = fixedCarousel.Position == 0 && Shown(fixedCarousel) == "A";
		fixedCarousel.Position = 2;
		Settle(app, window);
		Drag(app, window, fixedCarousel, -0.6);
		check("a carousel with Loop off stops at its ends", atStart && fixedCarousel.Position == 2 && Shown(fixedCarousel) == "C");
		Application.Current.CloseWindow(window);

		foreach (var count in new[] { 2, 5 })
		{
			var peek = Create(Enumerable.Range(0, count).Select(i => $"{i}"));
			peek.PeekAreaInsets = new Thickness(100, 0);
			window = app.Show(new ContentPage { Content = peek });
			Settle(app, window);
			check($"the items beside the current one are visible and have their states ({count} items)", States(peek) == $"{count - 1} PreviousItem, 0 CurrentItem, 1 NextItem");
			Drag(app, window, peek, -0.6);
			check($"the states follow a scroll ({count} items)", States(peek) == $"0 PreviousItem, 1 CurrentItem, {2 % count} NextItem");
			Application.Current.CloseWindow(window);
		}
		app.DoEvents();
	}

	static CarouselView Create(IEnumerable<string> items) => new()
	{
		ItemsSource = items is ObservableCollection<string> ? items : items.ToList(),
		ItemTemplate = new DataTemplate(() =>
		{
			var label = new Label();
			label.SetBinding(Label.TextProperty, static (string item) => item);
			var group = new VisualStateGroup { Name = "CommonStates" };
			foreach (var name in new[] { "CurrentItem", "PreviousItem", "NextItem", "DefaultItem" })
				group.States.Add(new VisualState { Name = name });
			VisualStateManager.SetVisualStateGroups(label, new VisualStateGroupList { group });
			return label;
		}),
	};

	/// <summary>The texts of the views in the viewport, by where they are, to tell that the right ones are drawn.</summary>
	static string Shown(CarouselView carousel)
	{
		var bounds = ((MgView)carousel.Handler!.PlatformView!).BoundsInRoot();
		return string.Join(", ", carousel.VisibleViews.Cast<Label>()
			.Where(l => ((MgView)l.Handler!.PlatformView!).BoundsInRoot() is var b && b.Right > bounds.X + 1 && b.X < bounds.Right - 1)
			.Select(l => l.Text));
	}

	static string States(CarouselView carousel) => string.Join(", ", carousel.VisibleViews.Cast<Label>()
		.OrderBy(l => ((MgView)l.Handler!.PlatformView!).BoundsInRoot().X)
		.Select(l => $"{l.Text} {VisualStateManager.GetVisualStateGroups(l)[0].CurrentState?.Name}"));

	/// <summary>Drags by a part of the width: to the left (negative) for the next item.</summary>
	static void Drag(HeadlessApp app, Window window, CarouselView carousel, double part)
	{
		var node = (MgView)carousel.Handler!.PlatformView!;
		var bounds = node.BoundsInRoot();
		var root = node.Root!;
		var from = new Point(bounds.Center.X - part * bounds.Width / 2, bounds.Center.Y);
		var to = new Point(from.X + part * bounds.Width, from.Y);
		root.OnPointerPressed(7, from, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		for (var i = 1; i <= 5; i++)
			root.OnPointerMoved(7, new Point(from.X + (to.X - from.X) * i / 5, from.Y), MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		// Resting before the release: no fling
		Thread.Sleep(120);
		root.OnPointerMoved(7, to, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerReleased(7, to, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		Settle(app, window);
	}

	static void Settle(HeadlessApp app, Window window)
	{
		var end = DateTime.UtcNow.AddMilliseconds(400);
		while (DateTime.UtcNow < end)
		{
			app.Screenshot(window);
			app.DoEvents();
			Thread.Sleep(10);
		}
	}
}
