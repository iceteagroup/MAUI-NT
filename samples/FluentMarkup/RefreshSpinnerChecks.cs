// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>A RefreshView that is refreshing spins again after it was away, such as on another tab (dotnet/maui#27104).</summary>
static class RefreshSpinnerChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var refresh = new RefreshView { Content = new ScrollView { Content = new Label { Text = "Content" } }, IsRefreshing = true };
		var page = new ContentPage { Content = refresh };
		var window = app.Show(page);
		check("the spinner of a RefreshView turns", Turns(app, window));

		page.Content = new Label { Text = "Another tab" };
		app.Screenshot(window);
		app.DoEvents();
		page.Content = refresh;
		check("the spinner of a RefreshView shown again turns", Turns(app, window));

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static bool Turns(HeadlessApp app, Window window)
	{
		var before = app.Screenshot(window);
		try
		{
			app.WaitUntil(() => !app.Screenshot(window).SequenceEqual(before), TimeSpan.FromSeconds(2));
			// Also after the first frames, which layout and the start can change
			Thread.Sleep(50);
			before = app.Screenshot(window);
			app.WaitUntil(() => !app.Screenshot(window).SequenceEqual(before), TimeSpan.FromSeconds(2));
			return true;
		}
		catch (TimeoutException)
		{
			return false;
		}
	}
}
