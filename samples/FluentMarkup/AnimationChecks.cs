// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Diagnostics;
using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>
/// Animations play: an ActivityIndicator that was hidden turns when it is shown, and a continuous animation whose frames
/// take longer than a display refresh leaves the UI loop time for timers, which MAUI's animations run on; an animated GIF
/// plays; and the system's animations switch turns animations off and on.
/// </summary>
static class AnimationChecks
{
	// 4 x 4 pixels, a red, a green and a blue frame of 60 ms each: played forever, and once
	const string LoopingGif = "R0lGODlhBAAEAIEAAP8AAAAAAAAAAAAAACH/C05FVFNDQVBFMi4wAwEAAAAh+QQABgAAACwAAAAABAAEAAAICQABCBxIsCCAgAAh+QQBBgABACwAAAAABAAEAIEA/wAAAAAAAAAAAAAICQABCBxIsCCAgAAh+QQBBgABACwAAAAABAAEAIEAAP8AAAAAAAAAAAAICQABCBxIsCCAgAA7";
	const string OnceGif = "R0lGODlhBAAEAIEAAP8AAAAAAAAAAAAAACH5BAAGAAAALAAAAAAEAAQAAAgJAAEIHEiwIICAACH5BAEGAAEALAAAAAAEAAQAgQD/AAAAAAAAAAAAAAgJAAEIHEiwIICAACH5BAEGAAEALAAAAAAEAAQAgQAA/wAAAAAAAAAAAAgJAAEIHEiwIICAADs=";

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		SlowFrames(app, check);
		Gifs(app, check);
		SystemSwitch(app, check);
	}

	static void SlowFrames(HeadlessApp app, Action<string, bool> check)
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
		var box = new BoxView { WidthRequest = 40, HeightRequest = 40, Color = Microsoft.Maui.Graphics.Colors.Red, VerticalOptions = LayoutOptions.Start };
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

	static void Gifs(HeadlessApp app, Action<string, bool> check)
	{
		static Image Gif(string data) => new() { WidthRequest = 60, HeightRequest = 60, Source = ImageSource.FromStream(() => new MemoryStream(Convert.FromBase64String(data))) };

		var image = Gif(LoopingGif);
		var window = app.Show(new ContentPage { Content = image });
		app.WaitUntil(() => Middle(app, window) == "red");
		check("an animated GIF stands still unless it is played", Colors(app, window, 250) == "red");
		image.IsAnimationPlaying = true;
		var played = Colors(app, window, 700);
		check("IsAnimationPlaying plays an animated GIF, over and over", played.StartsWith("red green blue red green blue", StringComparison.Ordinal));
		image.IsAnimationPlaying = false;
		app.DoEvents();
		var stopped = Middle(app, window);
		check("and stops it", Colors(app, window, 250) == stopped);
		image.IsAnimationPlaying = true;
		image.IsVisible = false;
		app.Screenshot(window);
		Colors(app, window, 150);
		image.IsVisible = true;
		app.Screenshot(window);
		check("a GIF shown again goes on", Colors(app, window, 400).Split(' ').Length > 3);
		app.Application.CloseWindow(window);

		image = Gif(OnceGif);
		image.IsAnimationPlaying = true;
		window = app.Show(new ContentPage { Content = image });
		app.WaitUntil(() => Middle(app, window) == "blue");
		check("a GIF that doesn't loop ends with its last frame", Colors(app, window, 300) == "blue");
		app.Application.CloseWindow(window);
		app.DoEvents();
	}

	/// <summary>The system's animations switch: Windows' "Animation effects", Reduce motion elsewhere.</summary>
	static void SystemSwitch(HeadlessApp app, Action<string, bool> check)
	{
		var settings = (HeadlessSystemSettings)PlatformServices.Current.SystemSettings;
		var box = new BoxView { WidthRequest = 40, HeightRequest = 40, Color = Microsoft.Maui.Graphics.Colors.Red };
		var window = app.Show(new ContentPage { Content = box });
		int Steps()
		{
			box.Opacity = 1;
			var steps = 0;
			void Count(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => steps += e.PropertyName == nameof(BoxView.Opacity) ? 1 : 0;
			box.PropertyChanged += Count;
			var fade = box.FadeToAsync(0, 200);
			app.WaitUntil(() => fade.IsCompleted);
			box.PropertyChanged -= Count;
			return box.Opacity == 0 ? steps : -1;
		}

		check("an animation plays by default", Steps() > 3);
		try
		{
			box.Opacity = 1;
			var running = box.FadeToAsync(0, 60000);
			settings.SetReduceMotion(true);
			app.DoEvents();
			check("an animation that runs when the system's animations are turned off ends", running.IsCompleted && box.Opacity == 0);
			check("animations end at once while the system's animations are off", Steps() is > 0 and <= 2);
		}
		finally
		{
			settings.SetReduceMotion(false);
			app.DoEvents();
		}
		check("animations play again when they are turned on", Steps() > 3);

		MgAccessibilitySettings.ReduceMotion = true;
		settings.SetAccentColor(new Rgb(1, 2, 3));
		app.DoEvents();
		check("another setting's change keeps the ReduceMotion an application set", MgAccessibilitySettings.ReduceMotion);
		MgAccessibilitySettings.ReduceMotion = false;
		settings.SetAccentColor(null);
		app.Application.CloseWindow(window);
		app.DoEvents();
	}

	/// <summary>The colors the middle of the window shows, one after the other.</summary>
	static string Colors(HeadlessApp app, Window window, int milliseconds)
	{
		var seen = new List<string>();
		var watch = Stopwatch.StartNew();
		app.WaitUntil(() =>
		{
			if (Middle(app, window) is var color && (seen.Count == 0 || seen[^1] != color))
				seen.Add(color);
			return watch.ElapsedMilliseconds >= milliseconds;
		});
		return string.Join(' ', seen);
	}

	static string Middle(HeadlessApp app, Window window)
	{
		var picture = RenderImage.FromEncodedData(app.Screenshot(window))!.Bitmap!;
		var at = ((picture.Height / 2 * picture.Width) + (picture.Width / 2)) * 4;
		return (picture.Pixels[at], picture.Pixels[at + 1], picture.Pixels[at + 2]) switch
		{
			( > 200, < 50, < 50) => "red",
			( < 50, > 200, < 50) => "green",
			( < 50, < 50, > 200) => "blue",
			_ => "other",
		};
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
