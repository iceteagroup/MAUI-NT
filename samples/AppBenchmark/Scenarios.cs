// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using System.Reflection;
using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;

namespace AppBenchmark;

/// <summary>What is measured. <c>Prepare</c> builds the page and returns the step that is timed; without it the start of the app is.</summary>
sealed record Scenario(string Description, Func<HeadlessApp, Action<int>>? Prepare = null, int WarmUp = 15, int Repeats = 40);

/// <summary>A row of the lists.</summary>
sealed record Person(string Name, string City, string Initials)
{
	static readonly string[] s_names = ["Ada", "Bruno", "Chiara", "Dario", "Elena", "Farid", "Greta", "Hugo", "Ines", "Jonas"];
	static readonly string[] s_cities = ["Milan", "Oslo", "Lisbon", "Austin", "Kyoto", "Lagos", "Quito"];

	public static List<Person> Many(int count) =>
		[.. Enumerable.Range(0, count).Select(i => new Person($"{s_names[i % s_names.Length]} {i}", s_cities[i % s_cities.Length], s_names[i % s_names.Length][..2]))];
}

static class Scenarios
{
	const int Rows = 100_000;

	public static readonly Dictionary<string, Scenario> All = new()
	{
		["start"] = new("From Main to the first drawn window"),
		["list-open"] = new("A new window with a CollectionView of 100,000 items", OpenList, 5, 15),
		["list-scroll"] = new("CollectionView of 100,000 items: 200 units further, drawn", ScrollList),
		["list-jump"] = new("CollectionView of 100,000 items: ScrollTo a far item, drawn", JumpList),
		["list-first-jump"] = new("CollectionView of 100,000 items that was just opened: ScrollTo item 5,000, drawn", FirstJump, 1, 3),
		["list-add"] = new("CollectionView of 100,000 items: one item more at the end", AddToList, 10, 25),
		["navigate"] = new("NavigationPage: push a page of 40 controls and pop it, without animation", Navigate, 10, 25),
		["layout"] = new("1,000 labels in nested grids and stacks: a new width for all of them", LayOut, 10, 25),
		["binding"] = new("400 bound labels: a new binding context, laid out and drawn", Bind, 10, 25),
		["typing"] = new("An Entry in a form of 40 controls: one key", Type),
	};

	static DataTemplate RowTemplate() => new(() =>
	{
		var initials = new Label { WidthRequest = 36, VerticalOptions = LayoutOptions.Center };
		initials.SetBinding(Label.TextProperty, static (Person p) => p.Initials);
		var name = new Label { FontAttributes = FontAttributes.Bold };
		name.SetBinding(Label.TextProperty, static (Person p) => p.Name);
		var city = new Label { FontSize = 12 };
		city.SetBinding(Label.TextProperty, static (Person p) => p.City);
		var row = new Grid { Padding = 8, ColumnSpacing = 8, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
		row.Add(initials);
		row.Add(new VerticalStackLayout { Children = { name, city } }, 1);
		return row;
	});

	static CollectionView List() => new() { ItemsSource = Person.Many(Rows), ItemTemplate = RowTemplate() };

	static Action<int> OpenList(HeadlessApp app)
	{
		var people = Person.Many(Rows);
		return _ =>
		{
			var window = app.Show(new ContentPage { Content = new CollectionView { ItemsSource = people, ItemTemplate = RowTemplate() } });
			app.Application.CloseWindow(window);
			app.DoEvents();
		};
	}

	static Action<int> ScrollList(HeadlessApp app)
	{
		var list = List();
		app.Show(new ContentPage { Content = list });
		var window = BenchmarkWindow.Newest;
		return _ =>
		{
			window.Wheel(100, 100, -2);
			window.Draw(app);
		};
	}

	static Action<int> JumpList(HeadlessApp app)
	{
		var list = List();
		app.Show(new ContentPage { Content = list });
		var window = BenchmarkWindow.Newest;
		return i =>
		{
			list.ScrollTo((i * 7919 + 500) % Rows, position: ScrollToPosition.Start, animate: false);
			window.Draw(app);
		};
	}

	// Only the first jump in a list meets rows that it never measured, so each step has a list of its own, opened before.
	static Action<int> FirstJump(HeadlessApp app)
	{
		var lists = new Queue<(CollectionView List, BenchmarkWindow Window)>();
		for (var i = 0; i < 5; i++)
		{
			var list = List();
			app.Show(new ContentPage { Content = list });
			lists.Enqueue((list, BenchmarkWindow.Newest));
		}

		return _ =>
		{
			var (list, window) = lists.Dequeue();
			list.ScrollTo(5000, position: ScrollToPosition.Start, animate: false);
			window.Draw(app);
		};
	}

	static Action<int> AddToList(HeadlessApp app)
	{
		var people = new ObservableCollection<Person>(Person.Many(Rows));
		app.Show(new ContentPage { Content = new CollectionView { ItemsSource = people, ItemTemplate = RowTemplate() } });
		var window = BenchmarkWindow.Newest;
		return i =>
		{
			people.Add(new Person($"New {i}", "Rome", "Ne"));
			window.Draw(app, changes: false);
		};
	}

	static VerticalStackLayout Form(int rows)
	{
		var form = new VerticalStackLayout { Padding = 16, Spacing = 6 };
		for (var i = 0; i < rows; i++)
		{
			View field = (i % 4) switch
			{
				0 => new Entry { Text = $"Value {i}" },
				1 => new CheckBox { IsChecked = i % 8 == 1 },
				2 => new Button { Text = $"Choose {i}" },
				_ => new Picker { ItemsSource = new[] { "One", "Two", "Three" }, SelectedIndex = 1 },
			};
			form.Add(new HorizontalStackLayout { Spacing = 8, Children = { new Label { Text = $"Field {i}", WidthRequest = 80 }, field } });
		}

		return form;
	}

	static Action<int> Navigate(HeadlessApp app)
	{
		var pages = new NavigationPage(new ContentPage { Title = "First", Content = new Label { Text = "First" } });
		app.Show(pages);
		var window = BenchmarkWindow.Newest;
		return _ =>
		{
			Wait(app, pages.PushAsync(new ContentPage { Title = "Second", Content = new ScrollView { Content = Form(20) } }, false));
			window.Draw(app);
			Wait(app, pages.PopAsync(false));
			window.Draw(app);
		};
	}

	static void Wait(HeadlessApp app, Task task)
	{
		if (!task.IsCompleted)
			app.WaitUntil(() => task.IsCompleted);
		task.GetAwaiter().GetResult();
	}

	static Action<int> LayOut(HeadlessApp app)
	{
		var root = new VerticalStackLayout { HorizontalOptions = LayoutOptions.Start, WidthRequest = 700 };
		for (var r = 0; r < 100; r++)
		{
			var grid = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(new GridLength(2, GridUnitType.Star))] };
			for (var c = 0; c < 3; c++)
			{
				var stack = new VerticalStackLayout();
				for (var i = 0; i < (c == 0 ? 4 : 3); i++)
					stack.Add(new Label { Text = $"Row {r}, column {c}, label {i} with some words to wrap" });
				grid.Add(stack, c);
			}

			root.Add(grid);
		}

		app.Show(new ContentPage { Content = new ScrollView { Content = root } });
		var window = BenchmarkWindow.Newest;
		return i =>
		{
			root.WidthRequest = 500 + (i * 37 % 200);
			window.Draw(app);
		};
	}

	static Action<int> Bind(HeadlessApp app)
	{
		var root = new Grid();
		for (var c = 0; c < 10; c++)
			root.ColumnDefinitions.Add(new(GridLength.Star));
		for (var i = 0; i < 400; i++)
		{
			if (i % 10 == 0)
				root.RowDefinitions.Add(new(GridLength.Auto));
			var label = new Label { LineBreakMode = LineBreakMode.TailTruncation };
			label.SetBinding(Label.TextProperty, static (Person p) => p.Name);
			root.Add(label, i % 10, i / 10);
		}

		var people = Person.Many(100);
		app.Show(new ContentPage { Content = root });
		var window = BenchmarkWindow.Newest;
		return i =>
		{
			root.BindingContext = people[i % people.Count];
			window.Draw(app);
		};
	}

	static Action<int> Type(HeadlessApp app)
	{
		var form = Form(20);
		var entry = new Entry();
		form.Insert(0, entry);
		app.Show(new ContentPage { Content = new ScrollView { Content = form } });
		var window = BenchmarkWindow.Newest;
		entry.Focus();
		app.DoEvents();
		return i =>
		{
			if (i % 20 == 0)
				entry.Text = "";
			window.Type("e");
			window.Draw(app);
		};
	}
}

/// <summary>A window on the headless platform, as the user's input and the display see it.</summary>
sealed class BenchmarkWindow(HeadlessWindow window)
{
	// The platform asks its client for a frame as in a live resize, so that no step waits for the display's next refresh.
	static readonly FieldInfo s_client = typeof(HeadlessWindow).GetField("_client", BindingFlags.Instance | BindingFlags.NonPublic)!;

	readonly IPlatformWindowClient _client = (IPlatformWindowClient)s_client.GetValue(window)!;

	public static BenchmarkWindow Newest => new(((HeadlessPlatform)PlatformServices.Current).HeadlessWindows.Windows.Last(w => w.IsVisible));

	public void Wheel(double x, double y, double notches) => window.Wheel(x, y, notches);

	public void Type(string text) => window.Type(text);

	/// <summary>Runs what is posted, lays out and draws. A step that changed nothing on the screen measures nothing, so it fails, unless <paramref name="changes"/> is false.</summary>
	public void Draw(HeadlessApp app, bool changes = true)
	{
		var frames = window.FrameCount;
		app.DoEvents();
		_client.RenderNow();
		if (changes && window.FrameCount == frames)
			throw new InvalidOperationException("The step changed nothing in the window.");
	}
}
