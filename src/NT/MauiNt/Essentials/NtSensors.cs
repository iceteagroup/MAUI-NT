using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Devices.Sensors;
using NtDevice = Microsoft.Maui.Controls.Device;
using NtDevices = MauiNt.Devices;

namespace MauiNt.Essentials;

// MAUI Essentials' sensors, flashlight, geocoding and app actions on MAUI NT's Device modules (Microsoft.Maui.Controls.Device, NT/Devices):
// the platform's device layer (Android: SensorManager, CameraManager, Geocoder, ShortcutManager; iOS: Core Motion, Core
// Location, AVCaptureDevice, CLGeocoder, the home screen's shortcut items; a web page: devicemotion and
// deviceorientation). Unsupported where the platform has none (IsSupported false, FeatureNotSupportedException).

/// <summary>Shared plumbing of the sensors: start, stop and the readings of a Device sensor, raised on the UI thread.</summary>
abstract class NtSensor<TReading, TArgs>
	where TReading : struct
	where TArgs : EventArgs
{
	readonly NtDevices.DeviceSensor<TReading> _sensor;
	readonly string _name;

	protected NtSensor(NtDevices.DeviceSensor<TReading> sensor, string name)
	{
		_sensor = sensor;
		_name = name;
		_sensor.ReadingChanged += (s, e) => ReadingChanged?.Invoke(this, Convert(e.Reading));
	}

	public event EventHandler<TArgs>? ReadingChanged;

	public bool IsSupported => _sensor.IsSupported;

	public bool IsMonitoring => _sensor.IsMonitoring;

	public void Start(SensorSpeed sensorSpeed)
	{
		if (!_sensor.IsSupported)
			throw NtEssentials.NotSupported(_name);
		if (_sensor.IsMonitoring)
			throw new InvalidOperationException($"{_name} has already been started.");
		try
		{
			OnStart((NtDevices.SensorSpeed)(int)sensorSpeed);
		}
		catch (PlatformNotSupportedException)
		{
			throw NtEssentials.NotSupported(_name);
		}
	}

	public void Stop() => _sensor.Stop();

	protected virtual void OnStart(NtDevices.SensorSpeed speed) => _sensor.Start(speed);

	protected abstract TArgs Convert(TReading reading);
}

sealed class NtAccelerometer : NtSensor<NtDevices.AccelerometerReading, AccelerometerChangedEventArgs>, IAccelerometer
{
	public NtAccelerometer()
		: base(NtDevice.Accelerometer, "The accelerometer")
		=> NtDevice.Accelerometer.ShakeDetected += (s, e) => ShakeDetected?.Invoke(this, EventArgs.Empty);

	public event EventHandler? ShakeDetected;

	protected override AccelerometerChangedEventArgs Convert(NtDevices.AccelerometerReading reading)
		=> new(new AccelerometerData(reading.Acceleration.X, reading.Acceleration.Y, reading.Acceleration.Z));
}

sealed class NtGyroscope() : NtSensor<NtDevices.GyroscopeReading, GyroscopeChangedEventArgs>(NtDevice.Gyroscope, "The gyroscope"), IGyroscope
{
	protected override GyroscopeChangedEventArgs Convert(NtDevices.GyroscopeReading reading)
		=> new(new GyroscopeData(reading.AngularVelocity.X, reading.AngularVelocity.Y, reading.AngularVelocity.Z));
}

sealed class NtMagnetometer() : NtSensor<NtDevices.MagnetometerReading, MagnetometerChangedEventArgs>(NtDevice.Magnetometer, "The magnetometer"), IMagnetometer
{
	protected override MagnetometerChangedEventArgs Convert(NtDevices.MagnetometerReading reading)
		=> new(new MagnetometerData(reading.MagneticField.X, reading.MagneticField.Y, reading.MagneticField.Z));
}

sealed class NtBarometer() : NtSensor<NtDevices.BarometerReading, BarometerChangedEventArgs>(NtDevice.Barometer, "The barometer"), IBarometer
{
	protected override BarometerChangedEventArgs Convert(NtDevices.BarometerReading reading)
		=> new(new BarometerData(reading.PressureInHectopascals));
}

sealed class NtOrientationSensor() : NtSensor<NtDevices.OrientationReading, OrientationSensorChangedEventArgs>(NtDevice.OrientationSensor, "The orientation sensor"), IOrientationSensor
{
	protected override OrientationSensorChangedEventArgs Convert(NtDevices.OrientationReading reading)
		=> new(new OrientationSensorData(reading.Orientation.X, reading.Orientation.Y, reading.Orientation.Z, reading.Orientation.W));
}

sealed class NtCompass() : NtSensor<NtDevices.CompassReading, CompassChangedEventArgs>(NtDevice.Compass, "The compass"), ICompass
{
	bool _applyLowPassFilter;

	public void Start(SensorSpeed sensorSpeed, bool applyLowPassFilter)
	{
		_applyLowPassFilter = applyLowPassFilter;
		try
		{
			Start(sensorSpeed);
		}
		finally
		{
			_applyLowPassFilter = false;
		}
	}

	protected override void OnStart(NtDevices.SensorSpeed speed) => NtDevice.Compass.Start(speed, _applyLowPassFilter);

	protected override CompassChangedEventArgs Convert(NtDevices.CompassReading reading)
		=> new(new CompassData(reading.HeadingMagneticNorth));
}

/// <summary>The flashlight: the torch of the camera (phones); none on a desktop or in a web page.</summary>
sealed class NtFlashlight : IFlashlight
{
	public Task<bool> IsSupportedAsync() => Task.FromResult(NtDevice.Flashlight.IsSupported);

	public Task TurnOnAsync() => Switch(true);

	public Task TurnOffAsync() => Switch(false);

	static Task Switch(bool on)
	{
		if (!NtDevice.Flashlight.IsSupported)
			throw NtEssentials.NotSupported("The flashlight");
		bool done = on ? NtDevice.Flashlight.TurnOn() : NtDevice.Flashlight.TurnOff();
		return done ? Task.CompletedTask : throw new InvalidOperationException("The flashlight could not be switched (the camera is in use).");
	}
}

/// <summary>
/// Geocoding: the platform's (Android's Geocoder, iOS's CLGeocoder), or the application's own service
/// (Device.Geocoding.Provider) on any platform.
/// </summary>
sealed class NtGeocoding : IGeocoding
{
	public async Task<IEnumerable<Placemark>> GetPlacemarksAsync(double latitude, double longitude)
	{
		if (!NtDevice.Geocoding.IsSupported)
			throw NtEssentials.NotSupported("Geocoding");
		var placemarks = await NtDevice.Geocoding.GetPlacemarksAsync(latitude, longitude).ConfigureAwait(false);
		return placemarks.Select(p => new Placemark
		{
			Location = p.Location is { } l ? new Location(l.Latitude, l.Longitude) : new Location(latitude, longitude),
			FeatureName = p.FeatureName,
			Thoroughfare = p.Thoroughfare,
			SubThoroughfare = p.SubThoroughfare,
			Locality = p.Locality,
			SubLocality = p.SubLocality,
			AdminArea = p.AdminArea,
			SubAdminArea = p.SubAdminArea,
			PostalCode = p.PostalCode,
			CountryName = p.CountryName,
			CountryCode = p.CountryCode,
		}).ToList();
	}

	public async Task<IEnumerable<Location>> GetLocationsAsync(string address)
	{
		if (!NtDevice.Geocoding.IsSupported)
			throw NtEssentials.NotSupported("Geocoding");
		var locations = await NtDevice.Geocoding.GetLocationsAsync(address).ConfigureAwait(false);
		return locations.Select(l => new Location(l.Latitude, l.Longitude)).ToList();
	}
}

/// <summary>App actions: the shortcuts of the application on the home screen (Android 7.1+, iOS); none elsewhere.</summary>
sealed class NtAppActions : IAppActions
{
	public NtAppActions()
		=> NtDevice.AppShortcuts.Activated += (s, e) =>
		{
			var shortcut = NtDevice.AppShortcuts.IsSupported ? NtDevice.AppShortcuts.Get().FirstOrDefault(a => a.Id == e.Id) : null;
			AppActionActivated?.Invoke(this, new AppActionEventArgs(new AppAction(e.Id, shortcut?.Title ?? e.Id, shortcut?.Subtitle, shortcut?.Icon)));
		};

	public bool IsSupported => NtDevice.AppShortcuts.IsSupported;

	public event EventHandler<AppActionEventArgs>? AppActionActivated;

	public Task<IEnumerable<AppAction>> GetAsync()
	{
		if (!IsSupported)
			throw NtEssentials.NotSupported("App actions");
		return Task.FromResult<IEnumerable<AppAction>>(NtDevice.AppShortcuts.Get().Select(a => new AppAction(a.Id, a.Title, a.Subtitle, a.Icon)).ToList());
	}

	public Task SetAsync(IEnumerable<AppAction> actions)
	{
		if (!IsSupported)
			throw NtEssentials.NotSupported("App actions");
		NtDevice.AppShortcuts.Set(actions.Select(a => new NtDevices.AppShortcut(a.Id, a.Title, a.Subtitle, a.Icon)));
		return Task.CompletedTask;
	}
}
