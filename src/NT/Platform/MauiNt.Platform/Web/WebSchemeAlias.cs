// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Linq;

namespace MauiNt.Platform.Web;

/// <summary>
/// The https addresses under which an engine without custom schemes shows their pages: Android's WebView gives a page of
/// <c>app://</c> no origin, so no <c>fetch</c>, module script or storage. <c>app://0.0.0.1/index.html</c> is
/// <c>https://0.0.0.1.app.localhost/index.html</c> in the page and <c>app://0.0.0.1/index.html</c> to the application.
/// <c>localhost</c> is reserved: no site has such an address, and nothing but the application answers it.
/// </summary>
public sealed class WebSchemeAlias
{
    private const string Https = "https://";
    private const string Localhost = ".localhost";

    private readonly string[] _schemes;

    /// <summary>Creates the addresses of the secure schemes with an authority among <paramref name="schemes"/>.</summary>
    public WebSchemeAlias(IEnumerable<PlatformWebScheme> schemes)
        => _schemes = schemes.Where(s => s.TreatAsSecure && s.HasAuthorityComponent).Select(s => s.Name.ToLowerInvariant()).ToArray();

    /// <summary>The page's address of an application's one; any other as it is.</summary>
    public string ToPage(string uri)
    {
        foreach (string scheme in _schemes)
        {
            if (uri.StartsWith(scheme + "://", StringComparison.OrdinalIgnoreCase))
            {
                int start = scheme.Length + 3;
                int end = EndOfHost(uri, start);
                return end == start ? uri : string.Concat(Https + uri.Substring(start, end - start), "." + scheme + Localhost, uri.AsSpan(end));
            }
        }

        return uri;
    }

    /// <summary>The application's address of a page's one (<see cref="ToPage"/>); any other as it is.</summary>
    public string FromPage(string uri) => Read(uri) ?? uri;

    /// <summary>Whether <paramref name="uri"/> is the page's address of an application's one.</summary>
    public bool IsPage(string uri) => Read(uri) is not null;

    private string? Read(string uri)
    {
        if (!uri.StartsWith(Https, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        int end = EndOfHost(uri, Https.Length);
        string host = uri.Substring(Https.Length, end - Https.Length);
        foreach (string scheme in _schemes)
        {
            string suffix = "." + scheme + Localhost;
            if (host.Length > suffix.Length && host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && host.IndexOfAny(['@', ':']) < 0)
            {
                return string.Concat(scheme, "://", host.AsSpan(0, host.Length - suffix.Length), uri.AsSpan(end));
            }
        }

        return null;
    }

    private static int EndOfHost(string uri, int start)
    {
        int end = uri.IndexOfAny(['/', '?', '#', '\\'], start);
        return end < 0 ? uri.Length : end;
    }
}
