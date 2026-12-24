// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>A CarouselView keeps its page, Position and CurrentItem in step when items come and go (dotnet/maui#27773).</summary>
static class CarouselPositionChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		foreach (var mode in new[] { ItemsUpdatingScrollMode.KeepItemsInView, ItemsUpdatingScrollMode.KeepScrollOffset })
			Run(app, check, mode);
	}

	static void Run(HeadlessApp app, Action<string, bool> check, ItemsUpdatingScrollMode mode)
	{
		var items = new ObservableCollection<string> { "A", "B", "C" };
		var changes = new List<string>();
		var views = new List<Label>();
		var carousel = new CarouselView
		{
			ItemsSource = items,
			ItemsUpdatingScrollMode = mode,
			ItemTemplate = new DataTemplate(() =>
			{
				var label = new Label();
				label.SetBinding(Label.TextProperty, static (string item) => item);
				views.Add(label);
				return label;
			}),
		};
		carousel.PositionChanged += (_, e) => changes.Add($"{e.CurrentPosition}");
		carousel.CurrentItemChanged += (_, e) => changes.Add($"{e.CurrentItem}");
		var window = app.Show(new ContentPage { Content = carousel });

		bool Is(int position, string item, params string[] expected)
		{
			// The scroll is animated: frames until it has ended.
			var offset = double.NaN;
			carousel.Scrolled += OnScrolled;
			var end = DateTime.UtcNow.AddMilliseconds(400);
			while (DateTime.UtcNow < end)
			{
				app.Screenshot(window);
				app.DoEvents();
				Thread.Sleep(10);
			}
			carousel.Scrolled -= OnScrolled;
			var ok = carousel.Position == position && Equals(carousel.CurrentItem, item) && changes.SequenceEqual(expected)
				&& (double.IsNaN(offset) || Math.Abs(offset - position * carousel.Width) < 1);
			changes.Clear();
			return ok;

			void OnScrolled(object? sender, ItemsViewScrolledEventArgs e) => offset = e.HorizontalOffset;
		}

		check($"a carousel starts with its first item ({mode})", Is(0, "A", "A"));
		carousel.Position = 1;
		check($"Position changes CurrentItem, once ({mode})", Is(1, "B", "1", "B"));
		items.Insert(0, "New");
		check($"the current item stays when one is inserted before it ({mode})", Is(2, "B", "2"));
		items.Add("D");
		check($"the page stays when an item is added at the end ({mode})", Is(2, "B"));
		carousel.CurrentItem = "D";
		check($"CurrentItem changes Position, once ({mode})", Is(4, "D", "D", "4"));
		items.Remove("D");
		check($"the last item takes the place of a removed one ({mode})", Is(3, "C", "3", "C"));

		carousel.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepLastItemInView;
		items.Insert(1, "E");
		check($"KeepLastItemInView goes to the last item ({mode})", Is(4, "C", "4"));
		carousel.Position = 0;
		check($"Position goes back ({mode})", Is(0, "New", "0", "New"));
		items.Add("F");
		check($"KeepLastItemInView goes to an added last item ({mode})", Is(5, "F", "5", "F"));

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}
}
