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
			app.Screenshot();
		}
		Border Bar(string button)
		{
			Element at = app.Find(button);
			while (at is not Border border || border.Material is null) at = at.Parent;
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

		var board = new Board();
		((HeadlessPlatform)PlatformServices.Current).Clipboard = board;
		byte[] Png(int width, int height)
		{
			using var bitmap = new System.Drawing.Bitmap(width, height);
			using (var g = System.Drawing.Graphics.FromImage(bitmap)) g.Clear(System.Drawing.Color.Teal);
			using var stream = new MemoryStream();
			bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
			return stream.ToArray();
		}
		void Enter(string name, string text)
		{
			var entry = app.Find<Entry>(name);
			entry.Text = text;
			((IEntryController)entry).SendCompleted();
			app.DoEvents();
			app.Screenshot();
		}
		void Fling(string name, string switchName)
		{
			Click(name);
			app.Find<Switch>(switchName).IsToggled = true;
			app.DoEvents();
		}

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
			check($"{name}: opening another picture asks before changes are lost", () =>
			{
				Reset();
				board.Content = new() { Png = Png(300, 200) };
				Tap(200, 890);
				Click("Delete");
				Click("Open a picture");
				Click("Paste");
				app.Press("Escape");
				var stayed = page.Scene.Source.Width != 300 && page.Scene.Layers.Length == 2 && page.Unsaved;
				Click("Paste");
				app.Press("Enter");
				app.WaitUntil(() => page.Scene.Source.Width == 300);
				return stayed && page.Scene.Layers.IsEmpty && !page.Unsaved;
			});
			check($"{name}: another photo under the same marks is checked before it goes out", () =>
			{
				Reset();
				var mask = page.Scene.Layers[^1].Mark.Bounds;
				board.Content = new() { Png = Png(1520, 2020) };
				Fling("Open a picture", "Keep the marks and the background");
				Click("Paste");
				app.WaitUntil(() => page.Scene.Source.Width == 1520);
				var moved = page.Scene.Layers[^1].Mark.Bounds;
				var scaled = page.Scene.Layers.Length == 3 && Math.Abs(moved.X - 2 * mask.X) < 2 && Math.Abs(moved.Width - 2 * mask.Width) < 2;
				board.Content = null;
				app.Press("Ctrl+C");
				app.DoEvents();
				app.Screenshot();
				var held = board.Content is null && page.Session.NeedsReview;
				Click("It is fine to share");
				Click("Copy the picture");
				app.WaitUntil(() => board.Content is not null);
				var size = page.Scene.Layout().FrameSize;
				return scaled && held && PhotoAsset.Decode(board.Content!.Png!).Width == (int)Math.Round(size.Width);
			});
			check($"{name}: a mark goes where its numbers say", () =>
			{
				Reset();
				Tap(200, 890);
				Click("Style");
				Enter("X", "100");
				Enter("Height", "90");
				var mark = canvas.Selected!.Mark.Bounds;
				Enter("Width", "99999");
				return mark is { X: 100, Height: 90 } && canvas.Selected!.Mark.Bounds.Right <= page.Scene.Source.Width && app.Find<Entry>("Height").Text == "90";
			});
			check($"{name}: free colors and gradients on a mark", () =>
			{
				Reset();
				Click("Arrow");
				Drag(100, 480, 380, 500);
				Click("Style");
				Click("Color Other");
				Enter("Color Other code", "#123456");
				var free = Last().Color == new InkColor(255, 0x12, 0x34, 0x56);
				Click("Gradient Ocean");
				var gradient = Last().StrokeGradient is { Angle: null };
				Click("Gradient to");
				app.Find<MauiNt.Modern.ColorPicker>("Gradient to picker").Color = Colors.Black;
				app.DoEvents();
				return free && gradient && Last().StrokeGradient!.End == InkColor.Black;
			});
			check($"{name}: the place of the photo and of the background picture", () =>
			{
				Reset();
				Click("Background");
				Click("Fit");
				Click("Down Top");
				var frame = page.Scene.Style.Canvas.Frame;
				var top = page.Scene.Layout().ImageBounds.Y;
				Click("Down Bottom");
				Click("Colors Other");
				Enter("Background color code", "#102030");
				return frame is { Placement: BackgroundImagePlacement.Fit, Vertical: ExportVerticalAlignment.Top } && page.Scene.Layout().ImageBounds.Y > top
					&& page.Scene.Style.Canvas.Primary == new InkColor(255, 0x10, 0x20, 0x30);
			});
			check($"{name}: a style is kept by name and used on another picture", () =>
			{
				var before = EditorPage.Looks;
				try
				{
					Reset(PhotoScene.Open(SamplePictures.Scene().Source));
					Click("Arrow");
					Click("Style");
					Click("Color Purple");
					Click("Background");
					Click("Colors Mint");
					page.Save("Check style");
					Reset(PhotoScene.Open(SamplePictures.Scene().Source));
					Click("Background");
					Click("Style Check style");
					Click("Close the panel");
					Click("Arrow");
					Drag(100, 480, 380, 500);
					return page.Scene.Style.Canvas.Backdrop == LookBackdrop.Solid && Last().Color == ScreenshotPalette.Inks.First(i => i.Name == "Purple").Color;
				}
				finally
				{
					EditorPage.Looks = before;
				}
			});
		}
		check("Closing the window asks when there are changes", () =>
		{
			Reset();
			var clean = new System.ComponentModel.CancelEventArgs();
			page.OnClosing(null, clean);
			Tap(200, 890);
			Click("Delete");
			var changed = new System.ComponentModel.CancelEventArgs();
			page.OnClosing(null, changed);
			app.Press("Escape");
			return !clean.Cancel && changed.Cancel;
		});
		check("Ctrl+V places the picture of the clipboard", () =>
		{
			Reset();
			board.Content = new() { Png = Png(300, 200) };
			Tap(5, 5);
			app.Press("Ctrl+V");
			app.WaitUntil(() => page.Scene.Layers.Length == 4);
			return Last().Tool == EditTool.Image && canvas.Selected?.Image?.Width == 300;
		});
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
				app.WaitUntil(() => { app.Screenshot(); return Nt.GetIsMaterialDark(dock) == dark; }, TimeSpan.FromSeconds(5));
				return Equals(dock.Resources[Nt.MaterialForegroundResource], edge);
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
			Nt.PreferSolid = true;
			var asked = Solid();
			Nt.PreferSolid = false;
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
			app.WaitUntil(() => { app.Screenshot(); return Nt.GetIsMaterialDark(dock); }, TimeSpan.FromSeconds(5));
			((GlassMaterial)dock.Material!).Appearance = MaterialAppearance.Light;
			var (whole, half, none) = (Green(1), Green(.5), Green(0));
			dock.Opacity = 1;
			((GlassMaterial)dock.Material!).Appearance = MaterialAppearance.Automatic;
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

	/// <summary>A clipboard in this process: headless has none of its own.</summary>
	sealed class Board : IPlatformClipboard
	{
		public PlatformClipboardContent? Content { get; set; }
		public string? GetText() => Content?.Text;
		public void SetText(string? text) => Content = new() { Text = text };
		public PlatformClipboardContent? GetContent() => Content;
		public void SetContent(PlatformClipboardContent content) => Content = content;
	}

	static int Right(this TinyClips.Core.Capture.PixelRect crop) => crop.X + crop.Width;
}
