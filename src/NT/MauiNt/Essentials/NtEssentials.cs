using Microsoft.Maui.Accessibility;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.Communication;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Authentication;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.Media;
using Microsoft.Maui.Storage;
using Microsoft.Maui.Platform.MauiGraphics;
using MauiNt.Platform;

namespace MauiNt.Essentials;

/// <summary>
/// MAUI Essentials on MAUI NT (docs/DEVICE.md): every Essentials API is answered by NT's device layer
/// (<see cref="IPlatformDevice"/>: the Android, iOS, browser and remote backends) or, on a desktop, by managed code
/// over the operating system's standard services (folders, the shell, D-Bus portals, /sys, processes). No native
/// interop of MAUI's own: the platform layer does what it needs, and an API that the platform cannot answer reports
/// <c>IsSupported == false</c> or throws <see cref="FeatureNotSupportedException"/>, as Essentials documents.
/// </summary>
internal static class NtEssentials
{
	static bool s_installed;

	/// <summary>Gets the platform the application runs on.</summary>
	internal static IPlatform Platform { get; private set; } = null!;

	/// <summary>Gets the platform's device features (null on a desktop).</summary>
	internal static IPlatformDevice? Device => PlatformServices.Device;

	/// <summary>Gets the application.</summary>
	internal static NtMauiApplication? Application { get; private set; }

	/// <summary>
	/// Registers the NT implementations in the application's services (MAUI bridges registered Essentials services to
	/// the static facades when the application is built): the application's own registrations win.
	/// </summary>
	internal static void Register(Microsoft.Extensions.DependencyInjection.IServiceCollection services)
	{
		Add<IFileSystem>(services, static () => FileSystem.Current);
		Add<IPreferences>(services, static () => Preferences.Default);
		Add<ISecureStorage>(services, static () => SecureStorage.Default);
		Add<IAppInfo>(services, static () => AppInfo.Current);
		Add<IDeviceInfo>(services, static () => DeviceInfo.Current);
		Add<IDeviceDisplay>(services, static () => DeviceDisplay.Current);
		Add<ILauncher>(services, static () => Launcher.Default);
		Add<IBrowser>(services, static () => Browser.Default);
		Add<IShare>(services, static () => Share.Default);
		Add<IClipboard>(services, static () => Clipboard.Default);
		Add<IFilePicker>(services, static () => FilePicker.Default);
		Add<IMediaPicker>(services, static () => MediaPicker.Default);
		Add<IConnectivity>(services, static () => Connectivity.Current);
		Add<IGeolocation>(services, static () => Geolocation.Default);
		Add<IScreenshot>(services, static () => Screenshot.Default);
	}

	static void Add<T>(Microsoft.Extensions.DependencyInjection.IServiceCollection services, Func<T> facade) where T : class
		=> Microsoft.Extensions.DependencyInjection.Extensions.ServiceCollectionDescriptorExtensions.TryAdd(services,
			Microsoft.Extensions.DependencyInjection.ServiceDescriptor.Singleton(typeof(T), _ => facade()));

	/// <summary>Installs the NT implementations (once, on the UI thread, before MAUI starts).</summary>
	internal static void Install(NtMauiApplication application, IPlatform platform, NtUiLoop loop)
	{
		Application = application;
		Platform = platform;
		if (s_installed)
			return;
		s_installed = true;

		MainThread.SetCustomImplementation(() => loop.IsUiThread, loop.Post);
		MgAlertManager.NativeAlert = NtAlerts.Show;
		Permissions.NtStatus = NtPermissions.StatusAsync;

		// Storage.
		var fileSystem = new NtFileSystem();
		FileSystem.SetCurrent(fileSystem);
		Preferences.SetDefault(new NtPreferences(fileSystem));
		SecureStorage.SetDefault(new NtSecureStorage(fileSystem));

		// Links, apps and sharing.
		var launcher = new NtLauncher();
		Launcher.SetDefault(launcher);
		Browser.SetDefault(new NtBrowser(launcher));
		Map.SetDefault(new NtMap(launcher));
		Email.SetDefault(new NtEmail(launcher));
		Sms.SetDefault(new NtSms(launcher));
		PhoneDialer.SetDefault(new NtPhoneDialer(launcher));
		Share.SetDefault(new NtShare(launcher));
		WebAuthenticator.SetDefault(new NtWebAuthenticator(launcher));

		// Pickers.
		FilePicker.SetDefault(new NtFilePicker());
		MediaPicker.SetDefault(new NtMediaPicker());
		Contacts.SetDefault(new NtContacts());

		// The device and its state.
		DeviceInfo.SetCurrent(new NtDeviceInfo());
		DeviceDisplay.SetCurrent(new NtDeviceDisplay());
		AppInfo.SetCurrent(new NtAppInfo());
		Connectivity.SetCurrent(new NtConnectivity());
		Battery.SetDefault(new NtBattery());
		Geolocation.SetDefault(new NtGeolocation());
		Geocoding.SetCurrent(new NtGeocoding());
		Vibration.SetDefault(new NtVibration());
		HapticFeedback.SetDefault(new NtHapticFeedback());
		Clipboard.SetDefault(new NtClipboard());
		SemanticScreenReader.SetDefault(new NtScreenReader());
		Screenshot.SetDefault(new NtScreenshot());
		TextToSpeech.SetDefault(new NtTextToSpeech());
		Flashlight.SetDefault(new NtFlashlight());
		AppActions.SetCurrent(new NtAppActions());

		// Sensors: the device's (phones, tablets, a web page on one); desktops have none.
		Accelerometer.SetDefault(new NtAccelerometer());
		Gyroscope.SetDefault(new NtGyroscope());
		Magnetometer.SetDefault(new NtMagnetometer());
		Compass.SetDefault(new NtCompass());
		Barometer.SetDefault(new NtBarometer());
		OrientationSensor.SetDefault(new NtOrientationSensor());
	}

	/// <summary>Runs <paramref name="action"/> on the UI thread (now when already there).</summary>
	internal static void OnUiThread(Action action)
	{
		if (NtUiLoop.Current is { } loop && !loop.IsUiThread)
			loop.Post(action);
		else
			action();
	}

	/// <summary>The exception of an API the platform does not have.</summary>
	internal static FeatureNotSupportedException NotSupported(string feature)
		=> new($"{feature} is not supported on the {SafePlatformName} platform of MAUI NT.");

	static string SafePlatformName
	{
		get
		{
			try
			{
				return Platform?.Name ?? "current";
			}
			catch (Exception)
			{
				return "current";
			}
		}
	}
}

/// <summary>Permissions: the platform's (Android, iOS, the browser); a desktop grants what its user can do.</summary>
static class NtPermissions
{
	internal static Task<PermissionStatus> StatusAsync(Type permission, bool request)
	{
		if (NtEssentials.Device?.Permissions is not { } permissions || Map(permission) is not { } type)
			return Task.FromResult(PermissionStatus.Granted);
		return request
			? permissions.RequestAsync(type).ContinueWith(t => Convert(t.Result), TaskScheduler.Default)
			: Task.FromResult(Convert(permissions.Check(type)));
	}

	static PermissionStatus Convert(MauiNt.Devices.PermissionStatus status) => status switch
	{
		MauiNt.Devices.PermissionStatus.Granted => PermissionStatus.Granted,
		MauiNt.Devices.PermissionStatus.Denied => PermissionStatus.Denied,
		MauiNt.Devices.PermissionStatus.Disabled => PermissionStatus.Disabled,
		MauiNt.Devices.PermissionStatus.Restricted => PermissionStatus.Restricted,
		MauiNt.Devices.PermissionStatus.Limited => PermissionStatus.Limited,
		_ => PermissionStatus.Unknown,
	};

	static MauiNt.Devices.PermissionType? Map(Type permission)
		=> Enum.TryParse<MauiNt.Devices.PermissionType>(permission.Name, out var type) ? type : null;
}
