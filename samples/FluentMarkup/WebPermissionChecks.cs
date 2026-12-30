// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using MauiNt.Platform.Web;
using MauiNt.Platform.Web.WebKitGtk;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>
/// WebView.PermissionRequested and HybridWebView.PermissionRequested. <see cref="Run"/> is part of <c>--headless-test</c>: the headless
/// engine's client gets the requests an engine would hand it. <see cref="RunWebKit"/> is <c>--web-permission-test</c> (Linux, needs a
/// display and WebKitGTK): a click in a real page asks for the clipboard, the microphone and the camera. The devices are WebKit's mock ones.
/// </summary>
static partial class WebPermissionChecks
{
	const string Origin = "https://editor.example.com/";
	static readonly TimeSpan Slow = TimeSpan.FromSeconds(20);

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		if (PlatformWeb.Current is not HeadlessWebEngine engine)
			return;
		foreach (var hybrid in new[] { false, true })
		{
			var name = hybrid ? "HybridWebView" : "WebView";
			View view = hybrid ? new HybridWebView() : new WebView();
			var window = app.Show(new ContentPage { Content = view });
			var client = engine.Views[^1].Client;
			var answers = new List<bool?>();
			var requests = new List<WebViewPermissionRequestedEventArgs>();
			var thread = 0;
			var uiThread = Environment.CurrentManagedThreadId;
			var kind = PlatformWebPermission.ClipboardRead;
			Action<WebViewPermissionRequestedEventArgs> answer = _ => { };
			void Ask(bool otherThread = false)
			{
				answers.Clear();
				requests.Clear();
				void Send() => client.OnPermissionRequested(kind, Origin, true, allow =>
				{
					thread = Environment.CurrentManagedThreadId;
					answers.Add(allow);
				});
				if (otherThread)
					Task.Run(Send).Wait();
				else
					Send();
				app.DoEvents();
			}
			bool Answered(bool? allow) => answers.Count == 1 && answers[0] == allow;

			Ask();
			check($"{name}: without a handler the engine decides", Answered(null));
			var raisedOn = 0;
			Subscribe(view, e =>
			{
				raisedOn = Environment.CurrentManagedThreadId;
				requests.Add(e);
				answer(e);
			});
			Ask();
			check($"{name}: Default leaves it to the engine", Answered(null) && requests is [{ Uri: Origin, PermissionKind: WebViewPermissionKind.ClipboardRead, IsUserInitiated: true, State: WebViewPermissionState.Default }]);
			foreach (var (permission, expected) in new[] { (PlatformWebPermission.ClipboardRead, WebViewPermissionKind.ClipboardRead), (PlatformWebPermission.Microphone, WebViewPermissionKind.Microphone), (PlatformWebPermission.Camera, WebViewPermissionKind.Camera) })
			{
				kind = permission;
				answer = e => e.State = WebViewPermissionState.Allow;
				Ask();
				check($"{name}: {expected} is allowed", Answered(true) && requests[0].PermissionKind == expected);
				answer = e => e.State = WebViewPermissionState.Deny;
				Ask();
				check($"{name}: {expected} is denied", Answered(false));
			}

			Ask(otherThread: true);
			check($"{name}: the event is raised on the UI thread", Answered(false) && raisedOn == uiThread);

			WebViewPermissionDeferral? deferral = null;
			answer = e => deferral = e.GetDeferral();
			Ask();
			check($"{name}: a deferral holds the answer back", answers.Count == 0);
			requests[0].State = WebViewPermissionState.Allow;
			Task.Run(deferral!.Complete).Wait();
			app.DoEvents();
			check($"{name}: a deferral completed on another thread answers on the UI thread", Answered(true) && thread == uiThread);
			requests[0].State = WebViewPermissionState.Deny;
			deferral.Complete();
			app.DoEvents();
			check($"{name}: a request is answered once", Answered(true));

			Application.Current!.CloseWindow(window);
			app.DoEvents();
			Ask();
			check($"{name}: a closed view raises nothing", requests.Count == 0);
		}
	}

	const string PageHtml = """
		<html><body style="margin:0;height:100vh" onclick="run()"><script>
		const calls = {
		  clipboard: async () => 'text ' + await navigator.clipboard.readText(),
		  microphone: async () => 'tracks ' + (await navigator.mediaDevices.getUserMedia({ audio: true })).getTracks().length,
		  camera: async () => 'tracks ' + (await navigator.mediaDevices.getUserMedia({ video: true })).getTracks().length,
		  both: async () => 'tracks ' + (await navigator.mediaDevices.getUserMedia({ audio: true, video: true })).getTracks().length };
		document.title = 'ready';
		async function run() {
		  try { document.title = kind + ': ' + await calls[kind](); } catch (e) { document.title = kind + ': ' + e.name; }
		}
		</script></body></html>
		""";

	// (a page asks only from a secure address: https, localhost or the application's own; the HTML of a string has none)
	static string s_site = "";

	/// <summary>The page on a free port of localhost, for the WebView.</summary>
	static TcpListener Serve()
	{
		var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		s_site = $"http://localhost:{((IPEndPoint)listener.LocalEndpoint).Port}/";
		var page = Encoding.UTF8.GetBytes(PageHtml);
		var answer = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nContent-Length: {page.Length}\r\nConnection: close\r\n\r\n").Concat(page).ToArray();
		_ = Task.Run(async () =>
		{
			while (true)
			{
				using var client = await listener.AcceptTcpClientAsync();
				var stream = client.GetStream();
				await stream.ReadAsync(new byte[8192]);
				await stream.WriteAsync(answer);
			}
		});
		return listener;
	}

	/// <summary>The real engine; the exit code is 0 when every check passed.</summary>
	public static int RunWebKit()
	{
		var engine = new RecordingEngine();
		if (!engine.IsAvailable(out var reason))
		{
			Console.WriteLine($"FAIL WebKitGTK: {reason}");
			return 1;
		}
		PlatformWeb.Use(engine);
		using var site = Serve();
		// A page of the application, for the HybridWebView.
		var folder = Path.Combine(AppContext.BaseDirectory, "permission-page");
		Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, "index.html"), PageHtml);
		var failed = 0;
		void Check(string what, bool passed)
		{
			Console.WriteLine($"{(passed ? "ok  " : "FAIL")} {what}");
			failed += passed ? 0 : 1;
		}

		Console.WriteLine($"{engine.Name} {engine.Version}");
		using (var app = HeadlessApp.Start(Program.CreateMauiApp))
		{
			foreach (var hybrid in new[] { false, true })
			{
				var name = hybrid ? "HybridWebView" : "WebView";
				string Ask(string kind, Action<WebViewPermissionRequestedEventArgs>? answer) => AskPage(app, engine, hybrid, kind, answer);
				foreach (var (kind, expected) in new[] { ("clipboard", WebViewPermissionKind.ClipboardRead), ("microphone", WebViewPermissionKind.Microphone), ("camera", WebViewPermissionKind.Camera) })
				{
					string allowed = kind == "clipboard" ? "clipboard: text" : kind + ": tracks 1", denied = kind + ": NotAllowedError";
					Check($"{name} {kind}: no handler", Ask(kind, null) == denied);
					Check($"{name} {kind}: Default", Ask(kind, _ => { }) == denied);
					Check($"{name} {kind}: deny", Ask(kind, e => e.State = WebViewPermissionState.Deny) == denied);
					WebViewPermissionRequestedEventArgs? request = null;
					Check($"{name} {kind}: allow", Ask(kind, e => (request, e.State) = (e, WebViewPermissionState.Allow)).StartsWith(allowed));
					Check($"{name} {kind}: origin and kind", request?.Uri == (hybrid ? "app://0.0.0.1/" : s_site) && request.PermissionKind == expected && request.IsUserInitiated == (kind == "clipboard"));
					Check($"{name} {kind}: deferred", Ask(kind, e =>
					{
						var deferral = e.GetDeferral();
						app.Application.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(300), () =>
						{
							e.State = WebViewPermissionState.Allow;
							deferral.Complete();
						});
					}).StartsWith(allowed));

					request = null;
					WebViewPermissionDeferral? open = null;
					var (window, view) = Open(app, engine, hybrid, e => (request, open) = (e, e.GetDeferral()));
					Click(app, view, kind);
					app.WaitUntil(() => open is not null, Slow);
					var native = engine.Views[^1];
					var waiting = Pending(native);
					app.Application.CloseWindow(window);
					app.WaitUntil(() => Pending(native) == 0, Slow);
					request!.State = WebViewPermissionState.Allow;
					open!.Complete();
					app.DoEvents();
					Check($"{name} {kind}: closed while it waits", waiting == 1);
				}

				Check($"{name} microphone and camera: both allowed", Ask("both", e => e.State = WebViewPermissionState.Allow) == "both: tracks 2");
				Check($"{name} microphone and camera: only the camera", Ask("both", e => e.State = e.PermissionKind == WebViewPermissionKind.Camera ? WebViewPermissionState.Allow : WebViewPermissionState.Deny) == "both: NotAllowedError");
				Check($"{name} microphone and camera: only the microphone", Ask("both", e => e.State = e.PermissionKind == WebViewPermissionKind.Microphone ? WebViewPermissionState.Allow : WebViewPermissionState.Deny) == "both: NotAllowedError");
			}
		}
		Console.WriteLine(failed == 0 ? "All web permission checks passed." : $"{failed} web permission checks failed.");
		return failed == 0 ? 0 : 1;
	}

	static void Subscribe(View view, Action<WebViewPermissionRequestedEventArgs> answer)
	{
		if (view is HybridWebView hybrid)
			hybrid.PermissionRequested += (_, e) => answer(e);
		else
			((WebView)view).PermissionRequested += (_, e) => answer(e);
	}

	/// <summary>Shows the page. Each answer needs a view of its own: WebKit keeps the answer about a device for the page.</summary>
	static (Window Window, View View) Open(HeadlessApp app, RecordingEngine engine, bool hybrid, Action<WebViewPermissionRequestedEventArgs>? answer)
	{
		View view = hybrid
			? new HybridWebView { HybridRoot = "permission-page", DefaultFile = "index.html" }
			: new WebView { Source = s_site + "doc?id=1" };
		if (answer is not null)
			Subscribe(view, answer);
		var window = app.Show(new ContentPage { Content = view });
		var native = Native(engine);
		OnGtk(() => webkit_settings_set_enable_mock_capture_devices(webkit_web_view_get_settings(native), 1));
		app.WaitUntil(() => Title(engine) == "ready", Slow);
		return (window, view);
	}

	static void Click(HeadlessApp app, View view, string kind)
	{
		var script = $"window.kind = '{kind}'; document.title = 'asking'";
		var task = view is HybridWebView hybrid ? hybrid.EvaluateJavaScriptAsync(script) : ((WebView)view).EvaluateJavaScriptAsync(script);
		app.WaitUntil(() => task.IsCompleted, Slow);
		app.Click(view);
	}

	static string AskPage(HeadlessApp app, RecordingEngine engine, bool hybrid, string kind, Action<WebViewPermissionRequestedEventArgs>? answer)
	{
		var (window, view) = Open(app, engine, hybrid, answer);
		Click(app, view, kind);
		// (not with a script: WebKit forgets the user's click when a script of the application ends)
		string? result = null;
		app.WaitUntil(() => (result = Title(engine)) != "asking", Slow);
		app.Application.CloseWindow(window);
		app.DoEvents();
		return result ?? "";
	}

	static nint Native(RecordingEngine engine)
		=> (nint)engine.Views[^1].GetType().GetProperty("WebView", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(engine.Views[^1])!;

	static string? Title(RecordingEngine engine)
	{
		string? title = null;
		var native = Native(engine);
		OnGtk(() => title = Marshal.PtrToStringUTF8(webkit_web_view_get_title(native)));
		return title;
	}

	static int Pending(IPlatformWebView view)
		=> ((System.Collections.IEnumerable)view.GetType().GetField("_permissions", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!).Cast<object>().Count();

	static void OnGtk(Action action)
	{
		using var done = new ManualResetEventSlim();
		SourceFunc run = _ =>
		{
			action();
			done.Set();
			return 0;
		};
		g_idle_add(run, 0);
		done.Wait();
		GC.KeepAlive(run);
	}

	delegate int SourceFunc(nint data);

	[DllImport("libglib-2.0.so.0")]
	static extern uint g_idle_add(SourceFunc function, nint data);

	[DllImport("libwebkit2gtk-4.1.so.0")]
	static extern nint webkit_web_view_get_settings(nint view);

	[DllImport("libwebkit2gtk-4.1.so.0")]
	static extern nint webkit_web_view_get_title(nint view);

	[DllImport("libwebkit2gtk-4.1.so.0")]
	static extern void webkit_settings_set_enable_mock_capture_devices(nint settings, int enabled);

	/// <summary>WebKitGTK, with the views it made.</summary>
	sealed class RecordingEngine : IPlatformWebEngine
	{
		readonly WebKitGtkEngine _engine = new();

		public List<IPlatformWebView> Views { get; } = [];
		public string Name => _engine.Name;
		public string? Version => _engine.Version;
		public bool IsAvailable(out string? reason) => _engine.IsAvailable(out reason);
		public IPlatformWebContext CreateContext(PlatformWebContextOptions options) => new Context(this, _engine.CreateContext(options));

		sealed class Context(RecordingEngine engine, IPlatformWebContext context) : IPlatformWebContext
		{
			public IPlatformWebView CreateView(IPlatformWebViewClient client)
			{
				var view = context.CreateView(client);
				engine.Views.Add(view);
				return view;
			}

			public Task<IReadOnlyList<PlatformWebCookie>> GetCookiesAsync(string? uri) => context.GetCookiesAsync(uri);
			public bool KnowsCookieOrigins => context.KnowsCookieOrigins;
			public Task SetCookieAsync(PlatformWebCookie cookie) => context.SetCookieAsync(cookie);
			public Task DeleteCookieAsync(PlatformWebCookie cookie) => context.DeleteCookieAsync(cookie);
			public Task DeleteAllCookiesAsync() => context.DeleteAllCookiesAsync();
			public void Dispose() => context.Dispose();
		}
	}
}
