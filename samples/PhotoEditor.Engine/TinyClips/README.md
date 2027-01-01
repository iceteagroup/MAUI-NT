# Tiny Clips sources

The editing model and geometry of [Tiny Clips](https://github.com/jamesmontemagno/tiny-clips), James Montemagno's screenshot and photo
editor, under the MIT license ([LICENSE](LICENSE)), at commit `af2db5032e3531ecb06fb16d7c1c1f56804fc5a6`.

| Here | There | Changes |
| --- | --- | --- |
| `Editing/` | `shared/screenshot/TinyClips.Editing/` | none (`EditorTypes.cs` comes from its `Portable/`) |
| `Photo/` | `mobile/src/TinyClips.Photo/`: `PhotoScene.cs`, `PhotoTools.cs`, `PhotoBackgroundEdit.cs` | none |
| `../Rendering/` | `mobile/src/TinyClips.Photo/`: `PhotoRenderer*.cs`, `PhotoText.cs`, `PhotoAsset.cs` | rewritten from SkiaSharp and HarfBuzz to System.Drawing.Managed |
| `../../PhotoEditor/PhotoCanvas.cs`, parts of `EditorPage*.cs` | `mobile/src/TinyClips.Mobile/Views/` | ported to MAUI NT and System.Drawing.Managed, with a new user interface |
| `../../PhotoEditor/Desktop/EngineChecks.cs` | the tests of `TinyClips.Photo` | ported, with more of our own |

Keep the files of `Editing/` and `Photo/` as they are there, so that a newer version can be copied over them.

Left out: text recognition (`SensitiveTextDetector.cs`), drafts, the share extension, and every image: the name, the icon and the
background pictures of Tiny Clips are not used.

`Editing/PenGeometry.cs` is itself a port of [perfect-freehand](https://github.com/steveruizok/perfect-freehand) (MIT, Copyright (c) 2021
Stephen Ruiz Ltd). THIRD-PARTY-NOTICES.TXT at the root of the repository has both notices.
