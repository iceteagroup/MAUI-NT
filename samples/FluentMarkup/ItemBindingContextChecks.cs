// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>An item template's root can bind its own BindingContext to a property of the item (dotnet/maui#9131).</summary>
static class ItemBindingContextChecks
{
	internal sealed record Person(string Name);

	internal sealed record Team(Person Leader);

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var list = new CollectionView
		{
			ItemsSource = new[] { new Team(new Person("Alice")), new Team(new Person("Bob")) },
			ItemTemplate = new DataTemplate(() =>
			{
				var name = new Label { HeightRequest = 40 };
				name.SetBinding(Label.TextProperty, static (Person p) => p.Name);
				var view = new ContentView { Content = name };
				view.SetBinding(BindableObject.BindingContextProperty, static (Team t) => t.Leader);
				return view;
			}),
		};
		var page = new ContentPage { Content = list };
		var window = app.Show(page);
		app.DoEvents();
		check("a template's root binds its BindingContext to the item", Names(list).SequenceEqual(["Alice", "Bob"]));

		page.BindingContext = "another page context";
		app.DoEvents();
		check("a change of the page's BindingContext leaves the items theirs", Names(list).SequenceEqual(["Alice", "Bob"]));

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static IEnumerable<string> Names(CollectionView list) => list.GetVisualTreeDescendants().OfType<Label>().Select(l => l.Text);
}
