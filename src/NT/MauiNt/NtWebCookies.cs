// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Net;
using MauiNt.Platform.Web;

namespace MauiNt;

/// <summary>
/// Keeps WebView.Cookies and the web engine's cookies the same, both ways: what the application changed goes to the engine before a page is
/// asked for (<see cref="SendAsync"/>), what the page's site changed comes into the container when the page is there (<see cref="ReceiveAsync"/>).
/// The value both had last tells who changed a cookie. So a site's own cookies are left alone, and an engine's cookie is deleted only when it
/// was in the container and the application took it out. UI thread.
/// </summary>
internal sealed class NtWebCookies(IPlatformWebContext context, CookieContainer jar)
{
	/// <summary>A cookie: its domain without the leading dot, its path and its name.</summary>
	readonly record struct Key(string Domain, string Path, string Name)
	{
		internal static Key Of(string domain, string path, string name)
			=> new(domain.TrimStart('.').ToLowerInvariant(), path.Length == 0 ? "/" : path, name);
	}

	/// <summary>What both sides had last. <paramref name="Sent"/> is the engine's cookie; <paramref name="Seen"/>, whether the engine has shown that it has it.</summary>
	readonly record struct Shared(PlatformWebCookie Sent, bool Seen);

	readonly Dictionary<Key, Shared> _shared = new();
	Task _last = Task.CompletedTask;

	internal CookieContainer Jar => jar;

	/// <summary>
	/// Gives the engine the cookies that the application added, changed or took out, of every site: a page can load from others, and be
	/// redirected to them. Completes at once when the engine takes them at once.
	/// </summary>
	internal Task SendAsync() => Next(Send);

	/// <summary>Takes over what the site of <paramref name="url"/> set, changed or deleted, unless the application changed the same cookie.</summary>
	internal Task ReceiveAsync(string url)
		=> Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? Next(() => Receive(uri)) : Task.CompletedTask;

	// One after the other: each builds on what the last one left.
	Task Next(Func<Task> step)
	{
		return _last = _last.IsCompleted ? Guard(step) : After(_last);

		async Task After(Task last)
		{
			await last.ConfigureAwait(true);
			await Guard(step).ConfigureAwait(true);
		}
	}

	static async Task Guard(Func<Task> step)
	{
		try
		{
			await step().ConfigureAwait(true);
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			// The page still loads, with the cookies that the engine has.
			Console.Error.WriteLine($"MAUI NT: WebView.Cookies: {ex.Message}");
		}
	}

	async Task Send()
	{
		var there = new HashSet<Key>();
		// (a copy: the engine may answer later, and the application may change the container meanwhile)
		foreach (var cookie in jar.GetAllCookies().ToArray())
		{
			if (cookie.Expired || cookie.Domain.Length == 0)
				continue;
			var key = Key.Of(cookie.Domain, cookie.Path, cookie.Name);
			there.Add(key);
			var sent = _shared.TryGetValue(key, out var shared) ? shared.Sent : null;
			if (sent is not null && sent.Value == cookie.Value)
				continue;
			var wanted = new PlatformWebCookie
			{
				Name = cookie.Name,
				Value = cookie.Value,
				// (the engine's own, when it has the cookie: it would be another one with a different domain)
				Domain = sent?.Domain ?? cookie.Domain,
				Path = key.Path,
				Expires = cookie.Expires == DateTime.MinValue ? null : cookie.Expires.ToUniversalTime(),
				HttpOnly = cookie.HttpOnly,
				Secure = cookie.Secure,
				SameSite = sent?.SameSite ?? 1,
			};
			_shared[key] = new Shared(wanted, shared.Seen);
			await context.SetCookieAsync(wanted).ConfigureAwait(true);
		}
		foreach (var (key, shared) in _shared.Where(s => !there.Contains(s.Key)).ToArray())
		{
			_shared.Remove(key);
			await context.DeleteCookieAsync(shared.Sent).ConfigureAwait(true);
		}
	}

	async Task Receive(Uri uri)
	{
		var theirs = await context.GetCookiesAsync(uri.AbsoluteUri).ConfigureAwait(true);
		var ours = jar.GetAllCookies().Where(c => !c.Expired).ToLookup(c => Key.Of(c.Domain, c.Path, c.Name));
		var forPage = jar.GetCookies(uri).ToArray();
		var found = new HashSet<Key>();
		foreach (var cookie in theirs)
		{
			// (some engines give those of hosts whose name only ends alike, too)
			if (!AppliesTo(uri, cookie.Domain))
				continue;
			var key = Key.Of(cookie.Domain, cookie.Path, cookie.Name);
			// Android tells names and values only: the cookie is the one that the container sends to this page by that name.
			if (!context.KnowsCookieOrigins && forPage.FirstOrDefault(c => c.Name == cookie.Name) is { } named)
				key = Key.Of(named.Domain, named.Path, named.Name);
			if (!found.Add(key))
				continue;
			var known = _shared.TryGetValue(key, out var shared);
			if (ours[key].FirstOrDefault() is not { } mine)
			{
				// (one that both had is gone from the container: the application took it out, and the next page tells the engine)
				if (!known && Add(uri, cookie))
					_shared[key] = new Shared(cookie, true);
			}
			else if (!known)
			{
				// Added since the last page: the application's value counts, unless both are the same.
				if (mine.Value == cookie.Value)
					_shared[key] = new Shared(cookie, true);
			}
			else if (mine.Value == shared.Sent.Value)
			{
				if (mine.Value != cookie.Value)
					mine.Value = cookie.Value;
				if (context.KnowsCookieOrigins)
				{
					mine.Expires = cookie.Expires ?? DateTime.MinValue;
					_shared[key] = new Shared(cookie, true);
				}
				else
				{
					shared.Sent.Value = cookie.Value;
					_shared[key] = shared with { Seen = true };
				}
			}
			else
			{
				_shared[key] = shared with { Seen = true };
			}
		}
		// The site deleted it, as a sign-out does. (Not one that the engine never had: it may refuse a cookie, or not tell.)
		foreach (var mine in forPage)
		{
			var key = Key.Of(mine.Domain, mine.Path, mine.Name);
			if (!found.Contains(key) && _shared.TryGetValue(key, out var shared) && shared.Seen && mine.Value == shared.Sent.Value)
			{
				mine.Expired = true;
				_shared.Remove(key);
			}
		}
	}

	/// <summary>Adds a site's cookie to the container; false when the container doesn't take it.</summary>
	bool Add(Uri uri, PlatformWebCookie cookie)
	{
		// A full container would drop another cookie for it, which would then look as if the application had taken that one out.
		if (jar.Count >= jar.Capacity || jar.GetAllCookies().Count(c => Key.Of(c.Domain, "/", "").Domain == Key.Of(cookie.Domain, "/", "").Domain) >= jar.PerDomainCapacity)
			return false;
		try
		{
			var added = new Cookie(cookie.Name, cookie.Value, cookie.Path.Length == 0 ? "/" : cookie.Path) { HttpOnly = cookie.HttpOnly, Secure = cookie.Secure };
			if (cookie.Expires is { } expires)
				added.Expires = expires;
			// (without a domain it is the page's host's alone)
			if (cookie.Domain.StartsWith('.'))
				added.Domain = cookie.Domain;
			jar.Add(uri, added);
			return true;
		}
		catch (CookieException)
		{
			// Engines allow names and values that .NET doesn't: the site's cookie works, the application just doesn't see it.
			return false;
		}
	}

	static bool AppliesTo(Uri uri, string domain)
	{
		var name = domain.TrimStart('.');
		return name.Length > 0 && uri.Host.EndsWith(name, StringComparison.OrdinalIgnoreCase)
			&& (uri.Host.Length == name.Length || uri.Host[uri.Host.Length - name.Length - 1] == '.');
	}
}
