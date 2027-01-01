// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;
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
