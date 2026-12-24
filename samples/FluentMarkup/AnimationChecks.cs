// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Diagnostics;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>
/// Animations play: an ActivityIndicator that was hidden turns when it is shown, and a continuous animation whose frames
/// take longer than a display refresh leaves the UI loop time for timers, which MAUI's animations run on.
/// </summary>
static class AnimationChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var indicator = new ActivityIndicator { IsRunning = true, IsVisible = false };
		var window = app.Show(new ContentPage { Content = indicator });
		indicator.IsVisible = true;
		check("an ActivityIndicator that was hidden at first turns", Turns(app, window));
		indicator.IsVisible = false;
		app.Screenshot(window);
		app.DoEvents();
		indicator.IsVisible = true;
		check("an ActivityIndicator shown again turns", Turns(app, window));
		app.Application.CloseWindow(window);

		var slow = new SlowDrawing();
		var box = new BoxView { WidthRequest = 40, HeightRequest = 40, Color = Colors.Red, VerticalOptions = LayoutOptions.Start };
		// The indicator asks for a frame after each one, and the drawing over it makes them slow
		window = app.Show(new ContentPage { Content = new Grid { Children = { new ActivityIndicator { IsRunning = true }, new GraphicsView { Drawable = slow }, box } } });
		var steps = 0;
		box.PropertyChanged += (_, e) => steps += e.PropertyName == nameof(BoxView.Opacity) ? 1 : 0;
		var fade = box.FadeToAsync(0, 250);
		// The drawing gives up being slow, so that a loop that runs no timers fails the check instead of hanging it
		app.WaitUntil(() => fade.IsCompleted, TimeSpan.FromSeconds(10));
		check("an animation plays while slow frames are drawn", slow.IsSlow && steps > 3 && box.Opacity == 0);
		app.Application.CloseWindow(window);
		app.DoEvents();
	}

	static bool Turns(HeadlessApp app, Window window)
	{
		var before = app.Screenshot(window);
		try
		{
			// Twice: the first change can be the indicator appearing
			for (var i = 0; i < 2; i++)
			{
				app.WaitUntil(() => !app.Screenshot(window).SequenceEqual(before), TimeSpan.FromSeconds(1));
				Thread.Sleep(50);
				before = app.Screenshot(window);
			}
			return true;
		}
		catch (TimeoutException)
		{
			return false;
		}
	}

	sealed class SlowDrawing : IDrawable
	{
		readonly Stopwatch _shown = Stopwatch.StartNew();

		public bool IsSlow => _shown.Elapsed < TimeSpan.FromSeconds(3);

		public void Draw(ICanvas canvas, RectF dirtyRect)
		{
			if (IsSlow)
				Thread.Sleep(25);
		}
	}
}
