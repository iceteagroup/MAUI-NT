// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>The dashes of a line drawn on a GraphicsView follow the stroke size and the offset set after the pattern.</summary>
static class DashChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		check("a stroke size set after the dash pattern scales the dashes", Same(app,
			c => { c.StrokeDashPattern = [2, 2]; c.StrokeSize = 1; Line(c, 5); c.StrokeSize = 6; },
			c => { c.StrokeSize = 6; c.StrokeDashPattern = [2, 2]; }));
		check("a dash offset set after the first line moves the dashes", Same(app,
			c => { c.StrokeSize = 4; c.StrokeDashPattern = [4, 2]; c.StrokeDashOffset = 0; Line(c, 5); c.StrokeDashOffset = 3; },
			c => { c.StrokeSize = 4; c.StrokeDashOffset = 3; c.StrokeDashPattern = [4, 2]; }));
		check("a solid line stays solid when its size changes", Row(app, c => { c.StrokeSize = 1; Line(c, 5); c.StrokeSize = 4; }).All(red => red));
	}

	// Whether the second line looks the same after both preparations, and is a dashed one.
	static bool Same(HeadlessApp app, Action<ICanvas> changed, Action<ICanvas> fresh)
	{
		var (actual, expected) = (Row(app, changed), Row(app, fresh));
		return expected.Contains(true) && expected.Contains(false) && actual.SequenceEqual(expected);
	}

	static void Line(ICanvas canvas, float y) => canvas.DrawLine(0, y, 200, y);

	/// <summary>Which pixels of a line over the whole width are drawn, after <paramref name="prepare"/>.</summary>
	static bool[] Row(HeadlessApp app, Action<ICanvas> prepare)
	{
		var view = new GraphicsView { Drawable = new Drawing(prepare), WidthRequest = 200, HeightRequest = 60, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start };
		var window = app.Show(new ContentPage { BackgroundColor = Colors.White, Content = view });
		try
		{
			var picture = RenderImage.FromEncodedData(app.Screenshot(window))!.Bitmap!;
			var scale = picture.Width / window.Width;
			var y = (int)(40 * scale);
			return Enumerable.Range(2, 196).Select(x =>
			{
				var i = (y * picture.Width + (int)((x + 0.5) * scale)) * 4;
				return picture.Pixels[i] > 200 && picture.Pixels[i + 1] < 128;
			}).ToArray();
		}
		finally
		{
			Application.Current!.CloseWindow(window);
		}
	}

	sealed class Drawing(Action<ICanvas> prepare) : IDrawable
	{
		public void Draw(ICanvas canvas, RectF dirtyRect)
		{
			canvas.StrokeColor = Colors.Red;
			prepare(canvas);
			Line(canvas, 40);
		}
	}
}
