// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>
/// A CollectionView goes to an item far away without a view for each item on the way, shows it at the exact place, and what it shows
/// stays in place when the rows above it turn out to have another size than guessed.
/// </summary>
static class LongListChecks
{
	const int Count = 100_000;
	const double ListHeight = 400;

	static int s_bound;

	// Rows of different heights: every guess is wrong.
	static double HeightOf(int item) => 30 + item % 7 * 11;

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		JumpsFar(app, check);
		ScrollsBack(app, check);
		Animates(app, check);
		AnimatesDuringChanges(app, check);
		OwnScrolls(app, check);
		OtherLists(app, check);
	}

	static CollectionView List(int count = Count) => new()
	{
		ItemsSource = Enumerable.Range(0, count).ToList(),
		ItemTemplate = new DataTemplate(() =>
		{
			var label = new Label();
			label.SetBinding(Label.TextProperty, ".");
			label.BindingContextChanged += (_, _) =>
			{
				if (label.BindingContext is int item)
				{
					s_bound++;
					label.HeightRequest = HeightOf(item);
				}
			};
			return label;
		}),
		HeightRequest = ListHeight,
		WidthRequest = 300,
		HorizontalOptions = LayoutOptions.Start,
		VerticalOptions = LayoutOptions.Start,
	};

	static MgItemsView Node(ItemsView view) => (MgItemsView)view.Handler!.PlatformView!;

	/// <summary>The items that are shown, with their places in the list.</summary>
	static List<(int Item, double Top, double Bottom)> Shown(ItemsView view)
	{
		var node = Node(view);
		return [.. node.Children.OfType<MgItemContainer>().Where(c => c.Children.FirstOrDefault()?.VirtualView is Label { BindingContext: int })
			.Select(c => (Item: (int)((Label)c.Children.First().VirtualView!).BindingContext, Top: node.FromRoot(c.ToRoot(Point.Zero)).Y, c.Frame.Height))
			.Where(r => r.Top < ListHeight - 0.01 && r.Top + r.Height > 0.01).OrderBy(r => r.Top).Select(r => (r.Item, r.Top, r.Top + r.Height))];
	}

	static bool Near(double a, double b) => Math.Abs(a - b) < 0.5;

	/// <summary>The viewport is full, with the items in order, one below the other, each as high as it is.</summary>
	static bool IsWhole(ItemsView view)
	{
		var shown = Shown(view);
		return shown.Count > 0 && shown[0].Top < 0.5 && shown[^1].Bottom > ListHeight - 0.5
			&& shown.All(r => Near(r.Bottom - r.Top, HeightOf(r.Item)))
			&& shown.Zip(shown.Skip(1)).All(p => p.Second.Item == p.First.Item + 1 && Near(p.Second.Top, p.First.Bottom));
	}

	static void Draw(HeadlessApp app)
	{
		app.DoEvents();
		app.Screenshot();
	}

	static void With(HeadlessApp app, CollectionView list, Action action)
	{
		var window = app.Show(new ContentPage { Content = list });
		Draw(app);
		try
		{
			action();
		}
		finally
		{
			Application.Current!.CloseWindow(window);
			app.DoEvents();
		}
	}

	static void JumpsFar(HeadlessApp app, Action<string, bool> check)
	{
		var list = List();
		With(app, list, () =>
		{
			void Jump(string name, int item, ScrollToPosition position, Func<(int Item, double Top, double Bottom), bool> place)
			{
				s_bound = 0;
				list.ScrollTo(item, position: position, animate: false);
				Draw(app);
				var at = Shown(list).FirstOrDefault(r => r.Item == item);
				check($"ScrollTo {name}: at its place", at.Bottom > 0 && place(at) && IsWhole(list));
				check($"ScrollTo {name}: views only for the items around it ({s_bound})", s_bound < 200);
			}

			Jump("a far item, Start", 70_000, ScrollToPosition.Start, r => Near(r.Top, 0));
			Jump("a far item, Center", 30_000, ScrollToPosition.Center, r => Near((r.Top + r.Bottom) / 2, ListHeight / 2));
			Jump("a far item, End", 90_001, ScrollToPosition.End, r => Near(r.Bottom, ListHeight));
			Jump("a far item, MakeVisible", 50_002, ScrollToPosition.MakeVisible, r => r.Top > -0.5 && r.Bottom < ListHeight + 0.5);
			Jump("an item in view, MakeVisible", 50_001, ScrollToPosition.MakeVisible, r => r.Top > -0.5);
			Jump("the last item", Count - 1, ScrollToPosition.Start, r => Near(r.Bottom, ListHeight));
			Jump("the first item", 0, ScrollToPosition.End, r => Near(r.Top, 0));
		});
	}

	/// <summary>Whether every step of the wheel moves what is shown by the same distance, though the rows that come in were never measured.</summary>
	static bool Moves(HeadlessApp app, CollectionView list, int notches, int steps)
	{
		var window = ((MauiNt.Platform.Headless.HeadlessPlatform)MauiNt.Platform.PlatformServices.Current).HeadlessWindows.Windows.Last(w => w.IsVisible);
		double? distance = null;
		var good = true;
		for (var i = 0; i < steps; i++)
		{
			var before = Shown(list);
			window.Wheel(50, 100, notches);
			Draw(app);
			var same = before.Join(Shown(list), r => r.Item, r => r.Item, (a, b) => b.Top - a.Top).ToList();
			good &= same.Count > 0 && same.All(d => Near(d, distance ??= d)) && Math.Sign(distance!.Value) == Math.Sign(notches) && IsWhole(list);
		}
		return good;
	}

	static void ScrollsBack(HeadlessApp app, Action<string, bool> check)
	{
		var list = List();
		With(app, list, () =>
		{
			list.ScrollTo(60_000, position: ScrollToPosition.Start, animate: false);
			Draw(app);
			check("the wheel goes evenly up from a far item", Moves(app, list, 1, 40));
			check("the wheel goes evenly down again", Moves(app, list, -1, 60));

			// Nothing is lost at the ends.
			list.ScrollTo(40, position: ScrollToPosition.Start, animate: false);
			Draw(app);
			Moves(app, list, 3, 30);
			check("the list begins with its first item", Shown(list)[0] is { Item: 0 } first && Near(first.Top, 0) && Near(Node(list).ScrollOffset.Y, 0));
			list.ScrollTo(Count - 40, position: ScrollToPosition.Start, animate: false);
			Draw(app);
			Moves(app, list, -3, 30);
			check("the list ends with its last item", Shown(list)[^1] is { Item: Count - 1 } last && Near(last.Bottom, ListHeight));
		});

		// The scroll bar's thumb drops the list where no row was measured.
		var dragged = List();
		With(app, dragged, () =>
		{
			Node(dragged).ScrollTo(0, Node(dragged).Extent.Height / 3, false);
			Draw(app);
			check("a drag of the scroll bar shows whole rows", IsWhole(dragged));
			check("the wheel goes evenly up from there", Moves(app, dragged, 1, 40));
			Node(dragged).ScrollTo(0, Node(dragged).Extent.Height, false);
			Draw(app);
			check("a drag of the scroll bar to the end shows the last item", IsWhole(dragged) && Shown(dragged)[^1] is { Item: Count - 1 } last && Near(last.Bottom, ListHeight));
		});
	}

	static void Animates(HeadlessApp app, Action<string, bool> check)
	{
		var list = List();
		With(app, list, () =>
		{
			foreach (var (item, position) in new[] { (300, ScrollToPosition.Start), (80_000, ScrollToPosition.Start), (79_000, ScrollToPosition.Center), (20_003, ScrollToPosition.End) })
			{
				var done = false;
				void Finished(object? sender, EventArgs e) => done = true;
				Node(list).ScrollFinished += Finished;
				list.ScrollTo(item, position: position, animate: true);
				app.WaitUntil(() => done);
				Node(list).ScrollFinished -= Finished;
				Draw(app);
				var at = Shown(list).FirstOrDefault(r => r.Item == item);
				check($"an animated ScrollTo ends at item {item}, {position}", at.Bottom > 0 && IsWhole(list) && Near(0, position switch
				{
					ScrollToPosition.Center => (at.Top + at.Bottom - ListHeight) / 2,
					ScrollToPosition.End => at.Bottom - ListHeight,
					_ => at.Top,
				}));
			}
		});
	}

	static void AnimatesDuringChanges(HeadlessApp app, Action<string, bool> check)
	{
		var items = new ObservableCollection<int>(Enumerable.Range(0, 20_000));
		var list = List(0);
		list.ItemsSource = items;
		With(app, list, () =>
		{
			var done = false;
			var scrolls = 0;
			Node(list).ScrollFinished += (_, _) => done = true;
			list.Scrolled += (_, _) => scrolls++;
			list.ScrollTo(15_000, position: ScrollToPosition.Start, animate: true);
			app.WaitUntil(() => scrolls > 1);
			var running = !done;
			items.Insert(0, -1);
			items.Insert(0, -2);
			items.RemoveAt(500);
			app.WaitUntil(() => done);
			Draw(app);
			check("an animated ScrollTo ends at its item when others come and go meanwhile", running && Shown(list)[0] is { Item: 15_000 } first && Near(first.Top, 0) && IsWhole(list));
		});
	}

	/// <summary>A scroll of the list's own view, as code of a handler does it, goes to its own place, whatever the list was scrolled to before.</summary>
	static void OwnScrolls(HeadlessApp app, Action<string, bool> check)
	{
		foreach (var interrupted in new[] { false, true })
		{
			var list = List();
			With(app, list, () =>
			{
				var node = Node(list);
				var (finished, scrolls) = (0, 0);
				node.ScrollFinished += (_, _) => finished++;
				list.Scrolled += (_, _) => scrolls++;
				list.ScrollTo(300, position: ScrollToPosition.Start, animate: true);
				app.WaitUntil(() => interrupted ? scrolls > 1 : finished == 1);
				var running = finished == 0;
				finished = 0;
				var before = node.ScrollOffset.Y;
				node.ScrollTo(0, before + 6_000, animated: true);
				app.WaitUntil(() => finished == 1);
				Draw(app);
				// (the rows on the way are higher than guessed, which moves the offset as well)
				check($"an animated scroll of the view after {(interrupted ? "an interrupted" : "a finished")} ScrollTo goes on from there",
					running == interrupted && node.ScrollOffset.Y > before + 5_000 && IsWhole(list));
			});
		}
	}

	static void OtherLists(HeadlessApp app, Action<string, bool> check)
	{
		// A header, a footer and rows of several items.
		var grid = List(9_000);
		(grid.Header, grid.Footer) = ("Header", "Footer");
		grid.ItemsLayout = new GridItemsLayout(3, ItemsLayoutOrientation.Vertical) { VerticalItemSpacing = 6 };
		With(app, grid, () =>
		{
			s_bound = 0;
			grid.ScrollTo(6_001, position: ScrollToPosition.Start, animate: false);
			Draw(app);
			check("a grid shows the far item's line at the top", Shown(grid) is [var line, ..] && line.Item / 3 == 2_000 && Near(line.Top, 0) && s_bound < 400);
		});

		var sideways = new CollectionView
		{
			ItemsSource = Enumerable.Range(0, Count).ToList(), ItemsLayout = LinearItemsLayout.Horizontal, HeightRequest = 60, WidthRequest = ListHeight,
			HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start,
			ItemTemplate = new DataTemplate(() =>
			{
				var label = new Label();
				label.SetBinding(Label.TextProperty, ".");
				label.BindingContextChanged += (_, _) => label.WidthRequest = label.BindingContext is int item ? HeightOf(item) : -1;
				return label;
			}),
		};
		ItemsViewScrolledEventArgs? scrolled = null;
		sideways.Scrolled += (_, e) => scrolled = e;
		With(app, sideways, () =>
		{
			sideways.ScrollTo(33_333, position: ScrollToPosition.Start, animate: false);
			Draw(app);
			check("a horizontal list goes to a far item, and Scrolled tells which items are in view",
				scrolled is { FirstVisibleItemIndex: 33_333 } e && Near(e.HorizontalOffset, Node(sideways).ScrollOffset.X) && e.LastVisibleItemIndex is > 33_336 and < 33_350);
		});

		var added = new ObservableCollection<int>(Enumerable.Range(0, 5_000));
		var chat = List(0);
		chat.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepLastItemInView;
		chat.ItemsSource = added;
		With(app, chat, () =>
		{
			added.Add(5_000);
			Draw(app);
			check("KeepLastItemInView shows the end of a long list", Shown(chat)[^1] is { Item: 5_000 } last && Near(last.Bottom, ListHeight));
			chat.ScrollTo(2_500, position: ScrollToPosition.Start, animate: false);
			Draw(app);
			chat.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepItemsInView;
			added.RemoveAt(10);
			added.Insert(0, -1);
			added.Insert(0, -2);
			Draw(app);
			check("a far item stays in place when items come and go above it", Shown(chat)[0] is { Item: 2_500 } first && Near(first.Top, 0) && IsWhole(chat));
		});
	}
}
