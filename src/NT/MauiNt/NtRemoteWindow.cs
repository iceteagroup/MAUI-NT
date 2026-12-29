// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Net.WebSockets;
using MauiNt.Platform.Dialogs;
using MauiNt.Platform.Remote;
using MauiWindow = Microsoft.Maui.Controls.Window;

namespace MauiNt;

/// <summary>A file of the page that shows a window (<see cref="NtRemoteWindow.PageFileAsync"/>).</summary>
/// <param name="ContentType">The value of its Content-Type header.</param>
/// <param name="Headers">The other headers it is to be served with: lines that end in CRLF.</param>
/// <param name="Body">What is in it.</param>
public sealed record NtRemotePageFile(string ContentType, string Headers, byte[] Body);

/// <summary>
/// Shows a window of the running application in a web page, and takes it back: the window that is open on the computer goes on
/// in the page as it is, with what is open and typed in it, at the size of the page (docs/REMOTE.md, "A window of a running
/// application"). Meanwhile the computer shows that it is away, and a press there brings it back; so does the end of the page.
/// </summary>
/// <remarks>
/// The page is the remote backend's (<see cref="PageFileAsync"/>), and the application says who may connect: it serves the page's
/// files and hands over the socket of a page it let in (<see cref="ServeAsync"/>). Nothing listens by itself. One window is
/// shown in one page at a time: a new page takes the window from the last one.
/// </remarks>
/// <example>
/// <code>
/// var remote = new NtRemoteWindow(window) { AwayTitle = "This window is on your phone" };
/// remote.Changed += (_, _) => ShowWhereItIs(remote.IsShown);
/// // for GET requests:                  await NtRemoteWindow.PageFileAsync(path)
/// // for the WebSocket at /ws:          await remote.ServeAsync(socket, cancel);
/// </code>
/// </example>
public sealed class NtRemoteWindow
{
	readonly MauiWindow _window;
	readonly NtUiLoop _loop;
	Session? _session;
	NtWindowHost? _host;

	/// <summary>Prepares <paramref name="window"/> for being shown elsewhere. UI thread.</summary>
	public NtRemoteWindow(MauiWindow window)
	{
		ArgumentNullException.ThrowIfNull(window);
		_window = window;
		_loop = NtUiLoop.Current ?? throw new InvalidOperationException("MAUI NT: a window is shown remotely from the UI thread, once the application runs.");
	}

	/// <summary>Gets the window that is shown in a page now, or null.</summary>
	internal static NtRemoteWindow? Current { get; private set; }

	/// <summary>Gets whether a page shows the window now.</summary>
	public bool IsShown => _session is not null;

	/// <summary>Gets whether that page is a phone's or a tablet's (its first pointer is a finger).</summary>
	public bool IsTouchPage => IsShown && MauiNt.Platform.Remote.Remote.IsTouchUserInterface;

	/// <summary>Raised on the UI thread when a page got the window, and when the window is back.</summary>
	public event EventHandler? Changed;

	/// <summary>Gets or sets what the computer shows in the window's place while it is away.</summary>
	public string AwayTitle { get; set; } = "This window is shown in a web page.";

	/// <summary>Gets or sets what it says under that: a press brings the window back.</summary>
	public string AwayHint { get; set; } = "Click here to bring it back.";

	/// <summary>Gets or sets what the page shows once the window was taken back.</summary>
	public string TakenText { get; set; } = "The window is on the computer again.";

	/// <summary>Gets or sets what the page shows once another page got the window.</summary>
	public string ElsewhereText { get; set; } = "The window is shown somewhere else now.";

	/// <summary>
	/// Gives the window to the page at the other end of <paramref name="socket"/>, and completes when the page is gone or the
	/// window was taken back. Any thread. The application has decided before that this page may have the window.
	/// </summary>
	/// <returns>True when the window was taken from the page (<see cref="TakeBack"/>, a press on the computer, another page); false when the page went.</returns>
	public async Task<bool> ServeAsync(WebSocket socket, CancellationToken cancel = default)
	{
		ArgumentNullException.ThrowIfNull(socket);
		using var session = new Session(this, _loop);
		try
		{
			await session.Remote.ServeAsync(socket, () => _loop.Post(() => Take(session)), cancel).ConfigureAwait(false);
		}
		finally
		{
			var over = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			_loop.Post(() =>
			{
				session.IsOver = true;
				if (_session == session)
					Return(null);
				session.Remote.Dispose();
				over.SetResult();
			});
			// (an application that ends meanwhile runs nothing more)
			await Task.WhenAny(over.Task, Task.Delay(TimeSpan.FromSeconds(5))).ConfigureAwait(false);
		}
		return session.WasTaken;
	}

	/// <summary>Brings the window back to the computer; the page says so. UI thread.</summary>
	public void TakeBack() => Return(TakenText);

	/// <summary>Opens a link where the window is shown: in the page's browser. False when the window is at home, or the link is not one a page opens.</summary>
	public bool OpenUri(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);
		return IsShown && uri.IsAbsoluteUri && MauiNt.Platform.Remote.Remote.OpenUri(uri.AbsoluteUri);
	}

	/// <summary>
	/// Lets the user choose files where the window is shown, such as a photo of their phone: they are uploaded, and the paths are those of
	/// the copies here. The other file dialogs of a window that is shown elsewhere are about the files of this computer. None when the user
	/// chose none, or the window is at home. UI thread.
	/// </summary>
	public async Task<IReadOnlyList<string>> PickFilesThereAsync(PlatformFileDialogRequest request)
	{
		ArgumentNullException.ThrowIfNull(request);
		if (_session is not { } session || PlatformDialogs.For(session.Remote.Platform) is not { } dialogs)
			return [];
		var result = await dialogs.ShowFileDialogAsync(request).ConfigureAwait(true);
		return result.Status == PlatformDialogStatus.Accepted ? result.Paths : [];
	}

	/// <summary>
	/// A file of the page: <c>/</c> or <c>/index.html</c>, and its scripts. The page opens a WebSocket at <c>/ws</c> of the address it
	/// came from. While the window is shown there, <c>/app/</c> has the application's packaged files, which a HybridWebView of the window
	/// loads in the page. Null for anything else. Any thread.
	/// </summary>
	public static async Task<NtRemotePageFile?> PageFileAsync(string path)
	{
		ArgumentNullException.ThrowIfNull(path);
		if (RemoteSession.PageFile(path) is var (type, body))
			return new NtRemotePageFile(type, RemoteSession.PageHeaders, body);
		const string app = "/" + NtHybridWebView.AwayFolder;
		if (Current is null || !path.StartsWith(app, StringComparison.Ordinal) || await NtHybridWebView.AwayFileAsync(path[app.Length..]).ConfigureAwait(false) is not var (fileType, file))
			return null;
		return new NtRemotePageFile(fileType, AppHeaders, file);
	}

	// (the application's own pages have no policy at home either; only the page that shows the window may frame them)
	const string AppHeaders = "Content-Security-Policy: frame-ancestors 'self'\r\nX-Frame-Options: SAMEORIGIN\r\n";

	void Take(Session session)
	{
		if (session.IsOver || NtWindow.HostOf(_window) is not { } host)
		{
			session.WasTaken = true;
			session.Remote.End(TakenText);
			return;
		}
		// one page at a time: the last one says that the window went on
		Current?.Return(Current.ElsewhereText);
		_session = session;
		_host = host;
		Current = this;
		host.GoRemote(session.Remote, this);
		Changed?.Invoke(this, EventArgs.Empty);
	}

	void Return(string? said)
	{
		if (_session is not { } session)
			return;
		_session = null;
		if (Current == this)
			Current = null;
		if (said is not null)
		{
			session.WasTaken = true;
			session.Remote.End(said);
		}
		_host?.ComeHome();
		_host = null;
		Changed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>A page, from its connection to its end: what it says is read by the loop of the computer's own platform.</summary>
	sealed class Session : IDisposable
	{
		readonly NtUiLoop _loop;
		int _asked;

		internal Session(NtRemoteWindow owner, NtUiLoop loop)
		{
			_loop = loop;
			Remote.Woken += OnWoken;
			Owner = owner;
		}

		internal NtRemoteWindow Owner { get; }

		internal RemoteSession Remote { get; } = new();

		internal bool IsOver { get; set; }

		internal bool WasTaken { get; set; }

		void OnWoken()
		{
			if (Interlocked.Exchange(ref _asked, 1) != 0)
				return;
			_loop.Post(() =>
			{
				Volatile.Write(ref _asked, 0);
				if (!IsOver && Owner._session == this)
					Remote.ProcessEvents();
			});
		}

		public void Dispose() => Remote.Woken -= OnWoken;
	}
}
