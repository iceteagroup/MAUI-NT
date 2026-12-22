// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using Microsoft.Maui.Storage;

namespace MauiNt.Modern;

// The files that go with the next message: the add button, drop and paste (CanAttach), and the chips above the input.
public partial class ChatBox : IMgFileDropTarget
{
	readonly Dictionary<ChatBoxAttachmentPart, ChatBoxAttachmentChip> _chips = new(ReferenceEqualityComparer.Instance);
	readonly HashSet<ChatBoxAttachmentPart> _watched = new(ReferenceEqualityComparer.Instance);
	int _attachmentUpdate;

	bool AttachmentsReady => Attachments.All(a => a.IsReady);

	bool AcceptsFiles => CanAttach && !IsReadOnly && IsEnabled;

	void OnCanAttachChanged() => UpdateInput();

	void AttachmentsChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		foreach (var gone in _watched.Where(a => !Attachments.Contains(a)).ToArray())
		{
			_watched.Remove(gone);
			gone.PropertyChanged -= AttachmentChanged;
		}
		foreach (var file in Attachments)
		{
			if (_watched.Add(file))
				file.PropertyChanged += AttachmentChanged;
		}
		UpdateAttachments();
	}

	// Progress and errors arrive from any thread.
	void AttachmentChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (Interlocked.Exchange(ref _attachmentUpdate, 1) != 0)
			return;
		Dispatcher.Dispatch(() =>
		{
			Volatile.Write(ref _attachmentUpdate, 0);
			UpdateAttachments();
		});
	}

	void UpdateAttachments()
	{
		UpdateInput();
		foreach (var gone in _chips.Keys.Where(a => !Attachments.Contains(a)).ToArray())
		{
			_attachmentPanel.Remove(_chips[gone]);
			_chips.Remove(gone);
		}
		var index = 0;
		foreach (var file in Attachments.Distinct())
		{
			if (!_chips.TryGetValue(file, out var chip))
				_chips[file] = chip = new ChatBoxAttachmentChip(this, file, () => RemoveAttachment(file));

			// The chips that stay are kept, with the keyboard focus.
			if (index >= _attachmentPanel.Count || !ReferenceEquals(_attachmentPanel[index], chip))
			{
				_attachmentPanel.Remove(chip);
				_attachmentPanel.Insert(index, chip);
			}
			chip.Update();
			index++;
		}
		_attachmentPanel.IsVisible = Attachments.Count > 0;
	}

	void RemoveAttachment(ChatBoxAttachmentPart file)
	{
		Attachments.Remove(file);
		FocusInput();
	}

	// The add button.

	async Task PickFilesAsync()
	{
		var options = new PickOptions { PickerTitle = ModernText.Attach };
		if (NormalizedExtensions() is { Length: > 0 } extensions)
			options.FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>> { [DeviceInfo.Platform] = extensions });
		try
		{
			var picked = await FilePicker.Default.PickMultipleAsync(options);
			if (AttachFiles(picked?.Where(f => f is not null).Select(f => f!.FullPath) ?? [], ChatBoxAttachmentSource.Picker) > 0)
				FocusInput();
		}
		catch (Exception e) when (e is NotSupportedException or PermissionException or FeatureNotSupportedException)
		{
			// There is no picker here, or the user does not allow it: nothing is added.
		}
	}

	string[] NormalizedExtensions() =>
		(AllowedExtensions ?? []).Select(x => x?.Trim().TrimStart('*') ?? "").Where(x => x.Length > 0).Select(x => x[0] == '.' ? x : "." + x).ToArray();

	/// <summary>Adds files as the user does. Returns how many were added.</summary>
	internal int AttachFiles(IEnumerable<string> paths, ChatBoxAttachmentSource source)
	{
		var added = 0;
		foreach (var path in paths)
		{
			if (string.IsNullOrEmpty(path) || Directory.Exists(path))
				continue;
			ChatBoxAttachmentPart file;
			try
			{
				file = ChatBoxAttachmentPart.FromFile(path);
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
			{
				// It is gone, or is not a file.
				continue;
			}
			added += Attach(file, source) ? 1 : 0;
		}
		return added;
	}

	bool Attach(ChatBoxAttachmentPart file, ChatBoxAttachmentSource source)
	{
		var extensions = NormalizedExtensions();
		var e = new ChatBoxAttachmentAddingEventArgs(file, source)
		{
			Cancel = extensions.Length > 0 && !extensions.Contains(Path.GetExtension(file.Name), StringComparer.OrdinalIgnoreCase),
		};
		OnAttachmentAdding(e);
		if (e.Cancel)
			return false;
		Attachments.Add(file);
		if (file.Image is null && ChatBoxThumbnail.IsPicture(file.Name))
			LoadThumbnail(file);
		return true;
	}

	static async void LoadThumbnail(ChatBoxAttachmentPart file)
	{
		// Large pictures take a while to decode.
		if (await Task.Run(() => ChatBoxThumbnail.LoadAsync(file)) is not { } picture || file.Image is not null)
			return;
		var image = ImageSource.FromStream(file.OpenRead);
		MarkupImages.Put(image, picture);
		file.Image = image;
	}

	// Drop.

	bool IMgFileDropTarget.OnFileDragOver(IReadOnlyList<string> files, Point position)
	{
		_dropHint.IsVisible = AcceptsFiles;
		return AcceptsFiles;
	}

	void IMgFileDropTarget.OnFileDragLeave() => _dropHint.IsVisible = false;

	bool IMgFileDropTarget.OnFilesDropped(IReadOnlyList<string> files, string? text, Point position)
	{
		_dropHint.IsVisible = false;
		if (!AcceptsFiles || AttachFiles(files, ChatBoxAttachmentSource.Drop) == 0)
			return false;
		FocusInput();
		return true;
	}

	// Paste: files, or a picture without text.

	async Task<bool> PasteFilesAsync(IMgClipboard clipboard)
	{
		if (!AcceptsFiles)
			return false;
		var (files, png) = await clipboard.GetFilesAsync();
		if (files.Count > 0)
			AttachFiles(files, ChatBoxAttachmentSource.Paste);
		else if (png is not null)
			Attach(ChatBoxAttachmentPart.FromBytes(ModernText.PastedImage, png), ChatBoxAttachmentSource.Paste);
		return files.Count > 0 || png is not null;
	}
}

/// <summary>The pictures of attached files, made small enough to keep.</summary>
internal static class ChatBoxThumbnail
{
	const int LargestSide = 960;
	const long LargestFile = 64L * 1024 * 1024;

	internal static bool IsPicture(string name) => Path.GetExtension(name).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".webp";

	/// <summary>Decodes the picture, on any thread. Returns null when it is not one.</summary>
	internal static async Task<RenderImage?> LoadAsync(ChatBoxAttachmentPart file)
	{
		try
		{
			if (file.Length > LargestFile)
				return null;
			using var content = new MemoryStream();
			using (var stream = file.OpenRead())
				await stream.CopyToAsync(content).ConfigureAwait(false);
			var image = await RenderImage.FromEncodedDataAsync(content.ToArray()).ConfigureAwait(false);
			return image?.Bitmap is { } bitmap && Math.Max(bitmap.Width, bitmap.Height) > LargestSide ? RenderImage.FromBitmap(Shrink(bitmap)) : image;
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or ArgumentException
			or InvalidOperationException or OverflowException or OutOfMemoryException or InvalidDataException or IndexOutOfRangeException)
		{
			// Not a picture, or a broken one: it is shown as a file.
			return null;
		}
	}

	/// <summary>Makes a bitmap fit into the largest size; each pixel is the mean of those it stands for.</summary>
	internal static RenderBitmap Shrink(RenderBitmap source)
	{
		var scale = (double)LargestSide / Math.Max(source.Width, source.Height);
		int width = Math.Max(1, (int)Math.Round(source.Width * scale)), height = Math.Max(1, (int)Math.Round(source.Height * scale));
		var result = new RenderBitmap(width, height);
		for (var y = 0; y < height; y++)
		{
			int top = (int)((long)y * source.Height / height), bottom = Math.Max(top + 1, (int)((long)(y + 1) * source.Height / height));
			for (var x = 0; x < width; x++)
			{
				int left = (int)((long)x * source.Width / width), right = Math.Max(left + 1, (int)((long)(x + 1) * source.Width / width));
				int r = 0, g = 0, b = 0, a = 0, count = (bottom - top) * (right - left);
				for (var sy = top; sy < bottom; sy++)
				{
					var row = source.Pixels.AsSpan((sy * source.RowBytes) + (left * 4), (right - left) * 4);
					for (var i = 0; i < row.Length; i += 4)
					{
						r += row[i];
						g += row[i + 1];
						b += row[i + 2];
						a += row[i + 3];
					}
				}
				var to = result.Pixels.AsSpan((y * result.RowBytes) + (x * 4), 4);
				(to[0], to[1], to[2], to[3]) = ((byte)(r / count), (byte)(g / count), (byte)(b / count), (byte)(a / count));
			}
		}
		return result;
	}
}
