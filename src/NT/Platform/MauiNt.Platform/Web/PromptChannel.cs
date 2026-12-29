// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;

namespace MauiNt.Platform.Web;

/// <summary>What a prompt of a page's told the application (<see cref="PromptChannel.Receive"/>).</summary>
/// <param name="Message">A bridge message (<see cref="NativeWebScripts.HandleBridgeMessage"/>), or null.</param>
/// <param name="Request">A request of the page's, or null. Its answer goes to <see cref="PromptChannel.Answer"/>.</param>
/// <param name="RequestId">The request's id.</param>
public readonly record struct PromptContent(string? Message, PlatformWebRequest? Request, string? RequestId);

/// <summary>
/// What a page tells the application through <c>window.prompt</c>, where the engine has no other channel that names the
/// sending page (Android's WebView): the bridge's messages, and the page's own requests that have a body. Android's
/// WebView does not report bodies, and asks for one answer after the other: a call that takes long would hold up the
/// page's other files. Such a request crosses as prompts instead; the page fetches its answer once there is one, which
/// is then an answer of the engine's like any other. Chromium cuts a prompt's text after 10 * 1024 characters, so all
/// of it crosses in parts: <c>mauint-bridge:&lt;id&gt;+&lt;part&gt;</c>, and <c>.</c> in place of <c>+</c> for the last one.
/// </summary>
public sealed class PromptChannel
{
    /// <summary>The header with the id of the request whose answer a page fetches.</summary>
    public const string AnswerHeader = "X-MauiNt-Answer";

    private const string MessagePrefix = "mauint-bridge:";
    private const string RequestPrefix = "mauint-request:";
    private const string BodyPrefix = "mauint-body:";

    // A page that never finishes what it began holds no more than this.
    private const int MostOpen = 256;

    private const string SendFunction = """
        function(kind,id,text){for(var at=0,end;;at=end){end=Math.min(at+8000,text.length);
        if(end<text.length&&(text.charCodeAt(end)&0xFC00)===0xDC00)end--;
        ask(kind+id+(end<text.length?'+':'.')+text.slice(at,end));if(end>=text.length)return;}}
        """;

    /// <summary>JavaScript: a function that sends a text to the host, for <see cref="PlatformWeb.BridgeScript"/>.</summary>
    public const string PostFunction = "(function(){var ask=window.prompt.bind(window),run=Math.random().toString(36).slice(2),next=0,send=" + SendFunction + """
        ;return function(m){send('mauint-bridge:',run+(++next),m);};})()
        """;

    /// <summary>
    /// JavaScript, at document start: <c>fetch</c> sends a request with a body to the page's own origin as prompts.
    /// <c>XMLHttpRequest</c>, forms and frames of another origin than their window's are not covered: the application gets
    /// their requests without a body.
    /// </summary>
    public const string RequestScript = "(function(){if(window.__mauintAnswer||!window.fetch)return;try{void window.top.location.href;}catch(e){return;}"
        + "var ask=window.prompt.bind(window),run=Math.random().toString(36).slice(2),next=0,send=" + SendFunction + """
        ;var native=window.fetch.bind(window),waiting={};
        Object.defineProperty(window,'__mauintAnswer',{value:function(id){var answered=waiting[id];delete waiting[id];if(answered)answered();return !!answered;}});
        window.fetch=function(input,init){var request;
        try{request=new Request(input,init);}catch(e){return Promise.reject(e);}
        if(request.method==='GET'||request.method==='HEAD'||new URL(request.url).origin!==location.origin)return native(request);
        var signal=request.signal;
        return request.arrayBuffer().then(function(buffer){return new Promise(function(resolve,reject){
        if(signal.aborted)return reject(signal.reason);
        var id=run+(++next),bytes=new Uint8Array(buffer);
        function abort(){delete waiting[id];reject(signal.reason);}
        signal.addEventListener('abort',abort,{once:true});
        waiting[id]=function(){signal.removeEventListener('abort',abort);resolve(native(request.url,{headers:{'X-MauiNt-Answer':id},cache:'no-store',signal:signal}));};
        for(var at=0,end;at<bytes.length;at=end){end=Math.min(at+6000,bytes.length);
        ask('mauint-body:'+id+(end<bytes.length?'+':'.')+btoa(String.fromCharCode.apply(null,bytes.subarray(at,end))));}
        send('mauint-request:',id,JSON.stringify({url:request.url,method:request.method,headers:Array.from(request.headers)}));
        });});};})();
        """;

    private readonly object _lock = new();
    private readonly List<(string Key, StringBuilder Text)> _texts = new();
    private readonly List<(string Key, MemoryStream Bytes)> _bodies = new();
    private readonly Dictionary<string, PlatformWebResponse?> _answers = new();

    /// <summary>JavaScript for the window: tells the page, or a frame of its, that the answer is there. Its value is whether one waited.</summary>
    public static string AnsweredScript(string id)
        => "(function tell(w){try{if(w.__mauintAnswer&&w.__mauintAnswer(" + JsonSerializer.Serialize(id, WebJson.Default.String) + "))return true;}catch(e){}"
            + "for(var i=0;i<w.length;i++)if(tell(w[i]))return true;return false;})(window)";

    /// <summary>Takes a prompt's text; false when it is a prompt of the page's own.</summary>
    /// <param name="prompt">The prompt's text.</param>
    /// <param name="source">The page, as the engine knows it and the application names it.</param>
    /// <param name="alias">The application's addresses for the page's.</param>
    /// <param name="content">What is whole now, if anything.</param>
    public bool Receive(string prompt, string source, WebSchemeAlias alias, out PromptContent content)
    {
        content = default;
        string? prefix = Array.Find([MessagePrefix, RequestPrefix, BodyPrefix], p => prompt.StartsWith(p, StringComparison.Ordinal));
        if (prefix is null)
        {
            return false;
        }

        int mark = prompt.AsSpan(prefix.Length).IndexOfAny('+', '.');
        if (mark <= 0)
        {
            return true;
        }

        string id = prompt.Substring(prefix.Length, mark);
        bool last = prompt[prefix.Length + mark] == '.';
        ReadOnlySpan<char> part = prompt.AsSpan(prefix.Length + mark + 1);

        // Pages of two origins may choose the same id.
        string key = source + " " + id;
        if (prefix == BodyPrefix)
        {
            AddBody(key, part);
        }
        else if (Join(prefix + key, part, last) is { } text)
        {
            content = prefix == MessagePrefix ? new(text, null, null)
                : Read(text, source, alias, TakeBody(key)) is { } request ? new(null, request, id)
                : default;
        }

        return true;
    }

    /// <summary>Keeps the answer to a request (null: there is none) until the page fetches it.</summary>
    public void Answer(string id, PlatformWebResponse? response)
    {
        lock (_lock)
        {
            _answers[id] = response;
        }
    }

    /// <summary>The answer the page fetches, once; false when there is none with this id.</summary>
    public bool TakeAnswer(string id, out PlatformWebResponse? response)
    {
        lock (_lock)
        {
            return _answers.Remove(id, out response);
        }
    }

    private static PlatformWebRequest? Read(string text, string source, WebSchemeAlias alias, byte[]? body)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(text);
            JsonElement root = document.RootElement;
            string uri = alias.FromPage(root.GetProperty("url").GetString() ?? "");
            string? origin = OriginOf(source);

            // The page's script checks this too, but any script can call prompt().
            if (origin is null || !string.Equals(origin, OriginOf(uri), StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var headers = new List<KeyValuePair<string, string>>();
            foreach (JsonElement header in root.GetProperty("headers").EnumerateArray())
            {
                string name = header[0].GetString() ?? "";
                if (!name.Equals("Origin", StringComparison.OrdinalIgnoreCase) && !name.Equals("Referer", StringComparison.OrdinalIgnoreCase))
                {
                    headers.Add(new(name, header[1].GetString() ?? ""));
                }
            }

            headers.Add(new("Origin", origin));
            return new PlatformWebRequest { Uri = uri, Method = root.GetProperty("method").GetString() ?? "POST", Headers = headers, Body = body };
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    private static string? OriginOf(string uri)
    {
        int start = uri.IndexOf("://", StringComparison.Ordinal);
        if (start <= 0)
        {
            return null;
        }

        int end = uri.IndexOfAny(['/', '?', '#', '\\'], start + 3);
        return end < 0 ? uri : uri.Substring(0, end);
    }

    private string? Join(string key, ReadOnlySpan<char> part, bool last)
    {
        lock (_lock)
        {
            int at = _texts.FindIndex(t => t.Key == key);
            if (at < 0)
            {
                if (last)
                {
                    return part.ToString();
                }

                Trim(_texts);
                at = _texts.Count;
                _texts.Add((key, new StringBuilder()));
            }

            StringBuilder text = _texts[at].Text.Append(part);
            if (!last)
            {
                return null;
            }

            _texts.RemoveAt(at);
            return text.ToString();
        }
    }

    private void AddBody(string key, ReadOnlySpan<char> part)
    {
        byte[] bytes = new byte[(part.Length / 4 * 3) + 3];
        if (!Convert.TryFromBase64Chars(part, bytes, out int count))
        {
            return;
        }

        lock (_lock)
        {
            int at = _bodies.FindIndex(b => b.Key == key);
            if (at < 0)
            {
                Trim(_bodies);
                at = _bodies.Count;
                _bodies.Add((key, new MemoryStream()));
            }

            _bodies[at].Bytes.Write(bytes, 0, count);
        }
    }

    private byte[]? TakeBody(string key)
    {
        lock (_lock)
        {
            int at = _bodies.FindIndex(b => b.Key == key);
            if (at < 0)
            {
                return null;
            }

            byte[] body = _bodies[at].Bytes.ToArray();
            _bodies.RemoveAt(at);
            return body;
        }
    }

    private static void Trim<T>(List<T> open)
    {
        if (open.Count >= MostOpen)
        {
            open.RemoveAt(0);
        }
    }
}
