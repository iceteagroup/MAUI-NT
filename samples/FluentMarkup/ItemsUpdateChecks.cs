// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>
/// CollectionView (part of <c>--headless-test</c>): it stays where it is when items are added above, headers and footers from a template
/// alone, and reordering its items; and a CarouselView that can't be swiped.
/// </summary>
static class ItemsUpdateChecks
{
	sealed class Group(string name, IEnumerable<string> items) : ObservableCollection<string>(items)
	{
		public string Name => name;
	}

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		KeepsItems(app, check);
		HeaderTemplates(app, check);
		Reorders(app, check);
		ReordersGroups(app, check);
		Carousel(app, check);
	}

	static DataTemplate Rows(Func<string, double> height) => new(() =>
	{
		var label = new Label();
		label.SetBinding(Label.TextProperty, ".");
		label.BindingContextChanged += (_, _) => label.HeightRequest = label.BindingContext is string item ? height(item) : -1;
		return label;
	});

	static MgItemsView Node(ItemsView view) => (MgItemsView)view.Handler!.PlatformView!;

	/// <summary>Where an item is shown, in the list; NaN when it isn't.</summary>
	static double Top(ItemsView view, string item)
	{
		var node = Node(view);
		var container = node.Children.OfType<MgItemContainer>().FirstOrDefault(c => c.Children.FirstOrDefault()?.VirtualView is Label { Text: var text } && text == item);
		return container is null ? double.NaN : node.FromRoot(container.ToRoot(Point.Zero)).Y;
	}

	static void KeepsItems(HeadlessApp app, Action<string, bool> check)
	{
		var items = new ObservableCollection<string>(Enumerable.Range(0, 100).Select(i => $"Item {i}"));
		// Rows of different heights, so that the sizes of the rows that aren't measured are wrong guesses
		var list = new CollectionView { ItemsSource = items, ItemTemplate = Rows(item => 30 + item[^1] % 10 * 5), HeightRequest = 300, VerticalOptions = LayoutOptions.Start };
		app.Show(new ContentPage { Content = list });
		list.ScrollTo(50, position: ScrollToPosition.Start, animate: false);
		app.DoEvents();
		app.Screenshot();
		var top = Top(list, "Item 50");
		void Change(string name, Action change)
		{
			change();
			app.DoEvents();
			app.Screenshot();
			check(name, Math.Abs(Top(list, "Item 50") - top) < 0.5);
		}
		Change("items added above leave the list where it is", () =>
		{
			for (var i = 0; i < 5; i++)
				items.Insert(0, $"New {i}");
		});
		Change("an item added below leaves the list where it is", () => items.Add("Last"));
		Change("an item removed above leaves the list where it is", () => items.RemoveAt(0));

		list.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepScrollOffset;
		var offset = Node(list).ScrollOffset.Y;
		items.Insert(0, "Top");
		app.DoEvents();
		app.Screenshot();
		check("KeepScrollOffset keeps the offset instead", Node(list).ScrollOffset.Y == offset);
	}

	static void HeaderTemplates(HeadlessApp app, Action<string, bool> check)
	{
		DataTemplate Template(string prefix) => new(() =>
		{
			var label = new Label();
			label.SetBinding(Label.TextProperty, ".", stringFormat: prefix + " {0}");
			return label;
		});
		var list = new CollectionView { BindingContext = "context", ItemsSource = new[] { "a" }, HeaderTemplate = Template("Header"), FooterTemplate = Template("Footer") };
		app.Show(new ContentPage { Content = list });
		check("a header template alone shows, with the list's BindingContext", Top(list, "Header context") == 0);
		check("a footer template alone shows, with the list's BindingContext", Top(list, "Footer context") > 0);
		list.Header = "own";
		app.DoEvents();
		app.Screenshot();
		check("the Header is its template's BindingContext", Top(list, "Header own") == 0);
		list.Header = null;
		app.DoEvents();
		app.Screenshot();
		check("without a Header the template has the list's BindingContext again", Top(list, "Header context") == 0);
	}

	static void Drag(HeadlessApp app, ItemsView list, Point from, Point to, MgPointerDevice device = MgPointerDevice.Mouse, bool drop = true)
	{
		var node = Node(list);
		var root = node.Root!;
		Point At(double t) => node.ToRoot(new Point(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t));
		root.OnPointerPressed(9, At(0), device, MgPointerButtons.Primary, MgKeyModifiers.None);
		if (device == MgPointerDevice.Touch)
			Wait(app, 650);
		for (var i = 1; i <= 10; i++)
			root.OnPointerMoved(9, At(i / 10.0), device, MgPointerButtons.Primary, MgKeyModifiers.None);
		if (drop)
			root.OnPointerReleased(9, At(1), device, MgPointerButtons.Primary, MgKeyModifiers.None);
		else
			root.OnPointerCanceled(9);
		app.DoEvents();
		app.Screenshot();
	}

	static void Reorders(HeadlessApp app, Action<string, bool> check)
	{
		var items = new ObservableCollection<string>(["a", "b", "c", "d", "e", "f"]);
		var completed = 0;
		var list = new CollectionView { ItemsSource = items, ItemTemplate = Rows(item => item == "b" ? 80 : 40), HeightRequest = 400, WidthRequest = 300, VerticalOptions = LayoutOptions.Start };
		list.ReorderCompleted += (_, _) => completed++;
		app.Show(new ContentPage { Content = list });
		string Order() => string.Concat(items);
		string Shown() => string.Concat(items.OrderBy(i => Top(list, i)));

		Drag(app, list, new Point(50, 20), new Point(50, 180));
		check("items don't move without CanReorderItems", Order() == "abcdef" && completed == 0);
		list.CanReorderItems = true;
		Drag(app, list, new Point(50, 20), new Point(50, 130));
		check("the mouse drags an item to another place", Order() == "bcadef" && Shown() == Order() && completed == 1);
		check("the items are where their order puts them", Top(list, "b") == 0 && Top(list, "c") == 80 && Top(list, "a") == 120 && Top(list, "d") == 160);
		Drag(app, list, new Point(50, 260), new Point(50, 5));
		check("an item goes to the top", Order() == "fbcade" || Order() == "ebcadf" ? Shown() == Order() : false);
		var order = Order();
		Drag(app, list, new Point(50, 20), new Point(50, 200), drop: false);
		check("a canceled drag changes nothing", Order() == order && Shown() == order && completed == 2);
		Drag(app, list, new Point(50, 20), new Point(50, 24));
		check("a small move isn't a drag", Order() == order && completed == 2);
		Drag(app, list, new Point(50, 20), new Point(50, 390), MgPointerDevice.Touch);
		check("a finger drags an item after it holds it", Order() == order[1..] + order[0] && Shown() == Order() && completed == 3);

		list.ItemsLayout = new GridItemsLayout(3, ItemsLayoutOrientation.Vertical);
		list.ItemTemplate = Rows(_ => 50);
		app.DoEvents();
		app.Screenshot();
		order = Order();
		Drag(app, list, new Point(50, 25), new Point(150, 75));
		check("an item goes to another cell of a grid", Order() == string.Concat(order[1], order[2], order[3], order[4], order[0], order[5]) && Top(list, order[0].ToString()) == 50);

		var many = new ObservableCollection<string>(Enumerable.Range(0, 60).Select(i => $"{i}"));
		list.ItemsLayout = LinearItemsLayout.Vertical;
		list.ItemsSource = many;
		app.DoEvents();
		app.Screenshot();
		var node = Node(list);
		var root = node.Root!;
		root.OnPointerPressed(9, node.ToRoot(new Point(50, 25)), MgPointerDevice.Mouse, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerMoved(9, node.ToRoot(new Point(50, 200)), MgPointerDevice.Mouse, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerMoved(9, node.ToRoot(new Point(50, 395)), MgPointerDevice.Mouse, MgPointerButtons.Primary, MgKeyModifiers.None);
		for (var i = 0; i < 400 && node.ScrollOffset.Y < 1000; i++)
		{
			app.DoEvents();
			app.Screenshot();
		}
		check("the list scrolls while an item is held at its edge", node.ScrollOffset.Y >= 1000 && Top(list, "0") > 300);
		root.OnPointerReleased(9, node.ToRoot(new Point(50, 395)), MgPointerDevice.Mouse, MgPointerButtons.Primary, MgKeyModifiers.None);
		check("the item is dropped where the list scrolled to", many.IndexOf("0") > 20 && many.Count == 60);
	}

	static void ReordersGroups(HeadlessApp app, Action<string, bool> check)
	{
		var groups = new ObservableCollection<Group> { new("A", ["1", "2"]), new("B", ["3", "4"]), new("C", []) };
		var header = new DataTemplate(() =>
		{
			var label = new Label { HeightRequest = 40 };
			label.SetBinding(Label.TextProperty, "Name");
			return label;
		});
		var list = new CollectionView { ItemsSource = groups, IsGrouped = true, GroupHeaderTemplate = header, ItemTemplate = Rows(_ => 40), CanReorderItems = true, HeightRequest = 400, VerticalOptions = LayoutOptions.Start };
		app.Show(new ContentPage { Content = list });
		string Order() => string.Join(" ", groups.Select(g => g.Name + string.Concat(g)));

		// A 1 2 B 3 4 C, 40 each
		Drag(app, list, new Point(50, 60), new Point(50, 220));
		check("an item stays in its group", Order() == "A21 B34 C" && Top(list, "1") == 80);
		list.CanMixGroups = true;
		Drag(app, list, new Point(50, 100), new Point(50, 180));
		check("CanMixGroups: an item goes to another group", Order() == "A2 B314 C" || Order() == "A2 B134 C");
		Drag(app, list, new Point(50, 220), new Point(50, 275));
		check("CanMixGroups: an item goes to an empty group", groups[2].Count == 1);
		Drag(app, list, new Point(50, 260), new Point(50, 10));
		check("CanMixGroups: an item goes back up to the first group", groups[2].Count == 0 && groups[0].Count == 2);
	}

	static void Carousel(HeadlessApp app, Action<string, bool> check)
	{
		var taps = 0;
		var carousel = new CarouselView
		{
			Loop = false,
			IsSwipeEnabled = false,
			ItemsSource = new[] { "1", "2", "3" },
			ItemTemplate = new DataTemplate(() =>
			{
				var view = new Grid { Background = Colors.Beige };
				view.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => taps++) });
				return view;
			}),
			HeightRequest = 200,
		};
		app.Show(new ContentPage { Content = carousel });
		Drag(app, carousel, new Point(300, 100), new Point(20, 100));
		Drag(app, carousel, new Point(300, 100), new Point(20, 100), MgPointerDevice.Touch);
		Node(carousel).Root!.OnPointerWheel(Node(carousel).ToRoot(new Point(100, 100)), new Vector2(300, 0), MgKeyModifiers.None);
		Wait(app, 400);
		check("IsSwipeEnabled=False: a carousel can't be swiped", carousel.Position == 0 && Node(carousel).ScrollOffset.X == 0);
		var at = Node(carousel).ToRoot(new Point(100, 100));
		Node(carousel).Root!.OnPointerPressed(3, at, MgPointerDevice.Mouse, MgPointerButtons.Primary, MgKeyModifiers.None);
		Node(carousel).Root!.OnPointerReleased(3, at, MgPointerDevice.Mouse, MgPointerButtons.Primary, MgKeyModifiers.None);
		check("IsSwipeEnabled=False: its items take taps", taps == 1);
		carousel.IsSwipeEnabled = true;
		Drag(app, carousel, new Point(300, 100), new Point(20, 100));
		Wait(app, 400);
		check("the carousel can be swiped again", carousel.Position == 1);
	}

	static void Wait(HeadlessApp app, int milliseconds)
	{
		var end = DateTime.UtcNow.AddMilliseconds(milliseconds);
		app.WaitUntil(() => DateTime.UtcNow >= end);
	}
}
