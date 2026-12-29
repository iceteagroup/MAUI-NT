// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.IO;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform.Remote;

/// <summary>
/// One page that shows a window of an application which runs on another platform (docs/REMOTE.md, "A window of a running
/// application"): the remote backend beside the desktop's, without a loop of its own. The toolkit gives the page's window
/// what it draws, and calls <see cref="ProcessEvents"/> on its UI thread when <see cref="Woken"/> says that something waits.
/// One session at a time: the page of a new one replaces the page of the last.
/// </summary>
public sealed class RemoteSession : IDisposable
{
    private readonly RemoteHost _host;
    private RemotePlatform? _platform;
    private bool _disposed;

    /// <summary>Creates a session that waits for its page (<see cref="ServeAsync"/>).</summary>
    public RemoteSession()
    {
        // (who may connect is decided before the socket is given to the session, and nobody comes back to one that ended)
        _host = new RemoteHost { ClientKeyPolicy = RemoteClientKeyPolicy.Off, Keep = TimeSpan.Zero, LeaveGrace = TimeSpan.Zero };
        _host.Woken = () =>
        {
            if (!_disposed)
            {
                Woken?.Invoke();
            }
        };
    }

    /// <summary>Raised when the page said something, on any thread: the UI thread then calls <see cref="ProcessEvents"/>.</summary>
    public event Action? Woken;

    /// <summary>
    /// Shows the application in the page at the other end of <paramref name="socket"/> until it is gone.
    /// <paramref name="ready"/> is called once, on any thread, when the page said how large it is.
    /// </summary>
    public async Task ServeAsync(WebSocket socket, Action ready, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(socket);
        ArgumentNullException.ThrowIfNull(ready);
        using var over = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        Task serving = _host.ServeAsync(socket, cancel);
        Task known = Task.Run(() =>
        {
            while (!over.IsCancellationRequested)
            {
                if (_host.WaitForClient(TimeSpan.FromMilliseconds(100)))
                {
                    ready();
                    return;
                }
            }
        }, CancellationToken.None);
        try
        {
            await serving.ConfigureAwait(false);
        }
        finally
        {
            await over.CancelAsync().ConfigureAwait(false);
            await known.ConfigureAwait(false);
        }
    }

    /// <summary>The page as a platform with windows; from the UI thread, once the page is ready.</summary>
    public IPlatform Platform
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _platform ??= new RemotePlatform(_host);
        }
    }

    /// <summary>Creates the window that is the page. UI thread.</summary>
    public IPlatformWindow CreateWindow(string title, IPlatformWindowClient client)
        => ((IWindowingPlatform)Platform).CreateWindow(new PlatformWindowOptions { Title = title, ApplicationMain = true }, client);

    /// <summary>Gives the window what the page said since the last call. UI thread.</summary>
    public void ProcessEvents()
    {
        if (!_disposed)
        {
            _platform?.ProcessEvents();
        }
    }

    /// <summary>Tells the page that the application is no longer shown there; it shows <paramref name="text"/> and does not connect again.</summary>
    public void End(string text)
    {
        if (!_disposed)
        {
            _host.Shutdown(text);
        }
    }

    /// <summary>Ends the session. UI thread, after its window was disposed.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _platform?.EndPicks();
        if (ReferenceEquals(RemoteInterop.Remote, _host))
        {
            RemoteInterop.Remote = null;
        }

        _host.Dispose();
    }

    /// <summary>
    /// A file of the page that connects to a session: <c>/</c> and <c>/index.html</c>, and its scripts. The page opens the
    /// WebSocket at <c>/ws</c> of the address it came from. Null for anything else.
    /// </summary>
    public static (string ContentType, byte[] Body)? PageFile(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return RemoteHttp.ClientFile(path, RemoteClientKeyPolicy.Off);
    }

    /// <summary>The headers the page's files are to be served with (lines that end in CRLF).</summary>
    public static string PageHeaders => RemoteHttp.PageHeaders;
}
