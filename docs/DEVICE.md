# Device integration: MAUI Essentials on MAUI NT

MAUI's device APIs (`Microsoft.Maui.Essentials`: preferences, files, the launcher, sharing, pickers, sensors and the
rest) run on MAUI NT without MAUI's native interop. MAUI NT's host installs its own implementation of every
Essentials interface at startup (src/NT/MauiNt/Essentials, `NtEssentials`), and each one answers from:

1. **NT's device layer** (`MauiNt.Platform.IPlatformDevice`), where the backend has one: the
   Android and iOS backends (permissions, the share sheet, the gallery and camera, location, contacts, notifications,
   biometrics, the keystore and keychain), and the browser and remote backends, whose page lends its own
   (`navigator.share`, `navigator.geolocation`, `navigator.vibrate`, links, `localStorage`, uploads and downloads).
2. **Managed code over the operating system's standard services** on a desktop: the XDG folders, the shell
   (`xdg-open`, `open`), the XDG desktop portal's file dialogs, `/sys/class/power_supply`, the network interfaces,
   processes such as `spd-say`. No P/Invoke of MAUI's own; what needs native calls is in the platform layer.
3. **MAUI NT itself** where nothing else exists: a drawn file dialog, an in-process clipboard on the headless backend,
   screenshots from the drawn scene, announcements through the window's accessibility bridge.

An API the platform cannot answer says so the way Essentials documents it: `IsSupported` is false, or the call throws
`FeatureNotSupportedException`. The implementations are also registered in the application's services, so MAUI's
own bridge from the container to the static facades keeps them (an application's own registrations still win).

## What each API uses

| API | Phones, tablets, browser (device layer) | Desktop (Linux, Windows, macOS) |
| --- | --- | --- |
| `Preferences` | SharedPreferences, NSUserDefaults, `localStorage` | a JSON file per store in the app data folder, written atomically |
| `SecureStorage` | Android Keystore, iOS keychain | AES-GCM values in the app data folder, key in `~/.config/maui-nt/securestorage.key` (mode 600) |
| `FileSystem` | the app's private folders and the package (`Content` that is copied to the output on a desktop) | `$XDG_DATA_HOME`/LocalApplicationData and `$XDG_CACHE_HOME` + the app's name; packaged files next to the app (also `Resources/Raw`) |
| `Launcher`, `Browser` | intents, `UIApplication.open`, `window.open` | the shell: `xdg-open`, `open`, ShellExecute |
| `Map` | the maps app | OpenStreetMap in the browser |
| `Email`, `Sms`, `PhoneDialer` | the composers | `mailto:`, `sms:`, `tel:` links |
| `Share` | the share sheet, `navigator.share` | text and links to the clipboard; files shown in the file manager |
| `FilePicker`, `MediaPicker` | the document picker and gallery; uploads in a page | the platform's dialog (Win32, macOS, the XDG portal), else MAUI NT's drawn dialog |
| `MediaPicker.Capture*` | the camera | not supported |
| `Clipboard` | the platform's | X11/Wayland selections, Win32, NSPasteboard; in-process on headless |
| `Geolocation` | the location service, `navigator.geolocation` | Windows: the Windows location service (WinRT `Geolocator`); macOS: Core Location; Linux: not supported (`IsEnabled` false) |
| `Vibration`, `HapticFeedback` | the vibrator, `navigator.vibrate` | not supported / nothing |
| `Contacts` | the contact picker | not supported |
| `Permissions` | the platform's permission prompts | granted |
| `DeviceInfo` | Android, iOS (Phone or Tablet by the screen) | `Linux`, `WinUI` on Windows, `MacCatalyst` on macOS; Desktop idiom (Phone or Tablet in a touch-first page); `MAUINT_DEVICE_PLATFORM` and `MAUINT_DEVICE_IDIOM` override |
| `DeviceDisplay` | the screen | the primary screen of the platform layer |
| `AppInfo` | the package | the entry assembly's name and version, the system's theme |
| `Connectivity` | the network | `System.Net.NetworkInformation`, with change events |
| `Battery` | the battery | `/sys/class/power_supply`, `pmset` on macOS; none: full, on AC |
| `Screenshot` | the drawn window | the drawn window (PNG or JPEG) |
| `SemanticScreenReader` | TalkBack, VoiceOver | the window's bridge ([ACCESSIBILITY.md](ACCESSIBILITY.md)): AT-SPI on Linux, UI Automation on Windows, NSAccessibility on macOS |
| `TextToSpeech` | the system voice | `spd-say` (speech-dispatcher), `say`, SAPI through PowerShell |
| `WebAuthenticator` | custom tabs, ASWebAuthenticationSession | the browser with a loopback redirect (RFC 8252): the callback must be `http://127.0.0.1:<port>/...` |
| `Accelerometer` (shake), `Gyroscope`, `Magnetometer`, `Compass`, `Barometer`, `OrientationSensor` | `SensorManager`, Core Motion; in a phone's browser `devicemotion`/`deviceorientation` (accelerometer, gyroscope, compass, orientation) | not supported |
| `Flashlight` | the camera's torch | not supported |
| `Geocoding` | `Geocoder` (Android with Google Play), `CLGeocoder` | not supported (an application `Device.Geocoding.Provider` serves both) |
| `AppActions` | dynamic shortcuts, home screen quick actions | not supported |
| `Device.AI` (`IChatClient`; add-on package `IceTeaGroup.MAUI-NT.AI`, a C# 14 extension member, `DeviceAI.Current` in Visual Basic; [README](../src/NT/MauiNt.AI/README.md)) | Android: Gemini Nano through ML Kit's GenAI Prompt API 1.0.0, called by `Android/NTAIBridge.java`, a Java bridge compiled and bound with the project (API 26+, the application's minimum too, and an AICore device; the model downloaded only by `DownloadModelAsync`); iOS 26+: Apple Intelligence through `iOS/Native/NTAI`, a Swift framework built by the `XcodeProject` item; both: text and streaming (tools, JSON schema and images throw); browser: not supported | not supported |
| `MainThread` | MAUI NT's UI loop | MAUI NT's UI loop |

## The `Device` class

MAUI NT's `Device` is MAUI's own `Microsoft.Maui.Controls.Device` with WinForms-NT's and WPF-NT's device modules
added (src/Controls/src/Core/NT/Devices), so device code moves between the three unchanged and a MAUI file uses it with
no using: `Device.Geolocation`, `Device.Accelerometer`, `Device.Flashlight`, `Device.Geocoding`,
`Device.AppShortcuts`, `Device.BarcodeScanner`, `Device.Authentication` and the rest. The class is no longer obsolete;
Xamarin.Forms' helpers on it (`Device.RuntimePlatform`, `BeginInvokeOnMainThread`, `StartTimer`...) still are, and
still work. Essentials' sensors, flashlight, geocoding, AppActions and location are built on the same modules, so both
see the same device.

```csharp
Device.Accelerometer.ShakeDetected += (s, e) => Undo();
Device.Accelerometer.Start(MauiNt.Devices.SensorSpeed.UI);
```

The modules' types are in `MauiNt.Devices` (the module classes in Microsoft.Maui.Controls.dll, the types the backends
share in MauiNt.Platform.dll). Essentials' `Location` and `Placemark` (`Microsoft.Maui.Devices.Sensors`, an implicit
using) have the same names as two of them: name those in full or with an alias. The modules exist in the `net`
target of Microsoft.Maui.Controls only, not in `netstandard2.0`. Their events are raised and their asynchronous
methods complete on MAUI NT's UI loop, which MAUI NT's host installs (`NtUiLoop.Create`); the synchronous variants
that wait for the user run the loop until the answer arrives. `Device.BarcodeScanner.GetLuminanceImage(Bitmap)` is an
extension method in MauiNt.dll (`MauiNt.Devices.BarcodeScannerExtensions`), which has System.Drawing.

Not run on a device yet: the Android and iOS code is WPF-NT's (compiled by its CI) with MAUI NT's names, and Windows
and macOS location are untested on real machines.

## The drawn file dialog

When the platform has no file dialog (a Linux desktop without the XDG portal, a headless run), the pickers show
MAUI NT's own dialog, a modal page drawn with MAUI's controls in the application's theme: the folder (type a path and
press Enter), Up, the user's places, the folder's entries with folders first, the file types, and Cancel and Open (or
Save, with a file name and an overwrite question). It has AutomationIds (`FileDialogFolder`, `FileDialogList`,
`FileDialogTypes`, `FileDialogName`, `FileDialogAccept`, `FileDialogCancel`), so scripts and agents drive it:

```
click Pickafile
set FileDialogFolder /tmp/pick
click FileDialogFolder
key Enter
select FileDialogList notes.txt
click FileDialogAccept
```

## Secure storage on a desktop

The values are encrypted with AES-GCM under a 256-bit key kept in the user's key file, created readable by the user
only. That protects them from other users of the computer and from a copy of the application's data folder alone; it
does not protect them from other programs of the same user, which a desktop keyring (libsecret, the macOS keychain,
DPAPI) would. The platform's own secure store is used wherever the backend has one.

## The gallery's Device page

`samples/MauiNtGallery` shows the device's state (platform, display, application, battery, network, preferences) and
runs the Essentials actions: pick a file or pictures, secure storage, the clipboard, a screenshot, a website, sharing,
e-mail, speech and location.
