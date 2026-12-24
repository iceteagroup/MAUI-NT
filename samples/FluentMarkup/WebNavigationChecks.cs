// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform.Web;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>
/// A WebView's navigation (part of <c>--headless-test</c>): its events, calling a page off, the history, the user agent and the base address.
/// </summary>
static class WebNavigationChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var log = new List<string>();
		string? refused = null;
		var web = new WebView { UserAgent = "Checks/1.0", Source = new HtmlWebViewSource { Html = "<!doctype html><html><head><title>1</title></head><body><img src='a.png'></body></html>", BaseUrl = "https://example.com/files/" } };
		web.Navigating += (_, e) =>
		{
			log.Add($"{e.NavigationEvent}?");
			e.Cancel = refused is not null && e.Url.StartsWith(refused, StringComparison.Ordinal);
		};
		web.Navigated += (_, e) => log.Add($"{e.NavigationEvent}:{e.Result}:{e.Url}");
		app.Show(new ContentPage { Content = web });
		var engine = PlatformWeb.Current as HeadlessWebEngine;
		check("the headless web engine shows the page", engine?.Views.Count > 0);
		if (engine?.Views is not { Count: > 0 } views)
			return;
		var native = views[^1];
		app.WaitUntil(() => log.Count == 2);
		check("WebView raises Navigating and Navigated for its page", log[0] == "NewPage?" && log[1].StartsWith("NewPage:Success:", StringComparison.Ordinal));
		check("WebView.UserAgent reaches the engine", native.UserAgent == "Checks/1.0");
		check("HtmlWebViewSource.BaseUrl becomes the page's base", native.Document.Contains("<head><base href=\"https://example.com/files/\"><title>", StringComparison.Ordinal));
		check("WebView can't go back from its first page", !web.CanGoBack && !web.CanGoForward);

		web.Source = new HtmlWebViewSource { Html = "<p>2</p>", BaseUrl = "https://example.com/" };
		app.WaitUntil(() => web.CanGoBack);
		check("a page without a head gets its base too", native.Document == "<base href=\"https://example.com/\"><p>2</p>");
		log.Clear();
		web.GoBack();
		app.WaitUntil(() => log.Count == 2 && web.CanGoForward);
		check("WebView.GoBack is a Back navigation", log[0] == "Back?" && log[1].StartsWith("Back:Success", StringComparison.Ordinal) && !web.CanGoBack);
		log.Clear();
		web.Reload();
		app.WaitUntil(() => log.Count == 2);
		check("WebView.Reload is a Refresh navigation", log[0] == "Refresh?" && log[1].StartsWith("Refresh:Success", StringComparison.Ordinal));

		log.Clear();
		web.Source = "https://example.com/unreachable";
		app.WaitUntil(() => log.Count == 2);
		check("WebView reports a page that fails", log[1] == "NewPage:Failure:https://example.com/unreachable");
		log.Clear();
		refused = "https://example.com/refused";
		var shown = native.Source;
		web.Source = refused;
		app.WaitUntil(() => log.Count == 2);
		check("WebNavigatingEventArgs.Cancel keeps the page", log[1] == $"NewPage:Cancel:{refused}" && native.Source == shown);
	}
}
