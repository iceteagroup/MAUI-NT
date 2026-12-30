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
/// Drop shadows: the coverage (alpha) of what casts the shadow, blurred with SDM's Gaussian blur, tinted with the shadow's
/// color and composited under the caster at its device offset. A shadow larger than <see cref="MaxPixels"/> with its margins
/// is blurred at a lower resolution and drawn scaled up. An application that turns SDM's GPU package on
/// (IceTeaGroup.SystemDrawing-NT.Gpu, <c>GpuAcceleration.Mode</c>) has the large blurs done there when that is faster.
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
	/// (draw it at <see cref="Extent"/>); null when the caster is larger than <see cref="MaxCasterPixels"/>.
	/// </summary>
	public static Bitmap? Create(Bitmap source, float sigma, GdiColor color)
	{
		sigma = Sigma(sigma);
		if (!Fits(source.Width, source.Height, sigma))
			return null;
		var (size, scale, pad) = Layout(source.Width, source.Height, sigma);
		var shadow = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
		if (scale == 1 && WindowPresenter.CanPresent(source))
			DrawTinted(source, shadow, pad, color);
		else
			Tint(source, shadow, scale, pad, color);
		ImageEffects.GaussianBlur(shadow, new Rectangle(0, 0, size.Width, size.Height), sigma / scale);
		return shadow;
	}

	/// <summary>
	/// The shadow of a filled <paramref name="path"/> in device pixels inside <paramref name="bounds"/> (its pixel box), as
	/// <see cref="Create(Bitmap, float, GdiColor)"/> makes it of a bitmap. Only its coverage is blurred: a quarter of the work.
	/// </summary>
	public static Bitmap? Create(GraphicsPath path, Rectangle bounds, float sigma, GdiColor color)
	{
		sigma = Sigma(sigma);
		if (!Fits(bounds.Width, bounds.Height, sigma))
			return null;
		var (size, scale, pad) = Layout(bounds.Width, bounds.Height, sigma);
		var shadow = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
		using var graphics = SdmGraphics.CreateGraphics(shadow);
		graphics.TranslateTransform(pad, pad);
		graphics.ScaleTransform(1f / scale, 1f / scale);
		graphics.TranslateTransform(-bounds.X, -bounds.Y);
		ImageEffects.DropShadow(graphics, path, color, sigma, System.Drawing.PointF.Empty);
		return shadow;
	}

	// The size a shadow is blurred at, with its margins; the resolution divisor; and the margin at that resolution.
	static (Size Size, int Scale, int Pad) Layout(int width, int height, float sigma)
	{
		var scale = Scale(width, height, sigma);
		var pad = (int)Ceiling(Pad(sigma), scale);
		return (new Size((int)Ceiling(width, scale) + 2 * pad, (int)Ceiling(height, scale) + 2 * pad), scale, pad);
	}

	// Tint for a source that SDM's GPU package holds: a color matrix draws the same pixels there, without a copy to memory.
	static void DrawTinted(Bitmap source, Bitmap shadow, int pad, GdiColor color)
	{
		using var graphics = GdiGraphics.FromImage(shadow);
		graphics.CompositingMode = CompositingMode.SourceCopy;
		using var attributes = new ImageAttributes();
		attributes.SetColorMatrix(new ColorMatrix
		{
			Matrix00 = 0,
			Matrix11 = 0,
			Matrix22 = 0,
			Matrix33 = color.A / 255f,
			Matrix40 = color.R / 255f,
			Matrix41 = color.G / 255f,
			Matrix42 = color.B / 255f,
		});
		graphics.DrawImage(source, new Rectangle(pad, pad, source.Width, source.Height), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
	}

	// The alpha of the source in the shadow's color, inside the margins.
	static void Tint(Bitmap source, Bitmap shadow, int scale, int pad, GdiColor color)
	{
		var columns = (int)Ceiling(source.Width, scale);
		var coverage = ArrayPool<int>.Shared.Rent(columns);
		var row = ArrayPool<int>.Shared.Rent(source.Width);
		// The color at every coverage.
		Span<int> tints = stackalloc int[256];
		for (var i = 0; i < tints.Length; i++)
		{
			var a = i / 255f * color.A / 255f;
			tints[i] = ((int)MathF.Round(255 * a) << 24) | ((int)MathF.Round(color.R * a) << 16) | ((int)MathF.Round(color.G * a) << 8) | (int)MathF.Round(color.B * a);
		}
		var data = source.LockBits(new Rectangle(0, 0, source.Width, source.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
		var target = shadow.LockBits(new Rectangle(pad, pad, shadow.Width - 2 * pad, shadow.Height - 2 * pad), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
		try
		{
			for (var top = 0; top < source.Height; top += scale)
			{
				// Each pixel covers scale × scale source pixels: their mean coverage.
				Array.Clear(coverage, 0, columns);
				for (var y = top; y < Math.Min(top + scale, source.Height); y++)
				{
					Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, source.Width);
					for (var x = 0; x < source.Width; x++)
						coverage[scale == 1 ? x : x / scale] += (int)((uint)row[x] >> 24);
				}
				var pixels = scale * scale;
				for (var x = 0; x < columns; x++)
					coverage[x] = tints[(coverage[x] + pixels / 2) / pixels];
				Marshal.Copy(coverage, 0, target.Scan0 + top / scale * target.Stride, columns);
			}
		}
		finally
		{
			shadow.UnlockBits(target);
			source.UnlockBits(data);
			ArrayPool<int>.Shared.Return(coverage);
			ArrayPool<int>.Shared.Return(row);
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
}
