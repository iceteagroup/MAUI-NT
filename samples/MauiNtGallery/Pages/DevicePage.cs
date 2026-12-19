using Microsoft.Maui.ApplicationModel.Communication;
using Microsoft.Maui.ApplicationModel.DataTransfer;

namespace MauiNtGallery.Pages;

/// <summary>MAUI Essentials on MAUI NT's device layer (docs/DEVICE.md): the device's state, storage and actions.</summary>
public sealed class DevicePage : ContentView
{
	readonly Label _result = new() { AutomationId = "DeviceResult", Text = "Results show here." };

	public DevicePage()
	{
		var launches = Preferences.Default.Get("gallery.launches", 0) + 1;
		Preferences.Default.Set("gallery.launches", launches);

		var display = DeviceDisplay.Current.MainDisplayInfo;
		var facts = new (string, string)[]
		{
			("Platform", $"{DeviceInfo.Current.Platform} {DeviceInfo.Current.VersionString} ({DeviceInfo.Current.Idiom}, {DeviceInfo.Current.DeviceType})"),
			("Device", $"{DeviceInfo.Current.Name} · {DeviceInfo.Current.Manufacturer}"),
			("Display", $"{display.Width:0}×{display.Height:0} px at {display.Density:0.##}x, {display.Orientation}"),
			("Application", $"{AppInfo.Current.Name} {AppInfo.Current.VersionString} ({AppInfo.Current.PackageName}), theme {AppInfo.Current.RequestedTheme}"),
			("Battery", Battery.Default.State == BatteryState.NotPresent ? "none (AC power)" : $"{Battery.Default.ChargeLevel:P0}, {Battery.Default.State}, {Battery.Default.PowerSource}"),
			("Network", Connectivity.Current.ConnectionProfiles.Any() ? $"{Connectivity.Current.NetworkAccess} via {string.Join(", ", Connectivity.Current.ConnectionProfiles)}" : $"{Connectivity.Current.NetworkAccess}"),
			("App data", FileSystem.AppDataDirectory),
			("Launches", $"{launches} (Preferences)"),
			("Sensors", $"accelerometer {(Accelerometer.Default.IsSupported ? "yes" : "no")}, geolocation {(Geolocation.Default is { } g && IsEnabled(g) ? "yes" : "no")}, vibration {(Vibration.Default.IsSupported ? "yes" : "no")}"),
		};
		var grid = new Grid { ColumnDefinitions = [new(new GridLength(130)), new(GridLength.Star)], ColumnSpacing = 16, RowSpacing = 8 };
		for (var i = 0; i < facts.Length; i++)
		{
			grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			grid.Add(new Label { Text = facts[i].Item1, Opacity = 0.7 }, 0, i);
			grid.Add(new Label { Text = facts[i].Item2, AutomationId = "Fact" + facts[i].Item1.Replace(" ", "") }, 1, i);
		}

		var actions = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, JustifyContent = Microsoft.Maui.Layouts.FlexJustify.Start };
		void Add(string text, Func<Task<string>> run)
		{
			var button = new Button { Text = text, Margin = new Thickness(0, 0, 10, 10), AutomationId = text.Replace(" ", "").Replace("…", "") };
			button.Clicked += async (_, _) =>
			{
				try
				{
					_result.Text = await run();
				}
				catch (Exception e)
				{
					_result.Text = Environment.GetEnvironmentVariable("GALLERY_TRACE") == "1" ? e.ToString() : $"{e.GetType().Name}: {e.Message}";
				}
			};
			actions.Add(button);
		}

		Add("Pick a file…", async () => await FilePicker.Default.PickAsync() is { } file
			? $"Picked {file.FileName} ({file.ContentType}, {(await file.OpenReadAsync()).Length:N0} bytes)"
			: "No file picked.");
		Add("Pick pictures…", async () => (await MediaPicker.Default.PickPhotosAsync(new MediaPickerOptions { SelectionLimit = 0 })) is { Count: > 0 } pictures
			? $"Picked {string.Join(", ", pictures.Select(p => p.FileName))}"
			: "No picture picked.");
		Add("Save a secret", async () =>
		{
			await SecureStorage.Default.SetAsync("gallery.secret", $"opened at {DateTime.Now:T}");
			return $"Secure storage now holds: {await SecureStorage.Default.GetAsync("gallery.secret")}";
		});
		Add("Copy", async () =>
		{
			await Clipboard.Default.SetTextAsync("Copied from the MAUI NT gallery");
			return $"Clipboard: {await Clipboard.Default.GetTextAsync()}";
		});
		Add("Screenshot", async () =>
		{
			var shot = await Screenshot.Default.CaptureAsync();
			var path = Path.Combine(FileSystem.CacheDirectory, "gallery-screenshot.png");
			await using (var file = File.Create(path))
				await shot.CopyToAsync(file);
			return $"Screenshot {shot.Width}×{shot.Height} saved to {path}";
		});
		Add("Open website", async () => await Launcher.Default.OpenAsync(new Uri("https://github.com/iceteagroup/MAUI-NT")) ? "Opened in the browser." : "No browser.");
		Add("Share", async () =>
		{
			await Share.Default.RequestAsync(new ShareTextRequest { Title = "MAUI NT", Text = "MAUI NT draws MAUI everywhere", Uri = "https://github.com/iceteagroup/MAUI-NT" });
			return "Shared (on a desktop: copied to the clipboard).";
		});
		Add("Email", async () =>
		{
			await Email.Default.ComposeAsync(new EmailMessage("Hello from MAUI NT", "Sent with Essentials.", "someone@example.com"));
			return "The mail program opened.";
		});
		Add("Speak", async () =>
		{
			await TextToSpeech.Default.SpeakAsync("Hello from MAUI NT");
			return "Spoken.";
		});
		Add("Location", async () => await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Medium)) is { } l
			? $"{l.Latitude:0.0000}, {l.Longitude:0.0000}"
			: "No location.");

		Content = new VerticalStackLayout
		{
			Spacing = 20,
			Children =
			{
				new Label { Text = "This device", Style = Resource("SubtitleTextStyle") },
				grid,
				new Label { Text = "Essentials", Style = Resource("SubtitleTextStyle") },
				actions,
				_result,
			},
		};
	}

	static bool IsEnabled(IGeolocation geolocation)
	{
		try
		{
			return geolocation.IsEnabled;
		}
		catch (Exception)
		{
			return false;
		}
	}

	static Style? Resource(string key) => Application.Current?.Resources.TryGetValue(key, out var value) == true ? value as Style : null;
}
