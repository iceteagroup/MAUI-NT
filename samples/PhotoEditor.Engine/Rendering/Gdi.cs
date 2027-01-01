// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace TinyClips.Photo;

/// <summary>The engine's points, rectangles and colors as System.Drawing's.</summary>
internal static class Gdi
{
	public static RectangleF F(this RectD r) => new((float)r.X, (float)r.Y, (float)r.Width, (float)r.Height);

	public static PointF F(this PointD p) => new((float)p.X, (float)p.Y);

	public static System.Drawing.Color F(this InkColor c) => System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);

	public static int Alpha(double opacity) => (int)Math.Round(Math.Clamp(opacity, 0, 1) * 255);

	/// <summary>A new 32-bit premultiplied bitmap at 96 dpi, where a pixel is a unit.</summary>
	public static Bitmap Canvas(int width, int height) => new(width, height, PixelFormat.Format32bppPArgb);

	/// <summary>Smooth shapes, pixels that start at whole numbers, and text that scales with the zoom.</summary>
	public static Graphics Open(Image image)
	{
		var g = Graphics.FromImage(image);
		g.PageUnit = GraphicsUnit.Pixel;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.PixelOffsetMode = PixelOffsetMode.Half;
		g.InterpolationMode = InterpolationMode.Bilinear;
		g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
		return g;
	}

	public static void AddRounded(this GraphicsPath path, RectangleF r, float radius)
	{
		var d = Math.Min(2 * radius, Math.Min(r.Width, r.Height));
		if (d <= 0)
		{
			path.AddRectangle(r);
			return;
		}
		path.StartFigure();
		path.AddArc(r.X, r.Y, d, d, 180, 90);
		path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
		path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
		path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
		path.CloseFigure();
	}

	public static GraphicsPath Rounded(RectangleF r, double radius)
	{
		var path = new GraphicsPath();
		path.AddRounded(r, (float)radius);
		return path;
	}

	/// <summary>Draws the image into <paramref name="to"/>; its edge pixels don't fade into what is under them.</summary>
	public static void Blit(this Graphics g, Image image, RectangleF to, double opacity = 1)
	{
		using var attributes = new ImageAttributes();
		attributes.SetWrapMode(WrapMode.TileFlipXY);
		if (opacity < 1)
			attributes.SetColorMatrix(new ColorMatrix { Matrix33 = (float)opacity });
		g.DrawImage(image, [to.Location, new PointF(to.Right, to.Top), new PointF(to.Left, to.Bottom)],
			new RectangleF(0, 0, image.Width, image.Height), GraphicsUnit.Pixel, attributes);
	}

	/// <summary>
	/// Draws the image into <paramref name="to"/> with smooth round corners. A clip has hard ones, and a texture brush doesn't smooth
	/// an image it makes smaller: the part that can be seen is scaled into a layer of the target's own pixels, which then fills the
	/// rounded shape one to one.
	/// </summary>
	public static void BlitRounded(this Graphics g, Bitmap image, RectangleF to, double radius)
	{
		if (radius <= 0)
		{
			g.Blit(image, to);
			return;
		}
		using var path = Rounded(to, radius);
		using var world = g.Transform;
		var m = world.MatrixElements;
		if (m.M12 != 0 || m.M21 != 0 || m.M11 <= 0 || m.M22 <= 0)
		{
			using var texture = new TextureBrush(image, WrapMode.TileFlipXY);
			texture.TranslateTransform(to.X, to.Y);
			texture.ScaleTransform(to.Width / image.Width, to.Height / image.Height);
			g.FillPath(texture, path);
			return;
		}
		RectangleF Device(RectangleF r) => new(r.X * m.M11 + m.M31, r.Y * m.M22 + m.M32, r.Width * m.M11, r.Height * m.M22);
		var target = Device(to);
		var seen = Rectangle.Ceiling(RectangleF.Intersect(target, Device(g.VisibleClipBounds)));
		seen = Rectangle.FromLTRB((int)MathF.Floor(Math.Max(target.Left, seen.Left - 1)), (int)MathF.Floor(Math.Max(target.Top, seen.Top - 1)), seen.Right + 1, seen.Bottom + 1);
		if (seen.Width <= 0 || seen.Height <= 0)
			return;
		using var layer = Canvas(seen.Width, seen.Height);
		using (var inner = Open(layer))
		{
			inner.InterpolationMode = g.InterpolationMode;
			inner.Blit(image, new(target.X - seen.X, target.Y - seen.Y, target.Width, target.Height));
		}
		using var brush = new TextureBrush(layer, WrapMode.Clamp);
		brush.TranslateTransform(seen.X, seen.Y);
		path.Transform(world);
		var saved = g.Save();
		g.ResetTransform();
		g.FillPath(brush, path);
		g.Restore(saved);
	}
}
