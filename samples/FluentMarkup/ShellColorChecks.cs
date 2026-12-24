// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>Shell.ForegroundColor colors the toolbar items and the menu button, which shows the FlyoutIcon (dotnet/maui#34071, dotnet/maui#26148).</summary>
static class ShellColorChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var item = new ToolbarItem { Text = "Save" };
		var page = new ContentPage { Title = "Page", ToolbarItems = { item } };
		var shell = new Shell
		{
			FlyoutBehavior = FlyoutBehavior.Flyout,
			FlyoutIcon = ImageSource.FromStream(() => new MemoryStream("<svg xmlns='http://www.w3.org/2000/svg' width='22' height='22'><rect width='22' height='22'/></svg>"u8.ToArray())),
			Items = { new ShellContent { Content = page } },
		};
		Shell.SetForegroundColor(shell, Colors.Red);
		var window = app.Show(shell);
		app.Screenshot(window);
		var bar = ((ShellHandler)shell.Handler!).PlatformView.Bar;
		Color? ItemColor() => ((MgTextBarButton)bar.ToolbarItemView(item)!).Color;
		check("the Shell's ForegroundColor colors toolbar items and menu button", ItemColor() == Colors.Red && bar.Leading.Color == Colors.Red);

		Shell.SetForegroundColor(shell, Colors.Green);
		app.DoEvents();
		check("a change of the Shell's ForegroundColor is shown", ItemColor() == Colors.Green);
		Shell.SetForegroundColor(page, Colors.Blue);
		app.DoEvents();
		check("the page's ForegroundColor comes first", ItemColor() == Colors.Blue);

		for (var i = 0; i < 100 && bar.Leading.Image is null; i++)
		{
			app.DoEvents();
			Thread.Sleep(10);
		}
		check("the menu button shows the FlyoutIcon", bar.Leading.Image is not null);
		check("the FlyoutIcon has the ForegroundColor", MiddleOf(app, window, bar.Leading) == (0, 0, 255));
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static (int Red, int Green, int Blue) MiddleOf(HeadlessApp app, Window window, MgView view)
	{
		app.Screenshot(window);
		var native = ((HeadlessWindowing)PlatformServices.Current.Windowing!).Windows.Last(w => w.Kind == PlatformWindowKind.TopLevel);
		((IPlatformWindowClient)native.Client).RenderNow();
		var frame = native.GetFrame()!.Value;
		var bounds = view.BoundsInRoot();
		var x = (int)((bounds.X + bounds.Width / 2) * native.Scale);
		var y = (int)((bounds.Y + bounds.Height / 2) * native.Scale);
		var pixel = frame.Pixels.AsSpan((y * frame.Width + x) * 4, 4);
		return (pixel[2], pixel[1], pixel[0]);
	}
}
