// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform.Web;
using MauiNt.Testing;
using Microsoft.Maui.Media;

namespace FluentMarkup;

/// <summary>
/// CaptureAsync has the page of a WebView that the engine shows in a view of its own, over the window (dotnet/maui#42374).
/// </summary>
static class WebCaptureChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var web = new WebView { WidthRequest = 60, HeightRequest = 40, HorizontalOptions = LayoutOptions.Start, Source = new HtmlWebViewSource { Html = "<p>page</p>" } };
		var over = new BoxView { Color = Colors.Lime, WidthRequest = 10, HeightRequest = 10, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start };
		var box = new BoxView { Color = Colors.Blue, WidthRequest = 30, HorizontalOptions = LayoutOptions.End };
		var grid = new Grid { WidthRequest = 100, HeightRequest = 40, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start, Children = { web, over, box } };
		var window = app.Show(new ContentPage { Content = grid });
		if (PlatformWeb.Current is not HeadlessWebEngine { Views: { Count: > 0 } views })
		{
			check("the headless web engine shows the page to capture", false);
			return;
		}
		var native = views[^1];
		native.Presentation = PlatformWebPresentation.NativeView;
		// The left column is another color, and there are 2 pixels too many on the right, as from an engine that rounds up
		native.CaptureHandler = (width, height) => Page(width + 2, height);
		app.Screenshot(window);

		var view = Capture(app, web.CaptureAsync());
		check("a WebView's CaptureAsync has the page", view is { Width: 60, Height: 40 } && Is(view, 30, 20, System.Drawing.Color.Red));
		check("the page isn't scaled in it", view is not null && Is(view, 0, 20, System.Drawing.Color.Yellow) && Is(view, 1, 20, System.Drawing.Color.Red) && Is(view, 59, 20, System.Drawing.Color.Red));

		var parent = Capture(app, grid.CaptureAsync());
		check("a capture of its parent has the page and the other views", parent is { Width: 100, Height: 40 }
			&& Is(parent, 30, 20, System.Drawing.Color.Red) && Is(parent, 5, 5, System.Drawing.Color.Lime) && Is(parent, 90, 20, System.Drawing.Color.Blue));

		check("a window's capture has the page", Capture(app, window.CaptureAsync()) is { } whole && Is(whole, 30, 20, System.Drawing.Color.Red));
		check("Screenshot.CaptureAsync has the page", Capture(app, Nullable(Screenshot.Default.CaptureAsync())) is { } screen && Is(screen, 30, 20, System.Drawing.Color.Red));

		using var drawn = new System.Drawing.Bitmap(new MemoryStream(app.Screenshot(window)));
		check("the page isn't left in the scene", !Is(drawn, 30, 20, System.Drawing.Color.Red));

		native.CaptureHandler = (_, _) => throw new InvalidOperationException("no picture");
		check("a page that can't be captured leaves the rest of the picture", Capture(app, grid.CaptureAsync()) is { } without
			&& !Is(without, 30, 20, System.Drawing.Color.Red) && Is(without, 90, 20, System.Drawing.Color.Blue));

		native.CaptureHandler = Page;
		web.IsVisible = false;
		app.Screenshot(window);
		check("a hidden WebView's page isn't captured", Capture(app, grid.CaptureAsync()) is { } hidden && !Is(hidden, 30, 20, System.Drawing.Color.Red));

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static async Task<IScreenshotResult?> Nullable(Task<IScreenshotResult> capture) => await capture;

	static bool Is(System.Drawing.Bitmap picture, int x, int y, System.Drawing.Color color) => picture.GetPixel(x, y).ToArgb() == color.ToArgb();

	static byte[] Page(int width, int height)
	{
		using var page = new System.Drawing.Bitmap(width, height);
		for (var y = 0; y < height; y++)
		{
			for (var x = 0; x < width; x++)
				page.SetPixel(x, y, x == 0 ? System.Drawing.Color.Yellow : System.Drawing.Color.Red);
		}
		var png = new MemoryStream();
		page.Save(png, System.Drawing.Imaging.ImageFormat.Png);
		return png.ToArray();
	}

	static System.Drawing.Bitmap? Capture(HeadlessApp app, Task<IScreenshotResult?> capture)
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
