// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace MauiNt.Platform.Web;

/// <summary>
/// Helpers shared by the native-view engines (WKWebView, Android's WebView), whose script APIs return platform
/// values instead of JSON: scripts are wrapped so that the page returns WebView2's JSON result itself.
/// </summary>
public static class NativeWebScripts
{
    /// <summary>
    /// Wraps a script so that it evaluates like a classic script (indirect eval: the value of its last statement) and
    /// returns that value as a JSON string ("null" for undefined, values without JSON form, and thrown exceptions).
    /// </summary>
    public static string JsonResult(string script)
        => "(function(){try{var r=(0,eval)(" + JsonSerializer.Serialize(script, WebJson.Default.String) + ");if(r===undefined)return 'null';var j=JSON.stringify(r);return j===undefined?'null':j;}catch(e){return 'null';}})()";

    /// <summary>A MIME type from a URI's extension, or "application/octet-stream".</summary>
    public static string ContentTypeOf(string uri)
    {
        string path = uri;
        int end = path.IndexOfAny(['?', '#']);
        if (end >= 0)
        {
            path = path.Substring(0, end);
        }

        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".html" or ".htm" => "text/html",
            ".js" or ".mjs" => "text/javascript",
            ".css" => "text/css",
            ".json" => "application/json",
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".woff2" => "font/woff2",
            _ => "application/octet-stream",
        };
    }

    /// <summary>
    /// Puts <paramref name="script"/> first into an HTML document, for an engine without document-start scripts. It goes
    /// behind the byte order mark, comments and the doctype: a document whose doctype is not its first tag is shown in quirks mode.
    /// </summary>
    public static byte[] InsertScript(byte[] html, string script)
    {
        ReadOnlySpan<byte> rest = html;
        if (rest.StartsWith("\uFEFF"u8))
        {
            rest = rest.Slice(3);
        }

        while (true)
        {
            rest = rest.TrimStart(" \t\r\n\f"u8);
            bool isComment = rest.StartsWith("<!--"u8);
            if (!isComment && !(rest.StartsWith("<!"u8) && rest.Length >= 9 && System.Text.Ascii.EqualsIgnoreCase(rest.Slice(2, 7), "doctype"u8)))
            {
                break;
            }

            ReadOnlySpan<byte> close = isComment ? "-->"u8 : ">"u8;
            int end = rest.IndexOf(close);
            if (end < 0)
            {
                break;
            }

            rest = rest.Slice(end + close.Length);
        }

        // "</script" ends the element wherever it is, in a string too.
        string text = "<script>" + script.Replace("</script", "<\\/script", StringComparison.OrdinalIgnoreCase) + "</script>";
        return [.. html.AsSpan(0, html.Length - rest.Length), .. System.Text.Encoding.UTF8.GetBytes(text), .. rest];
    }

    /// <summary>
    /// Handles a bridge message (see <see cref="PlatformWeb.BridgeScript"/>) for a client. <paramref name="sourceUri"/> is
    /// the sending page as the engine knows it; the page's own claim (<c>u</c>) is used only where the engine has none
    /// (the browser's page frame), since a page can post the bridge's message with any <c>u</c> it likes.
    /// </summary>
    public static void HandleBridgeMessage(string text, IPlatformWebViewClient client, ulong navigationId, bool messagesEnabled, string? sourceUri = null)
    {
        try
        {
            using JsonDocument message = JsonDocument.Parse(text);
            JsonElement root = message.RootElement;
            string kind = root.GetProperty("k").GetString() ?? "";
            if (kind == "dom")
            {
                client.OnDomContentLoaded(navigationId);
            }
            else if (kind == "message" && messagesEnabled)
            {
                client.OnWebMessage(root.GetProperty("d").GetString() ?? "null", sourceUri ?? (root.TryGetProperty("u", out JsonElement u) ? u.GetString() ?? "" : ""));
            }
        }
        catch (JsonException)
        {
        }
        catch (KeyNotFoundException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }
}

/// <summary>JSON strings without reflection, which a Native AOT application's <see cref="JsonSerializer"/> does not have.</summary>
[System.Text.Json.Serialization.JsonSerializable(typeof(string))]
internal sealed partial class WebJson : System.Text.Json.Serialization.JsonSerializerContext
{
}
