// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>CaptureAsync takes a picture of one view, in its own size also inside a scaled parent (dotnet/maui#41471).</summary>
static class ViewCaptureChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var view = new Grid
		{
			WidthRequest = 60,
			HeightRequest = 40,
			Background = Colors.Red,
			Children = { new BoxView { Color = Colors.Blue, WidthRequest = 30, HorizontalOptions = LayoutOptions.Start } },
		};
		var parent = new Grid { Children = { view } };
		var window = app.Show(new ContentPage { Content = parent });
		app.Screenshot(window);
		var plain = Png(app, view.CaptureAsync());
		check("a view's CaptureAsync returns its picture", plain is { Width: 60, Height: 40 } picture
			&& picture.GetPixel(10, 20).ToArgb() == System.Drawing.Color.Blue.ToArgb() && picture.GetPixel(50, 20).ToArgb() == System.Drawing.Color.Red.ToArgb());

		parent.Scale = 0.4;
		view.TranslationX = 100;
		app.Screenshot(window);
		var scaled = Png(app, view.CaptureAsync());
		check("a view in a scaled parent is captured in its own size", scaled is { Width: 60, Height: 40 } same
			&& same.GetPixel(10, 20).ToArgb() == System.Drawing.Color.Blue.ToArgb() && same.GetPixel(50, 20).ToArgb() == System.Drawing.Color.Red.ToArgb());

		var whole = Png(app, window.CaptureAsync());
		check("a window's CaptureAsync returns its picture", whole is { Width: > 100, Height: > 100 });
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static System.Drawing.Bitmap? Png(HeadlessApp app, Task<IScreenshotResult?> capture)
	{
		app.WaitUntil(() => capture.IsCompleted);
		if (capture.Result is not { } result)
			return null;
		var stream = new MemoryStream();
		result.CopyToAsync(stream).Wait();
		stream.Position = 0;
		return new System.Drawing.Bitmap(stream);
	}
}
