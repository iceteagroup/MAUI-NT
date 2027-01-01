// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>ResetState takes back the transformations since SaveState, on a GraphicsView and in a recorded picture.</summary>
static class CanvasResetChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		check("a canvas that is reset draws at its place again", DrawsAtItsPlace(app, Moved));
		check("a picture with a reset draws at its place again", DrawsAtItsPlace(app, canvas =>
		{
			using var recorder = new PictureCanvas(0, 0, 200, 60);
			Moved(recorder);
			recorder.Picture.Draw(canvas);
		}));
		check("a canvas can be saved and restored after a reset", DrawsAtItsPlace(app, canvas =>
		{
			canvas.SaveState();
			canvas.ResetState();
			canvas.SaveState();
			canvas.Translate(100, 0);
			canvas.RestoreState();
			Square(canvas);
		}));
	}

	static void Moved(ICanvas canvas)
	{
		canvas.SaveState();
		canvas.Translate(50, 0);
		canvas.SaveState();
		canvas.Translate(50, 0);
		canvas.ResetState();
		Square(canvas);
	}

	static void Square(ICanvas canvas)
	{
		canvas.FillColor = Colors.Red;
		canvas.FillRectangle(10, 10, 20, 20);
	}

	// Whether the square is drawn at 10, 10 of a view that lies at 30, 0, and nowhere else.
	static bool DrawsAtItsPlace(HeadlessApp app, Action<ICanvas> draw)
	{
		var view = new GraphicsView { Drawable = new Drawing(draw), WidthRequest = 200, HeightRequest = 60, Margin = new Thickness(30, 0, 0, 0), HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start };
		var window = app.Show(new ContentPage { BackgroundColor = Colors.White, Content = view });
		try
		{
			var picture = RenderImage.FromEncodedData(app.Screenshot(window))!.Bitmap!;
			var scale = picture.Width / window.Width;
			var y = (int)(20 * scale);
			return Enumerable.Range(0, 230).All(x =>
			{
				var i = (y * picture.Width + (int)((x + 0.5) * scale)) * 4;
				var red = picture.Pixels[i] > 200 && picture.Pixels[i + 1] < 128;
				return x is 39 or 40 or 59 or 60 || red == (x is > 40 and < 59);
			});
		}
		finally
		{
			Application.Current!.CloseWindow(window);
		}
	}

	sealed class Drawing(Action<ICanvas> draw) : IDrawable
	{
		public void Draw(ICanvas canvas, RectF dirtyRect) => draw(canvas);
	}
}
