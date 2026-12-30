// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>ToolbarItem.BadgeText, BadgeColor and BadgeTextColor (part of <c>--headless-test</c>).</summary>
static class ToolbarBadgeChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		Run(app, check, "text", () => new ToolbarItem { Text = "Inbox" }, FlowDirection.LeftToRight);
		Run(app, check, "icon", () => new ToolbarItem { Text = "Inbox", IconImageSource = new FontImageSource { Glyph = "+", Color = Colors.Black } }, FlowDirection.LeftToRight);
		Run(app, check, "right-to-left", () => new ToolbarItem { Text = "Inbox" }, FlowDirection.RightToLeft);
	}

	static void Run(HeadlessApp app, Action<string, bool> check, string kind, Func<ToolbarItem> create, FlowDirection direction)
	{
		var item = create();
		(item.BadgeColor, item.BadgeTextColor) = (Colors.Lime, Colors.Blue);
		var menu = new ToolbarItem { Text = "Settings", Order = ToolbarItemOrder.Secondary, BadgeText = "9", BadgeColor = Colors.Lime };
		var navigation = new NavigationPage(new ContentPage { ToolbarItems = { item, menu } }) { FlowDirection = direction };
		var window = app.Show(navigation);
		app.DoEvents();
		var bar = ((NavigationPageHandler)navigation.Handler!).PlatformView.Bar;
		MgView Button() => bar.ToolbarItemView(item)!;

		check($"a {kind} toolbar item without BadgeText has no badge, nor has the overflow menu", Badge(app, window) is null);
		item.BadgeText = "";
		var dot = Badge(app, window);
		check($"an empty BadgeText shows a dot on a {kind} toolbar item", dot is { Width: >= 7 and <= 9, Height: >= 7 and <= 9 });
		item.BadgeText = "5";
		var five = Badge(app, window);
		var button = Button().BoundsInRoot();
		check($"BadgeText shows on a {kind} toolbar item", five is { Width: >= 15 and <= 17, Height: >= 15 and <= 17 } && button.Contains(five.Value));
		check($"the badge of a {kind} toolbar item is at its end", five is { } at && (direction == FlowDirection.RightToLeft ? at.Center.X < button.Center.X : at.Center.X > button.Center.X));
		item.BadgeText = "a badge that is far too long for its button";
		check($"a long badge stays on its {kind} toolbar item", Badge(app, window) is { } wide && wide.Width > 20 && button.Contains(wide));
		item.BadgeText = "12";
		check($"a screen reader gets the badge of a {kind} toolbar item", MgAccessibility.Collect(Button().Root!).Any(node => node.Label == "Inbox, 12"));
		item.BadgeColor = Colors.Magenta;
		check($"BadgeColor changes the badge of a {kind} toolbar item", Badge(app, window) is null);
		item.BadgeColor = Colors.Lime;
		item.BadgeText = null;
		check($"BadgeText = null takes the badge off a {kind} toolbar item", Badge(app, window) is null);
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	/// <summary>Where the window shows the badge's color.</summary>
	static Rect? Badge(HeadlessApp app, Window window)
	{
		var picture = RenderImage.FromEncodedData(app.Screenshot(window))!.Bitmap!;
		var scale = picture.Width / window.Width;
		var (left, top, right, bottom) = (int.MaxValue, int.MaxValue, -1, -1);
		for (var y = 0; y < picture.Height; y++)
		{
			for (var x = 0; x < picture.Width; x++)
			{
				var i = (y * picture.Width + x) * 4;
				if (picture.Pixels[i] < 90 && picture.Pixels[i + 1] > 200 && picture.Pixels[i + 2] < 90)
					(left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
			}
		}
		return right < 0 ? null : new Rect(left / scale, top / scale, (right + 1 - left) / scale, (bottom + 1 - top) / scale);
	}
}
