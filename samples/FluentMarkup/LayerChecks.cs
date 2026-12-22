// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;
using Microsoft.Maui.Controls.Shapes;

namespace FluentMarkup;

/// <summary>
/// Views with an opacity below one are drawn into a layer of their own that is as large as what they paint. What they
/// paint outside their bounds (a child that is moved or turned out of them, a shadow) belongs to it.
/// </summary>
static class LayerChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		check("a half-transparent view shows its children outside its bounds", Reaches(app, 0.5, () => new BoxView { Color = Colors.Black, WidthRequest = 40, HeightRequest = 40, TranslationX = 70, TranslationY = 50 }));
		check("a half-transparent view shows a turned child whole", Reaches(app, 0.5, () => new BoxView { Color = Colors.Black, WidthRequest = 10, HeightRequest = 150, Rotation = 45 }));
		check("a half-transparent view shows a child's shadow", Reaches(app, 0.5, () => new Border
		{
			WidthRequest = 40, HeightRequest = 40, Background = Colors.Black, StrokeThickness = 0, StrokeShape = new Rectangle(),
			Shadow = new Shadow { Brush = Colors.Black, Opacity = 1, Radius = 20, Offset = new Point(30, 30) }
		}));
	}

	// Whether what the view paints reaches as far as it does without a layer.
	static bool Reaches(HeadlessApp app, double opacity, Func<View> child)
	{
		var whole = Inked(app, 1, child());
		var half = Inked(app, opacity, child());
		return whole.Right - whole.Left > 30 && Math.Abs(whole.Left - half.Left) <= 3 && Math.Abs(whole.Top - half.Top) <= 3 && Math.Abs(whole.Right - half.Right) <= 3 && Math.Abs(whole.Bottom - half.Bottom) <= 3;
	}

	// The area of the white page that the view and its child paint, in device pixels.
	static (int Left, int Top, int Right, int Bottom) Inked(HeadlessApp app, double opacity, View child)
	{
		var view = new AbsoluteLayout { WidthRequest = 20, HeightRequest = 20, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, Opacity = opacity, Children = { child } };
		var window = app.Show(new ContentPage { Background = Colors.White, Content = view });
		app.DoEvents();
		var native = ((HeadlessWindowing)PlatformServices.Current.Windowing!).Windows.Last(w => w.Kind == PlatformWindowKind.TopLevel);
		((IPlatformWindowClient)native.Client).RenderNow();
		var frame = native.GetFrame()!.Value;
		var (left, top, right, bottom) = (frame.Width, frame.Height, -1, -1);
		// (the title bar and the window's edge are not the page's)
		for (var y = 60; y < frame.Height - 10; y++)
		{
			for (var x = 10; x < frame.Width - 10; x++)
			{
				if (frame.Pixels[(y * frame.Width + x) * 4 + 1] < 250)
					(left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
			}
		}
		Application.Current!.CloseWindow(window);
		app.DoEvents();
		return (left, top, right, bottom);
	}
}
