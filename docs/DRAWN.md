# The drawn MAUI: where its parts come from

MAUI NT draws every control itself. Three parts make that, each in `src/NT`:

| Project | What it is | Source |
|---|---|---|
| `MauiNt.Drawn` | The drawn handlers: a scene of drawn views (`MgView`, `MgRoot`), one handler per MAUI control, text layout and shaping (HarfBuzz), input, focus, gestures, accessibility semantics, SVG, and the recording canvas (`MgCanvas`) played through Microsoft.Maui.Graphics' `ICanvas`. | shinyorg/mauiplatforms (MIT, Allan Ritchie), `src/Platform.Maui.Graphics` at commit `1571d64` (11 December 2026), the "Graphics" backend of [MAUI Impeller and Graphics backends](https://allanritchie.com/blog/2026/12/maui-impeller-graphics-backends/). Unchanged except for the project file: built against this tree's MAUI projects instead of the Microsoft.Maui.Controls package. Namespaces kept (`Microsoft.Maui.Platform.MauiGraphics`) so upstream fixes merge. |
| `MauiNt.Sdm` | The renderer: `ICanvas` on System.Drawing.Managed (`SdmCanvas`), transparency layers, image codecs and the snapshot rasterizer (`SdmPlatformCanvas`, `SdmImageCodec`), and a window's retained frame (`SdmRenderer`, only the damage is repainted). | MAUI NT (the maui-sdm prototype, December 2026). |
| `MauiNt` | The host: runs the scene in windows of the NT platform layer. Its classes are internal; apps only see `UseMauiApp`, the generated entry point and `MauiNtHost.Run` for an app with its own `Main`. `NtMauiApplication` (startup, the UI loop, snapshots), `NtWindowHost` (frames presented to the platform window's surface; pointer, wheel, keys, text and composition into the scene), `NtUiLoop` (MAUI's dispatcher, timers, ticker and the UI thread's synchronization context on the platform's message loop), `NtFontProvider` (the system's fonts from the platform's font directories, read with a managed OpenType reader; no fontconfig). | MAUI NT. |

The NT platform layer (`src/NT/Platform`: `MauiNt.Platform` and the X11, Wayland, Windows, macOS and SDL backends) is
the NT frameworks' shared platform layer, imported in December 2026 with project files adapted to this tree.
`MAUINT_PLATFORM` chooses a backend.

## Running

```sh
./build.sh
dotnet artifacts/bin/HelloMauiNt/Debug/net10.0/HelloMauiNt.dll                       # a window (X11, Wayland, Win32, Cocoa)
MAUINT_PLATFORM=Headless MAUINT_SNAPSHOT=/tmp/hello.png MAUINT_QUIT_AFTER=3 \
  dotnet artifacts/bin/HelloMauiNt/Debug/net10.0/HelloMauiNt.dll                     # no display: a PNG of the window
```

`MAUINT_THEME=Dark` starts in the dark theme; `MAUINT_VERBOSE=1` logs the platform, renderer and UI font.

## GPU package

SDM's optional package `IceTeaGroup.SystemDrawing-NT.Gpu` (Windows with Direct3D 12, macOS with Metal, Linux with Vulkan) can do large shadows
and scaled or rotated images on the GPU, or all of the drawing. MAUI NT does not reference it; an app adds the package and turns it on at startup,
in `MauiProgram.CreateMauiApp`:

```csharp
System.Drawing.GpuAcceleration.Mode = System.Drawing.GpuMode.Auto;
```

The package measures the computer and uses the GPU only where it expects it to be faster
([its README](https://github.com/iceteagroup/System.Drawing.Managed/tree/main/Gpu)). It takes over, from 65,536 pixels on:

| Operation | Where |
|---|---|
| The blur of a shadow, sigma 2 to 100 device pixels | `SdmShadow` |
| A rotated or skewed image | `SdmCanvas.DrawImage` |
| An image drawn smaller than it is, down to an eighth | `SdmCanvas.DrawImage`; needs an SDM version after 4.2.1-beta.14 |

With `Auto`, everything else is drawn on the CPU. The pictures are the same to one level of 255. Shadows of filled shapes are kept between
frames (`SdmShadowCache`), so only the first frame of such a shadow has a blur to do.

`GpuMode.Full` draws the whole window on the GPU. The window host asks SDM to show the frame from there (`IPlatformGpuSurface`,
SDM's `WindowPresenter`), so its pixels are not copied to memory, unless something reads them, such as a screenshot. That works in
the windows of Windows, macOS, X11 and Wayland. The other platforms, layered windows of Windows (an opacity below 1) and windows
with a glass frame take the frame from memory, as without the package.
