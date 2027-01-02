// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Color = System.Drawing.Color;
using LinearGradientBrush = System.Drawing.Drawing2D.LinearGradientBrush;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;
using SizeF = System.Drawing.SizeF;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace CustomMaterials;

/// <summary>Ribbed glass: every rib is a lens that shows more of the picture than is behind it.</summary>
public sealed class RibbedGlassStyle : BackdropStyle
{
	/// <summary>Gets or sets the width of a rib.</summary>
	public float RibWidth { get; set; } = 12F;

	/// <summary>Gets or sets how much more than itself a rib shows: 0 is flat glass.</summary>
	public float Strength { get; set; } = 2F;

	/// <summary>Gets or sets the blur of what is behind the glass.</summary>
	public float BlurRadius { get; set; } = 1.5F;

	/// <inheritdoc/>
	protected override float Reach => (RibWidth * Strength / 2F) + (3F * BlurRadius) + 2F;

	/// <inheritdoc/>
	protected override void Paint(Graphics graphics, Bitmap backdrop, RectangleF backdropBounds, GraphicsPath shape, RectangleF bounds, float cornerRadius)
	{
		// The backdrop is in pixels of the screen, everything else in units.
		float scale = backdrop.Width / backdropBounds.Width;
		ImageEffects.GaussianBlur(backdrop, new Rectangle(0, 0, backdrop.Width, backdrop.Height), BlurRadius * scale, BlurEdgeMode.Duplicate);

		using Bitmap glass = new((int)MathF.Ceiling(bounds.Width * scale), (int)MathF.Ceiling(bounds.Height * scale), PixelFormat.Format32bppPArgb);
		using (Graphics g = Graphics.FromImage(glass))
		{
			g.PixelOffsetMode = PixelOffsetMode.Half;
			float left = (bounds.X - backdropBounds.X) * scale, top = (bounds.Y - backdropBounds.Y) * scale;
			int rib = Math.Max(2, (int)MathF.Round(RibWidth * scale));
			float more = rib * Strength / 2F;
			using LinearGradientBrush light = new(new Rectangle(0, 0, rib, 1), Color.Empty, Color.Empty, LinearGradientMode.Horizontal);
			light.InterpolationColors = new ColorBlend
			{
				Positions = [0F, 0.25F, 0.6F, 1F],
				Colors = [Color.FromArgb(50, Color.White), Color.FromArgb(70, Color.White), Color.FromArgb(0, Color.Black), Color.FromArgb(70, Color.Black)],
			};
			for (int x = 0; x < glass.Width; x += rib)
			{
				g.DrawImage(backdrop, new RectangleF(x, 0, rib, glass.Height), new RectangleF(left + x - more, top, rib + (2F * more), glass.Height), GraphicsUnit.Pixel);
			}

			g.FillRectangle(light, 0, 0, glass.Width, glass.Height);
		}

		// Filling the shape keeps its edge smooth.
		using TextureBrush brush = new(glass, WrapMode.Clamp);
		brush.TranslateTransform(bounds.X, bounds.Y);
		brush.ScaleTransform(1F / scale, 1F / scale);
		graphics.FillPath(brush, shape);
		using SolidBrush tint = new(Tint);
		graphics.FillPath(tint, shape);
	}
}
