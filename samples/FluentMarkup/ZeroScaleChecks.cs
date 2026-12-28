// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>
/// A view scaled to nothing (the end of a collapse or flip animation) is not drawn, and the page goes on: its transform
/// has no inverse, which the renderer refuses.
/// </summary>
static class ZeroScaleChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		(string Name, Func<View> Create)[] views =
		[
			("a label", () => new Label { Text = "Text", TextColor = Colors.Red, BackgroundColor = Colors.Red }),
			("a button", () => new Button { Text = "Text", BackgroundColor = Colors.Red }),
			("a half-transparent layout with a shadow", () => new Grid
			{
				Background = Colors.Red, Opacity = 0.99, Shadow = new Shadow { Brush = Colors.Red, Radius = 10 },
				Children = { new Label { Text = "Text", Rotation = 20 }, new BoxView { Color = Colors.Red, Scale = 0.5 } }
			}),
		];
		foreach (var (name, create) in views)
		{
			check($"{name} that starts with ScaleX 0 is drawn when it grows, and gone when it shrinks", Grows(app, create(), v => v.ScaleX = 0, v => v.ScaleX = 1));
			check($"{name} that starts with ScaleY 0 is drawn when it grows, and gone when it shrinks", Grows(app, create(), v => v.ScaleY = 0, v => v.ScaleY = 1));
			check($"{name} that starts with Scale 0, turned, is drawn when it grows, and gone when it shrinks", Grows(app, create(), v => (v.Scale, v.Rotation) = (0, 30), v => (v.Scale, v.Rotation) = (1, 0)));
		}

		check("ScaleYToAsync from 0 to 1 and back plays to its end", Grows(app, views[1].Create(), v => v.ScaleY = 0, v => Play(v, 1), v => Play(v, 0)));
		check("a drawing that scales its canvas to nothing goes on after RestoreState", Draws(app, new ZeroDrawing()));

		void Play(View view, double scale)
		{
			var animation = view.ScaleYToAsync(scale, 100);
			app.WaitUntil(() => animation.IsCompleted, TimeSpan.FromSeconds(10));
		}
	}

	// The red view between nothing and its size. The blue one after it is there in every picture.
	static bool Grows(HeadlessApp app, View view, Action<View> none, Action<View> grow, Action<View>? shrink = null)
	{
		(view.WidthRequest, view.HeightRequest, view.HorizontalOptions) = (100, 60, LayoutOptions.Center);
		none(view);
		return OnPage(app, view, picture =>
		{
			var first = picture();
			grow(view);
			var grown = picture();
			(shrink ?? none)(view);
			var last = picture();
			return first.Red == 0 && grown.Red > 1000 && last.Red == 0 && first.Blue > 1000 && grown.Blue > 1000 && last.Blue > 1000;
		});
	}

	static bool Draws(HeadlessApp app, IDrawable drawable) => OnPage(app, new GraphicsView { Drawable = drawable, WidthRequest = 100, HeightRequest = 60, HorizontalOptions = LayoutOptions.Center },
		picture => picture() is { Red: 0, Blue: > 10000 });

	static bool OnPage(HeadlessApp app, View view, Func<Func<(int Red, int Blue)>, bool> look)
	{
		Window? window = null;
		try
		{
			var after = new BoxView { Color = Colors.Blue, WidthRequest = 100, HeightRequest = 60, HorizontalOptions = LayoutOptions.Center };
			window = app.Show(new ContentPage { BackgroundColor = Colors.White, Content = new VerticalStackLayout { Padding = 40, Spacing = 40, Children = { view, after } } });
			return look(() => Count(app, window));
		}
		catch (ArgumentException e)
		{
			Console.WriteLine($"  {e.GetType().Name}: {e.Message}");
			return false;
		}
		finally
		{
			(view.Scale, view.ScaleX, view.ScaleY) = (1, 1, 1);
			if (window is not null)
				Application.Current!.CloseWindow(window);
		}
	}

	static (int Red, int Blue) Count(HeadlessApp app, Window window)
	{
		var picture = RenderImage.FromEncodedData(app.Screenshot(window))!.Bitmap!;
		var (red, blue) = (0, 0);
		for (var i = 0; i < picture.Pixels.Length; i += 4)
		{
			var (r, g, b) = (picture.Pixels[i], picture.Pixels[i + 1], picture.Pixels[i + 2]);
			red += r > 200 && g < 60 && b < 60 ? 1 : 0;
			blue += b > 200 && r < 60 && g < 60 ? 1 : 0;
		}
		return (red, blue);
	}

	sealed class ZeroDrawing : IDrawable
	{
		public void Draw(ICanvas canvas, RectF dirtyRect)
		{
			canvas.SaveState();
			canvas.Scale(1, 0);
			canvas.SaveState();
			canvas.FillColor = Colors.Red;
			canvas.FillRectangle(0, 0, 100, 60);
			canvas.RestoreState();
			canvas.RestoreState();
			canvas.FillColor = Colors.Blue;
			canvas.FillRectangle(0, 0, 100, 60);
		}
	}
}
