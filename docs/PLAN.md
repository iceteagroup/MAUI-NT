# MAUI NT — Plan

MAUI NT is .NET MAUI with every control drawn by MAUI itself instead of mapped to a native control. It follows the NT
approach: the upstream MIT sources are kept and changed as little as possible (docs/PATCHES.md), the native
dependencies are replaced by managed code, and the platform services come from the NT platform layer.

## Architecture

```mermaid
flowchart TB
    app["<b>Application</b> (XAML<br/>+ C#, MVVM)<br/>unchanged MAUI API:<br/>Microsoft.Maui.Controls"]
    subgraph upstream ["Upstream MAUI"]
    ctrls["<b>Microsoft.Maui.Controls<br/>.Xaml / Essentials</b><br/>upstream, net10.0, no<br/>native code"]
    core["<b>Microsoft.Maui</b><br/>Core: handlers, layout,<br/>hosting. Upstream;<br/>handlers' PlatformView<br/>is the drawn view"]
    end
    subgraph nt ["MAUI NT"]
    drawn["<b>MauiNt</b> (drawn handlers)<br/>every MAUI view drawn<br/>through<br/>Microsoft.Maui.Graphics'<br/>ICanvas: scene tree,<br/>text layout (HarfBuzz),<br/>input, focus,<br/>accessibility"]
    sdm["<b>MauiNt.Sdm</b><br/>ICanvas on<br/>System.Drawing.Managed<br/>(SDM): one managed<br/>renderer"]
    plat["<b>MauiNt.Platform</b><br/>(NT platform layer)<br/>windows, input,<br/>dispatcher, clipboard,<br/>screens, settings,<br/>dialogs: X11, Wayland,<br/>Windows, macOS, iOS,<br/>Android, browser, SDL,<br/>remote, headless"]
    end
    app --> ctrls --> core --> drawn --> sdm --> plat
```

## Phases

| Phase | What | Status |
|---|---|---|
| 1 | Import dotnet/maui 11.0.20 as a source snapshot | done |
| 2 | Remove the native handlers, renderers and platform projects; Core, Controls, Essentials and Graphics build for `net10.0`; upstream unit tests pass | done |
| 3 | Drawn handlers (from shinyorg/mauiplatforms' Microsoft.Maui.Graphics backend, MIT) rendering on SDM; the NT platform layer with all its backends; a sample on Linux (X11, headless) | done (headless and X11 verified: rendering, typing, clicks, bindings) |
| 4 | Modern controls and the theme system (Fluent, Material 3, iOS, Bootstrap, Breeze, Aero2, Native) | done |
| 5 | Demos (gallery, Northwind dashboard) and the theme builder | done |
| 6 | Packaging (one MAUI-NT NuGet SDK), CI, mobile and browser hosts | done (Android CI emulator run pending; iOS not yet built on a Mac) |
