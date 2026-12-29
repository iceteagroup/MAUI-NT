using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Reflection;
using Microsoft.Maui;
using Microsoft.Maui.Accessibility;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.Media;
using Microsoft.Maui.Platform.MauiGraphics;
using MauiNt.Platform;

namespace MauiNt.Essentials;

/// <summary>
/// The device: on a desktop the computer (its operating system and name), on the Android and iOS backends the phone or
/// tablet; on the remote and browser backends the server's operating system with the page's idiom (a phone or tablet
/// when the page is touch-first). <c>MAUINT_DEVICE_PLATFORM</c> overrides the platform name and <c>MAUINT_DEVICE_IDIOM</c> the idiom (the designer's preview
/// of a phone, a tablet or a desktop).
/// </summary>
sealed class NtDeviceInfo : IDeviceInfo
{
	public string Model => OperatingSystem.IsMacOS() ? "Mac" : Environment.OSVersion.Platform.ToString();

	public string Manufacturer => ReadFirst("/sys/class/dmi/id/sys_vendor") ?? (OperatingSystem.IsMacOS() ? "Apple" : "Unknown");

	public string Name => Environment.MachineName;

	public string VersionString => Environment.OSVersion.Version.ToString();

	public Version Version => Environment.OSVersion.Version;

	public DevicePlatform Platform
	{
		get
		{
			if (Environment.GetEnvironmentVariable("MAUINT_DEVICE_PLATFORM") is { Length: > 0 } forced)
				return DevicePlatform.Create(forced);
			var name = NtEssentials.Platform?.Name ?? string.Empty;
			if (name.Equals("Android", StringComparison.OrdinalIgnoreCase))
				return DevicePlatform.Android;
			if (name.Equals("iOS", StringComparison.OrdinalIgnoreCase))
				return DevicePlatform.iOS;
			if (name.Equals("Browser", StringComparison.OrdinalIgnoreCase) || name.Equals("Wasm", StringComparison.OrdinalIgnoreCase))
				return DevicePlatform.Create("Browser");
			if (OperatingSystem.IsWindows())
				return DevicePlatform.WinUI;
			if (OperatingSystem.IsMacOS())
				return DevicePlatform.MacCatalyst;
			return DevicePlatform.Create("Linux");
		}
	}

	public DeviceIdiom Idiom
	{
		get
		{
			if (Environment.GetEnvironmentVariable("MAUINT_DEVICE_IDIOM") is { Length: > 0 } forced)
				return DeviceIdiom.Create(forced);
			if (Platform == DevicePlatform.Android || Platform == DevicePlatform.iOS || IsTouchPage())
			{
				var screen = NtEssentials.Platform?.Screens.All.FirstOrDefault();
				if (screen is { } s && s.Scale > 0)
					return Math.Min(s.Bounds.Width, s.Bounds.Height) / s.Scale >= 600 ? DeviceIdiom.Tablet : DeviceIdiom.Phone;
				return DeviceIdiom.Phone;
			}
			return DeviceIdiom.Desktop;
		}
	}

	public DeviceType DeviceType => NtEssentials.Platform?.Name == "Headless" ? DeviceType.Virtual : DeviceType.Physical;

	static bool IsTouchPage()
	{
		try
		{
			return NtEssentials.Platform?.Name == "Remote" && MauiNt.Platform.Remote.Remote.IsTouchUserInterface;
		}
		catch (Exception)
		{
			return false;
		}
	}

	static string? ReadFirst(string path)
	{
		try
		{
			return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			return null;
		}
	}
}

/// <summary>The main display: the platform's primary screen; KeepScreenOn asks the platform (no effect where it cannot).</summary>
sealed class NtDeviceDisplay : IDeviceDisplay
{
	EventHandler<DisplayInfoChangedEventArgs>? _changed;
	bool _subscribed;

	bool _keepScreenOn;

	public bool KeepScreenOn
	{
		get => _keepScreenOn;
		set
		{
			_keepScreenOn = value;
			if (NtEssentials.Device?.Power is { } power)
				power.KeepScreenOn = value;
		}
	}

	public DisplayInfo MainDisplayInfo
	{
		get
		{
			var screens = NtEssentials.Platform?.Screens.All;
			if (screens is not { Count: > 0 })
				return new DisplayInfo(0, 0, 1, DisplayOrientation.Unknown, DisplayRotation.Unknown, 60);
			var s = screens.FirstOrDefault(x => x.IsPrimary);
			if (s.Bounds.Width == 0)
				s = screens[0];
			return new DisplayInfo(s.Bounds.Width, s.Bounds.Height, s.Scale > 0 ? s.Scale : 1,
				s.Bounds.Width >= s.Bounds.Height ? DisplayOrientation.Landscape : DisplayOrientation.Portrait, DisplayRotation.Rotation0, 60);
		}
	}

	public event EventHandler<DisplayInfoChangedEventArgs> MainDisplayInfoChanged
	{
		add
		{
			_changed += value;
			if (!_subscribed && NtEssentials.Platform is { } platform)
			{
				_subscribed = true;
				platform.Screens.Changed += (_, _) => NtEssentials.OnUiThread(() => _changed?.Invoke(this, new DisplayInfoChangedEventArgs(MainDisplayInfo)));
			}
		}
		remove => _changed -= value;
	}
}

/// <summary>The application: its entry assembly's name and version; the theme and direction the system asks for.</summary>
sealed class NtAppInfo : IAppInfo
{
	static Assembly? Entry => Assembly.GetEntryAssembly();

	public string PackageName => Environment.GetEnvironmentVariable("MAUINT_APP_ID") ?? Entry?.GetName().Name ?? "MauiNtApp";

	public string Name => Entry?.GetCustomAttribute<AssemblyTitleAttribute>()?.Title ?? Entry?.GetCustomAttribute<AssemblyProductAttribute>()?.Product ?? Entry?.GetName().Name ?? "MauiNtApp";

	public string VersionString => Version.ToString(3);

	public Version Version
	{
		get
		{
			var informational = Entry?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
			if (informational is not null && Version.TryParse(informational.Split('+', '-')[0], out var parsed))
				return parsed;
			return Entry?.GetName().Version ?? new Version(1, 0, 0);
		}
	}

	public string BuildString => (Entry?.GetName().Version?.Revision ?? 0).ToString(CultureInfo.InvariantCulture);

	public void ShowSettingsUI()
	{
		if (NtEssentials.Device?.Permissions is { } permissions && permissions.OpenAppSettings())
			return;
		// A desktop has no settings page per application: the folder of its data.
		NtLauncher.Shell(Microsoft.Maui.Storage.FileSystem.AppDataDirectory);
	}

	public AppTheme RequestedTheme
	{
		get
		{
			try
			{
				return NtEssentials.Platform?.SystemSettings.PrefersDarkTheme == true ? AppTheme.Dark : AppTheme.Light;
			}
			catch (Exception)
			{
				return AppTheme.Unspecified;
			}
		}
	}

	public AppPackagingModel PackagingModel => AppPackagingModel.Unpackaged;

	public LayoutDirection RequestedLayoutDirection => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? LayoutDirection.RightToLeft : LayoutDirection.LeftToRight;
}

/// <summary>
/// Connectivity from the operating system's network interfaces (System.Net.NetworkInformation). A web page cannot list
/// them (the browser runtime throws PlatformNotSupportedException): there it reports Unknown, no profiles and no changes.
/// </summary>
sealed class NtConnectivity : IConnectivity
{
	EventHandler<ConnectivityChangedEventArgs>? _changed;
	bool _subscribed;
	NetworkAccess _last;

	public IEnumerable<ConnectionProfile> ConnectionProfiles
	{
		get
		{
			var profiles = new HashSet<ConnectionProfile>();
			foreach (var nic in Interfaces())
			{
				profiles.Add(nic.NetworkInterfaceType switch
				{
					NetworkInterfaceType.Wireless80211 => ConnectionProfile.WiFi,
					NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.FastEthernetFx or NetworkInterfaceType.Ethernet3Megabit => ConnectionProfile.Ethernet,
					NetworkInterfaceType.Wwanpp or NetworkInterfaceType.Wwanpp2 or NetworkInterfaceType.Ppp => ConnectionProfile.Cellular,
					_ => nic.Name.StartsWith("wl", StringComparison.Ordinal) ? ConnectionProfile.WiFi
						: nic.Name.StartsWith("en", StringComparison.Ordinal) || nic.Name.StartsWith("eth", StringComparison.Ordinal) ? ConnectionProfile.Ethernet
						: ConnectionProfile.Unknown,
				});
			}
			return profiles;
		}
	}

	public NetworkAccess NetworkAccess
	{
		get
		{
			if (OperatingSystem.IsBrowser())
				return NetworkAccess.Unknown;
			try
			{
				var up = Interfaces().ToList();
				if (up.Count == 0)
					return NetworkAccess.None;
				return up.Any(n => n.GetIPProperties().GatewayAddresses.Any(g => !g.Address.Equals(System.Net.IPAddress.Any) && !g.Address.Equals(System.Net.IPAddress.IPv6Any)))
					? NetworkAccess.Internet
					: NetworkAccess.Local;
			}
			catch (NetworkInformationException)
			{
				return NetworkAccess.Unknown;
			}

		}
	}

	static IEnumerable<NetworkInterface> Interfaces()
	{
		if (OperatingSystem.IsBrowser())
			return [];
		NetworkInterface[] all;
		try
		{
			all = NetworkInterface.GetAllNetworkInterfaces();
		}
		catch (NetworkInformationException)
		{
			return [];
		}
		return all.Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel);
	}

	public event EventHandler<ConnectivityChangedEventArgs> ConnectivityChanged
	{
		add
		{
			_changed += value;
			if (_subscribed)
				return;
			_subscribed = true;
			_last = NetworkAccess;
			if (OperatingSystem.IsBrowser())
				return;
			NetworkChange.NetworkAddressChanged += (_, _) => Raise();
			NetworkChange.NetworkAvailabilityChanged += (_, _) => Raise();
		}
		remove => _changed -= value;
	}

	void Raise()
	{
		var access = NetworkAccess;
		var profiles = ConnectionProfiles.ToList();
		NtEssentials.OnUiThread(() =>
		{
			_last = access;
			_changed?.Invoke(this, new ConnectivityChangedEventArgs(access, profiles));
		});
	}
}

/// <summary>The battery: /sys/class/power_supply on Linux, pmset on macOS; a desktop without one is on AC, full.</summary>
sealed class NtBattery : IBattery
{
	EventHandler<BatteryInfoChangedEventArgs>? _changed;
	EventHandler<EnergySaverStatusChangedEventArgs>? _saver;
	Timer? _timer;
	(double, BatteryState, BatteryPowerSource) _last;

	public double ChargeLevel => Read().Level;

	public BatteryState State => Read().State;

	public BatteryPowerSource PowerSource => Read().Source;

	public EnergySaverStatus EnergySaverStatus => EnergySaverStatus.Off;

	public event EventHandler<BatteryInfoChangedEventArgs> BatteryInfoChanged
	{
		add
		{
			_changed += value;
			_last = Read();
			_timer ??= new Timer(_ =>
			{
				// A phone's modules are for the UI thread.
				if (NtEssentials.Device?.Power is not null)
					NtEssentials.OnUiThread(Poll);
				else
					Poll();
			}, null, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(30));
		}
		remove => _changed -= value;
	}

	public event EventHandler<EnergySaverStatusChangedEventArgs> EnergySaverStatusChanged
	{
		add => _saver += value;
		remove => _saver -= value;
	}

	void Poll()
	{
		var now = Read();
		if (now == _last)
			return;
		_last = now;
		NtEssentials.OnUiThread(() => _changed?.Invoke(this, new BatteryInfoChangedEventArgs(now.Item1, now.Item2, now.Item3)));
	}

	static (double Level, BatteryState State, BatteryPowerSource Source) Read()
	{
		if (NtEssentials.Device?.Power?.ReadBattery() is { } b)
			return (b.Level, b.IsFull ? BatteryState.Full : b.IsCharging ? BatteryState.Charging : b.IsPluggedIn ? BatteryState.NotCharging : BatteryState.Discharging, b.IsPluggedIn ? BatteryPowerSource.AC : BatteryPowerSource.Battery);
		try
		{
			if (OperatingSystem.IsLinux() && Directory.Exists("/sys/class/power_supply"))
				return ReadLinux();
			if (OperatingSystem.IsMacOS())
				return ReadMac();
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or FormatException)
		{
		}
		return (1.0, BatteryState.NotPresent, BatteryPowerSource.AC);
	}

	static (double, BatteryState, BatteryPowerSource) ReadLinux()
	{
		double? level = null;
		var state = BatteryState.NotPresent;
		var online = false;
		foreach (var supply in Directory.GetDirectories("/sys/class/power_supply"))
		{
			var type = Text(Path.Combine(supply, "type"));
			if (type == "Battery")
			{
				if (double.TryParse(Text(Path.Combine(supply, "capacity")), CultureInfo.InvariantCulture, out var capacity))
					level = capacity / 100;
				state = Text(Path.Combine(supply, "status")) switch
				{
					"Charging" => BatteryState.Charging,
					"Discharging" => BatteryState.Discharging,
					"Full" => BatteryState.Full,
					"Not charging" => BatteryState.NotCharging,
					_ => BatteryState.Unknown,
				};
			}
			else if (type is "Mains" or "USB" && Text(Path.Combine(supply, "online")) == "1")
			{
				online = true;
			}
		}
		if (level is null)
			return (1.0, BatteryState.NotPresent, BatteryPowerSource.AC);
		return (level.Value, state, online ? BatteryPowerSource.AC : BatteryPowerSource.Battery);

		static string? Text(string path) => File.Exists(path) ? File.ReadAllText(path).Trim() : null;
	}

	static (double, BatteryState, BatteryPowerSource) ReadMac()
	{
		using var process = Process.Start(new ProcessStartInfo("pmset", ["-g", "batt"]) { RedirectStandardOutput = true });
		var output = process?.StandardOutput.ReadToEnd() ?? string.Empty;
		process?.WaitForExit(2000);
		var source = output.Contains("AC Power", StringComparison.Ordinal) ? BatteryPowerSource.AC : BatteryPowerSource.Battery;
		var percent = System.Text.RegularExpressions.Regex.Match(output, @"(\d+)%");
		if (!percent.Success)
			return (1.0, BatteryState.NotPresent, BatteryPowerSource.AC);
		var state = output.Contains("discharging", StringComparison.Ordinal) ? BatteryState.Discharging
			: output.Contains("charged", StringComparison.Ordinal) ? BatteryState.Full
			: output.Contains("charging", StringComparison.Ordinal) ? BatteryState.Charging
			: BatteryState.Unknown;
		return (int.Parse(percent.Groups[1].Value, CultureInfo.InvariantCulture) / 100.0, state, source);
	}
}

/// <summary>Location: the platform's (Android, iOS, the page's navigator.geolocation, the Windows location service, Core Location on macOS); none on Linux.</summary>
sealed class NtGeolocation : IGeolocation
{
	static IPlatformGeolocation? Native => PlatformServices.Geolocation;

	public bool IsListeningForeground { get; private set; }

	public bool IsEnabled => Native is not null;

	public event EventHandler<GeolocationLocationChangedEventArgs>? LocationChanged;

	public event EventHandler<GeolocationListeningFailedEventArgs>? ListeningFailed;

	public Task<Location?> GetLastKnownLocationAsync()
		=> Task.FromResult(Native is { } native ? Convert(native.GetLastKnownLocation()) : throw NtEssentials.NotSupported("Geolocation"));

	public async Task<Location?> GetLocationAsync(GeolocationRequest request, CancellationToken cancelToken)
	{
		if (Native is not { } native)
			throw NtEssentials.NotSupported("Geolocation");
		var location = await native.GetLocationAsync(new MauiNt.Devices.GeolocationRequest((MauiNt.Devices.GeolocationAccuracy)(int)request.DesiredAccuracy, request.Timeout == TimeSpan.Zero ? TimeSpan.FromSeconds(30) : request.Timeout), cancelToken).ConfigureAwait(true);
		return Convert(location);
	}

	public Task<bool> StartListeningForegroundAsync(GeolocationListeningRequest request)
	{
		if (Native is not { } native)
			throw NtEssentials.NotSupported("Geolocation");
		var nt = new MauiNt.Devices.GeolocationRequest((MauiNt.Devices.GeolocationAccuracy)(int)request.DesiredAccuracy) { MinimumTime = request.MinimumTime };
		IsListeningForeground = native.StartListening(nt,
			location => NtEssentials.OnUiThread(() => { if (Convert(location) is { } l) LocationChanged?.Invoke(this, new GeolocationLocationChangedEventArgs(l)); }),
			_ => NtEssentials.OnUiThread(() => { IsListeningForeground = false; ListeningFailed?.Invoke(this, new GeolocationListeningFailedEventArgs(GeolocationError.PositionUnavailable)); }));
		return Task.FromResult(IsListeningForeground);
	}

	public void StopListeningForeground()
	{
		Native?.StopListening();
		IsListeningForeground = false;
	}

	static Location? Convert(MauiNt.Devices.Location? l) => l is null ? null : new Location(l.Latitude, l.Longitude, l.Timestamp)
	{
		Altitude = l.Altitude,
		Accuracy = l.Accuracy,
		VerticalAccuracy = l.VerticalAccuracy,
		Speed = l.Speed,
		Course = l.Course,
		IsFromMockProvider = l.IsFromMockProvider,
		ReducedAccuracy = l.ReducedAccuracy,
	};
}

/// <summary>Vibration: the platform's (phones, the page's navigator.vibrate); none on a desktop.</summary>
sealed class NtVibration : IVibration
{
	static IPlatformVibration? Native => NtEssentials.Device?.Vibration;

	public bool IsSupported => Native?.IsSupported ?? false;

	public void Vibrate() => Vibrate(TimeSpan.FromMilliseconds(500));

	public void Vibrate(TimeSpan duration)
	{
		if (Native is not { IsSupported: true } native)
			throw NtEssentials.NotSupported("Vibration");
		native.Vibrate(duration);
	}

	public void Cancel() => Native?.Cancel();
}

/// <summary>Haptic feedback: the platform's; on a desktop, nothing (it is a hint, never an error).</summary>
sealed class NtHapticFeedback : IHapticFeedback
{
	static IPlatformHapticFeedback? Native => NtEssentials.Device?.HapticFeedback;

	public bool IsSupported => Native?.IsSupported ?? false;

	public void Perform(HapticFeedbackType type)
	{
		if (Native is { IsSupported: true } native)
			native.Perform(type == HapticFeedbackType.LongPress ? MauiNt.Devices.HapticFeedbackType.LongPress : MauiNt.Devices.HapticFeedbackType.Click);
	}
}

/// <summary>
/// The clipboard: the platform's (X11 and Wayland selections, Win32, NSPasteboard, the browser's); a platform without
/// one (headless) keeps the text in the process, so applications and their tests still copy and paste.
/// </summary>
sealed class NtClipboard : IClipboard
{
	EventHandler<EventArgs>? _changed;

	static IPlatformClipboard? Native => NtEssentials.Platform?.Clipboard;

	public bool HasText => !string.IsNullOrEmpty(Native is { } native ? native.GetText() : InProcessClipboard.Shared.Text);

	public Task SetTextAsync(string? text)
	{
		if (Native is { } native)
			native.SetText(text);
		else
			InProcessClipboard.Shared.Text = text;
		_changed?.Invoke(this, EventArgs.Empty);
		return Task.CompletedTask;
	}

	public Task<string?> GetTextAsync() => Task.FromResult(Native is { } native ? native.GetText() : InProcessClipboard.Shared.Text);

	public event EventHandler<EventArgs> ClipboardContentChanged
	{
		add => _changed += value;
		remove => _changed -= value;
	}
}

/// <summary>Announcements: through the window's accessibility bridge (AT-SPI, UI Automation, NSAccessibility).</summary>
sealed class NtScreenReader : ISemanticScreenReader
{
	public void Announce(string text)
	{
		if (string.IsNullOrEmpty(text))
			return;
		NtEssentials.OnUiThread(() =>
		{
			foreach (var host in NtEssentials.Application?.WindowHosts.Reverse() ?? [])
			{
				if (!host.IsClosed && host.Root is { } root && root.Announce(text))
					return;
			}
		});
	}
}

/// <summary>Screenshots of the application: its newest window drawn now, or one view, as on every MAUI NT platform.</summary>
sealed class NtScreenshot : IScreenshot, IViewScreenshot
{
	public bool IsCaptureSupported => true;

	public Task<IScreenshotResult> CaptureAsync() => OnUiThread(async () =>
	{
		var host = NtEssentials.Application?.WindowHosts.LastOrDefault(h => !h.IsClosed) ?? throw new InvalidOperationException("No window is shown.");
		var picture = await NtWebView.DrawWithPagesAsync(host.Root, () => MauiNt.Mcp.McpEngine.Frame(host)).ConfigureAwait(true)
			?? throw new InvalidOperationException("The window has not been drawn.");
		return (IScreenshotResult)new NtScreenshotResult(picture);
	});

	public Task<IScreenshotResult?> CaptureViewAsync(object platformView) => OnUiThread(async () =>
	{
		var bitmap = await NtWebView.DrawWithPagesAsync(platformView as MgView, () => platformView switch
		{
			MgRoot root => root.Snapshot(),
			MgView view => view.Capture(),
			_ => null,
		}).ConfigureAwait(true);
		return (IScreenshotResult?)(bitmap is null ? null : new NtScreenshotResult(Straight(bitmap)));
	});

	static Task<T> OnUiThread<T>(Func<Task<T>> capture)
	{
		var tcs = new TaskCompletionSource<T>();
		NtEssentials.OnUiThread(async () =>
		{
			try
			{
				tcs.SetResult(await capture().ConfigureAwait(true));
			}
			catch (Exception e)
			{
				tcs.SetException(e);
			}
		});
		return tcs.Task;
	}

	/// <summary>Premultiplied RGBA to straight BGRA.</summary>
	static MauiNt.Mcp.McpEngine.Picture Straight(RenderBitmap bitmap)
	{
		var source = bitmap.Pixels;
		var pixels = new byte[source.Length];
		for (var i = 0; i + 3 < source.Length; i += 4)
		{
			var alpha = source[i + 3];
			if (alpha == 0)
				continue;
			pixels[i] = (byte)Math.Min(255, source[i + 2] * 255 / alpha);
			pixels[i + 1] = (byte)Math.Min(255, source[i + 1] * 255 / alpha);
			pixels[i + 2] = (byte)Math.Min(255, source[i] * 255 / alpha);
			pixels[i + 3] = alpha;
		}
		return new(pixels, bitmap.Width, bitmap.Height);
	}
}

sealed class NtScreenshotResult(MauiNt.Mcp.McpEngine.Picture picture) : IScreenshotResult
{
	public int Width => picture.Width;

	public int Height => picture.Height;

	public async Task<Stream> OpenReadAsync(ScreenshotFormat format = ScreenshotFormat.Png, int quality = 100)
	{
		var stream = new MemoryStream();
		await CopyToAsync(stream, format, quality).ConfigureAwait(false);
		stream.Position = 0;
		return stream;
	}

	public Task CopyToAsync(Stream destination, ScreenshotFormat format = ScreenshotFormat.Png, int quality = 100)
	{
		if (format == ScreenshotFormat.Jpeg)
		{
			using var bitmap = new System.Drawing.Bitmap(picture.Width, picture.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, picture.Width, picture.Height), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
			try
			{
				for (var y = 0; y < picture.Height; y++)
					System.Runtime.InteropServices.Marshal.Copy(picture.Pixels, y * picture.Width * 4, data.Scan0 + y * data.Stride, picture.Width * 4);
			}
			finally
			{
				bitmap.UnlockBits(data);
			}
			bitmap.Save(destination, System.Drawing.Imaging.ImageFormat.Jpeg);
			return Task.CompletedTask;
		}
		var png = MauiNt.Mcp.McpEngine.Png(picture);
		return destination.WriteAsync(png, 0, png.Length);
	}
}

/// <summary>
/// Text to speech through the system's speech service, as a process: speech-dispatcher (spd-say) on Linux, say on
/// macOS, SAPI through PowerShell on Windows. No speech service (and in a web page, where the Web Speech API is not wired
/// yet): <see cref="FeatureNotSupportedException"/>.
/// </summary>
sealed class NtTextToSpeech : ITextToSpeech
{
	public Task<IEnumerable<Locale>> GetLocalesAsync()
	{
		var culture = CultureInfo.CurrentUICulture;
		var region = culture.Name.Contains('-') ? culture.Name.Split('-')[1] : string.Empty;
		return Task.FromResult<IEnumerable<Locale>>([new Locale(culture.TwoLetterISOLanguageName, region, culture.DisplayName, culture.Name)]);
	}

	public async Task SpeakAsync(string text, SpeechOptions? options = default, CancellationToken cancelToken = default)
	{
		if (string.IsNullOrWhiteSpace(text))
			return;
		if (OperatingSystem.IsBrowser())
			throw new FeatureNotSupportedException("Text to speech is not available in a web page yet.");
		ProcessStartInfo start;
		var inv = CultureInfo.InvariantCulture;
		if (OperatingSystem.IsMacOS())
		{
			start = new ProcessStartInfo("say");
			if (options?.Rate is { } rate)
			{
				start.ArgumentList.Add("-r");
				start.ArgumentList.Add(((int)(175 * rate)).ToString(inv));
			}
			start.ArgumentList.Add(text);
		}
		else if (OperatingSystem.IsWindows())
		{
			var escaped = text.Replace("'", "''", StringComparison.Ordinal);
			start = new ProcessStartInfo("powershell", ["-NoProfile", "-Command", $"Add-Type -AssemblyName System.Speech; $s = New-Object System.Speech.Synthesis.SpeechSynthesizer; $s.Speak('{escaped}')"]);
		}
		else
		{
			start = new ProcessStartInfo("spd-say", ["-w"]);
			if (options?.Locale?.Language is { Length: > 0 } language)
			{
				start.ArgumentList.Add("-l");
				start.ArgumentList.Add(language);
			}
			if (options?.Rate is { } rate)
			{
				start.ArgumentList.Add("-r");
				start.ArgumentList.Add(((int)Math.Clamp((rate - 1) * 100, -100, 100)).ToString(inv));
			}
			if (options?.Pitch is { } pitch)
			{
				start.ArgumentList.Add("-p");
				start.ArgumentList.Add(((int)Math.Clamp((pitch - 1) * 100, -100, 100)).ToString(inv));
			}
			if (options?.Volume is { } volume)
			{
				start.ArgumentList.Add("-i");
				start.ArgumentList.Add(((int)Math.Clamp(volume * 200 - 100, -100, 100)).ToString(inv));
			}
			start.ArgumentList.Add(text);
		}
		start.UseShellExecute = false;
		start.RedirectStandardOutput = start.RedirectStandardError = true;
		Process? process;
		try
		{
			process = Process.Start(start);
		}
		catch (System.ComponentModel.Win32Exception)
		{
			throw NtEssentials.NotSupported("Text to speech (no speech service: install speech-dispatcher)");
		}
		if (process is null)
			return;
		using (process)
		using (cancelToken.Register(() => { try { process.Kill(); } catch (InvalidOperationException) { } }))
			await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
	}
}
