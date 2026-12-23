// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>An EmptyView takes the space that header and footer leave, and more when it needs it (dotnet/maui#31347, dotnet/maui#28118).</summary>
static class EmptyViewSizeChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var header = new Label { Text = "Header", HeightRequest = 50 };
		var footer = new Label { Text = "Footer", HeightRequest = 30 };
		var empty = new Grid { Children = { new Label { Text = "Nothing here" } } };
		var list = new CollectionView { Header = header, Footer = footer, EmptyView = empty };
		var window = app.Show(new ContentPage { Content = list });
		app.Screenshot(window);
		var node = (MgView)list.Handler!.PlatformView!;
		double Bottom(View view) => ((MgView)view.Handler!.PlatformView!).BoundsInRoot().Bottom - node.BoundsInRoot().Top;
		check("the empty view leaves room for header and footer", Near(empty.Height, node.Height - 80) && Near(Bottom(footer), node.Height));

		header.HeightRequest = 100;
		app.DoEvents();
		app.Screenshot(window);
		check("the empty view follows the header's size", Near(empty.Height, node.Height - 130) && Near(Bottom(footer), node.Height));

		list.EmptyView = empty = new Grid { Children = { new BoxView { HeightRequest = 2000 } } };
		app.DoEvents();
		app.Screenshot(window);
		check("a larger empty view can be scrolled", Near(empty.Height, 2000));
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static bool Near(double value, double expected) => Math.Abs(value - expected) < 1;
}
