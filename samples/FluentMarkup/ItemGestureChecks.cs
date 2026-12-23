// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>A click selects a CollectionView's item also when its content has gesture recognizers (dotnet/maui#28449).</summary>
static class ItemGestureChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var taps = 0;
		TapGestureRecognizer Tap(ButtonsMask buttons = ButtonsMask.Primary)
		{
			var tap = new TapGestureRecognizer { Buttons = buttons };
			tap.Tapped += (_, _) => taps++;
			return tap;
		}

		foreach (var (name, create) in new (string, Func<GestureRecognizer>)[]
		{
			("tap", () => Tap()),
			("secondary tap", () => Tap(ButtonsMask.Secondary)),
			("pan", () => new PanGestureRecognizer()),
			("swipe", () => new SwipeGestureRecognizer { Direction = SwipeDirection.Left }),
			("pinch", () => new PinchGestureRecognizer()),
			("drag", () => new DragGestureRecognizer()),
			("pointer", () => new PointerGestureRecognizer()),
			("drop", () => new DropGestureRecognizer()),
		})
		{
			taps = 0;
			var list = CreateList(SelectionMode.Single, create);
			var window = Show(app, list);
			app.Click(Item(list, "B"));
			app.DoEvents();
			check($"a click selects an item with a {name} gesture", (string?)list.SelectedItem == "B" && taps == (name == "tap" ? 1 : 0));
			Close(app, window);
		}

		// Each click counts once
		var multiple = CreateList(SelectionMode.Multiple, () => Tap());
		var shown = Show(app, multiple);
		app.Click(Item(multiple, "A"));
		app.Click(Item(multiple, "C"));
		app.DoEvents();
		var both = multiple.SelectedItems.Cast<string>().SequenceEqual(["A", "C"]);
		app.Click(Item(multiple, "A"));
		app.DoEvents();
		check("clicks on items with a gesture add and remove them", both && multiple.SelectedItems.Cast<string>().SequenceEqual(["C"]));
		Close(app, shown);

		taps = 0;
		var none = CreateList(SelectionMode.None, () => Tap());
		shown = Show(app, none);
		app.Click(Item(none, "B"));
		app.DoEvents();
		check("an item's gesture selects nothing in a list without selection", taps == 1 && none.SelectedItem is null);
		Close(app, shown);

		var source = new ObservableCollection<string> { "A", "B", "C" };
		var removing = CreateList(SelectionMode.Single, () =>
		{
			var tap = new TapGestureRecognizer();
			tap.Tapped += (_, _) => source.Remove("B");
			return tap;
		});
		removing.ItemsSource = source;
		shown = Show(app, removing);
		app.Click(Item(removing, "B"));
		app.DoEvents();
		check("a tap can remove its item", source.SequenceEqual(["A", "C"]));
		Close(app, shown);
	}

	static CollectionView CreateList(SelectionMode mode, Func<GestureRecognizer> gesture) => new()
	{
		ItemsSource = new[] { "A", "B", "C" },
		SelectionMode = mode,
		ItemTemplate = new DataTemplate(() =>
		{
			var label = new Label { HeightRequest = 40 };
			label.SetBinding(Label.TextProperty, ".");
			label.GestureRecognizers.Add(gesture());
			return new Grid { Children = { label } };
		}),
	};

	static Label Item(CollectionView list, string text) =>
		list.GetVisualTreeDescendants().OfType<Label>().Single(l => l.Text == text);

	static Window Show(HeadlessApp app, View content)
	{
		var window = app.Show(new ContentPage { Content = content });
		app.DoEvents();
		return window;
	}

	static void Close(HeadlessApp app, Window window)
	{
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}
}
