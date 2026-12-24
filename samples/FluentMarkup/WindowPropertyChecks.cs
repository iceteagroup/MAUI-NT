// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt;
using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>
/// Window (part of <c>--headless-test</c>): its size limits, Stopped and Resumed, and its display density; and files and text that are
/// dropped on it from the system.
/// </summary>
static class WindowPropertyChecks
{
	static HeadlessWindow Newest() => ((HeadlessWindowing)PlatformServices.Current.Windowing!).Windows.Last(w => w.Kind == PlatformWindowKind.TopLevel);

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		Limits(app, check);
		States(app, check);
		Drops(app, check);
	}

	static void Limits(HeadlessApp app, Action<string, bool> check)
	{
		var window = new Window(new ContentPage()) { Width = 900, Height = 700, MinimumWidth = 200, MaximumWidth = 800 };
		Application.Current!.OpenWindow(window);
		app.DoEvents();
		var native = Newest();
		check("Window.MaximumWidth and MinimumWidth reach the system's window", native.SizeLimits is ((200, 0), (800, double.PositiveInfinity)));
		check("a window opens within its limits", native.ClientSize is { Width: 800, Height: 700 });
		window.MaximumHeight = 500;
		app.DoEvents();
		check("Window.MaximumHeight while it is shown", native.SizeLimits.Max is (800, 500) && native.ClientSize.Height == 500);
		(window.MaximumWidth, window.MaximumHeight, window.MinimumWidth) = (double.PositiveInfinity, double.PositiveInfinity, 850);
		app.DoEvents();
		check("Window.MinimumWidth while it is shown", native.SizeLimits is ((850, 0), null) && native.ClientSize.Width == 850);
		Application.Current.CloseWindow(window);
		app.DoEvents();
	}

	static void States(HeadlessApp app, Action<string, bool> check)
	{
		var window = app.Show(new ContentPage());
		var native = Newest();
		var log = new List<string>();
		window.Stopped += (_, _) => log.Add("stopped");
		window.Resumed += (_, _) => log.Add("resumed");
		window.DisplayDensityChanged += (_, e) => log.Add($"density {e.DisplayDensity}");
		var bounds = new PixelRect(0, 0, 800, 600);
		native.UserSetState(PlatformWindowState.Maximized, bounds);
		check("a maximized window isn't stopped", log.Count == 0);
		native.UserSetState(PlatformWindowState.Minimized, bounds);
		native.UserSetState(PlatformWindowState.Normal, bounds);
		check("minimizing a window stops it, and restoring it resumes it", log.SequenceEqual(["stopped", "resumed"]));

		log.Clear();
		var density = window.DisplayDensity;
		native.ChangeScale(2);
		app.DoEvents();
		check("Window.DisplayDensity follows the display", density == 1 && window.DisplayDensity == 2 && log.SequenceEqual(["density 2"]));
		native.ChangeScale(1);
	}

	static void Drops(HeadlessApp app, Action<string, bool> check)
	{
		var log = new List<string>();
		var accepts = true;
		var drop = new DropGestureRecognizer();
		drop.DragOver += (_, e) =>
		{
			log.Add($"over {e.GetPosition(null)?.X}");
			e.AcceptedOperation = accepts ? DataPackageOperation.Copy : DataPackageOperation.None;
		};
		drop.DragLeave += (_, _) => log.Add("leave");
		drop.Drop += async (_, e) => log.Add($"drop {string.Join(",", MgDropData.GetFiles(e.Data))} {await e.Data.GetTextAsync()}");
		var target = new Grid { HeightRequest = 100, Background = Colors.Beige, VerticalOptions = LayoutOptions.Start, GestureRecognizers = { drop }, Children = { new Label { Text = "Drop here" } } };
		app.Show(new ContentPage { Content = target });
		var native = Newest();
		native.DragFilesEnter(50, 50);
		native.DragFilesOver(60, 300);
		check("DropGestureRecognizer: a drag from the system goes over a view and leaves it", log.SequenceEqual(["over 50", "leave"]));
		log.Clear();
		var taken = native.DropFiles(50, 50, "/a.txt", "/b.txt");
		app.DoEvents();
		check("DropGestureRecognizer gets files from the system", taken && log.Distinct().SequenceEqual(["over 50", "drop /a.txt,/b.txt "]));
		log.Clear();
		taken = native.DropText(50, 50, "text");
		app.DoEvents();
		check("DropGestureRecognizer gets text from another application", taken && log.LastOrDefault() == "drop  text");
		accepts = false;
		log.Clear();
		check("a view that doesn't accept a drop gets none", !native.DropFiles(50, 50, "/a.txt") && log.Distinct().SequenceEqual(["over 50", "leave"]));
	}
}
