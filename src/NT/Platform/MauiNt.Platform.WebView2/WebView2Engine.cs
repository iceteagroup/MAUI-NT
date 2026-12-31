// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MauiNt.Platform.Web;
using MauiNt.Platform.Windowing;
using Microsoft.Web.WebView2.Core;

namespace MauiNt.Platform.WebView2;

/// <summary>
/// The web engine of the Windows backend: Microsoft Edge WebView2 (its Core API), each view a
/// <see cref="CoreWebView2Controller"/> in the window, placed over the canvas
/// (<see cref="PlatformWebPresentation.NativeView"/>). It needs the WebView2 runtime (preinstalled on Windows 10 and 11)
/// and a UI thread in a single-threaded apartment (the generated <c>Main</c> is <c>[STAThread]</c>).
/// </summary>
public sealed class WebView2Engine : IPlatformWebEngine
{
    private string? _version;
    private string? _missing;

    /// <inheritdoc/>
    public string Name => "WebView2";

    /// <inheritdoc/>
    public string? Version
    {
        get
        {
            if (_version is null && _missing is null)
            {
                try
                {
                    _version = CoreWebView2Environment.GetAvailableBrowserVersionString();
                }
                catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
                {
                    _missing = "the WebView2 runtime is not installed (https://developer.microsoft.com/microsoft-edge/webview2/): " + ex.Message;
                }
            }

            return _version;
        }
    }

    /// <inheritdoc/>
    public bool IsAvailable(out string? reason)
    {
        if (!OperatingSystem.IsWindows())
        {
            reason = "MAUI NT: WebView2 runs on Windows only.";
            return false;
        }

        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
        {
            reason = "MAUI NT: WebView2 needs a single-threaded apartment: mark Main with [STAThread].";
            return false;
        }

        if (string.IsNullOrEmpty(Version))
        {
            reason = "MAUI NT: " + (_missing ?? "the WebView2 runtime is not installed.");
            return false;
        }

        reason = null;
        return true;
    }

    /// <inheritdoc/>
    public IPlatformWebContext CreateContext(PlatformWebContextOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!IsAvailable(out string? reason))
        {
            throw new PlatformNotSupportedException(reason);
        }

        return new WebView2Context(options);
    }

    /// <summary>The user data folder of an application: <c>%LOCALAPPDATA%\&lt;application&gt;\WebView2</c>.</summary>
    internal static string DefaultDataFolder()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrEmpty(root))
        {
            root = Path.GetTempPath();
        }

        string name = Assembly.GetEntryAssembly()?.GetName().Name ?? AppDomain.CurrentDomain.FriendlyName;
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalid, '_');
        }

        return Path.Combine(root, string.IsNullOrWhiteSpace(name) ? "MauiNt" : name, "WebView2");
    }
}

/// <summary>A browsing context: one WebView2 environment (browser process, user data folder, custom schemes).</summary>
internal sealed class WebView2Context : IPlatformWebContext
{
    private readonly List<WebView2View> _views = new();

    internal WebView2Context(PlatformWebContextOptions options)
    {
        Options = options;
        var schemes = new List<CoreWebView2CustomSchemeRegistration>();
        foreach (PlatformWebScheme scheme in options.Schemes)
        {
            var registration = new CoreWebView2CustomSchemeRegistration(scheme.Name)
            {
                TreatAsSecure = scheme.TreatAsSecure,
                HasAuthorityComponent = scheme.HasAuthorityComponent,
            };
            foreach (string origin in scheme.AllowedOrigins)
            {
                registration.AllowedOrigins.Add(origin);
            }

            schemes.Add(registration);
        }

        var environmentOptions = new CoreWebView2EnvironmentOptions(language: options.Language, customSchemeRegistrations: schemes);
        Environment = CoreWebView2Environment.CreateAsync(null, options.DataFolder ?? WebView2Engine.DefaultDataFolder(), environmentOptions);
    }

    internal PlatformWebContextOptions Options { get; }

    internal Task<CoreWebView2Environment> Environment { get; }

    public IPlatformWebView CreateView(IPlatformWebViewClient client)
    {
        var view = new WebView2View(this, client);
        _views.Add(view);
        return view;
    }

    internal void Removed(WebView2View view) => _views.Remove(view);

    private CoreWebView2CookieManager? Cookies => _views.Find(v => v.Core is not null)?.Core!.CookieManager;

    // Cookies set or deleted before the first view was there: it has them before its first page.
    private readonly List<Action> _early = new();

    internal void CookiesReady()
    {
        foreach (Action action in _early)
        {
            action();
        }

        _early.Clear();
    }

    public async Task<IReadOnlyList<PlatformWebCookie>> GetCookiesAsync(string? uri)
    {
        if (Cookies is not { } cookies)
        {
            return Array.Empty<PlatformWebCookie>();
        }

        var result = new List<PlatformWebCookie>();
        foreach (CoreWebView2Cookie cookie in await cookies.GetCookiesAsync(uri ?? string.Empty))
        {
            result.Add(new PlatformWebCookie
            {
                Name = cookie.Name,
                Value = cookie.Value,
                Domain = cookie.Domain,
                Path = cookie.Path,
                Expires = cookie.IsSession ? null : cookie.Expires.ToUniversalTime(),
                HttpOnly = cookie.IsHttpOnly,
                Secure = cookie.IsSecure,
                SameSite = cookie.SameSite switch
                {
                    CoreWebView2CookieSameSiteKind.None => 0,
                    CoreWebView2CookieSameSiteKind.Strict => 2,
                    _ => 1,
                },
            });
        }

        return result;
    }

    public Task SetCookieAsync(PlatformWebCookie cookie)
    {
        if (Cookies is { } cookies)
        {
            CoreWebView2Cookie created = cookies.CreateCookie(cookie.Name, cookie.Value, cookie.Domain, cookie.Path);
            created.IsHttpOnly = cookie.HttpOnly;
            created.IsSecure = cookie.Secure;
            created.SameSite = cookie.SameSite switch
            {
                0 => CoreWebView2CookieSameSiteKind.None,
                2 => CoreWebView2CookieSameSiteKind.Strict,
                _ => CoreWebView2CookieSameSiteKind.Lax,
            };
            if (cookie.Expires is { } expires)
            {
                created.Expires = expires.ToLocalTime();
            }

            cookies.AddOrUpdateCookie(created);
        }
        else
        {
            _early.Add(() => SetCookieAsync(cookie));
        }

        return Task.CompletedTask;
    }

    public Task DeleteCookieAsync(PlatformWebCookie cookie)
    {
        if (Cookies is { } cookies)
        {
            cookies.DeleteCookiesWithDomainAndPath(cookie.Name, cookie.Domain, cookie.Path);
        }
        else
        {
            _early.Add(() => DeleteCookieAsync(cookie));
        }

        return Task.CompletedTask;
    }

    public Task DeleteAllCookiesAsync()
    {
        if (Cookies is { } cookies)
        {
            cookies.DeleteAllCookies();
        }
        else
        {
            _early.Add(() => DeleteAllCookiesAsync());
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
    }
}

/// <summary>
/// A WebView2 view: its controller is created asynchronously in the host window (<see cref="SetHost"/>); what is asked
/// before it exists (placement, navigation, scripts) is kept and applied when it is ready.
/// </summary>
internal sealed class WebView2View : IPlatformWebView
{
    private readonly WebView2Context _context;
    private readonly IPlatformWebViewClient _client;
    private readonly SynchronizationContext? _thread;
    private readonly List<Action<CoreWebView2>> _pending = new();
    private readonly HashSet<Action<bool?>> _permissions = new();
    private readonly Dictionary<string, string> _userScripts = new();
    private readonly Dictionary<string, Task<string>> _userScriptIds = new();
    private CoreWebView2Environment? _environment;
    private CoreWebView2Controller? _controller;
    private PlatformWebSettings _settings = new();
    private System.Drawing.Rectangle _bounds;
    private bool _visible = true;
    private double _zoom = 1;
    private uint _background = 0xFFFFFFFF;
    private nint _hwnd;
    private bool _creating;
    private bool _disposed;

    internal WebView2View(WebView2Context context, IPlatformWebViewClient client)
    {
        _context = context;
        _client = client;
        _thread = SynchronizationContext.Current;
    }

    internal CoreWebView2? Core => _controller?.CoreWebView2;

    public PlatformWebPresentation Presentation => PlatformWebPresentation.NativeView;

    public string UserAgent => Core?.Settings.UserAgent ?? _settings.UserAgent ?? string.Empty;

    // ── Placement ────────────────────────────────────────────────────────────

    public void SetHost(IPlatformWindow? window)
    {
        nint hwnd = window?.Handle ?? 0;
        if (hwnd == _hwnd || _disposed)
        {
            return;
        }

        _hwnd = hwnd;
        if (_controller is { } controller)
        {
            if (hwnd != 0)
            {
                controller.ParentWindow = hwnd;
            }

            controller.IsVisible = hwnd != 0 && _visible;
        }
        else if (hwnd != 0 && !_creating)
        {
            _creating = true;
            _ = CreateAsync();
        }
    }

    private async Task CreateAsync()
    {
        try
        {
            CoreWebView2Environment environment = await _context.Environment.ConfigureAwait(true);
            _environment = environment;
            CoreWebView2ControllerOptions options = environment.CreateCoreWebView2ControllerOptions();
            options.IsInPrivateModeEnabled = _context.Options.Ephemeral;
            CoreWebView2Controller controller = await environment.CreateCoreWebView2ControllerAsync(_hwnd, options).ConfigureAwait(true);
            if (_disposed)
            {
                controller.Close();
                return;
            }

            _controller = controller;
            Ready(controller);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"MAUI NT: WebView2 did not start: {ex.Message}");
            _client.OnProcessFailed(PlatformWebProcessFailure.Terminated);
        }
    }

    private void Ready(CoreWebView2Controller controller)
    {
        controller.Bounds = _bounds;
        controller.IsVisible = _visible;
        controller.ZoomFactor = _zoom;
        controller.DefaultBackgroundColor = System.Drawing.Color.FromArgb(unchecked((int)_background));
        CoreWebView2 core = controller.CoreWebView2;
        Apply(core, _settings);
        foreach (string scheme in SchemeFilters())
        {
            // All sources: without them WebView2 leaves out what a frame of another origin loads.
            core.AddWebResourceRequestedFilter(scheme, CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        }

        core.NavigationStarting += OnNavigationStarting;
        core.ContentLoading += (_, e) => _client.OnContentLoading(e.NavigationId);
        core.SourceChanged += (_, e) => _client.OnSourceChanged(core.Source, e.IsNewDocument);
        core.HistoryChanged += (_, _) => _client.OnHistoryChanged(core.CanGoBack, core.CanGoForward);
        core.DOMContentLoaded += (_, e) => _client.OnDomContentLoaded(e.NavigationId);
        core.NavigationCompleted += (_, e) => _client.OnNavigationCompleted(e.NavigationId, e.IsSuccess, e.HttpStatusCode,
            (int)e.WebErrorStatus is >= 0 and <= (int)PlatformWebError.UnexpectedError ? (PlatformWebError)(int)e.WebErrorStatus : PlatformWebError.Unknown);
        core.DocumentTitleChanged += (_, _) => _client.OnTitleChanged(core.DocumentTitle);
        core.WebMessageReceived += (_, e) => _client.OnWebMessage(e.WebMessageAsJson, e.Source);
        core.WebResourceRequested += OnWebResourceRequested;
        core.NewWindowRequested += OnNewWindowRequested;
        core.PermissionRequested += OnPermissionRequested;
        core.BasicAuthenticationRequested += OnBasicAuthenticationRequested;
        core.WindowCloseRequested += (_, _) => _client.OnCloseRequested();
        core.ProcessFailed += (_, e) => _client.OnProcessFailed(e.ProcessFailedKind switch
        {
            CoreWebView2ProcessFailedKind.RenderProcessUnresponsive => PlatformWebProcessFailure.Unresponsive,
            CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited => PlatformWebProcessFailure.Crashed,
            _ => PlatformWebProcessFailure.Terminated,
        });
        core.StatusBarTextChanged += (_, _) => _client.OnStatusTextChanged(core.StatusBarText);
        foreach (KeyValuePair<string, string> script in _userScripts)
        {
            _userScriptIds[script.Key] = core.AddScriptToExecuteOnDocumentCreatedAsync(script.Value);
        }

        _context.CookiesReady();
        foreach (Action<CoreWebView2> action in _pending)
        {
            action(core);
        }

        _pending.Clear();
    }

    private IEnumerable<string> SchemeFilters()
    {
        foreach (PlatformWebScheme scheme in _context.Options.Schemes)
        {
            yield return scheme.Name + ":*";
        }
    }

    public void SetBounds(double x, double y, double width, double height, double scale)
    {
        _bounds = new System.Drawing.Rectangle((int)Math.Round(x * scale), (int)Math.Round(y * scale), (int)Math.Round(width * scale), (int)Math.Round(height * scale));
        if (_controller is { } controller)
        {
            controller.Bounds = _bounds;
        }
    }

    public void SetVisible(bool visible)
    {
        _visible = visible;
        if (_controller is { } controller)
        {
            controller.IsVisible = visible;
        }
    }

    public void SetFocus(bool focused)
    {
        if (focused)
        {
            _controller?.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
        }
    }

    public void SetZoom(double zoom)
    {
        _zoom = zoom;
        if (_controller is { } controller)
        {
            controller.ZoomFactor = zoom;
        }
    }

    public void SetBackgroundColor(uint argb)
    {
        // WebView2 refuses a color that is neither opaque nor fully transparent.
        _background = argb >> 24 == 0 ? argb : argb | 0xFF000000;
        if (_controller is { } controller)
        {
            controller.DefaultBackgroundColor = System.Drawing.Color.FromArgb(unchecked((int)_background));
        }
    }

    // ── Content ──────────────────────────────────────────────────────────────

    /// <summary>Runs <paramref name="action"/> now, or once the view is ready.</summary>
    private void With(Action<CoreWebView2> action)
    {
        if (_disposed)
        {
            return;
        }

        if (Core is { } core)
        {
            action(core);
        }
        else
        {
            _pending.Add(action);
        }
    }

    public void Navigate(string uri) => With(core => core.Navigate(uri));

    public void LoadHtml(string html) => With(core => core.NavigateToString(html));

    public void Reload() => With(core => core.Reload());

    public void Stop() => With(core => core.Stop());

    public void GoBack() => With(core => core.GoBack());

    public void GoForward() => With(core => core.GoForward());

    public Task<string> ExecuteScriptAsync(string script)
    {
        var result = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        With(async core =>
        {
            try
            {
                result.TrySetResult(await core.ExecuteScriptAsync(script).ConfigureAwait(true));
            }
            catch (Exception ex)
            {
                result.TrySetException(ex);
            }
        });
        return result.Task;
    }

    public void AddUserScript(string id, string source)
    {
        RemoveUserScript(id);
        _userScripts[id] = source;
        if (Core is { } core)
        {
            _userScriptIds[id] = core.AddScriptToExecuteOnDocumentCreatedAsync(source);
        }
    }

    public async void RemoveUserScript(string id)
    {
        _userScripts.Remove(id);
        if (_userScriptIds.Remove(id, out Task<string>? added) && Core is { } core)
        {
            try
            {
                core.RemoveScriptToExecuteOnDocumentCreated(await added.ConfigureAwait(true));
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
            }
        }
    }

    public void PostWebMessage(string json) => With(core => core.PostWebMessageAsJson(json));

    public void ApplySettings(PlatformWebSettings settings)
    {
        _settings = settings;
        if (Core is { } core)
        {
            Apply(core, settings);
        }
    }

    private static void Apply(CoreWebView2 core, PlatformWebSettings settings)
    {
        core.Settings.IsScriptEnabled = settings.ScriptEnabled;
        core.Settings.IsWebMessageEnabled = settings.WebMessageEnabled;
        core.Settings.AreDevToolsEnabled = settings.DevToolsEnabled;
        core.Settings.AreDefaultContextMenusEnabled = settings.ContextMenusEnabled;
        core.Settings.AreDefaultScriptDialogsEnabled = settings.ScriptDialogsEnabled;
        if (settings.UserAgent is { Length: > 0 } agent)
        {
            core.Settings.UserAgent = agent;
        }
    }

    public void OpenDevTools() => With(core => core.OpenDevToolsWindow());

    public async Task<bool> CapturePngAsync(Stream png)
    {
        if (Core is not { } core)
        {
            return false;
        }

        await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, png).ConfigureAwait(true);
        return true;
    }

    // Frames and forwarded input are for frame-presenting engines: WebView2 has its own window.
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

    // ── Requests the client answers (maybe later, from any thread) ───────────

    /// <summary>Runs <paramref name="action"/> on the view's thread (WebView2's objects belong to it).</summary>
    private void OnThread(Action action)
    {
        if (_thread is null || SynchronizationContext.Current == _thread)
        {
            action();
        }
        else
        {
            _thread.Post(_ => action(), null);
        }
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        var headers = new List<KeyValuePair<string, string>>();
        foreach (KeyValuePair<string, string> header in e.RequestHeaders)
        {
            headers.Add(header);
        }

        // WebView2 decides a navigation in its event (no deferral): an answer that comes later lets it go on.
        bool? decided = null;
        _client.OnNavigationStarting(
            new PlatformWebNavigation { Id = e.NavigationId, Uri = e.Uri, IsUserInitiated = e.IsUserInitiated, IsRedirected = e.IsRedirected, Headers = headers },
            allow => decided ??= allow);
        e.Cancel = decided == false;
    }

    private void OnWebResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var headers = new List<KeyValuePair<string, string>>();
        foreach (KeyValuePair<string, string> header in e.Request.Headers)
        {
            headers.Add(header);
        }

        byte[]? body = null;
        if (e.Request.Content is { } content)
        {
            using var copy = new MemoryStream();
            content.CopyTo(copy);
            body = copy.ToArray();
        }

        var request = new PlatformWebRequest
        {
            Uri = e.Request.Uri,
            Method = e.Request.Method,
            Headers = headers,
            Body = body,
            IsMainFrameDocument = e.ResourceContext == CoreWebView2WebResourceContext.Document,
        };
        CoreWebView2Deferral deferral = e.GetDeferral();
        _client.OnResourceRequested(request, response => OnThread(() =>
        {
            if (_environment is { } environment)
            {
                if (response is null)
                {
                    e.Response = environment.CreateWebResourceResponse(null, 404, "Not Found", string.Empty);
                }
                else
                {
                    var lines = new System.Text.StringBuilder();
                    foreach (KeyValuePair<string, string> header in response.Headers)
                    {
                        lines.Append(header.Key).Append(": ").Append(header.Value).Append("\r\n");
                    }

                    e.Response = environment.CreateWebResourceResponse(new MemoryStream(response.Body), response.StatusCode, response.ReasonPhrase, lines.ToString());
                }
            }

            deferral.Complete();
        }));
    }

    private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        CoreWebView2Deferral deferral = e.GetDeferral();
        _client.OnNewWindowRequested(e.Uri, e.IsUserInitiated, handled => OnThread(() =>
        {
            e.Handled = handled;
            deferral.Complete();
        }));
    }

    private void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
    {
        PlatformWebPermission permission = e.PermissionKind switch
        {
            CoreWebView2PermissionKind.Microphone => PlatformWebPermission.Microphone,
            CoreWebView2PermissionKind.Camera => PlatformWebPermission.Camera,
            CoreWebView2PermissionKind.Geolocation => PlatformWebPermission.Geolocation,
            CoreWebView2PermissionKind.Notifications => PlatformWebPermission.Notifications,
            CoreWebView2PermissionKind.OtherSensors => PlatformWebPermission.OtherSensors,
            CoreWebView2PermissionKind.ClipboardRead => PlatformWebPermission.ClipboardRead,
            _ => PlatformWebPermission.Unknown,
        };
        CoreWebView2Deferral deferral = e.GetDeferral();
        void Answer(bool? decision)
        {
            // Answered already, or the view is closed (Dispose).
            if (!_permissions.Remove(Answer))
            {
                return;
            }

            if (decision is { } allow)
            {
                e.State = allow ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;

                // The application is asked each time, as on the other systems; Edge would keep its answer for the site.
                e.SavesInProfile = false;
            }

            deferral.Complete();
        }

        _permissions.Add(Answer);
        _client.OnPermissionRequested(permission, e.Uri, e.IsUserInitiated, decision => OnThread(() => Answer(decision)));
    }

    private void OnBasicAuthenticationRequested(object? sender, CoreWebView2BasicAuthenticationRequestedEventArgs e)
    {
        CoreWebView2Deferral deferral = e.GetDeferral();
        _client.OnAuthenticationRequested(e.Uri, e.Challenge, credentials => OnThread(() =>
        {
            if (credentials is { } given)
            {
                e.Response.UserName = given.UserName;
                e.Response.Password = given.Password;
            }
            else
            {
                e.Cancel = true;
            }

            deferral.Complete();
        }));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _pending.Clear();
        foreach (Action<bool?> answer in new List<Action<bool?>>(_permissions))
        {
            answer(false);
        }

        _context.Removed(this);
        _controller?.Close();
        _controller = null;
    }
}
