# MAUI NT on iOS and iPadOS

MAUI NT apps run on iOS on the `MauiNt.Platform.iOS` backend.
There are no MAUI handlers and no UIKit views per control: one `UIView`
(`IosHostView`) shows every window, dialog and popup, drawn by MAUI NT with SDM
and composited into the view's layer. Input, the keyboard and the device
features go through NT's own layers, not MAUI's iOS interop.

| Piece | How |
| --- | --- |
| Screen | `IosHostView`; windows laid out inside the safe area and above the soft keyboard; the status bar style follows the colors under it. |
| Threads | The app runs on a UI thread of its own with a blocking loop, so modal dialogs work; UIKit's main thread keeps the view, touches and the text input. |
| Touch | The first finger is the mouse (tap, double tap, drag after a short hold); a quick move pans what is under the finger as wheel steps, with a fling after the lift. The Apple Pencil is pen input. |
| Keyboard | Hardware keys map to NT keys; the soft keyboard follows MAUI NT's focus (`IPageToolkit`, password keyboard for passwords); marked text (Japanese, Chinese, autocorrect) composes in place through `OnComposition`. |
| Device | `IPlatformDevice` on iOS's APIs: permissions, photo and document pickers, sharing, contacts, geolocation, local and push notifications, authentication, barcode scanning, secure storage. MAUI Essentials reach them through `NtEssentials` ([DEVICE.md](DEVICE.md)). |
| Lifecycle | Inactive/active deactivates and activates the window, the background stops rendering, memory warnings drop hidden windows' frames. |

## The app delegate

The IceTeaGroup.MAUI-NT package generates the application delegate and UIKit's `Main` for a
`net10.0-ios` head project; the delegate runs `MauiProgram.CreateMauiApp()`.
See `samples/MauiNtGallery.iOS` (the gallery's shared sources, `Info.plist`
with the usage descriptions of the Device page, `HarfBuzzSharp.NativeAssets.iOS`).

## Build

On macOS with Xcode and the iOS workload:

```bash
dotnet workload install ios
dotnet build samples/MauiNtGallery.iOS -c Release -r iossimulator-arm64
xcrun simctl install booted artifacts/bin/MauiNtGallery.iOS/Release/net10.0-ios/iossimulator-arm64/MauiNtGallery.app
xcrun simctl launch booted com.icetea.mauint.gallery
```

On Linux, where the iOS workload does not exist, the backend and the app's own
code are type-checked against the iOS reference assembly
(`Microsoft.iOS.Ref.net10.0_27.2`, downloaded once):

```bash
eng/NT/ios/compile-check.sh            # the backend
B=artifacts/bin/MauiNtGallery/Debug/net10.0
eng/NT/ios/compile-check.sh <the generated MauiNt.EntryPoint.g.cs for iOS> \
  $B/MauiNt.dll $B/MauiNt.Drawn.dll $B/Microsoft.Maui.dll $B/Microsoft.Maui.Controls.dll \
  $B/Microsoft.Maui.Essentials.dll $B/Microsoft.Maui.Graphics.dll $B/MauiNtGallery.dll
```

## Status

* Type-checked on Linux (backend and gallery app code). The gallery builds on macOS and starts in the iPhone simulator.
* The drawn controls are there for VoiceOver ([ACCESSIBILITY.md](ACCESSIBILITY.md)), checked in the simulator, not yet
  heard.
* Not ported yet: multi-finger manipulations.
