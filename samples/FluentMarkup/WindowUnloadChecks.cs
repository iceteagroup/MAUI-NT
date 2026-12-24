// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>Closing a window unloads its page and disconnects the handlers (dotnet/maui#40928).</summary>
static class WindowUnloadChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var events = new List<string>();
		var label = new Label { Text = "Text" };
		var page = new ContentPage { Content = label };
		page.Loaded += (_, _) => events.Add("page loaded");
		page.Unloaded += (_, _) => events.Add("page unloaded");
		label.Unloaded += (_, _) => events.Add("label unloaded");
		var window = app.Show(page);
		app.DoEvents();
		var loaded = events.SequenceEqual(["page loaded"]);
		var modal = new ContentPage { Content = new Label { Text = "Modal" } };
		modal.Unloaded += (_, _) => events.Add("modal unloaded");
		page.Navigation.PushModalAsync(modal, false);
		app.DoEvents();

		Application.Current!.CloseWindow(window);
		app.DoEvents();
		check("closing a window unloads its pages once", loaded && events.Order().SequenceEqual(["label unloaded", "modal unloaded", "page loaded", "page unloaded"]));
		check("closing a window disconnects its pages", label.Handler?.PlatformView is null && modal.Handler?.PlatformView is null);
		label.Text = "Changed after closing";

		var again = app.Show(new ContentPage { Content = new Grid { Children = { new Label { Text = "Another window" } } } });
		check("another window opens afterwards", app.Windows.Contains(again));
		Application.Current!.CloseWindow(again);
		app.DoEvents();

		var picker = new Picker { ItemsSource = new[] { "One", "Two" } };
		var date = new DatePicker();
		check("a window with an open picker closes", Closes(app, new ContentPage { Content = new VerticalStackLayout { Children = { picker } } }, () => app.Click(picker), () => picker.IsOpen));
		check("a window with an open date picker closes", Closes(app, new ContentPage { Content = new VerticalStackLayout { Children = { date } } }, () => app.Click(date), () => date.IsOpen));

		var rows = 0;
		var shell = new Shell { FlyoutBehavior = FlyoutBehavior.Locked, Items = { new ShellContent { Title = "Home", Content = new ContentPage() } } };
		shell.ItemTemplate = new DataTemplate(() =>
		{
			rows++;
			return new Label { Text = "Item" };
		});
		check("a window with templated flyout items closes", Closes(app, shell, () => { }, () => rows == 1));
	}

	static bool Closes(HeadlessApp app, Page page, Action open, Func<bool> isOpen)
	{
		var window = app.Show(page);
		app.Screenshot(window);
		open();
		app.DoEvents();
		if (!isOpen())
			return false;
		try
		{
			Application.Current!.CloseWindow(window);
			app.DoEvents();
			return !app.Windows.Contains(window) && page.Handler is null;
		}
		catch (InvalidOperationException)
		{
			return false;
		}
	}
}
