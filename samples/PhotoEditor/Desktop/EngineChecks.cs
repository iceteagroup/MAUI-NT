// Copyright (c) 2026 James Montemagno. Ported to System.Drawing.Managed by Ice Tea Group LLC.
// Licensed under the MIT license (samples/PhotoEditor.Engine/TinyClips/LICENSE).

using System.Drawing;
using System.Drawing.Imaging;
using TinyClips.Core.Capture;
using TinyClips.Core.Editing;
using TinyClips.Photo;
using SDColor = System.Drawing.Color;

using ImageFormat = System.Drawing.Imaging.ImageFormat;

namespace PhotoEditor;

/// <summary>Tiny Clips' tests of its photo engine (PhotoSceneTests.cs), against the same engine drawn with SDM.</summary>
static class EngineChecks
{
	static PhotoAsset Source(SDColor secret, int width = 320, int height = 200)
	{
		using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
		using (var g = Graphics.FromImage(bitmap))
		using (var brush = new SolidBrush(secret))
		{
			g.Clear(SDColor.CornflowerBlue);
			g.FillRectangle(brush, 102, 90, 18, 20);
			g.FillRectangle(brush, 0, 0, 15, height);
		}
		using var stream = new MemoryStream();
		bitmap.Save(stream, ImageFormat.Png);
		return PhotoAsset.Decode(stream.ToArray());
	}

	static PhotoScene Protected(SDColor secret)
	{
		var scene = PhotoScene.Open(Source(secret)) with { Crop = new(15, 20, 230, 165) };
		var solid = PhotoTools.Template(scene, EditTool.Redact) with { Bounds = new(102.4, 90.2, 17.4, 19.6) };
		var lens = PhotoTools.Template(scene, EditTool.Magnify) with { Bounds = new(56, 45, 132, 132) };
		var edge = lens with { Bounds = new(-5, 30, 52, 52), Lens = new(1, false) };
		var blur = solid with { RedactStyle = RedactionStyle.Blur, Bounds = new(92, 84, 46, 29) };
		return scene.Put(Layer.Create(lens)).Put(Layer.Create(edge)).Put(Layer.Create(blur)).Put(Layer.Create(solid));
	}

	static Bitmap Decode(byte[] data) => new(new MemoryStream(data));

	static Bitmap Encoded(PhotoScene scene, PhotoOutput? options = null) => Decode(PhotoRenderer.Encode(scene, options ?? new()));

	static bool Same(SDColor a, SDColor b) => a.ToArgb() == b.ToArgb();

	public static void Run(Action<string, Func<bool>> check)
	{
		check("Pixels under a mask or outside the crop change nothing in lenses, blurs or a scaled export", () =>
		{
			var options = new PhotoOutput(Percent: 81);
			byte[] a = PhotoRenderer.Encode(Protected(SDColor.White), options), b = PhotoRenderer.Encode(Protected(SDColor.Black), options);
			using var bitmap = Decode(a);
			return a.AsSpan().SequenceEqual(b) && bitmap.Width == 186 && bitmap.Height == 134 && Same(bitmap.GetPixel(77, 66), SDColor.Black);
		});
		check("A pixelated part under a mask gives nothing away either", () =>
		{
			static PhotoScene Pixelated(SDColor c)
			{
				var scene = Protected(c);
				return scene with { Layers = [.. scene.Layers.Select(l => l.Mark.RedactStyle == RedactionStyle.Blur ? l with { Mark = l.Mark with { RedactStyle = RedactionStyle.Pixelate } } : l)] };
			}
			return PhotoRenderer.Encode(Pixelated(SDColor.White), new()).AsSpan().SequenceEqual(PhotoRenderer.Encode(Pixelated(SDColor.Black), new()));
		});
		check("A new mask reaches cached lenses and covers inserted images", () =>
		{
			var scene = Protected(SDColor.White);
			using var renderer = new PhotoRenderer();
			using var bitmap = new Bitmap(230, 165, PixelFormat.Format32bppPArgb);
			using (var g = Gdi.Open(bitmap))
			{
				renderer.Draw(g, scene with { Layers = scene.Layers.RemoveAt(3) }, scene.Layout(), 1);
				var overlay = PhotoTools.Template(scene, EditTool.Image) with { Bounds = new(100, 91, 30, 19) };
				scene = scene.Put(Layer.Create(overlay, Source(SDColor.Yellow)));
				g.Clear(SDColor.Transparent);
				renderer.Draw(g, scene, scene.Layout(), 1);
			}
			using var clean = Encoded(scene);
			return Same(bitmap.GetPixel(99, 84), SDColor.Black) && PhotoAsset.From(bitmap).Pixels.BgraPixels.AsSpan().SequenceEqual(PhotoAsset.From(clean).Pixels.BgraPixels);
		});
		check("Replacing the source maps the crop and the marks, and undo brings back the same scene", () =>
		{
			var session = new PhotoSession(Protected(SDColor.White));
			var original = session.Scene;
			var next = Source(SDColor.Red, 680, 400);
			session.Commit(original.Replace(next, original.Propose(next, ReplacementPlacement.FitAndCenter)));
			var mapped = session.Scene.Crop == new PixelRect(50, 40, 460, 330) && Math.Abs(session.Scene.Layers[^1].Mark.Bounds.X - 224.8) < 1e-6;
			session.Undo();
			return mapped && ReferenceEquals(original, session.Scene);
		});
		check("Shapes start with even sides, other tools do not", () =>
		{
			var scene = PhotoScene.Open(Source(SDColor.White));
			var shape = PhotoTools.Template(scene, EditTool.Shape, ShapeKind.Ellipse);
			var center = scene.Image.Center;
			var tap = PhotoTools.Place(scene, shape, center, center);
			var end = new PointD(100, 80);
			return tap.Bounds.Width == tap.Bounds.Height && PhotoTools.Place(scene, shape, center, end).Bounds == new RectD(100, 40, 60, 60)
				&& PhotoTools.Place(scene, PhotoTools.Template(scene, EditTool.Redact), center, end).Bounds == new RectD(100, 80, 60, 20);
		});
		check("A duplicated step takes the next number", () =>
		{
			var scene = PhotoScene.Open(Source(SDColor.White));
			var first = Layer.Create(PhotoTools.Place(scene, PhotoTools.Template(scene, EditTool.Counter), new(100, 60), new(100, 60)));
			var result = scene.Put(first).Put(Layer.Create(first.Mark with { Number = 5 })).Duplicate(first, out var selected);
			return result.Layers[1].Id == selected && result.Layers.Select(l => l.Mark.Number).SequenceEqual([1, 6, 5]);
		});
		check("A text turned into a callout keeps its tip, and its body stays in the crop", () =>
		{
			var scene = PhotoScene.Open(Source(SDColor.White, 680, 400)) with { Crop = new(180, 120, 300, 250) };
			var label = PhotoText.Place(PhotoTools.Template(scene, EditTool.Text) with { Text = "Here" }, new(192, 132), scene.Visible);
			var bubble = PhotoText.Edit(label, label with { Tool = EditTool.Callout, TextBoxStyle = PhotoTools.Template(scene, EditTool.Callout).TextBoxStyle }, scene);
			var final = PhotoText.Edit(bubble, PhotoTools.Resize(bubble, bubble.Bounds with { Width = 140 }), scene);
			return bubble.Bounds.Left >= 180 && bubble.Bounds.Top >= 120 && final.Bounds.Width == 140 && final.Points[0] == bubble.Points[0]
				&& final.Bounds.Left >= 180 && final.Bounds.Right <= 480;
		});
		check("Gradients span the frame and the shape", () =>
		{
			var scene = PhotoScene.Open(Source(SDColor.White));
			var canvas = scene.Style.Canvas with { Backdrop = LookBackdrop.Gradient, Primary = InkColor.Black, Secondary = InkColor.White, Direction = 0, Padding = 20 };
			var shape = PhotoTools.Template(scene, EditTool.Shape) with { Bounds = new(80, 40, 120, 80), FillGradient = new(InkColor.Black, InkColor.White, 90) };
			using var bitmap = Encoded(scene.Put(Layer.Create(shape)) with { Style = scene.Style with { Canvas = canvas } });
			return bitmap.GetPixel(90, 8).R is >= 62 and <= 66 && bitmap.GetPixel(270, 8).R is >= 190 and <= 194
				&& bitmap.GetPixel(160, 80).R is >= 62 and <= 66 && bitmap.GetPixel(160, 120).R is >= 190 and <= 194;
		});
		check("A background is one undo step", () =>
		{
			var session = new PhotoSession(Protected(SDColor.White));
			var original = session.Scene;
			var edit = new PhotoBackgroundEdit(original);
			edit.Use(ScreenshotPalette.Gradients.First(p => p.Id == "ocean"));
			edit.Use(ScreenshotPalette.Solids.First(p => p.Id == "mint"));
			session.Commit(edit.Preview);
			using var bitmap = Encoded(session.Scene);
			session.Undo();
			return Same(bitmap.GetPixel(4, 4), SDColor.FromArgb(105, 219, 158)) && ReferenceEquals(original, session.Scene) && !session.CanUndo;
		});
		check("The spotlight tints the frame, or the opaque parts of the photo", () =>
		{
			using var pixels = new Bitmap(80, 40, PixelFormat.Format32bppArgb);
			pixels.SetPixel(65, 18, SDColor.White);
			using var stream = new MemoryStream();
			pixels.Save(stream, ImageFormat.Png);
			var scene = PhotoScene.Open(PhotoAsset.Decode(stream.ToArray()));
			var canvas = scene.Style.Canvas with { Backdrop = LookBackdrop.Solid, Primary = InkColor.White, Padding = 10 };
			scene = scene with { Style = scene.Style with { Canvas = canvas } };
			var light = PhotoTools.Template(scene, EditTool.Spotlight) with { Bounds = new(20, 10, 30, 20), Spotlight = SpotlightStyle.Default with { IncludeBackground = false, Opacity = .5 } };
			using var local = Encoded(scene.Put(Layer.Create(light)));
			canvas = canvas with { Backdrop = LookBackdrop.None, Primary = null };
			scene = scene with { Style = scene.Style with { Canvas = canvas } };
			using var full = Encoded(scene.Put(Layer.Create(light with { Spotlight = light.Spotlight with { IncludeBackground = true } })));
			return Same(local.GetPixel(70, 28), SDColor.White) && local.GetPixel(75, 28).R is >= 126 and <= 128 && full.GetPixel(5, 5).A == 128 && full.GetPixel(40, 30).A == 0;
		});
		check("A crop neither scales nor drops arrows and labels", () =>
		{
			var scene = PhotoScene.Open(Source(SDColor.White));
			var arrow = PhotoTools.Template(scene, EditTool.Arrow) with { Arrow = ArrowShapeOptions.Tapered with { Bend = .3 } };
			scene = scene.Put(Layer.Create(PhotoTools.Place(scene, arrow, new(100, 60), new(155, 120))));
			var label = PhotoTools.Template(scene, EditTool.Callout, label: CalloutShape.Thought) with { Text = "Read this" };
			scene = scene.Put(Layer.Create(PhotoText.Place(label, new(170, 70), scene.Visible)));
			using Bitmap before = Encoded(scene), after = Encoded(scene with { Crop = new(12, 15, 288, 170) });
			return after.Width == 288 && after.Height == 170 && Same(before.GetPixel(170, 70), after.GetPixel(158, 55));
		});
		check("JPEG and WebP exports open again at their size", () =>
		{
			var scene = Protected(SDColor.White);
			using Bitmap jpeg = Encoded(scene, new(PhotoFormat.Jpeg, 50, 90, InkColor.White)), webp = Encoded(scene, new(PhotoFormat.Webp));
			return jpeg.Width == 115 && webp.Width == 230;
		});
		check("A photo turned by its Exif orientation opens upright", () =>
		{
			using var bitmap = new Bitmap(40, 20, PixelFormat.Format24bppRgb);
			using var stream = new MemoryStream();
			var turned = (PropertyItem)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(PropertyItem));
			(turned.Id, turned.Type, turned.Len, turned.Value) = (0x0112, 3, 2, [6, 0]);
			bitmap.SetPropertyItem(turned);
			bitmap.Save(stream, ImageFormat.Jpeg);
			var asset = PhotoAsset.Decode(stream.ToArray());
			return asset is { Width: 20, Height: 40 };
		});
	}
}
