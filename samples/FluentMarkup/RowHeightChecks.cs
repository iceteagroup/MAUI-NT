// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>A CollectionView's rows follow their items when these change size (dotnet/maui#23302, dotnet/maui#30814).</summary>
static class RowHeightChecks
{
	sealed class Item(double height) : BindableObject
	{
		public static readonly BindableProperty HeightProperty = BindableProperty.Create(nameof(Height), typeof(double), typeof(Item), 0d);

		public double Height { get => (double)GetValue(HeightProperty); set => SetValue(HeightProperty, value); }

		public Item Initialize()
		{
			Height = height;
			return this;
		}
	}

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var items = Create(20);
		var list = CreateList(items);
		list.HeightRequest = 400;
		var window = app.Show(new ContentPage { Content = list });
		app.DoEvents();
		check("a CollectionView's rows start at their items' height", Row(list, items[1]) == (40, 40) && Row(list, items[2]) == (80, 40));

		items[1].Height = 120;
		app.DoEvents();
		check("a row grows with its item and moves the next ones", Row(list, items[1]) == (40, 120) && Row(list, items[2]) == (160, 40));

		items[1].Height = 10;
		items[2].Height = 60;
		app.DoEvents();
		check("rows shrink and grow together", Row(list, items[1]) == (40, 10) && Row(list, items[2]) == (50, 60) && Row(list, items[3]) == (110, 40));

		list.ScrollTo(19, animate: false);
		app.DoEvents();
		items[0].Height = 90;
		list.ScrollTo(0, animate: false);
		app.DoEvents();
		check("an item that changes out of view has its height when it is back", Row(list, items[0]) == (0, 90) && Row(list, items[1]) == (90, 10));
		Close(app, window);

		items = Create(3);
		list = CreateList(items);
		window = app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { list } } });
		app.DoEvents();
		items[1].Height = 100;
		var grown = Until(app, () => list.Height == 180);
		check("a CollectionView as high as its items grows with them", grown && Row(list, items[2]) == (140, 40));
		Close(app, window);

		items = Create(5);
		list = CreateList(items);
		list.HeightRequest = 400;
		list.ItemSizingStrategy = ItemSizingStrategy.MeasureFirstItem;
		window = app.Show(new ContentPage { Content = list });
		app.DoEvents();
		items[2].Height = 100;
		app.DoEvents();
		var kept = Row(list, items[3]) == (120, 40);
		items[0].Height = 70;
		app.DoEvents();
		check("with MeasureFirstItem the rows follow the first item only", kept && Row(list, items[3]) == (210, 70));
		Close(app, window);
	}

	static List<Item> Create(int count) => [.. Enumerable.Range(0, count).Select(_ => new Item(40).Initialize())];

	static CollectionView CreateList(List<Item> items) => new()
	{
		ItemsSource = items,
		ItemTemplate = new DataTemplate(() =>
		{
			var content = new BoxView();
			content.SetBinding(VisualElement.HeightRequestProperty, nameof(Item.Height));
			return new VerticalStackLayout { Children = { content } };
		}),
	};

	// Where the item's row starts in the list, and its height.
	static (double Top, double Height) Row(CollectionView list, Item item)
	{
		var view = ((IVisualTreeElement)list).GetVisualChildren().OfType<VerticalStackLayout>().Single(v => v.BindingContext == item && Container(v).Parent is not null);
		var frame = Container(view).Frame;
		return (Math.Round(frame.Top), Math.Round(frame.Height));
	}

	static MgView Container(View view) => ((MgView)view.Handler!.PlatformView!).Parent!;

	// The page's next layout comes with the next frame.
	static bool Until(HeadlessApp app, Func<bool> condition)
	{
		try
		{
			app.WaitUntil(condition);
			return true;
		}
		catch (TimeoutException)
		{
			return false;
		}
	}

	static void Close(HeadlessApp app, Window window)
	{
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}
}
