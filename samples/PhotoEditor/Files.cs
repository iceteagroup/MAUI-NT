// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Essentials;
using MauiNt.Platform.Dialogs;
using TinyClips.Photo;

namespace PhotoEditor;

/// <summary>Pictures in and out: the gallery and the share sheet on phones, file dialogs elsewhere (in the browser, an upload and a download).</summary>
static class Files
{
	public static bool IsPhone => OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();

	public static async Task<PhotoAsset?> OpenAsync(long budget = PhotoAsset.MaximumPixels)
	{
		var file = IsPhone
			? (await MediaPicker.Default.PickPhotosAsync(new() { SelectionLimit = 1 })).FirstOrDefault()
			: await FilePicker.Default.PickAsync(PickOptions.Images);
		if (file is null) return null;
		await using var stream = await file.OpenReadAsync();
		return PhotoAsset.Decode(await PhotoAsset.ReadAsync(stream), budget);
	}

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
