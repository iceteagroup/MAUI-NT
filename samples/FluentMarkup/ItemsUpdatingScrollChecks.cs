// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>ItemsUpdatingScrollMode.KeepLastItemInView shows the last item after items were added (dotnet/maui#35802).</summary>
static class ItemsUpdatingScrollChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var (last, removed) = AddAnItem(app, ItemsUpdatingScrollMode.KeepLastItemInView);
		check("KeepLastItemInView scrolls to an added item", last == 100);
		check("KeepLastItemInView doesn't scroll when an item is removed", removed < 50);
		(last, _) = AddAnItem(app, ItemsUpdatingScrollMode.KeepItemsInView);
		check("KeepItemsInView doesn't scroll to an added item", last < 50);
	}

	/// <summary>The index of the last visible item after an item was added, and after the list was scrolled back and an item removed.</summary>
	static (int Added, int Removed) AddAnItem(HeadlessApp app, ItemsUpdatingScrollMode mode)
	{
		var source = new ObservableCollection<string>(Enumerable.Range(0, 100).Select(i => $"Item {i}"));
		var last = 0;
		var list = new CollectionView
		{
			HeightRequest = 300,
			ItemsUpdatingScrollMode = mode,
			ItemsSource = source,
			ItemTemplate = new DataTemplate(() =>
			{
				var label = new Label { HeightRequest = 40 };
				label.SetBinding(Label.TextProperty, ".");
				return label;
			}),
		};
		list.Scrolled += (_, e) => last = e.LastVisibleItemIndex;
		var window = app.Show(new ContentPage { Content = list });
		app.DoEvents();

		source.Add("Item 100");
		app.Screenshot(window); // lays out the changed list
		app.DoEvents();
		var added = last;

		list.ScrollTo(0, position: ScrollToPosition.Start, animate: false);
		app.DoEvents();
		source.RemoveAt(50);
		app.Screenshot(window); // lays out the changed list
		app.DoEvents();
		var removed = last;

		Application.Current!.CloseWindow(window);
		app.DoEvents();
		return (added, removed);
	}
}
