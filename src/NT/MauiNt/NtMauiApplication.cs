// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Drawing.Imaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Maui.Animations;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Hosting;
using Microsoft.Maui.Platform.MauiGraphics.Sdm;
using MauiNt.Platform;

namespace MauiNt;

/// <summary>
/// The platform application of MAUI NT: what native MAUI's <c>MauiApplication</c> (Android),
/// <c>MauiUIApplicationDelegate</c> (iOS) and <c>MauiWinUIApplication</c> (Windows) are, for the NT backends. An app never
/// needs to see it: the MAUI-NT SDK generates the entry point of every target (desktop and browser <c>Main</c>, the
/// Android activity, the iOS application delegate), which calls <see cref="Run(Func{MauiApp}, string[])"/> with the
/// app's <c>MauiProgram.CreateMauiApp</c>; the app is configured with MAUI's own <c>UseMauiApp&lt;App&gt;()</c>.
/// </summary>
/// <remarks>
/// The platform backend is the NT platform layer's choice for this system (X11 or Wayland on Linux, Win32 on Windows,
/// Cocoa on macOS, headless without a display); <c>MAUINT_PLATFORM</c> (or MAUI NT's <c>MAUINT_PLATFORM</c>) forces one:
/// Headless, X11, Wayland, Windows, MacOS, Sdl. For tests and screenshots, <c>MAUINT_SNAPSHOT=file.png</c> saves the
/// first window's frame and <c>MAUINT_QUIT_AFTER=seconds</c> ends the application (with the snapshot) after a delay.
/// </remarks>
internal abstract class NtMauiApplication : MgMauiApplication
{
	readonly List<NtWindowHost> _hosts = new();
	IPlatform _platform = null!;
	NtUiLoop _loop = null!;

	/// <summary>Gets the NT platform the application runs on.</summary>
	public IPlatform Platform => _platform;

	/// <summary>Gets the open windows' hosts, oldest first.</summary>
	public IReadOnlyList<NtWindowHost> WindowHosts => _hosts;

	/// <summary>Gets the font provider (the system's and the application's fonts).</summary>
	public NtFontProvider Fonts { get; private set; } = null!;

	static NtMauiApplication()
	{
		// MAUI's Application.Quit() ("Terminate", which native MAUI's platform handlers map) ends the application.
		Microsoft.Maui.Platform.MauiGraphics.Handlers.ApplicationHandler.CommandMapper.AppendToMapping("Terminate",
			static (handler, _, _) => (handler.PlatformView as NtMauiApplication)?.Quit());
		// An app configured with MAUI's UseMauiApp<App>() alone gets the NT backend right after UseMauiApp (as native MAUI's
		// platform heads add theirs).
		MauiAppBuilder.AppConfigured += static builder =>
		{
			if (builder.Services.Any(s => s.ServiceType == typeof(IApplication)))
				builder.UseMauiNt();
		};
	}

	/// <summary>Starts the platform and MAUI and runs the UI loop on the calling thread until the last window closes.</summary>
	public static void Run<TApp>(string[] args) where TApp : NtMauiApplication, new() => new TApp().RunCore(args);

	/// <summary>
	/// Runs the app <paramref name="createMauiApp"/> builds (<c>MauiProgram.CreateMauiApp</c>): starts the platform and
	/// MAUI, and runs the UI loop on the calling thread until the last window closes. The generated entry points call it.
	/// </summary>
	public static void Run(Func<MauiApp> createMauiApp, string[] args) => new HostedApplication(createMauiApp).RunCore(args);

	/// <summary>
	/// Starts the platform, the UI loop of the calling thread and MAUI, and returns without running the loop: the host
	/// pumps it (a web page without JavaScript Promise Integration). The thread keeps the UI loop's synchronization context.
	/// </summary>
	internal static void Start(Func<MauiApp> createMauiApp, string[] args) => new HostedApplication(createMauiApp).Begin();

	sealed class HostedApplication(Func<MauiApp> create) : NtMauiApplication
	{
		protected override MauiApp CreateMauiApp() => create();
	}

	void RunCore(string[] args)
	{
		var previous = Begin();
		try
		{
			_loop.Run();
		}
		finally
		{
			SynchronizationContext.SetSynchronizationContext(previous);
		}
	}

	/// <summary>
	/// Starts the platform, the UI loop of the calling thread and (posted to it) MAUI; returns the synchronization context
	/// the thread had.
	/// </summary>
	SynchronizationContext? Begin()
	{
		if (Environment.GetEnvironmentVariable("MAUINT_PLATFORM") is { Length: > 0 } requested && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MAUINT_PLATFORM")))
			Environment.SetEnvironmentVariable("MAUINT_PLATFORM", requested);
		// The remote backend (MAUINT_PLATFORM=remote, maui-nt serve) asks the drawn views for the soft keyboard.
		MauiNt.Platform.Web.PageToolkit.Current = NtPageToolkit.Instance;
		_platform = PlatformServices.Current;
		_loop = NtUiLoop.Create(_platform);
		// MAUI Essentials on NT's device layer (docs/DEVICE.md), before MAUI starts.
		Essentials.NtEssentials.Install(this, _platform, _loop);
		var previous = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new NtSynchronizationContext(_loop));
		_loop.Post(Launch);
		return previous;
	}

	/// <summary>
	/// Starts the app <paramref name="createMauiApp"/> builds on the calling thread without running its loop
	/// (<see cref="Testing.HeadlessApp"/>, which pumps the loop itself); a failure to start is thrown, not an exit.
	/// </summary>
	internal static NtMauiApplication StartPumped(Func<MauiApp> createMauiApp, out SynchronizationContext? previousContext)
	{
		var app = new HostedApplication(createMauiApp) { _pumped = true };
		previousContext = app.Begin();
		return app;
	}

	bool _pumped;

	/// <summary>Gets the UI loop.</summary>
	internal NtUiLoop Loop => _loop;

	/// <summary>Gets whether MAUI started (or failed to: <see cref="LaunchFailure"/>).</summary>
	internal bool Launched { get; private set; }

	/// <summary>Gets why MAUI failed to start, when the app is pumped.</summary>
	internal Exception? LaunchFailure { get; private set; }

	void Launch()
	{
		try
		{
			ConfigureGraphics();
			ApplyAccessibility();
			// A picture that moves behind glass is sent again with the glass: twice the data of a solid bar.
			MgGlass.PreferSolid = _platform.Name.Equals("Remote", StringComparison.OrdinalIgnoreCase);
			StartMaui();
			StartAutomation();
			_platform.SystemSettings.Changed += (_, _) => _loop.Post(() =>
			{
				ApplyAccessibility();
				SetSystemTheme(SystemTheme);
			});
			ScheduleSnapshot();
		}
		catch (Exception ex) when (_pumped)
		{
			LaunchFailure = ex;
		}
		catch (Exception ex)
		{
			MgDiagnostics.ReportUnhandled("Starting the app", ex);
			Environment.Exit(1);
		}
		finally
		{
			Launched = true;
		}
	}

	bool _systemReducesMotion, _systemReducesTransparency;

	/// <summary>
	/// The system's animations switch (Windows' "Animation effects", Reduce motion elsewhere) for MAUI's animations and
	/// the drawn transitions, and its transparency switch for glass: a high-contrast mode has solid
	/// surfaces too. Only a change is passed on, so what an application or the designer set stays.
	/// </summary>
	void ApplyAccessibility()
	{
		bool reduce, solid;
		try
		{
			reduce = _platform.SystemSettings.ReduceMotion;
			solid = _platform.SystemSettings.ReduceTransparency || _platform.SystemSettings.HighContrast;
		}
		catch (Exception)
		{
			return;
		}
		if (reduce != _systemReducesMotion)
			MgAccessibilitySettings.ReduceMotion = _systemReducesMotion = reduce;
		if (solid != _systemReducesTransparency)
			MgAccessibilitySettings.ReduceTransparency = _systemReducesTransparency = solid;
	}

	AppTheme SystemTheme
	{
		get
		{
			try
			{
				return _platform.SystemSettings.PrefersDarkTheme ? AppTheme.Dark : AppTheme.Light;
			}
			catch (Exception)
			{
				return AppTheme.Light;
			}
		}
	}

	protected override AppTheme InitialSystemTheme => SystemTheme;

	/// <summary>
	/// Applies the theme: <c>MAUINT_THEME</c> when set (a theme mode such as <c>Fluent</c>, <c>Material.Dark</c> or
	/// <c>dark</c>), else the application's <c>ThemeMode</c> (App.xaml), else <c>Native</c>; and again whenever
	/// <c>ThemeMode</c> changes.
	/// </summary>
	protected override void OnApplicationCreated()
	{
		if (Application is not Microsoft.Maui.Controls.Application application)
			return;
		if (Environment.GetEnvironmentVariable("MAUINT_THEME") is { Length: > 0 } requested)
			application.ThemeMode = requested;
		ApplyTheme(application, application.ThemeMode);
		Microsoft.Maui.Controls.Application.ThemeModeChanged = static app => ApplyTheme(app, app.ThemeMode);
	}

	static void ApplyTheme(Microsoft.Maui.Controls.Application application, string? mode)
	{
		try
		{
			MauiNt.Theming.NtTheme.ApplyThemeMode(mode, application);
		}
		catch (Exception ex) when (ex is ArgumentException or IOException or FormatException or System.Text.Json.JsonException)
		{
			Console.Error.WriteLine($"[maui-nt] Theme '{mode}': {ex.Message} Using the native theme.");
			MauiNt.Theming.NtTheme.Apply("Native", application);
		}
		if (Environment.GetEnvironmentVariable("MAUINT_VERBOSE") == "1")
			Console.Error.WriteLine($"[maui-nt] Theme {MauiNt.Theming.NtTheme.Mode}.");
	}

	/// <summary>
	/// The application runs: MCP (MAUINT_MCP or <c>Application.EnableMcp</c>) and the scripts of
	/// the command line (--script, --do, --shot; docs/MCP.md) start.
	/// </summary>
	void StartAutomation() => Mcp.McpStartup.OnStarted();

	/// <summary>SDM draws, rasterizes and decodes; the fonts come from the platform's font directories.</summary>
	void ConfigureGraphics()
	{
		SdmGraphics.Configure();
		Fonts = new NtFontProvider(_platform.FontDirectories);
		MgFonts.Provider ??= Fonts;
		string? uiFont = null;
		try
		{
			uiFont = _platform.SystemSettings.MessageFont.Family;
		}
		catch (Exception)
		{
		}
		MgFonts.DefaultFamily = Fonts.FirstInstalled([uiFont, "Segoe UI", "SF Pro Text", "Helvetica Neue", "Cantarell", "Ubuntu", "Noto Sans", "DejaVu Sans", "Liberation Sans", "Arial"]) ?? "sans-serif";
		if (Environment.GetEnvironmentVariable("MAUINT_VERBOSE") == "1")
			Console.Error.WriteLine($"[maui-nt] {_platform.Name} platform, drawn by {SdmGraphics.Describe()}, UI font {MgFonts.DefaultFamily}.");
	}

	protected override IMgWindowHost CreateWindowHost(IWindow window)
	{
		var host = new NtWindowHost(this, window, _platform);
		_hosts.Add(host);
		return host;
	}

	internal void OnHostClosed(NtWindowHost host) => _hosts.Remove(host);

	protected override void OnLastWindowClosed()
	{
		// A pumped app (UI tests) keeps its loop for the next window.
		if (!_pumped)
			_loop.Quit();
	}

	/// <summary>Ends the application: closes every window and the UI loop.</summary>
	public void Quit()
	{
		foreach (var host in _hosts.ToArray())
			host.Close();
		_loop.Quit();
	}

	void ScheduleSnapshot()
	{
		var snapshot = Environment.GetEnvironmentVariable("MAUINT_SNAPSHOT");
		var quitAfter = double.TryParse(Environment.GetEnvironmentVariable("MAUINT_QUIT_AFTER"), System.Globalization.CultureInfo.InvariantCulture, out var seconds) ? seconds : (double?)null;
		if (snapshot is null && quitAfter is null)
			return;
		_loop.PostDelayed(TimeSpan.FromSeconds(quitAfter ?? 3), () =>
		{
			if (snapshot is not null)
				SaveSnapshot(snapshot);
			if (quitAfter is not null)
				Quit();
		});
	}

	/// <summary>Draws the first window now and saves its frame as a PNG.</summary>
	public bool SaveSnapshot(string path)
	{
		if (_hosts.FirstOrDefault() is not { } host)
			return false;
		((MauiNt.Platform.Windowing.IPlatformWindowClient)host).RenderNow();
		if (host.LastFrame is not { } frame)
			return false;
		var directory = Path.GetDirectoryName(Path.GetFullPath(path));
		if (directory is not null)
			Directory.CreateDirectory(directory);
		frame.Save(path, System.Drawing.Imaging.ImageFormat.Png);
		return true;
	}
}

