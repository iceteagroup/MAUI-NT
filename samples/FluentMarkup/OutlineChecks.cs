// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>Outlines lie on whole pixels: a one-unit border is one sharp pixel on every side, inside the view.</summary>
static class OutlineChecks
{
	sealed class Outline : IDrawable
	{
		public void Draw(ICanvas canvas, RectF bounds)
		{
			canvas.FillColor = Colors.Yellow;
			canvas.FillRectangle(bounds);
			canvas.StrokeColor = Colors.Red;
			canvas.StrokeSize = 1;
			canvas.DrawRectangle(bounds.Inflate(-0.5f, -0.5f));
		}
	}

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
#pragma warning disable CS0618 // Frame is obsolete, and still drawn
		Check("a Frame", new Frame { BorderColor = Colors.Red, BackgroundColor = Colors.Yellow }, 1);
#pragma warning restore CS0618
		Check("a Border", new Border { Stroke = Colors.Red, StrokeThickness = 1, BackgroundColor = Colors.Yellow }, 1);
		Check("a rounded Border", new Border { Stroke = Colors.Red, StrokeThickness = 1, BackgroundColor = Colors.Yellow, StrokeShape = new RoundRectangle { CornerRadius = 8 } }, 1);
		Check("a thicker Border", new Border { Stroke = Colors.Red, StrokeThickness = 2, BackgroundColor = Colors.Yellow }, 2);
		Check("a drawn rectangle", new GraphicsView { Drawable = new Outline() }, 1);

		void Check(string name, View view, int thickness)
		{
			view.WidthRequest = 100;
			view.HeightRequest = 80;
			view.HorizontalOptions = view.VerticalOptions = LayoutOptions.Center;
			var window = app.Show(new ContentPage { BackgroundColor = Colors.White, Content = view });
			app.Screenshot(window);
			var native = ((HeadlessWindowing)PlatformServices.Current.Windowing!).Windows.Last(w => w.Kind == PlatformWindowKind.TopLevel);
			((IPlatformWindowClient)native.Client).RenderNow();
			var frame = native.GetFrame()!.Value;
			var bounds = ((MgView)view.Handler!.PlatformView!).BoundsInRoot();
			var (left, top, right, bottom) = ((int)bounds.Left, (int)bounds.Top, (int)bounds.Right, (int)bounds.Bottom);
			var (x, y) = ((int)bounds.Center.X, (int)bounds.Center.Y);

			// From outside to inside on each side: the page, the outline, the view's background
			var sharp = native.Scale == 1;
			for (var i = -1; i <= thickness; i++)
			{
				var expected = i < 0 ? (255, 255, 255) : i < thickness ? (255, 0, 0) : (255, 255, 0);
				sharp &= Pixel(left + i, y) == expected && Pixel(right - 1 - i, y) == expected
					&& Pixel(x, top + i) == expected && Pixel(x, bottom - 1 - i) == expected;
			}
			check($"{name} has a sharp outline", sharp);
			Application.Current!.CloseWindow(window);
			app.DoEvents();

			(int Red, int Green, int Blue) Pixel(int px, int py)
			{
				var i = (py * frame.Width + px) * 4;
				return (frame.Pixels[i + 2], frame.Pixels[i + 1], frame.Pixels[i]);
			}
		}
	}
}
