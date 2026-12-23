// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Controls.Shapes;

namespace FluentMarkup;

/// <summary>A view gets no input where its Clip cuts it away (dotnet/maui#22164).</summary>
static class ClipHitTestChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var behind = 0;
		var clipped = 0;
		var back = CreateBox(() => behind++);
		var front = CreateBox(() => clipped++);
		front.Clip = new EllipseGeometry { Center = new Point(100, 100), RadiusX = 100, RadiusY = 100 };
		var window = app.Show(new ContentPage { Content = new Grid { Children = { back, front } } });
		app.DoEvents();

		app.Click(front, 10, 10);
		check("a click outside the clip goes to the view behind", behind == 1 && clipped == 0);
		app.Click(front, 100, 100);
		check("a click inside the clip goes to the clipped view", behind == 1 && clipped == 1);

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static BoxView CreateBox(Action tapped)
	{
		var tap = new TapGestureRecognizer();
		tap.Tapped += (_, _) => tapped();
		return new BoxView { WidthRequest = 200, HeightRequest = 200, GestureRecognizers = { tap } };
	}
}
