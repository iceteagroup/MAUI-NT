# MAUI NT on Android

MAUI NT apps run on Android on the `MauiNt.Platform.Android` backend, shared with
MAUI NT. There are no MAUI handlers and no Android views per control: the
activity shows one `SurfaceView`, and MAUI NT draws every window, dialog and
popup into it with SDM. Input, the soft keyboard and the device features go
through NT's own layers, not through MAUI's Android interop.

| Piece | How |
| --- | --- |
| Screen | `AndroidHostView` (a `SurfaceView`); windows composited through `ANativeWindow` on a compositor thread; edge to edge, laid out inside the system bars, the display cutout and the soft keyboard. |
| Threads | The app runs on a UI thread of its own with a blocking loop (`AndroidDispatcherLoop`), so modal dialogs work; Android's main thread keeps the activity, input and the input method. |
| Touch | The first finger is the mouse (tap, double tap, drag after a short hold); a quick move pans what is under the finger as wheel steps, with a fling after the lift. |
| Keyboard | Hardware keys map to NT keys; the soft keyboard follows MAUI NT's focus (`IPageToolkit`: shown for a focused `Entry`/`Editor`, password keyboard for passwords) and the focused field scrolls into view. The input method composes in place (underlined) through `OnComposition`. |
| Device | `IPlatformDevice` on Android's APIs: permissions, file and media pickers (Storage Access Framework), sharing, contacts, geolocation, notifications, authentication, barcode scanning, storage. MAUI Essentials reach them through `NtEssentials` ([DEVICE.md](DEVICE.md)). |
| Web | `WebView` and `HybridWebView` are Android's own web view over the drawn window. Android's web view gives a page of a custom scheme no origin and tells no request's body, so the application's pages have the address `https://0.0.0.1.app.localhost/` in the page (`app://0.0.0.1/` to .NET), and `fetch` hands requests with a body over as messages. `XMLHttpRequest` and forms are not covered: .NET gets their requests without the body. |
| Fonts | `/system/fonts` (Roboto, Noto). |
| Back | Closes popups and dialogs, else the system's Back. |

## The host activity

An app adds a small Android head project (`net10.0-android`) that compiles its
shared sources, `MauiProgram.cs` included. The IceTeaGroup.MAUI-NT package generates the launcher
activity: it runs `MauiProgram.CreateMauiApp()` on the UI thread, and finishes
when the app quits. `ApplicationTitle` is its label and `MauiNtAndroidTheme`
its theme. See `samples/MauiNtGallery.Android`.

The head project compiles the app's shared sources, references
`MauiNt.Platform.Android` and `HarfBuzzSharp.NativeAssets.Android`.

## Build

Needs the `android` workload and an Android SDK with platform 37:

```bash
dotnet workload install android
dotnet build samples/MauiNtGallery.Android -c Release -p:AndroidSdkDirectory=$ANDROID_HOME
adb install -r artifacts/bin/MauiNtGallery.Android/Release/net10.0-android/com.icetea.mauint.gallery-Signed.apk
```

The APK is self-contained (`EmbedAssembliesIntoApk`), for arm64 devices and
x86_64 emulators. The backend and the head project are not in `MAUI-NT.slnx`
because they need the Android workload.

## Status

* Builds: the backend and the gallery APK (Release, about 83 MB with both ABIs).
* Not yet run on a device or emulator in CI (the build machine has no KVM).
* The drawn controls are there for TalkBack ([ACCESSIBILITY.md](ACCESSIBILITY.md)): read by uiautomator in an emulator, not
  yet heard.
* Not ported yet: Android's native text selection
  handles and multi-finger manipulations (pinch). The input method sees no field text yet, so it composes word by word
  and cannot recompose a word the caret returns to.
