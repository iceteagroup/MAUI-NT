// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>
/// The items of a SwipeView (part of <c>--headless-test</c>): hidden and disabled ones, changes while it is open, and whether it stays
/// open; and the size requests of a SwipeView and a RefreshView.
/// </summary>
static class SwipeItemChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var log = new List<string>();
		SwipeItem Item(string text)
		{
			var item = new SwipeItem { Text = text, BackgroundColor = Colors.Navy };
			item.Invoked += (_, _) => log.Add(text);
			return item;
		}

		var (one, two, hidden) = (Item("One"), Item("Two"), Item("Hidden"));
		hidden.IsVisible = false;
		var swipe = new SwipeView
		{
			LeftItems = new SwipeItems { hidden, one, two },
			Content = new Grid { Background = Colors.White },
			WidthRequest = 300,
			HeightRequest = 60,
			HorizontalOptions = LayoutOptions.Start,
			VerticalOptions = LayoutOptions.Start,
		};
		var refresh = new RefreshView { WidthRequest = 120, HeightRequest = 50, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.End, Content = new Grid() };
		var window = app.Show(new ContentPage { Content = new Grid { swipe, refresh } });
		var node = (MgSwipeView)swipe.Handler!.PlatformView!;
		check("a SwipeView has the size it asks for", node.Width == 300 && node.Height == 60);
		check("a RefreshView has the size it asks for", refresh.Width == 120 && refresh.Height == 50);

		string Shown() => string.Join(" ", node.LeftItems.Select(i => i.Text));
		void Tap(double x)
		{
			var at = node.ToRoot(new Point(x, 30));
			node.Root!.OnPointerPressed(1, at, MgPointerDevice.Mouse, MgPointerButtons.Primary, MgKeyModifiers.None);
			node.Root!.OnPointerReleased(1, at, MgPointerDevice.Mouse, MgPointerButtons.Primary, MgKeyModifiers.None);
			app.DoEvents();
		}

		check("a swipe item with IsVisible=False isn't there", Shown() == "One Two");
		swipe.Open(OpenSwipeItem.LeftItems, false);
		check("the items open", node.Offset == 160);
		hidden.IsVisible = true;
		check("a swipe item appears while the items are open", Shown() == "Hidden One Two" && node.Offset == 240);
		hidden.IsVisible = false;
		check("a swipe item goes while the items are open", Shown() == "One Two" && node.Offset == 160);

		var before = app.Screenshot(window);
		bool Repaints(Action change)
		{
			change();
			app.DoEvents();
			var after = app.Screenshot(window);
			var changed = !after.AsSpan().SequenceEqual(before);
			before = after;
			return changed;
		}
		check("a swipe item's text changes", Repaints(() => one.Text = "Uno"));
		check("a swipe item's color changes", Repaints(() => one.BackgroundColor = Colors.Green));
		check("a swipe item's text color changes", Repaints(() => one.TextColor = Colors.Yellow));

		check("a disabled swipe item looks so", Repaints(() => one.IsEnabled = false));
		Tap(40);
		check("a disabled swipe item doesn't run, and leaves the items open", log.Count == 0 && node.Offset == 160);
		one.IsEnabled = true;

		swipe.LeftItems.SwipeBehaviorOnInvoked = SwipeBehaviorOnInvoked.RemainOpen;
		Tap(40);
		Wait(app, 300);
		check("RemainOpen leaves the items open", log.SequenceEqual(["One"]) && node.Offset == 160);
		swipe.LeftItems.SwipeBehaviorOnInvoked = SwipeBehaviorOnInvoked.Auto;
		Tap(120);
		app.WaitUntil(() => node.Offset == 0);
		check("the items close after one runs", log.SequenceEqual(["One", "Two"]) && node.Offset == 0);

		var custom = new SwipeItemView { Content = new Label { Text = "View" }, WidthRequest = 90 };
		custom.Invoked += (_, _) => log.Add("View");
		swipe.LeftItems = new SwipeItems { custom };
		swipe.Open(OpenSwipeItem.LeftItems, false);
		app.DoEvents();
		Tap(45);
		check("a tap runs a swipe item view", log.LastOrDefault() == "View");
	}

	static void Wait(HeadlessApp app, int milliseconds)
	{
		var end = DateTime.UtcNow.AddMilliseconds(milliseconds);
		app.WaitUntil(() => DateTime.UtcNow >= end);
	}
}
