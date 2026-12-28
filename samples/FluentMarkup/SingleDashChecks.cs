// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>One dash value means a dash and a gap of that length, on a GraphicsView as in a shape.</summary>
static class SingleDashChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var single = Drawn(app, [3]);
		check("a line drawn with one dash value is dashed", single.Contains(true) && single.Contains(false) && single.SequenceEqual(Drawn(app, [3, 3])));
		check("a line drawn with three dash values repeats them", Drawn(app, [3, 1, 2]).SequenceEqual(Drawn(app, [3, 1, 2, 3, 1, 2])));
		check("a line drawn with an empty dash pattern is solid", Drawn(app, []).All(red => red));
		var shape = Shape(app, [3]);
		check("a Line with one dash value is dashed", shape.Contains(true) && shape.Contains(false) && shape.SequenceEqual(Shape(app, [3, 3])));
	}

	static bool[] Drawn(HeadlessApp app, float[] pattern) => Row(app, new GraphicsView { Drawable = new Drawing(pattern), WidthRequest = 200, HeightRequest = 60 });

	static bool[] Shape(HeadlessApp app, double[] pattern) => Row(app, new Line { X2 = 200, Y1 = 40, Y2 = 40, Stroke = Colors.Red, StrokeThickness = 4, StrokeDashArray = new DoubleCollection(pattern), WidthRequest = 200, HeightRequest = 60 });

	// Which pixels of the line at y = 40 are drawn.
	static bool[] Row(HeadlessApp app, View view)
	{
		(view.HorizontalOptions, view.VerticalOptions) = (LayoutOptions.Start, LayoutOptions.Start);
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

	sealed class Drawing(float[] pattern) : IDrawable
	{
		public void Draw(ICanvas canvas, RectF dirtyRect)
		{
			canvas.StrokeColor = Colors.Red;
			canvas.StrokeSize = 4;
			canvas.StrokeDashPattern = pattern;
			canvas.DrawLine(0, 40, 200, 40);
		}
	}
}
