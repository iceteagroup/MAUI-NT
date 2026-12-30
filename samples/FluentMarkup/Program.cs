// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace FluentMarkup;

/// <summary>
/// An app with its own Main (MauiNtGenerateEntryPoint=false in the project): it picks the headless backend for --check
/// before MAUI NT starts, then runs as the generated entry point would.
/// </summary>
static class Program
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();
		return builder.Build();
	}

	/// <summary>Whether to run the markup checks (MarkupChecks) in the started application, then exit.</summary>
	public static bool Check { get; private set; }

	static void Main(string[] args)
	{
		if (args.Contains("--headless-test"))
			Environment.Exit(HeadlessChecks.Run());
		if (args.Contains("--web-permission-test"))
			Environment.Exit(WebPermissionChecks.RunWebKit());
		Check = args.Contains("--check");
		if (Check && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MAUINT_PLATFORM")))
			Environment.SetEnvironmentVariable("MAUINT_PLATFORM", "headless");
		MauiNt.MauiNtHost.Run(CreateMauiApp, args.Where(a => a != "--check").ToArray());
	}
}

/// <summary>The application, without App.xaml.</summary>
sealed class App : Application
{
	public App() => ThemeMode = "Fluent";

	protected override Window CreateWindow(IActivationState? activationState)
	{
		Window window = new Window(new MainPage()).Title("Fluent markup").Width(980).Height(620);
		if (Program.Check)
			window.OnCreated(w => w.Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(1), () => Environment.Exit(MarkupChecks.Run())));
		return window;
	}
}
