// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>A CollectionView with IsGrouped shows the items of a source without groups (dotnet/maui#28826).</summary>
static class FlatGroupChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var list = new CollectionView
		{
			IsGrouped = true,
			ItemsSource = new[] { 1, 2, 3 },
			ItemTemplate = CreateTemplate("item "),
			GroupHeaderTemplate = CreateTemplate("group "),
		};
		var window = app.Show(new ContentPage { Content = list });
		app.DoEvents();
		check("IsGrouped with a flat source shows its items", Texts(list).SequenceEqual(["item 1", "item 2", "item 3"]));

		var groups = new[] { new[] { "D", "E" } };
		list.ItemsSource = groups;
		app.Screenshot(window); // lays out the changed list
		var texts = Texts(list);
		check("a grouped source shows its groups", texts.Contains("group " + groups[0]) && texts.Contains("item D") && texts.Contains("item E"));

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static DataTemplate CreateTemplate(string prefix) => new(() =>
	{
		var label = new Label { HeightRequest = 40 };
		label.SetBinding(Label.TextProperty, new Binding(".", stringFormat: prefix + "{0}"));
		return label;
	});

	static string[] Texts(CollectionView list) =>
		[.. list.GetVisualTreeDescendants().OfType<Label>().Select(l => l.Text).Order(StringComparer.Ordinal)];
}
