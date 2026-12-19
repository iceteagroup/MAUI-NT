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
