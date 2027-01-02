// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Automation;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using SD = System.Drawing;

namespace FluentMarkup;

/// <summary>SceneView: what it draws, and how it passes on the mouse, the fingers, the keys and automation.</summary>
static class SceneViewChecks
{
	sealed class Plan : SD.Scene
	{
		protected override SD.RectangleF ContentBounds => new(0, 0, 100, 100);

		protected override void Draw(SD.Graphics graphics, SD.RectangleF visible) => graphics.FillRectangle(SD.Brushes.Red, 0, 0, 100, 100);

		protected override object? HitTest(SD.PointF point) => point is { X: >= 0 and < 50, Y: >= 0 and < 100 } ? "left" : null;
	}

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var clicks = new List<object>();
		var moves = 0;
		var view = new SceneView { AutomationId = "Scene", Scene = new Plan(), WidthRequest = 116, HeightRequest = 116, HorizontalOptions = LayoutOptions.Start };
		view.ItemClicked += (_, e) => clicks.Add(e.Item);
		view.ViewMoved += (_, _) => moves++;
		var page = new ScrollView { Content = new VerticalStackLayout { Children = { view, new BoxView { HeightRequest = 3000, Color = Colors.White } } } };
		var window = app.Show(new ContentPage { BackgroundColor = Colors.White, Content = page });
		app.DoEvents();

		bool Red(double x, double y)
		{
			app.DoEvents();
			var picture = RenderImage.FromEncodedData(app.Screenshot(window))!.Bitmap!;
			var scale = picture.Width / window.Width;
			var at = ((MgView)view.Handler!.PlatformView!).ToRoot(new Point(x, y));
			var i = ((int)(at.Y * scale) * picture.Width + (int)(at.X * scale)) * 4;
			return picture.Pixels[i] > 200 && picture.Pixels[i + 1] < 60;
		}

		var node = (MgView)view.Handler!.PlatformView!;
		var root = node.Root!;
		void Press(long id, double x, double y, MgPointerDevice device = MgPointerDevice.Mouse) => root.OnPointerPressed(id, node.ToRoot(new Point(x, y)), device, MgPointerButtons.Primary, MgKeyModifiers.None);
		void Move(long id, double x, double y, MgPointerDevice device = MgPointerDevice.Mouse) => root.OnPointerMoved(id, node.ToRoot(new Point(x, y)), device, MgPointerButtons.Primary, MgKeyModifiers.None);
		void Release(long id, double x, double y, MgPointerDevice device = MgPointerDevice.Mouse) => root.OnPointerReleased(id, node.ToRoot(new Point(x, y)), device, MgPointerButtons.Primary, MgKeyModifiers.None);

		check("a SceneView shows the whole scene", Red(20, 50) && !Red(3, 50));

		Press(0, 20, 50);
		Release(0, 20, 50);
		Press(0, 90, 50);
		Release(0, 90, 50);
		check("a click tells the item of the scene", clicks.Count == 1 && clicks[0] is "left" && moves == 0);

		view.View!.Inertia = false;
		Press(0, 20, 50);
		Move(0, 50, 50);
		Release(0, 50, 50);
		check("a drag moves the scene", clicks.Count == 1 && moves > 0 && !Red(20, 50) && Red(60, 50));
		app.Press("Home");
		check("Home shows the whole scene again", Red(20, 50));

		root.OnPointerWheel(node.ToRoot(new Point(58, 58)), new Vector2(0, -96), MgKeyModifiers.None);
		check("the wheel zooms, and the page doesn't scroll", Red(2, 58) && page.ScrollY == 0);
		view.ResetView();

		Press(5, 48, 58, MgPointerDevice.Touch);
		Press(6, 68, 58, MgPointerDevice.Touch);
		Move(5, 38, 58, MgPointerDevice.Touch);
		Move(6, 78, 58, MgPointerDevice.Touch);
		Release(6, 78, 58, MgPointerDevice.Touch);
		Release(5, 38, 58, MgPointerDevice.Touch);
		check("two fingers zoom", Red(2, 58) && clicks.Count == 1);
		view.ResetView();

		Press(5, 58, 90, MgPointerDevice.Touch);
		for (var y = 80; y >= 40; y -= 10)
			Move(5, 58, y, MgPointerDevice.Touch);
		Release(5, 58, 40, MgPointerDevice.Touch);
		check("a finger on the scene moves it and not the page", page.ScrollY == 0 && !Red(58, 100));
		view.ResetView();

		view.View.Inertia = true;
		Press(0, 20, 50);
		for (var i = 1; i <= 4; i++)
		{
			Thread.Sleep(10);
			Move(0, 20 + (i * 8), 50);
		}
		Release(0, 52, 50);
		var thrown = view.View.NeedsFrames;
		app.WaitUntil(() =>
		{
			app.Screenshot(window);
			return !view.View.NeedsFrames;
		});
		check("a thrown scene goes on moving, and stops", thrown && !Red(50, 50));

		IAutomationActions actions = view;
		actions.Invoke("reset_view", new Dictionary<string, object?>());
		actions.Invoke("zoom", new Dictionary<string, object?> { ["factor"] = 2.0 });
		check("automation zooms the scene", Red(2, 58));

		var first = view.View;
		view.AllowTurn = false;
		view.Scene = new Plan();
		check("another scene gets another view with the same settings", view.View != first && !view.View.AllowTurn && Red(20, 50));
		view.Scene = null;
		check("without a scene nothing is drawn", view.View is null && !Red(20, 50) && view.HitTest(new Point(20, 50)) is null);

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}
}
