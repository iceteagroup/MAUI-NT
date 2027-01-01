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
	public static PhotoScene Scene()
	{
		var scene = PhotoScene.Open(BoardingPass());
		var style = scene.Style.Canvas with { Backdrop = LookBackdrop.Keep, Padding = 120, Corners = 36, Shadow = 32, Frame = scene.Style.Canvas.Frame with { Preset = ExportFramePreset.PortraitThreeByFour } };
		scene = scene with { Backdrop = Backdrops[0].Create(), GalleryId = Backdrops[0].Name, Style = scene.Style with { Canvas = style } };
		void Add(AnnotationSnapshot mark) => scene = scene.Put(Layer.Create(mark));
		Add(PhotoTools.Template(scene, EditTool.Magnify) with { Bounds = new(428, 470, 250, 250), Lens = new(1.9, true) });
		var arrow = PhotoTools.Template(scene, EditTool.Arrow);
		Add(PhotoTools.Segment(arrow with { Arrow = arrow.Arrow with { Bend = -.34 }, Thickness = 9 }, new(150, 600), new(408, 634), false));
		Add(PhotoTools.Template(scene, EditTool.Redact) with { Bounds = new(64, 866, 400, 56) });
		return scene;
	}

	static PhotoAsset BoardingPass()
	{
		const int Width = 760, Height = 1010;
		using var bitmap = Gdi.Canvas(Width, Height);
		using (var g = Gdi.Open(bitmap))
		{
			g.Clear(SDColor.FromArgb(252, 252, 255));
			SDColor ink = SDColor.FromArgb(24, 32, 66), muted = SDColor.FromArgb(98, 106, 130), blue = SDColor.FromArgb(36, 84, 190);
			using var near = new StringFormat(StringFormat.GenericTypographic);
			void Text(string text, float x, float y, float size, SDColor color, bool bold = false)
			{
				using var font = new SDFont(FontFamily.GenericSansSerif, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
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
		const int Side = 480;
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

	// Folds of cloth: the slope of a few warped waves is the light on them.
	static PhotoAsset Silk() => Paint(static (x, y) =>
	{
		var warp = .22f * MathF.Sin(3.1f * y + 1.2f) + .08f * MathF.Sin(7.3f * y + 4 * x);
		var t = 9.5f * (x + .55f * y + warp);
		var fold = MathF.Cos(t) + .5f * MathF.Cos(2.1f * t + 3 * y) + .22f * MathF.Cos(4.7f * t - 5 * y);
		var light = Math.Clamp(.34f + .3f * fold, 0, 1);
		var shine = MathF.Pow(light, 6);
		var depth = .35f + .65f * (1 - y * .5f);
		return ((.01f + .1f * light + .5f * shine) * depth, (.03f + .25f * light + .5f * shine) * depth, (.2f + .72f * light + .3f * shine) * depth);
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
