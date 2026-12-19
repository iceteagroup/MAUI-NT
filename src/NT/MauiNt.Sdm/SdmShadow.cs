using System.Buffers;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using GdiColor = System.Drawing.Color;
using GdiGraphics = System.Drawing.Graphics;
using Region = System.Drawing.Region;
using Size = System.Drawing.Size;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

namespace Microsoft.Maui.Platform.MauiGraphics.Sdm;

/// <summary>
/// Drop shadows on SDM, which has none of its own: the coverage (alpha) of what casts the shadow, blurred with three box
/// passes (a close Gaussian), tinted with the shadow's color and composited under the caster at its device offset. A
/// shadow larger than <see cref="MaxPixels"/> with its margins is blurred at a lower resolution and drawn scaled up.
/// </summary>
static class SdmShadow
{
	/// <summary>The largest blur drawn (a larger one is drawn as this one): 300 pixels of margin on each side.</summary>
	public const float MaxSigma = 100;

	/// <summary>
	/// The most pixels a shadow is blurred at (the caster and its margins): 16M, 64 MB of coverage. A larger one is
	/// blurred at 1/2, 1/3... of its resolution (a blur that wide loses nothing visible) and drawn scaled up.
	/// </summary>
	public const long MaxPixels = 16L * 1024 * 1024;

	/// <summary>The most pixels a caster may have (a shadow of a larger one is not drawn): 64M, 256 MB of pixels.</summary>
	public const long MaxCasterPixels = 64L * 1024 * 1024;

	/// <summary>The blur drawn for <paramref name="sigma"/>: never negative, at most <see cref="MaxSigma"/>.</summary>
	public static float Sigma(float sigma) => float.IsNaN(sigma) ? 0 : Math.Clamp(sigma, 0, MaxSigma);

	/// <summary>The margin a blur of <paramref name="sigma"/> spreads past its source, in pixels.</summary>
	public static int Pad(float sigma) => Sigma(sigma) <= 0 ? 0 : (int)Math.Ceiling(3 * Sigma(sigma));

	/// <summary>Whether a <paramref name="width"/> × <paramref name="height"/> caster has a shadow to draw.</summary>
	public static bool Fits(int width, int height, float sigma) =>
		width > 0 && height > 0 && (long)width * height <= MaxCasterPixels;

	/// <summary>The size the shadow of a <paramref name="width"/> × <paramref name="height"/> caster is drawn at: the caster and its margins.</summary>
	public static Size Extent(int width, int height, float sigma) => new(width + 2 * Pad(sigma), height + 2 * Pad(sigma));

	/// <summary>The resolution divisor a shadow is blurred at: 1 when it has at most <see cref="MaxPixels"/>.</summary>
	public static int Scale(int width, int height, float sigma)
	{
		long pad = Pad(sigma);
		var scale = 1;
		while ((Ceiling(width, scale) + 2 * Ceiling(pad, scale)) * (Ceiling(height, scale) + 2 * Ceiling(pad, scale)) > MaxPixels)
			scale++;
		return scale;
	}

	static long Ceiling(long value, int divisor) => (value + divisor - 1) / divisor;

	/// <summary>
	/// The shadow of <paramref name="source"/> (32bpp premultiplied): a bitmap <see cref="Pad"/> pixels larger on each
	/// side whose alpha is the source's, blurred, times the color's alpha, at 1/<see cref="Scale"/> of the resolution
	/// (draw it at <see cref="Extent"/>); null when the caster is larger than <see cref="MaxCasterPixels"/>. The working
	/// buffers are pooled: shadows are drawn every frame.
	/// </summary>
	public static Bitmap? Create(Bitmap source, float sigma, GdiColor color)
	{
		sigma = Sigma(sigma);
		if (!Fits(source.Width, source.Height, sigma))
			return null;
		var scale = Scale(source.Width, source.Height, sigma);
		var pad = (int)Ceiling(Pad(sigma), scale);
		var width = (int)Ceiling(source.Width, scale) + 2 * pad;
		var height = (int)Ceiling(source.Height, scale) + 2 * pad;
		sigma /= scale;
		var length = width * height;
		var alpha = ArrayPool<float>.Shared.Rent(length);
		var scratch = sigma > 0 ? ArrayPool<float>.Shared.Rent(length) : null;
		var row = ArrayPool<byte>.Shared.Rent(Math.Max(width, source.Width) * 4);
		try
		{
			Array.Clear(alpha, 0, length);
			var data = source.LockBits(new Rectangle(0, 0, source.Width, source.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
			try
			{
				// Each blurred pixel covers scale × scale source pixels: their mean coverage.
				var weight = 1f / (scale * scale);
				for (var y = 0; y < source.Height; y++)
				{
					Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, source.Width * 4);
					var offset = (y / scale + pad) * width + pad;
					if (scale == 1)
					{
						for (var x = 0; x < source.Width; x++)
							alpha[offset + x] = row[x * 4 + 3];
					}
					else
					{
						for (var x = 0; x < source.Width; x++)
							alpha[offset + x / scale] += row[x * 4 + 3] * weight;
					}
				}
			}
			finally
			{
				source.UnlockBits(data);
			}
			if (scratch is not null)
			{
				foreach (var box in Boxes(sigma))
				{
					BlurRows(alpha, scratch, width, height, box);
					BlurColumns(scratch, alpha, width, height, box);
				}
			}
			var shadow = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
			var target = shadow.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
			try
			{
				for (var y = 0; y < height; y++)
				{
					for (var x = 0; x < width; x++)
					{
						var a = Math.Clamp(alpha[y * width + x] * color.A / 255f, 0, 255) / 255f;
						var i = x * 4;
						row[i] = (byte)MathF.Round(color.B * a);
						row[i + 1] = (byte)MathF.Round(color.G * a);
						row[i + 2] = (byte)MathF.Round(color.R * a);
						row[i + 3] = (byte)MathF.Round(255 * a);
					}
					Marshal.Copy(row, 0, target.Scan0 + y * target.Stride, width * 4);
				}
			}
			finally
			{
				shadow.UnlockBits(target);
			}
			return shadow;
		}
		finally
		{
			ArrayPool<float>.Shared.Return(alpha);
			if (scratch is not null)
				ArrayPool<float>.Shared.Return(scratch);
			ArrayPool<byte>.Shared.Return(row);
		}
	}

	/// <summary>
	/// Draws <paramref name="shadow"/> into <paramref name="destination"/> in device pixels (its <see cref="Extent"/>;
	/// scaled up when it was blurred at a lower resolution), inside <paramref name="deviceClip"/> when there is one, at
	/// <paramref name="opacity"/>.
	/// </summary>
	public static void Draw(GdiGraphics graphics, Bitmap shadow, Rectangle destination, Region? deviceClip, float opacity = 1)
	{
		var state = graphics.Save();
		try
		{
			graphics.ResetTransform();
			if (deviceClip is null)
				graphics.ResetClip();
			else
				graphics.SetClip(deviceClip, CombineMode.Replace);
			graphics.CompositingMode = CompositingMode.SourceOver;
			graphics.InterpolationMode = destination.Size == shadow.Size ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
			graphics.PixelOffsetMode = PixelOffsetMode.Half;
			if (opacity >= 1)
			{
				graphics.DrawImage(shadow, destination, 0, 0, shadow.Width, shadow.Height, GraphicsUnit.Pixel);
			}
			else
			{
				using var attributes = new ImageAttributes();
				attributes.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
				graphics.DrawImage(shadow, destination, 0, 0, shadow.Width, shadow.Height, GraphicsUnit.Pixel, attributes);
			}
		}
		finally
		{
			graphics.Restore(state);
		}
	}

	/// <summary>The current clip of <paramref name="graphics"/> in device pixels, or null when nothing is clipped.</summary>
	public static Region? DeviceClip(GdiGraphics graphics)
	{
		using var clip = graphics.Clip;
		if (clip.IsInfinite(graphics))
			return null;
		var device = clip.Clone();
		using var toDevice = graphics.Transform;
		device.Transform(toDevice);
		return device;
	}

	/// <summary>Three box widths whose passes approximate a Gaussian of <paramref name="sigma"/> (Kovesi's method).</summary>
	static int[] Boxes(float sigma)
	{
		const int n = 3;
		var ideal = Math.Sqrt(12 * sigma * sigma / n + 1);
		var lower = (int)Math.Floor(ideal);
		if (lower % 2 == 0)
			lower--;
		var upper = lower + 2;
		var m = (int)Math.Round((12 * sigma * sigma - n * lower * lower - 4 * n * lower - 3 * n) / (-4.0 * lower - 4));
		var sizes = new int[n];
		for (var i = 0; i < n; i++)
			sizes[i] = i < m ? lower : upper;
		return sizes;
	}

	static void BlurRows(float[] source, float[] target, int width, int height, int box)
	{
		var radius = box / 2;
		for (var y = 0; y < height; y++)
		{
			var row = y * width;
			var sum = 0f;
			for (var x = -radius; x <= radius; x++)
				sum += At(source, row, x, width);
			for (var x = 0; x < width; x++)
			{
				target[row + x] = sum / box;
				sum += At(source, row, x + radius + 1, width) - At(source, row, x - radius, width);
			}
		}
	}

	static void BlurColumns(float[] source, float[] target, int width, int height, int box)
	{
		var radius = box / 2;
		for (var x = 0; x < width; x++)
		{
			var sum = 0f;
			for (var y = -radius; y <= radius; y++)
				sum += y >= 0 && y < height ? source[y * width + x] : 0;
			for (var y = 0; y < height; y++)
			{
				target[y * width + x] = sum / box;
				var add = y + radius + 1;
				var remove = y - radius;
				sum += (add < height ? source[add * width + x] : 0) - (remove >= 0 ? source[remove * width + x] : 0);
			}
		}
	}

	static float At(float[] values, int row, int x, int width) => x >= 0 && x < width ? values[row + x] : 0;
}
