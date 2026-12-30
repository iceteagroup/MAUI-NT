// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace AnimatedDialog;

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
	public App() => ThemeMode = "iOS.Dark";

	protected override Window CreateWindow(IActivationState? activationState) =>
		new(new PairingPage()) { Title = "Animated dialog", Width = 960, Height = 600, MinimumWidth = 420, MinimumHeight = 560 };
}
