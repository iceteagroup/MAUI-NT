using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.Communication;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Authentication;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.Storage;

namespace MauiNt.Essentials;

/// <summary>
/// Opens links, files and other apps: the platform's launcher (Android intents, iOS, the page's window.open), else the
/// desktop's shell (xdg-open on Linux, open on macOS, the shell on Windows).
/// </summary>
sealed class NtLauncher : ILauncher
{
	static MauiNt.Platform.IPlatformLauncher? Native => NtEssentials.Device?.Launcher;

	public Task<bool> CanOpenAsync(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);
		return Native is { } native ? native.CanOpenAsync(uri) : Task.FromResult(uri.IsAbsoluteUri);
	}

	public Task<bool> OpenAsync(Uri uri)
	{
		ArgumentNullException.ThrowIfNull(uri);
		// (a link that is pressed in a page opens where the page is)
		if (NtRemoteWindow.Current?.OpenUri(uri) == true)
			return Task.FromResult(true);
		return Native is { } native ? native.OpenAsync(uri) : Task.FromResult(Shell(uri.IsFile ? uri.LocalPath : uri.AbsoluteUri));
	}

	public Task<bool> OpenAsync(OpenFileRequest request)
	{
		ArgumentNullException.ThrowIfNull(request?.File);
		var file = request.File!;
		return Native is { } native ? native.OpenFileAsync(file.FullPath, file.ContentType) : Task.FromResult(Shell(file.FullPath));
	}

	public async Task<bool> TryOpenAsync(Uri uri)
	{
		try
		{
			return await CanOpenAsync(uri).ConfigureAwait(false) && await OpenAsync(uri).ConfigureAwait(false);
		}
		catch (Exception)
		{
			return false;
		}
	}

	/// <summary>Opens a link or file with the desktop's shell. Returns whether a program took it.</summary>
	internal static bool Shell(string target)
	{
		try
		{
			ProcessStartInfo start = OperatingSystem.IsMacOS() ? new("open", [target])
				: OperatingSystem.IsWindows() ? new(target) { UseShellExecute = true }
				: new("xdg-open", [target]);
			start.RedirectStandardOutput = start.RedirectStandardError = !start.UseShellExecute;
			using var process = Process.Start(start);
			return process is not null;
		}
		catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or PlatformNotSupportedException)
		{
			return false;
		}
	}
}

/// <summary>Web pages in the user's browser (in-app browsers are the system browser on MAUI NT).</summary>
sealed class NtBrowser(NtLauncher launcher) : IBrowser
{
	public Task<bool> OpenAsync(Uri uri, BrowserLaunchOptions options) => launcher.OpenAsync(uri);
}

/// <summary>Maps: the platform's maps app, else OpenStreetMap in the browser (directions with OSRM's planner).</summary>
sealed class NtMap(NtLauncher launcher) : IMap
{
	static MauiNt.Platform.IPlatformMap? Native => NtEssentials.Device?.Map;

	public Task OpenAsync(double latitude, double longitude, MapLaunchOptions options) => Open(latitude, longitude, null, options);

	public Task OpenAsync(Placemark placemark, MapLaunchOptions options)
	{
		ArgumentNullException.ThrowIfNull(placemark);
		return placemark.Location is { } location
			? Open(location.Latitude, location.Longitude, Address(placemark), options)
			: Open(null, null, Address(placemark), options);
	}

	public async Task<bool> TryOpenAsync(double latitude, double longitude, MapLaunchOptions options)
	{
		try
		{
			await OpenAsync(latitude, longitude, options).ConfigureAwait(false);
			return true;
		}
		catch (Exception)
		{
			return false;
		}
	}

	public async Task<bool> TryOpenAsync(Placemark placemark, MapLaunchOptions options)
	{
		try
		{
			await OpenAsync(placemark, options).ConfigureAwait(false);
			return true;
		}
		catch (Exception)
		{
			return false;
		}
	}

	static string Address(Placemark p)
		=> string.Join(", ", new[] { p.Thoroughfare, p.Locality, p.AdminArea, p.PostalCode, p.CountryName }.Where(s => !string.IsNullOrWhiteSpace(s)));

	async Task Open(double? latitude, double? longitude, string? address, MapLaunchOptions? options)
	{
		if (Native is { } native)
		{
			var request = new MauiNt.Platform.PlatformMapRequest
			{
				Latitude = latitude,
				Longitude = longitude,
				Address = address,
				Name = options?.Name,
				NavigationMode = (MauiNt.Devices.NavigationMode)(int)(options?.NavigationMode ?? NavigationMode.None),
			};
			if (await native.OpenAsync(request).ConfigureAwait(false))
				return;
		}

		string url;
		var inv = CultureInfo.InvariantCulture;
		if (latitude is { } lat && longitude is { } lon)
		{
			url = options?.NavigationMode is null or NavigationMode.None
				? string.Format(inv, "https://www.openstreetmap.org/?mlat={0}&mlon={1}#map=16/{0}/{1}", lat, lon)
				: string.Format(inv, "https://www.openstreetmap.org/directions?route=%3B{0}%2C{1}", lat, lon);
		}
		else
		{
			url = "https://www.openstreetmap.org/search?query=" + Uri.EscapeDataString(address ?? string.Empty);
		}
		if (!await launcher.OpenAsync(new Uri(url)).ConfigureAwait(false))
			throw NtEssentials.NotSupported("Map");
	}
}

/// <summary>E-mail: the platform's composer, else a mailto: link (the user's mail program; attachments are not carried).</summary>
sealed class NtEmail(NtLauncher launcher) : IEmail
{
	static MauiNt.Platform.IPlatformEmail? Native => NtEssentials.Device?.Email;

	public bool IsComposeSupported => Native?.IsComposeSupported ?? true;

	public async Task ComposeAsync(EmailMessage? message)
	{
		message ??= new EmailMessage();
		var nt = new MauiNt.Devices.EmailMessage
		{
			Subject = message.Subject,
			Body = message.Body,
			BodyFormat = (MauiNt.Devices.EmailBodyFormat)(int)message.BodyFormat,
			To = message.To ?? [],
			Cc = message.Cc ?? [],
			Bcc = message.Bcc ?? [],
			Attachments = message.Attachments?.Select(a => new MauiNt.Devices.EmailAttachment(a.FullPath, a.ContentType)).ToList() ?? [],
		};
		if (Native is { IsComposeSupported: true } native)
		{
			await native.ComposeAsync(nt).ConfigureAwait(false);
			return;
		}
		if (!await launcher.OpenAsync(new Uri(nt.ToMailtoLink())).ConfigureAwait(false))
			throw NtEssentials.NotSupported("Email");
	}
}

/// <summary>Text messages: the platform's composer, else an sms: link.</summary>
sealed class NtSms(NtLauncher launcher) : ISms
{
	static MauiNt.Platform.IPlatformSms? Native => NtEssentials.Device?.Sms;

	public bool IsComposeSupported => Native?.IsComposeSupported ?? true;

	public async Task ComposeAsync(SmsMessage? message)
	{
		message ??= new SmsMessage();
		if (Native is { IsComposeSupported: true } native)
		{
			await native.ComposeAsync(new MauiNt.Devices.SmsMessage(message.Body, [.. message.Recipients])).ConfigureAwait(false);
			return;
		}
		var link = "sms:" + string.Join(",", message.Recipients.Select(Uri.EscapeDataString))
			+ (string.IsNullOrEmpty(message.Body) ? string.Empty : "?body=" + Uri.EscapeDataString(message.Body));
		if (!await launcher.OpenAsync(new Uri(link)).ConfigureAwait(false))
			throw NtEssentials.NotSupported("Sms");
	}
}

/// <summary>The phone dialer: the platform's, else a tel: link (a softphone, or the phone linked to the desktop).</summary>
sealed class NtPhoneDialer(NtLauncher launcher) : IPhoneDialer
{
	static MauiNt.Platform.IPlatformPhoneDialer? Native => NtEssentials.Device?.PhoneDialer;

	public bool IsSupported => Native?.IsSupported ?? true;

	public void Open(string number)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(number);
		if (Native is { IsSupported: true } native)
		{
			_ = native.OpenAsync(number);
			return;
		}
		_ = launcher.OpenAsync(new Uri("tel:" + Uri.EscapeDataString(number)));
	}
}

/// <summary>
/// Sharing: the platform's share sheet (Android, iOS, the page's navigator.share), else on a desktop the text and link
/// go to the clipboard and files are shown in the file manager.
/// </summary>
sealed class NtShare(NtLauncher launcher) : IShare
{
	static MauiNt.Platform.IPlatformSharing? Native => NtEssentials.Device?.Sharing;

	public Task RequestAsync(ShareTextRequest request)
	{
		ArgumentNullException.ThrowIfNull(request);
		Uri? uri = request.Uri is { Length: > 0 } link ? new Uri(link) : null;
		if (Native is { } native)
			return native.ShareAsync(new MauiNt.Platform.PlatformShareRequest { Title = request.Title ?? request.Subject, Text = request.Text, Uri = uri });
		var text = string.Join(Environment.NewLine, new[] { request.Text, request.Uri }.Where(s => !string.IsNullOrEmpty(s)));
		return Clipboard.Default.SetTextAsync(text);
	}

	public Task RequestAsync(ShareFileRequest request)
	{
		ArgumentNullException.ThrowIfNull(request?.File);
		return Files(request.Title, [request.File!]);
	}

	public Task RequestAsync(ShareMultipleFilesRequest request)
	{
		ArgumentNullException.ThrowIfNull(request?.Files);
		return Files(request.Title, request.Files!);
	}

	Task Files(string? title, IReadOnlyList<ShareFile> files)
	{
		if (Native is { } native)
			return native.ShareAsync(new MauiNt.Platform.PlatformShareRequest { Title = title, Files = [.. files.Select(f => (f.FullPath, (string?)f.ContentType))] });
		// A desktop has no share sheet: show the files where they are.
		var folder = Path.GetDirectoryName(files[0].FullPath);
		return folder is null ? Task.CompletedTask : launcher.OpenAsync(new Uri(folder));
	}
}

/// <summary>
/// Web authentication (OAuth): the platform's (Android custom tabs, iOS ASWebAuthenticationSession), else on a desktop
/// the system browser with a loopback redirect (RFC 8252): the callback URL must be http://127.0.0.1 or
/// http://localhost with a port; maui-nt listens there for the redirect and ends the flow with its parameters.
/// </summary>
sealed class NtWebAuthenticator(NtLauncher launcher) : IWebAuthenticator
{
	public Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions webAuthenticatorOptions)
		=> AuthenticateAsync(webAuthenticatorOptions, CancellationToken.None);

	public async Task<WebAuthenticatorResult> AuthenticateAsync(WebAuthenticatorOptions options, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(options?.Url);
		ArgumentNullException.ThrowIfNull(options.CallbackUrl);
		var callback = options.CallbackUrl;
		if (callback.Scheme != Uri.UriSchemeHttp || !(callback.IsLoopback) || callback.IsDefaultPort)
			throw new FeatureNotSupportedException($"On a desktop, MAUI NT completes web authentication through a loopback redirect: use a callback URL such as http://127.0.0.1:7890/callback (not {callback}).");

		using var listener = new TcpListener(IPAddress.Loopback, callback.Port);
		listener.Start();
		if (!await launcher.OpenAsync(options.Url).ConfigureAwait(false))
			throw NtEssentials.NotSupported("WebAuthenticator");

		while (true)
		{
			using var client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
			using var stream = client.GetStream();
			var buffer = new byte[16384];
			var read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
			var head = Encoding.ASCII.GetString(buffer, 0, read);
			var line = head.Split("\r\n", 2)[0].Split(' ');
			if (line.Length < 2 || !line[1].StartsWith(callback.AbsolutePath, StringComparison.Ordinal))
			{
				await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), cancellationToken).ConfigureAwait(false);
				continue;
			}
			const string page = "<!DOCTYPE html><html><body style=\"font-family:sans-serif\"><p>Signed in. You can close this tab and return to the application.</p></body></html>";
			var bytes = Encoding.UTF8.GetBytes(page);
			await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n"), cancellationToken).ConfigureAwait(false);
			await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
			var uri = new Uri(new Uri(callback.GetLeftPart(UriPartial.Authority)), line[1]);
			return options.ResponseDecoder is { } decoder ? new WebAuthenticatorResult(uri, decoder) : new WebAuthenticatorResult(uri);
		}
	}
}
