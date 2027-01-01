// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using TinyClips.Core.Capture;
using TinyClips.Core.Editing;
using TinyClips.Photo;

namespace PhotoEditor;

/// <summary>The page itself on the headless backend: real touches, clicks, keys and the wheel, at a phone's size and a window's.</summary>
static class EditorChecks
{
	public static void Run(Action<string, Func<bool>> check)
	{
		using var app = HeadlessApp.Start(MauiProgram.CreateMauiApp);
		var window = app.Windows[0];
		var page = (EditorPage)window.Page!;
		var canvas = page.Canvas;
		var screen = ((HeadlessWindowing)PlatformServices.Current.Windowing!).Windows.Last(w => w.Kind == PlatformWindowKind.TopLevel);

		void Size(double width, double height)
		{
			screen.Resize(width, height);
			app.DoEvents();
			app.Screenshot();
			app.DoEvents();
		}
		void Reset(PhotoScene? scene = null)
		{
			page.Load(scene ?? SamplePictures.Scene());
			app.DoEvents();
			app.Screenshot();
			app.DoEvents();
		}
		void Click(string name)
		{
			app.Click(name);
			app.Screenshot(); // What the click showed gets its place.
			app.DoEvents();
		}
		void Drag(double x1, double y1, double x2, double y2)
		{
			Point from = canvas.Locate(x1, y1), to = canvas.Locate(x2, y2);
			screen.Touch(TouchEventKind.Down, 1, from.X, from.Y);
			for (var i = 1; i <= 6; i++)
				screen.Touch(TouchEventKind.Move, 1, from.X + (to.X - from.X) * i / 6, from.Y + (to.Y - from.Y) * i / 6);
			screen.Touch(TouchEventKind.Up, 1, to.X, to.Y);
			app.DoEvents();
			app.Screenshot();
		}
		void Tap(double x, double y)
		{
			var at = canvas.Locate(x, y);
			screen.Tap(at.X, at.Y);
			app.DoEvents();
		}
		Border Bar(string button)
		{
			Element at = app.Find(button);
			while (at is not Border border || MgGlass.GetMaterial(border) == MgGlassMaterial.None) at = at.Parent;
			return (Border)at;
		}
		static PhotoScene Plain(System.Drawing.Color color)
		{
			using var picture = new System.Drawing.Bitmap(2400, 2400);
			using (var g = System.Drawing.Graphics.FromImage(picture)) g.Clear(color);
			using var file = new MemoryStream();
			picture.Save(file, System.Drawing.Imaging.ImageFormat.Png);
			return PhotoScene.Open(PhotoAsset.Decode(file.ToArray()));
		}
		AnnotationSnapshot Last() => page.Scene.Layers[^1].Mark;

		foreach (var (name, width, height) in new[] { ("phone", 390.0, 780.0), ("window", 1120.0, 780.0) })
		{
			Size(width, height);
			check($"{name}: an arrow is drawn, undone and done again", () =>
			{
				Reset();
				Click("Arrow");
				Drag(100, 480, 380, 500);
				var drawn = page.Scene.Layers.Length == 4 && Last().Tool == EditTool.Arrow && Math.Abs(Last().Points[1].X - 380) < 3;
				Click("Undo");
				var undone = page.Scene.Layers.Length == 3;
				Click("Redo");
				return drawn && undone && page.Scene.Layers.Length == 4;
			});
			check($"{name}: a mark is picked, moved and deleted", () =>
			{
				Reset();
				Tap(200, 890);
				var picked = canvas.Selected?.Mark.Tool == EditTool.Redact;
				var before = canvas.Selected!.Mark.Bounds;
				Drag(200, 890, 260, 860);
				var moved = canvas.Selected!.Mark.Bounds;
				Click("Delete");
				return picked && Math.Abs(moved.X - before.X - 60) < 3 && Math.Abs(moved.Y - before.Y + 30) < 3 && page.Scene.Layers.Length == 2;
			});
			check($"{name}: text is typed, as one step to undo", () =>
			{
				Reset();
				Click("Text");
				app.Find<Editor>("Words").Text = "Be there at six";
				app.DoEvents();
				var typed = Last().Text == "Be there at six";
				Click("Close the panel");
				Click("Undo");
				return typed && Last().Text == "Text";
			});
			check($"{name}: the crop frame cuts the picture", () =>
			{
				Reset();
				Click("Crop");
				Drag(0, 0, 100, 150);
				Click("Apply the crop");
				return page.Scene.Crop is { } crop && Math.Abs(crop.X - 100) < 4 && Math.Abs(crop.Y - 150) < 4 && crop.Right() == 760 && page.Scene.Layers.Length == 3;
			});
			check($"{name}: a background is picked and its padding changed, each one step", () =>
			{
				Reset(PhotoScene.Open(SamplePictures.Scene().Source));
				Click("Background");
				Click("Dunes");
				var picked = page.Scene.GalleryId == "Dunes";
				var padding = page.Scene.Style.Canvas.Padding;
				app.Find<Slider>("Padding").Value = 150;
				app.DoEvents();
				var changed = page.Scene.Style.Canvas.Padding == 150;
				Click("Undo");
				var back = page.Scene.Style.Canvas.Padding == padding;
				Click("Undo");
				return picked && changed && back && page.Scene.Style.Canvas.Backdrop == LookBackdrop.None;
			});
			check($"{name}: two fingers zoom and never draw", () =>
			{
				Reset();
				Click("Pen");
				var scale = canvas.PixelScale;
				Point a = canvas.Locate(300, 400), b = canvas.Locate(420, 400);
				screen.Touch(TouchEventKind.Down, 1, a.X, a.Y);
				screen.Touch(TouchEventKind.Down, 2, b.X, b.Y, primary: false);
				for (var i = 1; i <= 6; i++)
				{
					screen.Touch(TouchEventKind.Move, 1, a.X - i * 5, a.Y);
					screen.Touch(TouchEventKind.Move, 2, b.X + i * 5, b.Y, primary: false);
				}
				screen.Touch(TouchEventKind.Up, 2, b.X + 30, b.Y, primary: false);
				screen.Touch(TouchEventKind.Up, 1, a.X - 30, a.Y);
				app.DoEvents();
				var zoomed = canvas.PixelScale / scale;
				canvas.Fit();
				return zoomed is > 1.6 and < 2.6 && page.Scene.Layers.Length == 3;
			});
		}
		check("A panel stays scrolled where it was after a choice", () =>
		{
			Reset();
			Click("Background");
			screen.Resize(1120, 560);
			app.Screenshot();
			_ = page.PanelScroll!.ScrollToAsync(0, 200, false);
			app.Screenshot();
			Click("Colors Mint");
			app.Screenshot();
			var offset = page.PanelScroll!.ScrollY;
			Click("Close the panel");
			Size(1120, 780);
			return page.Scene.Style.Canvas.Backdrop == LookBackdrop.Solid && Math.Abs(offset - 200) < 60;
		});
		check("The wheel zooms at the pointer", () =>
		{
			Reset();
			var (scale, at) = (canvas.PixelScale, canvas.Locate(600, 800));
			screen.Wheel(at.X, at.Y, 1);
			app.DoEvents();
			var after = canvas.Locate(600, 800);
			return canvas.PixelScale > scale * 1.1 && Math.Abs(after.X - at.X) < 1.5 && Math.Abs(after.Y - at.Y) < 1.5;
		});
		check("The keyboard undoes, duplicates and deletes", () =>
		{
			Reset();
			Tap(200, 890);
			app.Press("Ctrl+D");
			var copied = page.Scene.Layers.Length == 4;
			app.Press("Delete");
			var deleted = page.Scene.Layers.Length == 3;
			app.Press("Ctrl+Z");
			return copied && deleted && page.Scene.Layers.Length == 4;
		});
		check("The symbols on a glass bar are light over a dark picture, and dark over a bright one", () =>
		{
			var dock = Bar("Arrow");
			bool Shows(bool dark)
			{
				var (color, edge) = dark ? (System.Drawing.Color.FromArgb(18, 22, 40), Colors.White) : (System.Drawing.Color.FromArgb(246, 246, 240), Colors.Black);
				Reset(Plain(color));
				canvas.ActualSize();
				app.WaitUntil(() => { app.Screenshot(); return MgGlass.GetIsDark(dock) == dark; }, TimeSpan.FromSeconds(5));
				return Equals(dock.Resources[MgGlass.ForegroundResource], edge);
			}
			return Shows(true) && Shows(false) && Shows(true);
		});
		check("With reduced transparency or increased contrast, and on request, the bars are solid", () =>
		{
			Reset(Plain(System.Drawing.Color.FromArgb(200, 30, 40)));
			canvas.ActualSize();
			var dock = Bar("Arrow");
			// Beside the symbols of the bar at the bottom: red shines through glass, and not through a surface.
			bool Solid()
			{
				app.DoEvents();
				using var picture = new System.Drawing.Bitmap(new MemoryStream(app.Screenshot()));
				var scale = picture.Width / page.Width;
				var pixel = picture.GetPixel((int)((dock.X + dock.Width / 2) * scale), (int)((dock.Y + 4) * scale));
				return Math.Abs(pixel.R - pixel.G) < 24;
			}
			var glass = !Solid();
			var settings = (HeadlessSystemSettings)PlatformServices.Current.SystemSettings;
			settings.SetReduceTransparency(true);
			var reduced = Solid();
			settings.SetReduceTransparency(false);
			MgAccessibilitySettings.IncreaseContrast = true;
			var contrast = Solid();
			MgAccessibilitySettings.IncreaseContrast = false;
			MgGlass.PreferSolid = true;
			var asked = Solid();
			MgGlass.PreferSolid = false;
			return glass && reduced && contrast && asked && !Solid();
		});
		check("A glass bar that fades shows the picture through it", () =>
		{
			Reset(Plain(System.Drawing.Color.FromArgb(200, 30, 40)));
			canvas.ActualSize();
			var dock = Bar("Arrow");
			double Green(double opacity)
			{
				dock.Opacity = opacity;
				app.DoEvents();
				using var picture = new System.Drawing.Bitmap(new MemoryStream(app.Screenshot()));
				var scale = picture.Width / page.Width;
				return picture.GetPixel((int)((dock.X + dock.Width / 2) * scale), (int)((dock.Y + 6) * scale)).G;
			}
			app.WaitUntil(() => { app.Screenshot(); return MgGlass.GetIsDark(dock); }, TimeSpan.FromSeconds(5));
			MgGlass.SetAppearance(dock, MgGlassAppearance.Light);
			var (whole, half, none) = (Green(1), Green(.5), Green(0));
			dock.Opacity = 1;
			MgGlass.SetAppearance(dock, MgGlassAppearance.Automatic);
			return whole > none + 20 && Math.Abs(half - (whole + none) / 2) < 6;
		});
		check("Every tool opens, with its panel", () =>
		{
			foreach (var tool in new[] { "Shape", "Line", "Step", "Pointer", "Spotlight", "Magnifier", "Redact", "Pen" })
			{
				Reset();
				Click(tool);
				Click("Style");
				Drag(140, 480, 300, 600);
				if (page.Scene.Layers.Length != 4 || app.Find<Button>("Close the panel") is null) return false;
			}
			return true;
		});
	}

	static int Right(this TinyClips.Core.Capture.PixelRect crop) => crop.X + crop.Width;
}
