// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Android.Graphics;
using Android.Views;
using Android.Webkit;
using MauiNt.Platform.Web;
using MauiNt.Platform.Windowing;
using AWebView = Android.Webkit.WebView;

namespace MauiNt.Platform.Android;

/// <summary>
/// Android's WebView as MAUI NT's web engine (docs/WEBVIEW.md): each view is an <c>android.webkit.WebView</c> added
/// to the activity's content above the toolkit's surface, over the WebView2 element
/// (<see cref="PlatformWebPresentation.NativeView"/>). Every request (custom schemes and others) goes through
/// <c>shouldInterceptRequest</c>, which asks the UI thread; pages of secure custom schemes have an https address
/// (<see cref="WebSchemeAlias"/>), and what they send arrives through <c>prompt()</c> (<see cref="PromptChannel"/>; no
/// Java interface is needed). Android has no document-start script API: the bridge and the document-created scripts are
/// added to HTML answered by the application, and run when any other page starts.
/// </summary>
public sealed class AndroidWebEngine : IPlatformWebEngine
{
    private readonly AndroidPlatform _platform;

    internal AndroidWebEngine(AndroidPlatform platform) => _platform = platform;

    /// <inheritdoc/>
    public string Name => "Android WebView";

    /// <inheritdoc/>
    public string? Version => global::Android.OS.Build.VERSION.Release;

    /// <inheritdoc/>
    public bool IsAvailable(out string? reason)
    {
        reason = null;
        return true;
    }

    /// <inheritdoc/>
    public IPlatformWebContext CreateContext(PlatformWebContextOptions options) => new AndroidWebContext(_platform, options);
}

/// <summary>A browsing context (Android's WebView has one cookie store per process).</summary>
internal sealed class AndroidWebContext : IPlatformWebContext
{
    internal AndroidWebContext(AndroidPlatform platform, PlatformWebContextOptions options)
    {
        Platform = platform;
        Options = options;
        Alias = new WebSchemeAlias(options.Schemes);
    }

    internal WebSchemeAlias Alias { get; }

    internal AndroidPlatform Platform { get; }

    internal PlatformWebContextOptions Options { get; }

    public IPlatformWebView CreateView(IPlatformWebViewClient client) => new AndroidWebViewHost(this, client);

    public bool KnowsCookieOrigins => false;

    public Task<IReadOnlyList<PlatformWebCookie>> GetCookiesAsync(string? uri)
    {
        // CookieManager reports names and values only.
        string? header = string.IsNullOrEmpty(uri) ? null : CookieManager.Instance?.GetCookie(Alias.ToPage(uri));
        string domain = Uri.TryCreate(uri, UriKind.Absolute, out Uri? parsed) ? parsed.Host : "";
        IReadOnlyList<PlatformWebCookie> cookies = (header ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(pair => pair.Split('=', 2))
            .Select(parts => new PlatformWebCookie { Name = parts[0], Value = parts.Length > 1 ? parts[1] : "", Domain = domain, Path = "/" })
            .ToArray();
        return Task.FromResult(cookies);
    }

    public Task SetCookieAsync(PlatformWebCookie cookie)
    {
        string value = cookie.Name + "=" + cookie.Value + "; Domain=" + cookie.Domain + "; Path=" + (string.IsNullOrEmpty(cookie.Path) ? "/" : cookie.Path)
            + (cookie.Expires is DateTime e ? "; Expires=" + e.ToUniversalTime().ToString("R", System.Globalization.CultureInfo.InvariantCulture) : "")
            + (cookie.Secure ? "; Secure" : "") + (cookie.HttpOnly ? "; HttpOnly" : "");
        CookieManager.Instance?.SetCookie((cookie.Secure ? "https://" : "http://") + cookie.Domain.TrimStart('.') + cookie.Path, value);
        return Task.CompletedTask;
    }

    public Task DeleteCookieAsync(PlatformWebCookie cookie)
        => SetCookieAsync(new PlatformWebCookie { Name = cookie.Name, Value = "", Domain = cookie.Domain, Path = cookie.Path, Expires = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc) });

    public Task DeleteAllCookiesAsync()
    {
        CookieManager.Instance?.RemoveAllCookies(null);
        return Task.CompletedTask;
    }

    public void Dispose()
    {
    }
}

/// <summary>An Android WebView over a WebView2 element. Android calls run on the main thread.</summary>
internal sealed class AndroidWebViewHost : IPlatformWebView
{
    private readonly AndroidWebContext _context;
    private readonly IPlatformWebViewClient _client;
    private readonly Dictionary<string, string> _userScripts = new();
    private readonly HashSet<string> _allowedOnce = new();
    private readonly PromptChannel _prompts = new();
    private AWebView? _view;

    // The activity that shows the page: its lists (select), date fields and dialogs are windows of it. Another one can take over later.
    private global::Android.Content.MutableContextWrapper? _activity;
    private AndroidWindow? _host;
    private double _x, _y, _width, _height;
    private bool _visible = true;
    private ulong _nextNavigation;
    private ulong _currentNavigation;
    private int _statusCode;
    private bool _failed;
    private PlatformWebError _error;
    private PlatformWebSettings _settings = new();
    private string _userAgent = "";

    internal AndroidWebViewHost(AndroidWebContext context, IPlatformWebViewClient client)
    {
        _context = context;
        _client = client;
        context.Platform.ViewAttached += OnViewAttached;
        Main(() =>
        {
            _activity = new global::Android.Content.MutableContextWrapper(context.Platform.View.Context);
            _view = new AWebView(_activity);
            _view.Settings.JavaScriptEnabled = true;
            _view.Settings.DomStorageEnabled = true;
            _view.Settings.JavaScriptCanOpenWindowsAutomatically = true;
            _view.Settings.SetSupportMultipleWindows(true);
            _userAgent = _view.Settings.UserAgentString ?? "";
            _view.SetWebViewClient(new Client(this));
            _view.SetWebChromeClient(new ChromeClient(this));

            // WebView2's AreDevToolsEnabled (true by default) is Android's web contents debugging, which is off for
            // applications that are not debuggable. The switch is the process's, for all its web views.
            AWebView.SetWebContentsDebuggingEnabled(_settings.DevToolsEnabled);
        });
    }

    public PlatformWebPresentation Presentation => PlatformWebPresentation.NativeView;

    public string UserAgent => _settings.UserAgent ?? _userAgent;

    private void Main(Action action) => _context.Platform.RunOnMainThread(action);

    private string StartScripts() => PlatformWeb.BridgeScript(PromptChannel.PostFunction) + string.Concat(_userScripts.Values);

    private WebSchemeAlias Alias => _context.Alias;

    // Navigation.

    public void Navigate(string uri) => Start(uri, () => _view?.LoadUrl(Alias.ToPage(uri)));

    public void LoadHtml(string html) => Start("about:blank", () => _view?.LoadDataWithBaseURL(null, html, "text/html", "utf-8", null));

    private void Start(string uri, Action load)
    {
        ulong id = Interlocked.Increment(ref _nextNavigation);
        _client.OnNavigationStarting(new PlatformWebNavigation { Id = id, Uri = uri }, allow =>
        {
            if (allow)
            {
                Main(() =>
                {
                    _currentNavigation = id;
                    load();
                });
            }
            else
            {
                _client.OnNavigationCompleted(id, false, 0, PlatformWebError.OperationCanceled);
            }
        });
    }

    public void Reload() => Main(() => _view?.Reload());

    public void Stop() => Main(() => _view?.StopLoading());

    public void GoBack() => Main(() => _view?.GoBack());

    public void GoForward() => Main(() => _view?.GoForward());

    public Task<string> ExecuteScriptAsync(string script) => NativeWebScripts.EvaluateAsync(script, EvaluateAsync);

    private Task<string> EvaluateAsync(string script)
    {
        var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

        // evaluateJavascript answers the value's JSON ("null" for undefined and exceptions).
        Main(() => _view?.EvaluateJavascript(script, new ValueCallback(value => result.TrySetResult(string.IsNullOrEmpty(value) ? "null" : value))));
        return result.Task;
    }

    public void AddUserScript(string id, string source) => _userScripts[id] = source;

    public void RemoveUserScript(string id) => _userScripts.Remove(id);

    public void PostWebMessage(string json) => Main(() =>
    {
        if (_settings.WebMessageEnabled)
        {
            _view?.EvaluateJavascript(PlatformWeb.DispatchScript(json), null);
        }
    });

    public void ApplySettings(PlatformWebSettings settings)
    {
        _settings = settings;
        Main(() =>
        {
            if (_view is null)
            {
                return;
            }

            _view.Settings.JavaScriptEnabled = settings.ScriptEnabled;
            if (settings.UserAgent is { } agent)
            {
                _view.Settings.UserAgentString = agent;
            }

            AWebView.SetWebContentsDebuggingEnabled(settings.DevToolsEnabled);
        });
    }

    public void SetZoom(double zoom) => Main(() =>
    {
        if (_view is not null)
        {
            _view.Settings.TextZoom = (int)Math.Round(zoom * 100);
        }
    });

    public void SetBackgroundColor(uint argb) => Main(() => _view?.SetBackgroundColor(new Color((int)argb)));

    public void SetBounds(double x, double y, double width, double height, double scale)
    {
        _x = x;
        _y = y;
        _width = width;
        _height = height;
        Main(Place);
    }

    public void SetVisible(bool visible)
    {
        _visible = visible;
        Main(() =>
        {
            if (_view is not null)
            {
                _view.Visibility = visible ? ViewStates.Visible : ViewStates.Gone;
            }
        });
    }

    public void SetHost(IPlatformWindow? window)
    {
        if (_host is not null)
        {
            _host.ScreenPositionChanged -= OnHostMoved;
        }

        _host = window as AndroidWindow;
        if (_host is not null)
        {
            // The view is the activity's, not the window's: the window moves without it, as when the system bars' insets come.
            _host.ScreenPositionChanged += OnHostMoved;
        }

        Main(Attach);
    }

    // Back and a new start, or the system, made a new activity for the running application.
    private void OnViewAttached()
    {
        if (_activity is not null)
        {
            _activity.SetBaseContext(_context.Platform.View.Context);
            Attach();
        }
    }

    private void Attach()
    {
        if (_view is null)
        {
            return;
        }

        (_view.Parent as ViewGroup)?.RemoveView(_view);
        if (_host is not null && _context.Platform.View.Parent is ViewGroup content)
        {
            // Above the SurfaceView that shows the toolkit.
            content.AddView(_view, new global::Android.Widget.FrameLayout.LayoutParams(1, 1));
            Place();
        }
    }

    private void OnHostMoved() => Main(Place);

    private void Place()
    {
        if (_view is null || _host is null)
        {
            return;
        }

        double density = _context.Platform.Density;
        PixelPoint origin = _host.ScreenPosition;

        // The activity's content is a FrameLayout, which takes no other kind.
        _view.LayoutParameters = new global::Android.Widget.FrameLayout.LayoutParams((int)Math.Round(_width * density), (int)Math.Round(_height * density));
        _view.SetX((float)(origin.X + (_x * density)));
        _view.SetY((float)(origin.Y + (_y * density)));
        _view.Visibility = _visible ? ViewStates.Visible : ViewStates.Gone;
        _view.RequestLayout();
    }

    public bool ReadFrame(PlatformWebFrameReader reader) => false;

    public void SendPointer(PlatformWebPointerEvent e)
    {
    }

    public void SendKey(PlatformWebKeyEvent e)
    {
    }

    public void SendText(string text)
    {
    }

    public void SetFocus(bool focused) => Main(() =>
    {
        if (focused)
        {
            _view?.RequestFocus();
        }
    });

    public void OpenDevTools()
        => throw new NotSupportedException("Android's WebView has no developer tools window; with AreDevToolsEnabled (web contents debugging) the page is inspected from chrome://inspect in Chrome on a computer connected with adb");

    public Task<bool> CapturePngAsync(Stream png) => Task.FromResult(false);

    public void Dispose()
    {
        if (_host is not null)
        {
            _host.ScreenPositionChanged -= OnHostMoved;
        }

        Main(() =>
        {
            _context.Platform.ViewAttached -= OnViewAttached;
            if (_view is not null)
            {
                (_view.Parent as ViewGroup)?.RemoveView(_view);
                _view.Destroy();
                _view = null;
            }
        });
    }

    private bool IsCustomScheme(string uri)
    {
        int colon = uri.IndexOf(':', StringComparison.Ordinal);
        return colon > 0 && _context.Options.Schemes.Any(s => string.Equals(s.Name, uri.Substring(0, colon), StringComparison.OrdinalIgnoreCase));
    }

    private WebResourceResponse ToResponse(PlatformWebResponse? response, string uri, bool isMainFrame, bool isRange = false)
    {
        // WebResourceResponse takes no redirects.
        if (response is null || response.StatusCode is < 100 or > 599 or (>= 300 and < 400))
        {
            return new WebResourceResponse("text/plain", "utf-8", 404, "Not Found", null, new MemoryStream());
        }

        if (isMainFrame)
        {
            _statusCode = response.StatusCode;
        }

        string mime = (response.ContentType ?? NativeWebScripts.ContentTypeOf(uri)).Split(';')[0].Trim();
        byte[] body = mime == "text/html" ? NativeWebScripts.InsertScript(response.Body, PromptChannel.RequestScript + StartScripts()) : response.Body;
        var headers = new Dictionary<string, string>();
        foreach (KeyValuePair<string, string> header in response.Headers)
        {
            // WebView writes this one from the type below: a page would read "text/css, text/css".
            if (header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            headers[header.Key] = header.Key.Equals("Access-Control-Allow-Origin", StringComparison.OrdinalIgnoreCase) ? Alias.ToPage(header.Value) : header.Value;
        }

        return new WebResourceResponse(mime, "utf-8", response.StatusCode, string.IsNullOrEmpty(response.ReasonPhrase) ? "OK" : response.ReasonPhrase, headers, new global::Android.Runtime.InputStreamInvoker(new AnswerStream(body, isRange)));
    }

    // The body of an answer. WebView takes it for the whole file, whatever the status says, and skips to the start of the request's
    // Range itself: the application has done that, or has answered 200 with all of it. The page gets what the application gave.
    private sealed class AnswerStream(byte[] body, bool isRange) : Java.IO.InputStream
    {
        private int _position;

        public override long Skip(long n) => n;

        // The Content-Length the page sees. WebView refuses a range that ends behind it, but not when there is none.
        public override int Available() => isRange ? 0 : body.Length - _position;

        public override int Read() => _position < body.Length ? body[_position++] : -1;

        public override int Read(byte[]? b, int off, int len)
        {
            if (b is null || len == 0)
            {
                return 0;
            }

            int count = Math.Min(len, body.Length - _position);
            if (count <= 0)
            {
                return -1;
            }

            Array.Copy(body, _position, b, off, count);
            _position += count;
            return count;
        }
    }

    // The headers as the application knows the addresses.
    private List<KeyValuePair<string, string>> HeadersOf(IWebResourceRequest request)
        => (request.RequestHeaders ?? new Dictionary<string, string>()).Select(h => new KeyValuePair<string, string>(h.Key,
            h.Key.Equals("Origin", StringComparison.OrdinalIgnoreCase) || h.Key.Equals("Referer", StringComparison.OrdinalIgnoreCase) ? Alias.FromPage(h.Value) : h.Value)).ToList();

    // A request that came as prompts: the page fetches the answer when it hears that there is one.
    private void Answer(string id, PlatformWebRequest request)
        => _client.OnResourceRequested(request, response => Main(() =>
        {
            _prompts.Answer(id, response);
            if (_view is null)
            {
                _prompts.TakeAnswer(id, out _);
                return;
            }

            // The page may be gone, or have given up.
            _view.EvaluateJavascript(PromptChannel.AnsweredScript(id), new ValueCallback(taken =>
            {
                if (taken != "true")
                {
                    _prompts.TakeAnswer(id, out _);
                }
            }));
        }));

    private sealed class ValueCallback(Action<string?> callback) : Java.Lang.Object, IValueCallback
    {
        public void OnReceiveValue(Java.Lang.Object? value) => callback(value?.ToString());
    }

    private sealed class Client(AndroidWebViewHost host) : WebViewClient
    {
        public override bool ShouldOverrideUrlLoading(AWebView? view, IWebResourceRequest? request)
        {
            string uri = host.Alias.FromPage(request?.Url?.ToString() ?? "");
            if (request is null || !request.IsForMainFrame || host._allowedOnce.Remove(uri))
            {
                return false;
            }

            // Asked on the main thread, which must not wait for the UI thread: the navigation is held and started
            // again when NavigationStarting allows it.
            ulong id = Interlocked.Increment(ref host._nextNavigation);
            host._client.OnNavigationStarting(new PlatformWebNavigation { Id = id, Uri = uri, IsUserInitiated = request.HasGesture, IsRedirected = request.IsRedirect }, allow =>
            {
                if (allow)
                {
                    host.Main(() =>
                    {
                        host._allowedOnce.Add(uri);
                        host._currentNavigation = id;
                        host._view?.LoadUrl(host.Alias.ToPage(uri));
                    });
                }
                else
                {
                    host._client.OnNavigationCompleted(id, false, 0, PlatformWebError.OperationCanceled);
                }
            });
            return true;
        }

        public override WebResourceResponse? ShouldInterceptRequest(AWebView? view, IWebResourceRequest? request)
        {
            // A thread of WebView's: it waits for the UI thread's answer.
            string uri = host.Alias.FromPage(request?.Url?.ToString() ?? "");
            if (request is null || !host.IsCustomScheme(uri))
            {
                return null;
            }

            PlatformWebResponse? response = null;
            List<KeyValuePair<string, string>> requestHeaders = host.HeadersOf(request);
            if (requestHeaders.Find(h => h.Key.Equals(PromptChannel.AnswerHeader, StringComparison.OrdinalIgnoreCase)).Value is { } id)
            {
                host._prompts.TakeAnswer(id, out response);
                return host.ToResponse(response, uri, isMainFrame: false);
            }
            using var done = new ManualResetEventSlim();
            var platformRequest = new PlatformWebRequest
            {
                Uri = uri,
                Method = request.Method ?? "GET",
                Headers = requestHeaders,
                IsMainFrameDocument = request.IsForMainFrame,
            };
            host._client.OnResourceRequested(platformRequest, r =>
            {
                response = r;
                done.Set();
            });
            if (!done.Wait(TimeSpan.FromSeconds(30)))
            {
                response = null;
            }

            return host.ToResponse(response, uri, request.IsForMainFrame, requestHeaders.Exists(h => h.Key.Equals("Range", StringComparison.OrdinalIgnoreCase)));
        }

        public override void OnPageStarted(AWebView? view, string? url, Bitmap? favicon)
        {
            host._failed = false;
            host._error = PlatformWebError.Unknown;
            host._allowedOnce.Clear();

            // The documents the application answers have them already.
            string uri = host.Alias.FromPage(url ?? "");
            if (!host.IsCustomScheme(uri))
            {
                view?.EvaluateJavascript(host.StartScripts(), null);
            }

            host._client.OnSourceChanged(uri, true);
            host._client.OnContentLoading(host._currentNavigation);
        }

        public override void OnPageFinished(AWebView? view, string? url)
        {
            host._client.OnHistoryChanged(view?.CanGoBack() ?? false, view?.CanGoForward() ?? false);
            bool success = !host._failed && (host._statusCode == 0 || host._statusCode < 400);
            host._client.OnNavigationCompleted(host._currentNavigation, success, host._statusCode, success ? PlatformWebError.Unknown : host._error);
            host._statusCode = 0;
        }

        public override void OnReceivedError(AWebView? view, IWebResourceRequest? request, WebResourceError? error)
        {
            if (request?.IsForMainFrame == true)
            {
                host._failed = true;
                host._error = error?.ErrorCode switch
                {
                    ClientError.HostLookup => PlatformWebError.HostNameNotResolved,
                    ClientError.Connect => PlatformWebError.CannotConnect,
                    ClientError.Timeout => PlatformWebError.Timeout,
                    ClientError.FailedSslHandshake => PlatformWebError.CertificateIsInvalid,
                    _ => PlatformWebError.UnexpectedError,
                };
            }
        }

        public override void OnReceivedHttpError(AWebView? view, IWebResourceRequest? request, WebResourceResponse? errorResponse)
        {
            if (request?.IsForMainFrame == true)
            {
                host._statusCode = errorResponse?.StatusCode ?? 0;
            }
        }

        public override void OnReceivedHttpAuthRequest(AWebView? view, HttpAuthHandler? handler, string? hostName, string? realm)
        {
            host._client.OnAuthenticationRequested("https://" + hostName + "/", realm ?? "", credentials => host.Main(() =>
            {
                if (credentials is { } c)
                {
                    handler?.Proceed(c.UserName, c.Password);
                }
                else
                {
                    handler?.Cancel();
                }
            }));
        }

        public override bool OnRenderProcessGone(AWebView? view, RenderProcessGoneDetail? detail)
        {
            host._client.OnProcessFailed(detail?.DidCrash() == true ? PlatformWebProcessFailure.Crashed : PlatformWebProcessFailure.Terminated);
            return true;
        }
    }

    private sealed class ChromeClient(AndroidWebViewHost host) : WebChromeClient
    {
        public override void OnReceivedTitle(AWebView? view, string? title) => host._client.OnTitleChanged(title ?? "");

        public override bool OnJsPrompt(AWebView? view, string? url, string? message, string? defaultValue, JsPromptResult? result)
        {
            // url: the page that asked, as the WebView knows it (the page's own claim can be anything).
            string source = host.Alias.FromPage(url ?? "");
            if (message is not null && host._prompts.Receive(message, source, host.Alias, out PromptContent content))
            {
                if (content is { Request: { } request, RequestId: { } id })
                {
                    host.Answer(id, request);
                }
                else if (content.Message is { } received)
                {
                    NativeWebScripts.HandleBridgeMessage(received, host._client, host._currentNavigation, host._settings.WebMessageEnabled, source);
                }

                result?.Confirm(string.Empty);
                return true;
            }

            return false;
        }

        public override bool OnCreateWindow(AWebView? view, bool isDialog, bool isUserGesture, global::Android.OS.Message? resultMsg)
        {
            string uri = host.Alias.FromPage(view?.GetHitTestResult()?.Extra ?? "");
            host._client.OnNewWindowRequested(uri, isUserGesture, _ => { });
            return false;
        }

        // <input type="file">: the system's picker. The page waits until it hears of a choice, or of none.
        public override bool OnShowFileChooser(AWebView? view, IValueCallback? callback, FileChooserParams? parameters)
        {
            if (callback is null || parameters is null)
            {
                return false;
            }

            var intent = new global::Android.Content.Intent(global::Android.Content.Intent.ActionGetContent);
            intent.AddCategory(global::Android.Content.Intent.CategoryOpenable);
            string[] types = AndroidDialogs.MimeTypesOf(parameters.GetAcceptTypes() ?? Array.Empty<string>());
            intent.SetType(types.Length == 1 ? types[0] : "*/*");
            if (types.Length > 1)
            {
                intent.PutExtra(global::Android.Content.Intent.ExtraMimeTypes, types);
            }

            intent.PutExtra(global::Android.Content.Intent.ExtraAllowMultiple, parameters.Mode == ChromeFileChooserMode.OpenMultiple);
            if (!AndroidDialogs.StartForResult(host._context.Platform.CurrentActivity, intent, (_, data) => callback.OnReceiveValue(Chosen(data))))
            {
                callback.OnReceiveValue(null);
            }

            return true;
        }

        private static Java.Lang.Object? Chosen(global::Android.Content.Intent? data)
        {
            var uris = new List<global::Android.Net.Uri>();
            if (data?.ClipData is { } clip)
            {
                for (int i = 0; i < clip.ItemCount; i++)
                {
                    if (clip.GetItemAt(i)?.Uri is { } uri)
                    {
                        uris.Add(uri);
                    }
                }
            }
            else if (data?.Data is { } single)
            {
                uris.Add(single);
            }

            // Only what another application offers: a file's path would be one of this application's own.
            uris.RemoveAll(uri => uri.Scheme != "content");
            return uris.Count == 0 ? null : Java.Lang.Object.FromArray(uris.ToArray());
        }

        public override void OnCloseWindow(AWebView? window) => host._client.OnCloseRequested();

        public override void OnPermissionRequest(PermissionRequest? request)
        {
            if (request is null)
            {
                return;
            }

            string[] resources = request.GetResources() ?? Array.Empty<string>();
            bool camera = resources.Contains(PermissionRequest.ResourceVideoCapture), microphone = resources.Contains(PermissionRequest.ResourceAudioCapture);
            PlatformWebPermission[] kinds = camera && microphone ? PlatformWebPermissions.MicrophoneAndCamera
                : new[] { camera ? PlatformWebPermission.Camera : microphone ? PlatformWebPermission.Microphone : PlatformWebPermission.Unknown };
            PlatformWebPermissions.Ask(host._client, kinds, host.Alias.FromPage(request.Origin?.ToString() ?? ""), false, allow => host.Main(() =>
            {
                if (allow == true)
                {
                    request.Grant(resources);
                }
                else
                {
                    request.Deny();
                }
            }));
        }
    }
}
