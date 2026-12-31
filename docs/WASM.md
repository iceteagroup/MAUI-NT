# MAUI NT in the browser (WebAssembly)

MAUI NT apps run in the browser on the `MauiNt.Platform.Browser` backend. The
whole app, the MAUI controls, layout, SDM rendering and HarfBuzz shaping, runs
as WebAssembly in the page and draws into a canvas. No server is involved after
the files are downloaded. (For server-side rendering streamed to a browser, see
[REMOTE.md](REMOTE.md).)

![Gallery in Chromium](images/wasm-gallery.png)

## Requirements

* The `wasm-tools` workload: `dotnet workload install wasm-tools`.
* Any current browser. With JavaScript Promise Integration (JSPI: Chrome and
  Edge 137 and later) the generated `Main` runs MAUI's loop inside the page and
  blocking calls work. Without it (Safari, older browsers, or `?nojspi` to try
  it in Chrome) `Main` starts the app with `MauiNtHost.Start` and the page's
  events and timers pump the loop; MAUI's own dialogs, pickers and popups are
  asynchronous and work the same.

## Project layout

An app needs a small WebAssembly head project next to the normal one. See
`samples/MauiNtGallery.Browser`:

* `MauiNtGallery.Browser.csproj` uses `Microsoft.NET.Sdk.WebAssembly`, sets
  `WasmBuildNative`, references `HarfBuzzSharp.NativeAssets.WebAssembly`,
  compiles the shared app sources and imports
  `MauiNt.Platform.Browser.targets`.
* The IceTeaGroup.MAUI-NT package generates `Main`: it loads the fonts under `wwwroot/fonts` (the
  browser has no system fonts; `MauiNtBrowserFont` items list others) and runs
  `MauiProgram.CreateMauiApp()` in the page.
* `wwwroot/` holds `index.html`, `main.js` and the fonts.

## Build and run

```bash
dotnet publish samples/MauiNtGallery.Browser -c Release
node eng/NT/wasm/serve.js \
  artifacts/bin/MauiNtGallery.Browser/Release/net10.0/publish/wwwroot 8099
# open http://127.0.0.1:8099/
```

Any static file server works, as long as it serves `.wasm` as
`application/wasm`.

The gallery's Release publish compiles the hot assemblies ahead of time
(`RunAOTCompilation`, trimmed): the renderer (System.Drawing.Managed,
MauiNt.Sdm, MauiNt.Drawn), MAUI NT and its browser backend, Microsoft.Maui,
Microsoft.Maui.Graphics and Microsoft.Maui.Controls. `MauiNtAotAssemblies`
names another set. In headless Chromium at 2x scale this halves the time of a
scroll step (Visual page: 165 to 69 ms; Standard controls: 69 to 29 ms) for
the same brotli download (about 14 MB). The build takes about 5 minutes;
`-p:GalleryAot=false` publishes for the interpreter.

## What works

Mouse, wheel, keyboard and IME text input (through a hidden text field, so
mobile keyboards open), touch with pan and fling, the theme system, dialogs,
pickers and popups, and screen readers through ARIA elements
([ACCESSIBILITY.md](ACCESSIBILITY.md#browser-aria)).
MAUI Essentials use the same managed implementations as the desktop (see
[DEVICE.md](DEVICE.md)); features the browser sandbox does not allow report
`FeatureNotSupportedException`. Browser-specific Essentials (Web clipboard,
localStorage preferences, text to speech through the Web Speech API) are not
wired yet; text to speech and secure storage report
`FeatureNotSupportedException`, and connectivity reports `Unknown`.

The head project is not in `MAUI-NT.slnx` because it needs the `wasm-tools`
workload; the backend library is.
