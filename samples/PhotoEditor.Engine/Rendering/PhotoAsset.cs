// Copyright (c) 2026 James Montemagno. Ported to System.Drawing.Managed by Ice Tea Group LLC.
// Licensed under the MIT license (TinyClips/LICENSE).

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TinyClips.Photo;

/// <summary>A decoded picture, upright: premultiplied BGRA, and never written to.</summary>
public sealed class PhotoAsset
{
	public const int MaximumBytes = 128 * 1024 * 1024;
	public const int MaximumEdge = 16383;
	public const long MaximumPixels = 32_000_000;

	const int OrientationTag = 0x0112;

	internal ScreenshotBackgroundPixels Pixels { get; }
	public int Width => Pixels.Width;
	public int Height => Pixels.Height;
	public PixelRect Extent => new(0, 0, Width, Height);

	/// <summary>Whether every pixel is opaque.</summary>
	internal bool IsOpaque { get; }

	PhotoAsset(byte[] pixels, int width, int height)
	{
		Pixels = new(pixels, width, height);
		IsOpaque = Opaque(pixels);
	}

	static bool Opaque(byte[] pixels)
	{
		foreach (var pixel in MemoryMarshal.Cast<byte, uint>(pixels))
			if (pixel < 0xFF000000)
				return false;
		return true;
	}

	public static async Task<byte[]> ReadAsync(Stream source, CancellationToken token = default)
	{
		if (source.CanSeek && source.Length > MaximumBytes) throw new PhotoLimitException();
		using var buffer = new MemoryStream();
		var chunk = new byte[65536];
		int n;
		while ((n = await source.ReadAsync(chunk, token).ConfigureAwait(false)) > 0)
		{
			if (buffer.Length + n > MaximumBytes) throw new PhotoLimitException();
			buffer.Write(chunk, 0, n);
		}
		return buffer.ToArray();
	}

	public static void CheckSize(int width, int height, long budget = MaximumPixels)
	{
		if (width <= 0 || height <= 0) throw new InvalidDataException("Invalid pixel dimensions.");
		if (Math.Max(width, height) > MaximumEdge || (long)width * height > Math.Min(MaximumPixels, budget))
			throw new PhotoLimitException();
	}

	/// <summary>Reads any format SDM reads (PNG, JPEG, WebP, AVIF...), in sRGB and turned as its Exif orientation says.</summary>
	public static PhotoAsset Decode(byte[] data, long budget = MaximumPixels)
	{
		if (data.Length > MaximumBytes) throw new PhotoLimitException();
		Image image;
		try
		{
			image = Image.FromStream(new MemoryStream(data, writable: false), useEmbeddedColorManagement: true);
		}
		catch (Exception e) when (e is ArgumentException or ExternalException or OutOfMemoryException or NotSupportedException)
		{
			throw new InvalidDataException("This file isn't an image that can be read.", e);
		}
		using (image)
		{
			CheckSize(image.Width, image.Height, budget);
			if (Array.IndexOf(image.PropertyIdList, OrientationTag) >= 0 && image.GetPropertyItem(OrientationTag)?.Value is { Length: >= 2 } value)
			{
				var turn = value[0] switch
				{
					2 => RotateFlipType.RotateNoneFlipX,
					3 => RotateFlipType.Rotate180FlipNone,
					4 => RotateFlipType.Rotate180FlipX,
					5 => RotateFlipType.Rotate90FlipX,
					6 => RotateFlipType.Rotate90FlipNone,
					7 => RotateFlipType.Rotate270FlipX,
					8 => RotateFlipType.Rotate270FlipNone,
					_ => RotateFlipType.RotateNoneFlipNone,
				};
				if (turn != RotateFlipType.RotateNoneFlipNone) image.RotateFlip(turn);
			}
			using var bitmap = Gdi.Canvas(image.Width, image.Height);
			using (var g = Graphics.FromImage(bitmap))
			{
				g.CompositingMode = CompositingMode.SourceCopy;
				g.DrawImage(image, new Rectangle(0, 0, image.Width, image.Height));
			}
			return From(bitmap);
		}
	}

	/// <summary>A copy of the bitmap's pixels.</summary>
	public static PhotoAsset From(Bitmap bitmap)
	{
		CheckSize(bitmap.Width, bitmap.Height);
		return new(Copy(bitmap, new(0, 0, bitmap.Width, bitmap.Height)), bitmap.Width, bitmap.Height);
	}

	internal static byte[] Copy(Bitmap bitmap, Rectangle area)
	{
		var pixels = new byte[area.Width * 4 * area.Height];
		var data = bitmap.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
		try
		{
			for (var y = 0; y < area.Height; y++)
				Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * area.Width * 4, area.Width * 4);
		}
		finally
		{
			bitmap.UnlockBits(data);
		}
		return pixels;
	}

	/// <summary>
	/// A bitmap of the crop alone: even a smoothing sampler cannot read across its edges into a hidden part of the original.
	/// </summary>
	internal Bitmap Bitmap(PixelRect? crop = null)
	{
		if (crop.HasValue && crop != Extent && crop != ScreenshotCropFrame.Normalize(crop, Width, Height))
			throw new InvalidDataException("The crop is outside the source.");
		var visible = ScreenshotCropFrame.Resolve(crop, Width, Height);
		return Bitmap(Pixels.BgraPixels, Width, visible);
	}

	internal static Bitmap Bitmap(byte[] pixels, int stridePixels, PixelRect area)
	{
		var bitmap = Gdi.Canvas(area.Width, area.Height);
		var data = bitmap.LockBits(new(0, 0, area.Width, area.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
		try
		{
			for (var y = 0; y < area.Height; y++)
				Marshal.Copy(pixels, ((area.Y + y) * stridePixels + area.X) * 4, data.Scan0 + y * data.Stride, area.Width * 4);
		}
		finally
		{
			bitmap.UnlockBits(data);
		}
		return bitmap;
	}
}

public sealed class PhotoLimitException() : Exception("The image, its layers or the export are larger than 32 megapixels.");
