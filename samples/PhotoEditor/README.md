# Photo editor

A photo editor on MAUI NT and System.Drawing.Managed: crop, arrows, lines, a pen, shapes, text, callouts, numbered steps, pointers, emoji,
placed pictures, a magnifier, a spotlight, redaction (solid, pixels or blur), backgrounds with padding, corners and a shadow, layers, undo,
and export to PNG, JPEG or WebP. It reuses the editing model of [Tiny Clips](https://github.com/jamesmontemagno/tiny-clips) by James
Montemagno (MIT; [what comes from there](../PhotoEditor.Engine/TinyClips/README.md)).

| Project | What it is |
| --- | --- |
| `PhotoEditor` | the application, and the desktop one: Windows, Linux, macOS, and the remote backend |
| `PhotoEditor.Android`, `PhotoEditor.iOS`, `PhotoEditor.Browser` | the same sources on the other platforms |
| `PhotoEditor.Engine` | the edits and the picture, without a user interface |

```bash
dotnet build samples/PhotoEditor
dotnet artifacts/bin/PhotoEditor/Debug/net10.0/PhotoEditor.dll [a picture]   # the desktop
dotnet artifacts/bin/PhotoEditor/Debug/net10.0/PhotoEditor.dll --check       # the checks, headless
MAUINT_PLATFORM=remote MAUINT_REMOTE=127.0.0.1:8090 dotnet artifacts/bin/PhotoEditor/Debug/net10.0/PhotoEditor.dll   # in a browser, docs/REMOTE.md

dotnet build samples/PhotoEditor.Android -c Release                          # docs/ANDROID.md
dotnet build samples/PhotoEditor.iOS -c Release -r iossimulator-arm64        # on macOS, docs/IOS.md
dotnet publish samples/PhotoEditor.Browser -c Release                        # docs/WASM.md
```

## How it draws

`PhotoCanvas` is a `GraphicsView`. It draws the whole view with System.Drawing.Managed into a bitmap of the screen's own pixels, and hands
that to MAUI's canvas: the background and the photo (kept until they change), the marks and the selection. The toolbars
are glass over it (`MgGlass`, [docs/THEMES.md](../../docs/THEMES.md#glass)): their symbols turn light over a dark part of the picture. The export runs the same renderer at the picture's full size.

Redaction is applied to the pixels before anything else reads them: a magnifier, a blur or a scaled export never sees what a mask hides
(`Desktop/EngineChecks.cs` holds that down).

## Limits

* One picture at a time, of up to 32 megapixels. The browser version has no emoji: its bundled fonts have none.
* On Android and iOS the export goes to the share sheet, elsewhere to a save dialog (in a browser, a download).
* There is no text recognition and there are no saved drafts.
