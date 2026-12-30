// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Net;
using MauiNt.Platform.Web;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>
/// WebView.Cookies (part of <c>--headless-test</c>): the application's cookies reach the site with the first request, the site's come into the
/// container, and neither side loses its own (dotnet/maui#42495, dotnet/maui#42497, dotnet/maui#42499).
/// </summary>
static class WebCookieChecks
{
	const string Host = "shop.example.com";

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		if (PlatformWeb.Current is not HeadlessWebEngine engine)
			return;
		var site = new CookieSite();
		engine.Site = (uri, context) =>
		{
			var address = new Uri(uri);
			// (the test's engine has no paths and no Secure: the site gets what the engine has for its host)
			var sent = context.GetCookiesAsync(uri).Result.ToDictionary(c => c.Name, c => c.Value);
			foreach (var (name, value) in site.Answer(address.AbsolutePath, sent))
			{
				var cookie = new PlatformWebCookie { Name = name, Value = value ?? "", Domain = address.Host, HttpOnly = name == "session" };
				if (value is null)
					context.DeleteCookieAsync(cookie);
				else
					context.SetCookieAsync(cookie);
			}
			return $"<title>{address.AbsolutePath}</title>";
		};
		try
		{
			Scenario(app, check, site, $"https://{Host}", Host, (_, url) => engine.Views[^1].Navigate(url));

			// A container that is full takes no more, and the site keeps the cookies that didn't fit.
			var small = new CookieContainer(300, 2, CookieContainer.DefaultCookieLengthLimit);
			small.Add(new Cookie("app", "1", "/", "small.example.com"));
			var web = new WebView { Cookies = small };
			app.Show(new ContentPage { Content = web });
			Load(app, web, "https://small.example.com/login");
			Load(app, web, "https://small.example.com/many");
			Load(app, web, "https://small.example.com/home");
			check("a full CookieContainer costs the site no cookie", site.Sent.Keys.Order().SequenceEqual(["app", "many1", "many2", "many3", "session"]) && small.Count == 2);

			web.Cookies = null!;
			small.Add(new Cookie("late", "1", "/", "small.example.com"));
			Load(app, web, "https://small.example.com/home");
			check("a container that was taken off is left alone", !site.Sent.ContainsKey("late") && site.Sent.ContainsKey("session"));
		}
		finally
		{
			engine.Site = null;
		}
	}

	/// <summary>The checks for any engine; <paramref name="follow"/> opens an address as a link on the page does.</summary>
	internal static void Scenario(HeadlessApp app, Action<string, bool> check, CookieSite site, string root, string host, Action<WebView, string> follow)
	{
		var jar = new CookieContainer();
		jar.Add(new Cookie("app", "maui", "/", host));
		string? InJar(string name) => jar.GetCookies(new Uri(root))[name]?.Value;
		bool Sent(string name, string? value) => site.Sent.GetValueOrDefault(name) == value;
		void Follow(WebView view, string path)
		{
			var done = Loaded(view);
			follow(view, root + path);
			app.WaitUntil(done);
		}

		var web = new WebView { Cookies = jar, Source = root + "/first" };
		var first = Loaded(web);
		app.Show(new ContentPage { Content = web });
		app.WaitUntil(first);
		check("WebView.Cookies go with the first request", Sent("app", "maui"));

		string? whenNavigated = null;
		web.Navigated += (_, _) => whenNavigated = InJar("session");
		Follow(web, "/login");
		check("a site's cookie is in WebView.Cookies when Navigated is raised", whenNavigated == "s1" && InJar("session") == "s1");
		Follow(web, "/home");
		check("a site keeps its own cookie", Sent("session", "s1") && Sent("app", "maui"));

		Follow(web, "/renew");
		Follow(web, "/home");
		check("a site can change its cookie", Sent("session", "s2") && InJar("session") == "s2");

		jar.Add(new Cookie("late", "1", "/", host));
		Follow(web, "/home");
		check("a cookie added after a page loaded goes with the next link", Sent("late", "1") && InJar("late") == "1");
		jar.GetCookies(new Uri(root))["late"]!.Value = "2";
		Follow(web, "/home");
		check("a changed cookie goes with the next link", Sent("late", "2") && InJar("late") == "2");
		jar.GetCookies(new Uri(root))["late"]!.Expired = true;
		Follow(web, "/home");
		check("a cookie taken out of WebView.Cookies is gone from the site", Sent("late", null) && InJar("late") is null && Sent("session", "s2"));

		jar.Add(new Cookie("reload", "1", "/", host));
		var reloaded = Loaded(web);
		web.Reload();
		app.WaitUntil(reloaded);
		check("a cookie added before Reload goes with it", Sent("reload", "1"));

		web.Navigating += AddWhenNavigating;
		Follow(web, "/home");
		web.Navigating -= AddWhenNavigating;
		check("a cookie added by a Navigating handler goes with that request", Sent("navigating", "1"));

		Follow(web, "/logout");
		check("a cookie that the site deletes leaves WebView.Cookies", InJar("session") is null && InJar("app") == "maui");
		Follow(web, "/home");
		check("a cookie that the site deleted stays deleted", Sent("session", null) && Sent("app", "maui"));

		Follow(web, "/login");
		jar.GetCookies(new Uri(root))["session"]!.Expired = true;
		Follow(web, "/home");
		check("the application can sign out by taking the site's cookie out", Sent("session", null));

		// An empty container, as in the reports: it must not sign the user out.
		var empty = new CookieContainer();
		web.Cookies = empty;
		Follow(web, "/login");
		Follow(web, "/home");
		check("an empty CookieContainer keeps the site's sign-in", Sent("session", "s1") && empty.GetCookies(new Uri(root))["session"]?.Value == "s1");

		void AddWhenNavigating(object? sender, WebNavigatingEventArgs e) => jar.Add(new Cookie("navigating", "1", "/", host));
	}

	static void Load(HeadlessApp app, WebView web, string url)
	{
		var done = Loaded(web);
		web.Source = url;
		app.WaitUntil(done);
	}

	static Func<bool> Loaded(WebView web)
	{
		var done = false;
		web.Navigated += Done;
		return () => done;

		void Done(object? sender, WebNavigatedEventArgs e)
		{
			web.Navigated -= Done;
			done = true;
		}
	}
}

/// <summary>A site that signs in and out with a cookie, and remembers the cookies of the last request.</summary>
sealed class CookieSite
{
	public IReadOnlyDictionary<string, string> Sent { get; private set; } = new Dictionary<string, string>();

	/// <summary>The cookies that the page at <paramref name="path"/> sets, or deletes (null).</summary>
	public IEnumerable<(string Name, string? Value)> Answer(string path, IReadOnlyDictionary<string, string> sent)
	{
		Sent = sent;
		return path switch
		{
			"/login" => [("session", "s1")],
			"/renew" => [("session", "s2")],
			"/logout" => [("session", null)],
			"/many" => [("many1", "1"), ("many2", "2"), ("many3", "3")],
			_ => [],
		};
	}
}
