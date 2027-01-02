// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using TinyClips.Core.Capture;
using TinyClips.Core.Editing;
using TinyClips.Photo;
using LineCap = System.Drawing.Drawing2D.LineCap;
using LinearGradientBrush = System.Drawing.Drawing2D.LinearGradientBrush;
using SDColor = System.Drawing.Color;
using SDFont = System.Drawing.Font;

namespace PhotoEditor;

/// <summary>The picture the editor starts with and the background pictures, drawn with System.Drawing.Managed rather than shipped as files.</summary>
static class SamplePictures
{
	public static readonly (string Name, Func<PhotoAsset> Create)[] Backdrops = [("Silk", Once(Silk)), ("Dunes", Once(Dunes)), ("Aurora", Once(Aurora)), ("Paper", Once(Paper))];

	static Func<PhotoAsset> Once(Func<PhotoAsset> create) => new Lazy<PhotoAsset>(create).Get;

	static T Get<T>(this Lazy<T> value) => value.Value;

	/// <summary>A boarding pass with a few marks, to try the tools on.</summary>
	public static PhotoScene Scene(bool phone = false)
	{
		// Smaller on a phone, where the background needs more of the width.
		var size = phone ? .85f : 1;
		var scene = PhotoScene.Open(BoardingPass(size));
		var style = scene.Style.Canvas with { Backdrop = LookBackdrop.Keep, Padding = phone ? 160 : 120, Corners = 36, Shadow = 32, Frame = scene.Style.Canvas.Frame with { Preset = phone ? ExportFramePreset.PortraitNineBySixteen : ExportFramePreset.PortraitThreeByFour } };
		scene = scene with { Backdrop = Backdrops[0].Create(), GalleryId = Backdrops[0].Name, Style = scene.Style with { Canvas = style } };
		void Add(AnnotationSnapshot mark) => scene = scene.Put(Layer.Create(mark));
		Add(PhotoTools.Template(scene, EditTool.Magnify) with { Bounds = new(428 * size, 470 * size, 250 * size, 250 * size), Lens = new(1.9, true) });
		var arrow = PhotoTools.Template(scene, EditTool.Arrow);
		Add(PhotoTools.Segment(arrow with { Arrow = arrow.Arrow with { Bend = -.34 }, Thickness = 9 * size }, new(150 * size, 600 * size), new(408 * size, 634 * size), false));
		Add(PhotoTools.Template(scene, EditTool.Redact) with { Bounds = new(64 * size, 866 * size, 400 * size, 56 * size) });
		return scene;
	}

	static PhotoAsset BoardingPass(float size)
	{
		const int Width = 760, Height = 1010;
		using var bitmap = Gdi.Canvas((int)(Width * size), (int)(Height * size));
		using (var g = Gdi.Open(bitmap))
		{
			g.Clear(SDColor.FromArgb(252, 252, 255));
			g.ScaleTransform(size, size);
			SDColor ink = SDColor.FromArgb(24, 32, 66), muted = SDColor.FromArgb(98, 106, 130), blue = SDColor.FromArgb(36, 84, 190);
			using var near = new StringFormat(StringFormat.GenericTypographic);
			void Text(string text, float x, float y, float height, SDColor color, bool bold = false)
			{
				using var font = new SDFont(FontFamily.GenericSansSerif, height, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
				using var brush = new SolidBrush(color);
				g.DrawString(text, font, brush, x, y, near);
			}
			using (var band = new LinearGradientBrush(new System.Drawing.Point(0, 0), new System.Drawing.Point(Width, 0), SDColor.FromArgb(24, 44, 122), blue))
				g.FillRectangle(band, 0, 0, Width, 116);
			Text("NORTHWIND AIR", 64, 38, 32, SDColor.White, true);
			Text("BOARDING PASS", 64, 158, 24, muted, true);
			Text("OSL", 64, 200, 118, ink, true);
			Text("LIS", 500, 200, 118, ink, true);
			using (var plane = new Pen(blue, 5) { DashStyle = DashStyle.Dot, EndCap = LineCap.ArrowAnchor })
				g.DrawLine(plane, 340, 266, 460, 266);
			Text("Oslo", 68, 330, 30, muted);
			Text("Lisbon", 504, 330, 30, muted);
			using (var rule = new Pen(SDColor.FromArgb(214, 218, 230), 2)) g.DrawLine(rule, 64, 402, Width - 64, 402);
			Text("Boards", 64, 430, 28, muted);
			Text("18:25", 64, 468, 52, ink, true);
			Text("Gate", 520, 430, 28, muted);
			Text("B2", 518, 564, 54, blue, true);
			using (var cut = new Pen(SDColor.FromArgb(178, 184, 202), 3) { DashPattern = [5, 4] }) g.DrawLine(cut, 24, 776, Width - 24, 776);
			Text("Passenger", 64, 816, 28, muted);
			Text("Ingrid Solberg", 70, 870, 42, ink, true);
			var random = new Random(7);
			using var bar = new SolidBrush(ink);
			for (var x = 500; x < Width - 64;)
			{
				var w = random.Next(2, 8);
				g.FillRectangle(bar, x, 820, w, 130);
				x += w + random.Next(3, 8);
			}
		}
		return PhotoAsset.From(bitmap);
	}

	/// <summary>A picture computed pixel by pixel, from the position (0 to 1) to red, green and blue (0 to 1).</summary>
	static PhotoAsset Paint(Func<float, float, (float R, float G, float B)> color)
	{
		const int Side = 960;
		var pixels = new byte[Side * Side * 4];
		static byte Byte(float v) => (byte)(Math.Clamp(v, 0, 1) * 255 + .5f);
		for (var y = 0; y < Side; y++)
			for (var x = 0; x < Side; x++)
			{
				var (r, g, b) = color(x / (float)Side, y / (float)Side);
				var i = (y * Side + x) * 4;
				(pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (Byte(b), Byte(g), Byte(r), 255);
			}
		using var bitmap = Gdi.Canvas(Side, Side);
		var data = bitmap.LockBits(new(0, 0, Side, Side), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
		for (var y = 0; y < Side; y++) Marshal.Copy(pixels, y * Side * 4, data.Scan0 + y * data.Stride, Side * 4);
		bitmap.UnlockBits(data);
		return PhotoAsset.From(bitmap);
	}

	// Two lengths of cloth over the dark, one down the left side and one across the top: in each, the folds run along it, with the
	// light on their slopes and a bright rim where one turns over the next.
	static PhotoAsset Silk() => Paint(static (x, y) =>
	{
		(float R, float G, float B) c = (.008f + .012f * x, .02f + .05f * (1 - y) * y, .11f + .22f * y * (1 - .4f * x));
		static float Smooth(float from, float to, float v) { v = Math.Clamp((v - from) / (to - from), 0, 1); return v * v * (3 - 2 * v); }
		void Cloth(float across, float along, float folds, float phase)
		{
			if (across is < 0 or >= 1) return;
			var t = folds * across + .35f * MathF.Sin(2.3f * along + phase) + .16f * MathF.Sin(5.1f * along + 2 * phase);
			var fold = t - MathF.Floor(t);
			var index = MathF.Floor(t);
			// Dark in the valley, rising to the crest, then the next fold's shadow.
			var light = .1f + .9f * MathF.Pow(Smooth(0, .8f, fold), 1.5f) * (1 - Smooth(.84f, 1, fold));
			light *= .72f + .28f * MathF.Sin(1.9f * index + 2.6f * along + phase);
			light += .12f * MathF.Sin(31 * t + 3 * along) * light;
			var rim = MathF.Exp(-MathF.Pow((fold - .84f) / .022f, 2)) * (.35f + .65f * Smooth(.2f, .9f, MathF.Sin(1.3f * along + index + phase) * .5f + .5f));
			var edge = Smooth(1, .985f, across);
			rim = Math.Max(rim, MathF.Exp(-MathF.Pow((across - .985f) / .01f, 2)) * .8f);
			c = (c.R + edge * (.02f + .13f * light + .35f * rim - c.R), c.G + edge * (.05f + .32f * light + .42f * rim - c.G), c.B + edge * (.2f + .78f * light + .3f * rim - c.B));
		}
		// Across the top: a swag that hangs lower at two places.
		Cloth(y / (.2f + .07f * MathF.Sin(9.4f * x - 2.6f) + .05f * x), 1.6f * x, 2.2f, 2.1f);
		// Down the side: wide at the top, narrow in the middle, wider again at the floor.
		Cloth(x / (.27f + .2f * MathF.Pow(1 - y, 3) + .13f * MathF.Pow(y, 3)), 1.5f * y, 3.6f, .7f);
		return c;
	});

	static PhotoAsset Dunes() => Paint(static (x, y) =>
	{
		(float R, float G, float B) c = (.98f - .1f * y, .8f - .16f * y, .66f + .1f * y);
		for (var i = 0; i < 5; i++)
		{
			var line = .36f + i * .14f + .07f * MathF.Sin(4.2f * x + i * 2.4f) + .025f * MathF.Sin(11 * x + i * 5);
			if (y < line) continue;
			var shade = Math.Clamp(1 - (y - line) * 2.2f, 0, 1) * (.75f + .25f * MathF.Cos(4.2f * x + i * 2.4f));
			c = (.45f + .5f * shade - .05f * i, .22f + .36f * shade - .03f * i, .26f + .14f * shade);
		}
		return c;
	});

	static PhotoAsset Aurora() => Paint(static (x, y) =>
	{
		float Glow(float cx, float cy, float size) => MathF.Exp(-((x - cx) * (x - cx) + (y - cy) * (y - cy)) / (size * size));
		float a = Glow(.15f, .2f, .5f), b = Glow(.9f, .25f, .45f), c = Glow(.55f, .95f, .55f);
		return (.06f + .2f * a + .75f * b + .35f * c, .05f + .75f * a + .25f * b + .2f * c, .16f + .55f * a + .6f * b + .8f * c);
	});

	static PhotoAsset Paper() => Paint(static (x, y) =>
	{
		var fibre = .012f * MathF.Sin(190 * x + 23 * MathF.Sin(31 * y)) + .012f * MathF.Sin(170 * y + 19 * MathF.Sin(37 * x));
		var v = .95f + fibre - .06f * y;
		return (v, v * .975f, v * .93f);
	});
}
