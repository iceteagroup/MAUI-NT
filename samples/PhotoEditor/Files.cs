// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Essentials;
using MauiNt.Platform;
using MauiNt.Platform.Dialogs;
using TinyClips.Photo;

namespace PhotoEditor;

/// <summary>Where a picture comes from.</summary>
enum PictureSource { Photos, Camera, Files, Clipboard }

/// <summary>Pictures in and out: the gallery, the camera and the share sheet on phones, file dialogs (in the browser, an upload and a download), and the clipboard.</summary>
static class Files
{
	static IPlatform Platform => PlatformServices.Current;

	public static bool IsPhone => OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();

	/// <summary>Whether the clipboard takes pictures: a page's (the browser's and the remote backend's) has text only.</summary>
	public static bool HasClipboard => Platform is { Clipboard: not null } && !OperatingSystem.IsBrowser() && Platform.Name != "Remote";

	/// <summary>The places this device has.</summary>
	public static IEnumerable<PictureSource> Sources
	{
		get
		{
			if (IsPhone) yield return PictureSource.Photos;
			if (IsPhone && MediaPicker.Default.IsCaptureSupported) yield return PictureSource.Camera;
			yield return PictureSource.Files;
			if (HasClipboard) yield return PictureSource.Clipboard;
		}
	}

	public static async Task<PhotoAsset?> OpenAsync(PictureSource source, long budget = PhotoAsset.MaximumPixels)
	{
		if (source == PictureSource.Clipboard) return PhotoAsset.Decode(await PasteAsync(), budget);
		var file = source switch
		{
			PictureSource.Photos => (await MediaPicker.Default.PickPhotosAsync(new() { SelectionLimit = 1 })).FirstOrDefault(),
			PictureSource.Camera => await MediaPicker.Default.CapturePhotoAsync(),
			_ => await FilePicker.Default.PickAsync(PickOptions.Images),
		};
		if (file is null) return null;
		await using var stream = await file.OpenReadAsync();
		return PhotoAsset.Decode(await PhotoAsset.ReadAsync(stream), budget);
	}

	// MAUI's clipboard has text only; the platform's has pictures and files.
	static async Task<byte[]> PasteAsync()
	{
		if (Platform.Clipboard is not { } clipboard) throw new NotSupportedException("There is no clipboard here.");
		var fresh = new TaskCompletionSource();
		clipboard.RefreshThen(fresh.SetResult);
		await fresh.Task;
		var content = clipboard.GetContent();
		if (content?.Png is { Length: > 0 } png) return png;
		if (content?.Files is [{ } path, ..] && File.Exists(path))
		{
			await using var stream = File.OpenRead(path);
			return await PhotoAsset.ReadAsync(stream);
		}
		throw new InvalidDataException("There is no picture on the clipboard.");
	}

	public static void Copy(byte[] png) => Platform.Clipboard?.SetContent(new() { Png = png });

	/// <summary>Saves or shares; false when the user gave up.</summary>
	public static async Task<bool> SaveAsync(byte[] data, PhotoOutput output)
	{
		var name = "picture." + output.Extension;
		if (IsPhone)
		{
			var file = Path.Combine(FileSystem.CacheDirectory, name);
			await File.WriteAllBytesAsync(file, data);
			await Share.Default.RequestAsync(new ShareFileRequest("Picture", new ShareFile(file, output.MimeType)));
			return true;
		}
		var paths = await NtFileDialogs.ShowAsync(new PlatformFileDialogRequest
		{
			Kind = PlatformFileDialogKind.Save, Title = "Save the picture", FileName = name, DefaultExtension = output.Extension,
			Filters = [new(output.Extension.ToUpperInvariant(), ["*." + output.Extension])],
		});
		if (paths is not [{ } path, ..]) return false;
		await File.WriteAllBytesAsync(path, data);
		return true;
	}
}
