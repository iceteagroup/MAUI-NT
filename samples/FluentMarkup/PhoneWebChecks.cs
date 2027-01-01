// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Text;
using MauiNt.Platform.Web;

namespace FluentMarkup;

/// <summary>
/// What Android's web view is given in place of custom schemes, request bodies and document-start scripts (part of
/// <c>--headless-test</c>): the parts that need no Android.
/// </summary>
static class PhoneWebChecks
{
	public static void Run(Action<string, bool> check)
	{
		var alias = new WebSchemeAlias([new PlatformWebScheme("app") { TreatAsSecure = true, HasAuthorityComponent = true }, new PlatformWebScheme("plain")]);
		check("a secure scheme's page has an https address", alias.ToPage("app://0.0.0.1/a/b.html?q#h") == "https://0.0.0.1.app.localhost/a/b.html?q#h" && alias.ToPage("app://0.0.0.1") == "https://0.0.0.1.app.localhost");
		check("other addresses stay as they are", new[] { "https://example.com/app://x", "plain://x/y", "about:blank", "app:x", "" }.All(u => alias.ToPage(u) == u && alias.FromPage(u) == u));
		check("the application gets its own address back", alias.FromPage("https://0.0.0.1.app.localhost/a?q") == "app://0.0.0.1/a?q" && alias.FromPage("https://0.0.0.1.APP.localhost") == "app://0.0.0.1");
		check("no other site is taken for the application's", new[]
		{
			"https://0.0.0.1.app.localhost.evil.com/", "https://evil.com/0.0.0.1.app.localhost/", "https://evil.com?.app.localhost/", "https://evil.com\\.app.localhost/", "https://0.0.0.1.app.localhost:8443/",
			"https://evil.com:1@0.0.0.1.app.localhost/", "https://.app.localhost/", "https://app.localhost/", "http://0.0.0.1.app.localhost/", "https://x.plain.localhost/",
		}.All(u => !alias.IsPage(u) && alias.FromPage(u) == u));

		static string Insert(string html) => Encoding.UTF8.GetString(NativeWebScripts.InsertScript(Encoding.UTF8.GetBytes(html), "s"));
		check("a script goes behind the doctype", Insert("\uFEFF <!-- > --><!doctype html>\n<html>") == "\uFEFF <!-- > --><!doctype html>\n<script>s</script><html>" && Insert("<p>") == "<script>s</script><p>" && Insert("") == "<script>s</script>" && Insert("<!-- open") == "<script>s</script><!-- open");
		check("a script does not end its element", Encoding.UTF8.GetString(NativeWebScripts.InsertScript([], "'</script>'")) == "<script>'<\\/script>'</script>");

		const string Page = "app://0.0.0.1/index.html", Ask = "{\"url\":\"https://0.0.0.1.app.localhost/x\",\"method\":\"POST\",\"headers\":[[\"x-a\",\"1\"],[\"Origin\",\"app://other\"]]}";
		var prompts = new PromptChannel();
		check("a page's own prompt is not the bridge's", !prompts.Receive("Your name?", Page, alias, out _));
		check("a long message comes in parts", prompts.Receive("mauint-bridge:a+on", Page, alias, out var content) && content.Message is null
			&& prompts.Receive("mauint-bridge:a.other", "https://example.com/", alias, out content) && content.Message == "other"
			&& prompts.Receive("mauint-bridge:a.e", Page, alias, out content) && content.Message == "one");
		prompts.Receive("mauint-body:b+" + Convert.ToBase64String([1, 2]), Page, alias, out _);
		prompts.Receive("mauint-body:b." + Convert.ToBase64String([3]), Page, alias, out _);
		prompts.Receive("mauint-request:b." + Ask, Page, alias, out content);
		check("a request comes with its body and its page's origin", content is { RequestId: "b", Request: { Uri: "app://0.0.0.1/x", Method: "POST", Body: [1, 2, 3] } request }
			&& request.Headers.Select(h => h.Key + "=" + h.Value).SequenceEqual(["x-a=1", "Origin=app://0.0.0.1"]));
		check("a request to another origin is refused", new[] { "https://example.com/", "app://other/", "" }.All(source => prompts.Receive("mauint-request:c." + Ask, source, alias, out content) && content.Request is null));
		check("what is no request is refused", new[] { "", "{}", "[1]", "{\"url\":1}", "{\"url\":\"https://0.0.0.1.app.localhost/x\",\"headers\":[[]]}" }.All(text => prompts.Receive("mauint-request:d." + text, Page, alias, out content) && content.Request is null));
		prompts.Answer("b", new PlatformWebResponse { StatusCode = 201 });
		ScriptChecks(check);
		check("an answer is given once", prompts.TakeAnswer("b", out var answer) && answer?.StatusCode == 201 && !prompts.TakeAnswer("b", out _));
	}

	// dotnet/maui#42701: a script that declares the same let or const again runs in a block
	static void ScriptChecks(Action<string, bool> check)
	{
		const string Script = "let a = 1; // one\nlet b = 2;\na + b // sum";
		var ran = new List<string>();
		// Answers what the page would: the result of the script, whether it is still marked as not run, and of the block
		string Evaluate(string script, string first, string isMarked)
		{
			ran.Clear();
			return NativeWebScripts.EvaluateAsync(script, s =>
			{
				ran.Add(s);
				return Task.FromResult(s[0] == '{' ? "3" : s.EndsWith("=0", StringComparison.Ordinal) ? "0" : s.Contains("===0", StringComparison.Ordinal) ? isMarked : first);
			}).GetAwaiter().GetResult();
		}

		check("a script that declares let runs once", Evaluate(Script, "3", "true") == "3" && ran.Count == 2 && ran[1].EndsWith(Script, StringComparison.Ordinal));
		check("a script that didn't start runs in a block", Evaluate(Script, "null", "true") == "3" && ran.Count == 4 && ran[3] == "{" + Script + "\n}");
		check("a script that ran and has no result isn't run again", Evaluate(Script, "null", "false") == "null" && ran.Count == 3);
		check("other scripts stay as they are", new[] { "var a = 1; a", "outlet", "'use strict'; let a = 1;", "/* x */ // y\n \"use strict\"; const a = 1;" }
			.All(s => Evaluate(s, "null", "true") == "null" && ran.SequenceEqual([s])));
	}
}
