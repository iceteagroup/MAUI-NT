// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace CaptionTabs;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();
		return builder.Build();
	}
}

/// <summary>The application, without App.xaml.</summary>
sealed class App : Application
{
	protected override Window CreateWindow(IActivationState? activationState)
	{
		var page = new MainPage();
		var window = new Window(page) { Title = "Caption tabs", Width = 900, Height = 420, MinimumWidth = 760, MinimumHeight = 240 };
		page.UseAsTitleBar(window);
		return window;
	}
}
