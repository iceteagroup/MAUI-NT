// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Brush = System.Drawing.Brush;
using Color = System.Drawing.Color;
using LinearGradientBrush = System.Drawing.Drawing2D.LinearGradientBrush;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;
using SizeF = System.Drawing.SizeF;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace CustomMaterials;

/// <summary>A wall of bricks; red by default.</summary>
public sealed class BrickStyle : SurfaceStyle
{
	private const int Columns = 4;
	private const int Rows = 6;

	// The pattern is drawn with more pixels than units, so that it stays sharp on a high-resolution screen.
	private const float Detail = 2F;

	/// <summary>Gets or sets the size of a brick with its joint.</summary>
	public SizeF BrickSize { get; set; } = new(44F, 16F);

	/// <summary>Gets or sets the width of the joints between the bricks.</summary>
	public float JointWidth { get; set; } = 2.5F;

	/// <summary>Gets or sets the color of the joints.</summary>
	public Color JointColor { get; set; } = Color.FromArgb(203, 196, 186);

	/// <inheritdoc/>
	protected override Color DefaultColor => Color.FromArgb(168, 74, 54);

	/// <inheritdoc/>
	protected override void Paint(Graphics graphics, GraphicsPath shape, RectangleF bounds, float cornerRadius)
	{
		// The bricks: a tile that repeats from the upper left corner of the plate. Filling the shape keeps its edge smooth.
		using (Bitmap tile = CreateTile())
		using (TextureBrush bricks = new(tile, WrapMode.Tile))
		{
			bricks.TranslateTransform(bounds.X, bounds.Y);
			bricks.ScaleTransform(Columns * BrickSize.Width / tile.Width, Rows * BrickSize.Height / tile.Height);
			graphics.FillPath(bricks, shape);
		}

		// Light from above. Highlight is the strength that the user of the style asks for.
		int light = (int)(70F * Math.Min(Highlight, 1F));
		using LinearGradientBrush shade = new(RectangleF.Inflate(bounds, 1F, 1F), Color.FromArgb(light, Color.White), Color.FromArgb(50, Color.Black), LinearGradientMode.Vertical);
		graphics.FillPath(shade, shape);
	}

	private Bitmap CreateTile()
	{
		float width = BrickSize.Width * Detail, height = BrickSize.Height * Detail, joint = JointWidth * Detail;
		Bitmap tile = new(Math.Max(1, (int)MathF.Round(Columns * width)), Math.Max(1, (int)MathF.Round(Rows * height)), PixelFormat.Format32bppPArgb);
		using Graphics g = Graphics.FromImage(tile);
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.Clear(JointColor);

		// The same bricks every time, or the wall would flicker when it is drawn again.
		Random random = new(3);
		for (int row = 0; row < Rows; row++)
		{
			for (int column = 0; column < Columns; column++)
			{
				using SolidBrush body = new(Shade(Color, (random.NextSingle() * 0.36F) - 0.2F));
				using Pen lit = new(Color.FromArgb(60, Color.White), Detail), dark = new(Color.FromArgb(70, Color.Black), Detail);
				RectangleF brick = new((column * width) + (joint / 2F), (row * height) + (joint / 2F), width - joint, height - joint);

				// Every other row is moved by half a brick; its last brick continues at the other side of the tile.
				brick.X += row % 2 == 0 ? 0F : width / 2F;
				DrawBrick(g, brick, body, lit, dark);
				if (brick.Right > tile.Width)
				{
					brick.X -= tile.Width;
					DrawBrick(g, brick, body, lit, dark);
				}
			}
		}

		return tile;
	}

	private static void DrawBrick(Graphics g, RectangleF brick, Brush body, Pen lit, Pen dark)
	{
		g.FillRectangle(body, brick);
		g.DrawLine(lit, brick.Left, brick.Top + (Detail / 2F), brick.Right, brick.Top + (Detail / 2F));
		g.DrawLine(dark, brick.Left, brick.Bottom - (Detail / 2F), brick.Right, brick.Bottom - (Detail / 2F));
	}

	// Lighter (to white, 1) or darker (to black, -1).
	private static Color Shade(Color color, float amount)
	{
		int Mix(int value) => (int)(value + (((amount > 0F ? 255 : 0) - value) * Math.Abs(amount)));
		return Color.FromArgb(Mix(color.R), Mix(color.G), Mix(color.B));
	}
}
