// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>Shell.SearchHandler: the search box, its suggestions, icons and visibility (dotnet/maui#28619, dotnet/maui#35085).</summary>
static class ShellSearchChecks
{
	sealed class Animals : SearchHandler
	{
		public List<string> Log { get; } = [];
		public ObservableCollection<string> Found { get; } = [];

		protected override void OnQueryChanged(string oldValue, string newValue)
		{
			Log.Add($"query {newValue}");
			Found.Clear();
			foreach (var name in new[] { "Bear", "Beaver", "Cat" }.Where(n => !string.IsNullOrEmpty(newValue) && n.StartsWith(newValue, StringComparison.OrdinalIgnoreCase)))
				Found.Add(name);
		}

		protected override void OnItemSelected(object item) => Log.Add($"selected {item}");
		protected override void OnQueryConfirmed() => Log.Add("confirmed");
		protected override void OnClearPlaceholderClicked() => Log.Add("placeholder");
		protected override void OnFocused() => Log.Add("focused");
		protected override void OnUnfocus() => Log.Add("unfocused");
	}

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var search = new Animals { Placeholder = "Find an animal", ShowsResults = true };
		search.ItemsSource = search.Found;
		var page = new ContentPage { Title = "Animals", Content = new Label { Text = "Page" } };
		var plain = new ContentPage { Title = "Plain" };
		var first = new ShellContent { Title = "Animals", Content = page };
		var second = new ShellContent { Title = "Plain", Content = plain };
		var shell = new Shell { Items = { new TabBar { Items = { first, second } } } };
		Shell.SetSearchHandler(page, search);
		var window = app.Show(shell);
		app.Screenshot(window);
		var view = ((ShellHandler)shell.Handler!).PlatformView;
		var row = view.SearchRow;
		var box = row.TextBox;
		var root = view.Root!;

		void Update()
		{
			app.DoEvents();
			app.Screenshot(window);
		}
		void Click(MgView target, Point? at = null)
		{
			var bounds = target.BoundsInRoot();
			var point = at ?? bounds.Center;
			root.OnPointerPressed(1, point, MgPointerDevice.Mouse, MgPointerButtons.Primary, MgKeyModifiers.None);
			root.OnPointerReleased(1, point, MgPointerDevice.Mouse, MgPointerButtons.Primary, MgKeyModifiers.None);
			Update();
		}
		void Type(string text)
		{
			root.OnTextInput(text);
			Update();
		}
		void Key(string key)
		{
			root.OnKeyDown(key, MgKeyModifiers.None);
			Update();
		}
		bool Logged(params string[] expected)
		{
			var ok = search.Log.SequenceEqual(expected);
			if (!ok)
				Console.WriteLine($"  logged: {string.Join(", ", search.Log)}");
			search.Log.Clear();
			return ok;
		}

		check("a SearchHandler shows a search box above the page", row.IsVisible && box.Placeholder == "Find an animal"
			&& row.BoundsInRoot().Top >= view.Bar.BoundsInRoot().Bottom && view.PageHost.BoundsInRoot().Top >= row.BoundsInRoot().Bottom);

		Click(box);
		check("a click focuses the search box", box.IsFocused && search.IsFocused && Logged("focused"));
		Type("be");
		var results = view.SearchResults;
		check("typing changes Query and shows the suggestions", search.Query == "be" && Logged("query be") && results.IsVisible
			&& results.Height is > 60 and < 200 && Texts(results).SequenceEqual(["Bear", "Beaver"]));
		check("the suggestions are over the page, below the box", results.BoundsInRoot().Top >= box.BoundsInRoot().Bottom);
		Type("av");
		check("the suggestions follow the query", Texts(results).SequenceEqual(["Beaver"]));
		search.Log.Clear();
		Click(results);
		check("a click on a suggestion picks it, and clears the text", Equals(search.SelectedItem, "Beaver") && string.IsNullOrEmpty(search.Query)
			&& box.Text == "" && !results.IsVisible && !search.IsFocused && Logged("unfocused", "query ", "selected Beaver", "confirmed"));

		check("Focus focuses the search box", search.Focus() && box.IsFocused);
		Type("b");
		search.Log.Clear();
		Key("ArrowDown");
		Key("ArrowDown");
		Key("ArrowUp");
		check("the arrow keys choose a suggestion without picking it", results.IsVisible && box.IsFocused && Logged());
		Key("Enter");
		check("Enter picks the chosen suggestion", Logged("unfocused", "query ", "selected Bear", "confirmed"));

		search.Focus();
		Type("b");
		search.Log.Clear();
		Key("Enter");
		check("Enter confirms the query", Logged("confirmed") && search.Query == "b" && !results.IsVisible);
		Type("e");
		check("typing shows the suggestions again", results.IsVisible);
		Key("Escape");
		check("Escape closes the suggestions", !results.IsVisible && search.Query == "be");
		Click(row.ClearButton);
		check("the clear button clears the query", string.IsNullOrEmpty(search.Query) && box.Text == "" && !row.ClearButton.IsVisible && box.IsFocused);
		search.ShowsResults = false;
		Type("b");
		check("ShowsResults turns the suggestions off", !results.IsVisible && search.Query == "b");
		search.Unfocus();
		check("Unfocus takes the focus", !box.IsFocused && !search.IsFocused);

		search.Query = "code";
		Update();
		check("a Query set in code is shown", box.Text == "code");
		search.Query = "";
		static ImageSource Icon() => ImageSource.FromStream(() => new MemoryStream("<svg xmlns='http://www.w3.org/2000/svg' width='22' height='22'><rect width='22' height='22'/></svg>"u8.ToArray()));
		search.QueryIcon = Icon();
		search.ClearIcon = Icon();
		search.ClearPlaceholderIcon = Icon();
		search.ClearPlaceholderEnabled = true;
		app.WaitUntil(() => row.QueryIcon is not null && row.ClearButton.Image is not null && row.PlaceholderButton.Image is not null);
		Update();
		search.Log.Clear();
		Click(row.PlaceholderButton);
		check("the search box shows its icons, and its placeholder button works", Logged("placeholder"));

		search.HorizontalTextAlignment = TextAlignment.End;
		search.TextColor = Colors.Red;
		search.BackgroundColor = Colors.Yellow;
		search.CancelButtonColor = Colors.Green;
		search.IsSearchEnabled = false;
		Update();
		check("the search box has the handler's look", box.HorizontalTextAlignment == TextAlignment.End && box.TextColor == Colors.Red
			&& row.BoxColor == Colors.Yellow && row.ClearButton.Color == Colors.Green && !box.IsEnabled);
		check("a disabled search box takes no focus", !search.Focus());
		search.IsSearchEnabled = true;

		search.ShowsResults = true;
		search.ItemTemplate = new DataTemplate(() =>
		{
			var label = new Label { HeightRequest = 40 };
			label.SetBinding(Label.TextProperty, static (string name) => name, stringFormat: "* {0}");
			return label;
		});
		search.Focus();
		Type("b");
		check("the suggestions use the ItemTemplate", Texts(results).SequenceEqual(["* Bear", "* Beaver"]));
		Click(view.PageHost, new Point(400, 500));
		check("a click on the page closes the suggestions", !results.IsVisible && !search.IsFocused);
		search.Query = "";

		search.SearchBoxVisibility = SearchBoxVisibility.Collapsible;
		Update();
		var button = view.Bar.SearchButton;
		check("a collapsible search box is a button", !row.IsVisible && button.IsVisible);
		Click(button);
		check("the button opens the search box", row.IsVisible && box.IsFocused && !button.IsVisible);
		Key("Escape");
		check("Escape collapses it", !row.IsVisible && button.IsVisible && !search.IsFocused);
		search.SearchBoxVisibility = SearchBoxVisibility.Hidden;
		Update();
		check("a hidden search box isn't shown", !row.IsVisible && !button.IsVisible && !search.Focus());
		search.SearchBoxVisibility = SearchBoxVisibility.Expanded;

		search.Focus();
		((TabBar)shell.Items[0]).CurrentItem = shell.Items[0].Items[1];
		Update();
		check("a page without a SearchHandler has no search box", shell.CurrentPage == plain && !row.IsVisible && !search.IsFocused);
		Shell.SetSearchHandler(shell, new SearchHandler { Placeholder = "Everywhere" });
		Update();
		check("the Shell's SearchHandler serves its pages", row.IsVisible && box.Placeholder == "Everywhere");
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static IEnumerable<string> Texts(MgView results)
	{
		foreach (var child in results.Children)
		{
			if (child is MgLabelView { VirtualView: Label label } && child.IsVisible)
				yield return label.FormattedText?.ToString() ?? label.Text;
			foreach (var text in Texts(child))
				yield return text;
		}
	}
}
