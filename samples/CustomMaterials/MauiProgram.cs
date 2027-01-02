// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace CustomMaterials;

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
	protected override Window CreateWindow(IActivationState? activationState) =>
		new(new MainPage()) { Title = "Custom materials", Width = 660, Height = 400 };
}
