// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>The shadow of a pop-up with round corners is soft all around: it has no dots where its clip meets them.</summary>
static class PopupShadowChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var window = app.Show(new ContentPage { Content = new ContentView { BackgroundColor = Colors.White } });
		app.Screenshot(window);
		var root = ((MgView)((ContentPage)window.Page!).Content!.Handler!.PlatformView!).Root!;
		root.ShowOverlay(new ShadowOnly());
		using var stream = new MemoryStream(app.Screenshot(window));
		using var picture = new System.Drawing.Bitmap(stream);
		var scale = picture.Width / root.Width;
		int darkest = 255, lightest = 255;
		// Around the shape; it isn't filled, so that what the shadow leaves in it shows too.
		for (var y = (int)(80 * scale); y < 220 * scale; y++)
		{
			for (var x = (int)(80 * scale); x < 320 * scale; x++)
			{
				darkest = Math.Min(darkest, picture.GetPixel(x, y).G);
				if (x == (int)(200 * scale) && y == (int)(203 * scale))
					lightest = picture.GetPixel(x, y).G;
			}
		}
		// A quarter of black over white is 191.
		check("the shadow of a pop-up has no dark dots at its corners", darkest >= 185);
		check("a pop-up has a shadow", lightest < 240);
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	sealed class ShadowOnly : MgOverlay
	{
		public override void Layout(Size windowSize) => Frame = new Rect(Point.Zero, windowSize);

		protected override void OnDraw(MgCanvas canvas)
			=> canvas.DrawRoundRect(MgPaints.RoundRect(new Rect(100, 100, 200, 100), 8),
				new RenderPaint { IsAntialias = true, ImageFilter = RenderImageFilter.CreateDropShadowOnly(0, 4, 10, 10, new RenderColor(0, 0, 0, 0x40)) });
	}
}
