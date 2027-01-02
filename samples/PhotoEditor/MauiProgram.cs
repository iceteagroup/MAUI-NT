// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using TinyClips.Photo;

namespace PhotoEditor;

/// <summary>The application: the same on the desktop, in the browser, on Android and on iOS.</summary>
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
	/// <summary>The picture to start with (the command line of the desktop application); null for the sample ticket.</summary>
	public static byte[]? Picture { get; set; }

	public App() => ThemeMode = "iOS.Light";

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var display = DeviceDisplay.Current.MainDisplayInfo;
		var phone = display.Width / display.Density < 600;
		var scene = Picture is { } data ? PhotoScene.Open(PhotoAsset.Decode(data)) : SamplePictures.Scene(phone);
		var page = new EditorPage(new PhotoSession(scene));
		var window = new Window(page) { Title = "Photo editor", MinimumWidth = 360, MinimumHeight = 520 };
		// On a screen with less room than this the window fills what there is.
		window.Width = Math.Min(1120, display.Width / display.Density);
		window.Height = Math.Min(780, display.Height / display.Density);
		window.Closing += page.OnClosing;
		return window;
	}
}
