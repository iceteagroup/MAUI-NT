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
	}
}
