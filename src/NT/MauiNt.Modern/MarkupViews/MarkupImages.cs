// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.CompilerServices;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using SD = System.Drawing;

namespace MauiNt.Modern;

/// <summary>The pictures of image sources, loaded once for as long as the source lives.</summary>
internal static class MarkupImages
{
	internal sealed class Loaded
	{
		internal RenderImage? Image { get; set; }

		/// <summary>Image pixels per device independent unit.</summary>
		internal double Scale { get; set; } = 1;

		internal bool IsDone { get; set; }

		internal List<Action> Waiting { get; } = [];

		internal Size Size => Image is null ? Size.Zero : new Size(Image.Width / Scale, Image.Height / Scale);
	}

	static readonly ConditionalWeakTable<ImageSource, Loaded> s_loaded = [];

	/// <summary>The picture of a source. While it loads its image is null; <paramref name="refresh"/> runs when it is there.</summary>
	internal static Loaded Get(ImageSource source, Action refresh)
	{
		if (!s_loaded.TryGetValue(source, out var loaded))
		{
			loaded = new Loaded();
			s_loaded.Add(source, loaded);
			Load(source, loaded);
		}
		if (!loaded.IsDone && !loaded.Waiting.Contains(refresh))
			loaded.Waiting.Add(refresh);
		return loaded;
	}

	/// <summary>Gives a source the picture that was decoded for it already.</summary>
	internal static void Put(ImageSource source, RenderImage image) => s_loaded.AddOrUpdate(source, new Loaded { Image = image, IsDone = true });

	static async void Load(ImageSource source, Loaded loaded)
	{
		// It reports what it cannot load.
		(loaded.Image, loaded.Scale) = await MgImages.LoadAsync(source);
		loaded.IsDone = true;
		var waiting = loaded.Waiting.ToArray();
		loaded.Waiting.Clear();
		foreach (var refresh in waiting)
			refresh();
	}

	/// <summary>The picture as a bitmap of System.Drawing, one pixel per device independent unit.</summary>
	internal static SD.Bitmap? ToBitmap(Loaded loaded)
	{
		if (loaded.Image is not { } image)
			return null;
		var bitmap = image.Bitmap;
		if (bitmap is null && image.Picture is { } picture)
		{
			// A drawing (an SVG image): in the size it asks for.
			var size = loaded.Size;
			bitmap = MgGraphics.Rasterizer?.Invoke(picture, (int)Math.Clamp(Math.Ceiling(size.Width), 1, 4096), (int)Math.Clamp(Math.Ceiling(size.Height), 1, 4096));
		}
		if (bitmap is null)
			return null;
		var result = new SD.Bitmap(bitmap.Width, bitmap.Height, SD.Imaging.PixelFormat.Format32bppPArgb);
		var data = result.LockBits(new SD.Rectangle(0, 0, bitmap.Width, bitmap.Height), SD.Imaging.ImageLockMode.WriteOnly, SD.Imaging.PixelFormat.Format32bppPArgb);
		var row = new byte[bitmap.RowBytes];
		for (var y = 0; y < bitmap.Height; y++)
		{
			bitmap.Pixels.AsSpan(y * bitmap.RowBytes, bitmap.RowBytes).CopyTo(row);
			SwapRedBlue(row);
			System.Runtime.InteropServices.Marshal.Copy(row, 0, data.Scan0 + (y * data.Stride), row.Length);
		}
		result.UnlockBits(data);
		return result;
	}

	/// <summary>The pixels of a bitmap of System.Drawing as an image of the renderer.</summary>
	internal static RenderImage ToImage(SD.Bitmap bitmap)
	{
		var pixels = new byte[bitmap.Width * bitmap.Height * 4];
		CopyPixels(bitmap, pixels);
		return RenderImage.FromPixels(bitmap.Width, bitmap.Height, pixels);
	}

	/// <summary>Copies the pixels of a bitmap of System.Drawing in the order of the renderer's.</summary>
	internal static void CopyPixels(SD.Bitmap bitmap, byte[] pixels)
	{
		int width = bitmap.Width, height = bitmap.Height;
		var data = bitmap.LockBits(new SD.Rectangle(0, 0, width, height), SD.Imaging.ImageLockMode.ReadOnly, SD.Imaging.PixelFormat.Format32bppPArgb);
		try
		{
			for (var y = 0; y < height; y++)
				System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + (y * data.Stride), pixels, y * width * 4, width * 4);
		}
		finally
		{
			bitmap.UnlockBits(data);
		}
		SwapRedBlue(pixels);
	}

	static void SwapRedBlue(Span<byte> pixels)
	{
		foreach (ref var pixel in System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(pixels))
			pixel = (pixel & 0xFF00FF00) | ((pixel & 0xFF) << 16) | ((pixel >> 16) & 0xFF);
	}
}
