// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>
/// A CollectionView that loads more items at its end stays where it is, while a footer shows that it loads and with rows of
/// different heights (dotnet/maui#42368).
/// </summary>
static class LoadMoreChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		foreach (var mode in new[] { ItemsUpdatingScrollMode.KeepScrollOffset, ItemsUpdatingScrollMode.KeepItemsInView })
			LoadMore(app, check, mode);
	}

	static double HeightOf(string item) => 30 + int.Parse(item[5..]) * 7 % 90;

	static void LoadMore(HeadlessApp app, Action<string, bool> check, ItemsUpdatingScrollMode mode)
	{
		var items = new ObservableCollection<string>(Enumerable.Range(0, 30).Select(i => $"Item {i}"));
		var list = new CollectionView
		{
			ItemsSource = items,
			ItemsUpdatingScrollMode = mode,
			HeightRequest = 300,
			VerticalOptions = LayoutOptions.Start,
			ItemTemplate = new DataTemplate(() =>
			{
				var label = new Label();
				label.SetBinding(Label.TextProperty, ".");
				label.BindingContextChanged += (_, _) => label.HeightRequest = label.BindingContext is string item ? HeightOf(item) : -1;
				return label;
			}),
		};
		var window = app.Show(new ContentPage { Content = list });
		var node = (MgItemsView)list.Handler!.PlatformView!;
		app.Screenshot(window);
		// To the end as a user gets there, so that every row has been measured
		for (var offset = 0.0; offset <= node.ScrollOffset.Y; offset += 100)
		{
			node.ScrollTo(0, offset + 100, false);
			app.Screenshot(window);
		}
		var end = items.Sum(HeightOf) - 300;
		check($"{mode}: the list is at its end", node.ScrollOffset.Y == end && Top() == 300 - HeightOf("Item 29"));

		void Change(string name, Action change)
		{
			change();
			app.DoEvents();
			app.Screenshot(window);
			check($"{mode}: {name} leaves the list where it is", node.ScrollOffset.Y == end && Top() == 300 - HeightOf("Item 29"));
		}
		double Top() => node.Children.OfType<MgItemContainer>()
			.Where(c => c.Children.FirstOrDefault()?.VirtualView is Label { Text: "Item 29" })
			.Select(c => node.FromRoot(c.ToRoot(Point.Zero)).Y).FirstOrDefault(double.NaN);
		void Add()
		{
			for (var i = 0; i < 20; i++)
				items.Add($"Item {items.Count}");
		}

		Change("a footer that is set", () => list.Footer = new Label { Text = "Loading", HeightRequest = 50 });
		Change("items added above the footer", Add);
		Change("a footer that is removed", () => list.Footer = null);
		Change("items added at the end", Add);
		Change("a footer that comes and goes while items are added", () =>
		{
			list.Footer = new Label { Text = "Loading", HeightRequest = 50 };
			Add();
			list.Footer = null;
		});

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}
}
