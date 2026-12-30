using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.Communication;
using Microsoft.Maui.Media;
using Microsoft.Maui.Storage;
using MauiNt.Platform;
using MauiNt.Platform.Dialogs;

namespace MauiNt.Essentials;

/// <summary>
/// File dialogs for the pickers: the platform's (the remote and browser backends upload from the user's computer, the
/// Windows and macOS backends show the system's, Linux the XDG desktop portal's), else MAUI NT's own drawn dialog
/// (<see cref="NtFileDialogPage"/>), the same on every platform; MAUI NT's while an MCP agent drives the application
/// (<see cref="UseDrawnDialogs"/>).
/// </summary>
public static class NtFileDialogs
{
	/// <summary>Shows an open, save or folder dialog (<see cref="PlatformFileDialogRequest.Kind"/>): the platform's, else MAUI NT's drawn one. Returns the chosen paths, none when cancelled.</summary>
	public static async Task<IReadOnlyList<string>> ShowAsync(PlatformFileDialogRequest request)
	{
		ArgumentNullException.ThrowIfNull(request);
		// A window that is shown elsewhere shows its dialogs there, and they are about this computer's files.
		if (NtRemoteWindow.Current is not null)
			return await NtFileDialogPage.ShowAsync(request).ConfigureAwait(true);
		if (request.Owner is null && NtEssentials.Application?.WindowHosts.LastOrDefault(h => !h.IsClosed) is { } host)
			request.Owner = host.PlatformWindow;
		if (!UseDrawnDialogs && PlatformDialogs.For(NtEssentials.Platform) is { } dialogs)
		{
			PlatformFileDialogResult result;
			try
			{
				result = await dialogs.ShowFileDialogAsync(request).ConfigureAwait(true);
			}
			catch (Exception e) when (e is not OperationCanceledException)
			{
				result = PlatformFileDialogResult.Unavailable;
			}
			if (result.Status == PlatformDialogStatus.Accepted)
				return result.Paths;
			if (result.Status == PlatformDialogStatus.Cancelled)
				return [];
		}
		return await NtFileDialogPage.ShowAsync(request).ConfigureAwait(true);
	}

	/// <summary>
	/// Whether the file dialogs are MAUI NT's own: while an MCP agent drives the application or a script of its command
	/// line runs (an agent cannot work a system dialog), unless <see cref="NativeUI.McpNativeDialogs"/> is true.
	/// </summary>
	internal static bool UseDrawnDialogs
		=> (MauiNt.Mcp.McpAgent.IsRunning || MauiNt.Mcp.McpScript.IsUnattended) && !NativeUI.McpNativeDialogs;

	internal static IReadOnlyList<PlatformFileFilter> Filters(string name, IEnumerable<string>? types)
	{
		var patterns = types?.Select(Pattern).Where(p => p is not null).Cast<string>().Distinct().ToList() ?? [];
		return patterns.Count == 0 || patterns.Contains("*")
			? [new PlatformFileFilter("All files", ["*"])]
			: [new PlatformFileFilter(name, patterns), new PlatformFileFilter("All files", ["*"])];
	}

	// ".png", "png", "*.png" -> "*.png"; MIME types ("image/png", "image/*") -> their extensions.
	static string? Pattern(string type)
	{
		type = type.Trim();
		if (type.Length == 0)
			return null;
		if (type.Contains('/'))
		{
			return type switch
			{
				"*/*" => "*",
				"image/*" => "*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp",
				"video/*" => "*.mp4;*.mov;*.mkv;*.webm;*.avi",
				"application/pdf" => "*.pdf",
				"text/plain" => "*.txt",
				"image/png" => "*.png",
				"image/jpeg" => "*.jpg;*.jpeg",
				_ => null,
			};
		}
		if (type.StartsWith("*.", StringComparison.Ordinal))
			return type;
		return "*." + type.TrimStart('.');
	}
}

/// <summary>Files: <see cref="NtFileDialogs"/>.</summary>
sealed class NtFilePicker : IFilePicker
{
	public async Task<FileResult?> PickAsync(PickOptions? options = null)
		=> (await Pick(options, multiple: false).ConfigureAwait(true)).FirstOrDefault();

	public async Task<IEnumerable<FileResult>?> PickMultipleAsync(PickOptions? options = null)
		=> await Pick(options, multiple: true).ConfigureAwait(true);

	static async Task<List<FileResult>> Pick(PickOptions? options, bool multiple)
	{
		var request = new PlatformFileDialogRequest
		{
			Kind = PlatformFileDialogKind.Open,
			Title = options?.PickerTitle ?? (multiple ? "Choose files" : "Choose a file"),
			Filters = NtFileDialogs.Filters("Supported files", options?.FileTypes?.Value),
			Multiselect = multiple,
		};
		var paths = await NtFileDialogs.ShowAsync(SplitPatterns(request)).ConfigureAwait(true);
		return [.. paths.Select(p => new FileResult(p))];
	}

	// "*.png;*.jpg" patterns given as one: split them.
	internal static PlatformFileDialogRequest SplitPatterns(PlatformFileDialogRequest request)
	{
		request.Filters = [.. request.Filters.Select(f => new PlatformFileFilter(f.Name, [.. f.Patterns.SelectMany(p => p.Split(';', StringSplitOptions.RemoveEmptyEntries))]))];
		return request;
	}
}

/// <summary>Photos and videos: the platform's gallery and camera (Android, iOS), else a file dialog of pictures or videos.</summary>
sealed class NtMediaPicker : IMediaPicker
{
	static IPlatformMediaPicker? Native => NtEssentials.Device?.Media;

	public bool IsCaptureSupported => Native?.CaptureSupported ?? false;

#pragma warning disable CS0618
	public async Task<FileResult?> PickPhotoAsync(MediaPickerOptions? options = null) => (await Pick(PlatformMediaKind.Photo, options, 1).ConfigureAwait(true)).FirstOrDefault();

	public async Task<FileResult?> PickVideoAsync(MediaPickerOptions? options = null) => (await Pick(PlatformMediaKind.Video, options, 1).ConfigureAwait(true)).FirstOrDefault();
#pragma warning restore CS0618

	public Task<List<FileResult>> PickPhotosAsync(MediaPickerOptions? options = null) => Pick(PlatformMediaKind.Photo, options, options?.SelectionLimit ?? 0);

	public Task<List<FileResult>> PickVideosAsync(MediaPickerOptions? options = null) => Pick(PlatformMediaKind.Video, options, options?.SelectionLimit ?? 0);

	public Task<FileResult?> CapturePhotoAsync(MediaPickerOptions? options = null) => Capture(PlatformMediaKind.Photo);

	public Task<FileResult?> CaptureVideoAsync(MediaPickerOptions? options = null) => Capture(PlatformMediaKind.Video);

	static async Task<List<FileResult>> Pick(PlatformMediaKind kind, MediaPickerOptions? options, int limit)
	{
		if (Native is { } native)
		{
			var picked = await native.PickAsync(kind, limit).ConfigureAwait(true);
			return picked?.Select(f => new FileResult(f.FullPath, f.ContentType)).ToList() ?? [];
		}
		var photos = kind == PlatformMediaKind.Photo;
		var request = new PlatformFileDialogRequest
		{
			Kind = PlatformFileDialogKind.Open,
			Title = options?.Title ?? (photos ? "Choose a picture" : "Choose a video"),
			Filters = NtFileDialogs.Filters(photos ? "Pictures" : "Videos", (photos ? FilePickerFileType.Images : FilePickerFileType.Videos).Value),
			Multiselect = limit != 1,
		};
		var paths = await NtFileDialogs.ShowAsync(NtFilePicker.SplitPatterns(request)).ConfigureAwait(true);
		var results = paths.Select(p => new FileResult(p));
		return [.. (limit > 0 ? results.Take(limit) : results)];
	}

	static async Task<FileResult?> Capture(PlatformMediaKind kind)
	{
		if (Native is not { CaptureSupported: true } native)
			throw NtEssentials.NotSupported(kind == PlatformMediaKind.Photo ? "Capturing photos" : "Capturing videos");
		var captured = await native.CaptureAsync(kind).ConfigureAwait(true);
		return captured is null ? null : new FileResult(captured.FullPath, captured.ContentType);
	}
}

/// <summary>Contacts: the platform's address book (Android, iOS); a desktop has none.</summary>
sealed class NtContacts : IContacts
{
	static IPlatformContacts? Native => NtEssentials.Device?.Contacts;

	public async Task<Contact?> PickContactAsync()
	{
		if (Native is not { } native)
			throw NtEssentials.NotSupported("Contacts");
		return await native.PickContactAsync().ConfigureAwait(true) is { } c ? Convert(c) : null;
	}

	public Task<IEnumerable<Contact>> GetAllAsync(CancellationToken cancellationToken = default)
		=> Native is null ? throw NtEssentials.NotSupported("Contacts") : Task.FromResult<IEnumerable<Contact>>([]);

	static Contact Convert(MauiNt.Devices.Contact c) => new(
		c.Id ?? string.Empty, c.NamePrefix ?? string.Empty, c.GivenName ?? string.Empty, c.MiddleName ?? string.Empty,
		c.FamilyName ?? string.Empty, c.NameSuffix ?? string.Empty,
		[.. c.Phones.Select(p => new ContactPhone(p.PhoneNumber))],
		[.. c.Emails.Select(e => new ContactEmail(e.EmailAddress))],
		c.DisplayName);
}
