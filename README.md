<p align="center">
<a href="https://maui-nt.org"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/banner/banner-dark.svg"><img src="docs/images/banner/banner-light.svg" alt="MAUI-NT: the MAUI you know, on New Technology. Run the live demo in your browser, no install." width="100%"></picture></a>
<br>
<a href="https://maui-nt.org"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/banner/demo-dark.svg"><img src="docs/images/banner/demo-light.svg" alt="Live demo" width="25%"></picture></a><a href="https://maui-nt.org/gallery"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/banner/gallery-dark.svg"><img src="docs/images/banner/gallery-light.svg" alt="Gallery" width="25%"></picture></a><a href="https://maui-nt.org/docs/"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/banner/docs-dark.svg"><img src="docs/images/banner/docs-light.svg" alt="Docs" width="25%"></picture></a><a href="https://maui-nt.org/designer"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/banner/designer-dark.svg"><img src="docs/images/banner/designer-light.svg" alt="Designer" width="25%"></picture></a>
</p>

# MAUI-NT

**Website, samples and docs: [maui-nt.org](https://maui-nt.org)**

**Release date: January 12, 2027**

.NET MAUI "New Technology": the .NET Multi-platform App UI drawing every control itself, on Linux, macOS, Windows,
iOS, Android and in web browsers. It is built from the MIT sources of [dotnet/maui](https://github.com/dotnet/maui)
with the native handlers and renderers removed (WinUI, UIKit, Android views, Tizen and the Xamarin.Forms
compatibility renderers). MAUI NT draws with [System.Drawing.Managed](https://github.com/iceteagroup/System.Drawing.Managed) (SDM) and runs
on the NT platform backends, like its siblings [WinForms-NT](https://winforms-nt.org) and [WPF-NT](https://wpf-nt.org),
with which it shares the fluent markup methods and the device modules behind MAUI's `Device` class.

<p align="center">
<a href="https://maui-nt.org"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/images/infographic/infographic-dark.svg"><img src="docs/images/infographic/infographic-light.svg" alt="MAUI-NT, New Technology for .NET MAUI. Every control is drawn, on every platform, Linux and the browser included, with the same XAML, startup code and Essentials. New ways to build: fluent C#, Reactor components, an MCP server for AI agents and a visual designer for Visual Studio, VS Code and Rider. Modern controls: charts, Kanban, planning, dashboards, chat and maps. Six theme families. Its drawing engine draws a 4K window 4.5x as fast as SkiaSharp on Linux. In any browser: as WebAssembly, or running on a server. Every platform: Windows, Linux, macOS, Android, iOS and the browser. Free and open source, MIT license." width="100%"></picture></a>
</p>

The preview is on NuGet as [IceTeaGroup.MAUI-NT](https://www.nuget.org/packages/IceTeaGroup.MAUI-NT). The plan and progress: [docs/PLAN.md](docs/PLAN.md).

![The gallery's business controls](docs/images/modern/business.png)

## Documentation

| Topic | Page |
|---|---|
| How the drawn MAUI is put together | [DRAWN.md](docs/DRAWN.md) |
| Themes and the theme builder | [THEMES.md](docs/THEMES.md) |
| Materials: glass, metal, wood, leather and others for any view | [MATERIALS.md](docs/MATERIALS.md) |
| Modern controls | [MODERN.md](docs/MODERN.md) |
| Suite controls, in a package of their own: a tree view, a tree with columns, a lookup and multi-select combo box | [SUITE.md](docs/SUITE.md) |
| Fluent markup: pages written as C# expressions, without XAML | [MARKUP.md](docs/MARKUP.md) |
| Visual inheritance: XAML pages and views that derive from XAML classes | [VISUAL-INHERITANCE.md](docs/VISUAL-INHERITANCE.md) |
| Accessibility: screen readers | [ACCESSIBILITY.md](docs/ACCESSIBILITY.md) |
| Device integration (Essentials on NT, no native interop) | [DEVICE.md](docs/DEVICE.md) |
| MCP: driving applications from an AI agent | [MCP.md](docs/MCP.md) |
| `maui-nt`, the runner | [RUNNER.md](docs/RUNNER.md) |
| Remote backend (an application on a server, shown in a browser) | [REMOTE.md](docs/REMOTE.md) |
| WebAssembly | [WASM.md](docs/WASM.md) |
| Android | [ANDROID.md](docs/ANDROID.md) |
| iOS and iPadOS | [IOS.md](docs/IOS.md) |
| The IceTeaGroup.MAUI-NT package and SDK | [PACKAGING.md](docs/PACKAGING.md) |
| Project and item templates (`dotnet new install IceTeaGroup.MAUI-NT.Templates`) | [templates/README.md](templates/README.md) |
| Changes to upstream files | [PATCHES.md](docs/PATCHES.md) |

![Hello, MAUI NT on X11](docs/images/hello-x11.png)

samples/HelloMauiNt on Linux (X11): a XAML page with MAUI's own controls, drawn by MAUI NT.

## What is in the tree

| Path | What it is |
|---|---|
| `src/Core`, `src/Controls`, `src/Essentials`, `src/Graphics` | dotnet/maui 11.0.20 without its native platform code, built for `net10.0` (and `netstandard2.0` for the XAML compiler). Every change to an upstream file is listed in [docs/PATCHES.md](docs/PATCHES.md). |
| `src/NT/MauiNt.Drawn` | The drawn handlers: every MAUI control drawn through Microsoft.Maui.Graphics (from shinyorg/mauiplatforms, MIT). |
| `src/NT/MauiNt.Sdm` | The renderer: Microsoft.Maui.Graphics on System.Drawing.Managed. |
| `src/NT/MauiNt` | The host: MAUI windows, input, the UI loop and fonts on the NT platform layer; device integration (Essentials) and the MCP agent. |
| `src/NT/MauiNt.Themes` | The theme system: Fluent, Material, Bootstrap, Breeze, Aero2, iOS and Android themes, light and dark, and the theme builder's model. |
| `src/NT/MauiNt.Modern` | The modern controls: charts, gauges, KPIs, Kanban, Gantt, scheduler, org chart, map, query builder, command palette...; and the fluent markup layer (`Markup/`, namespace `MauiNt.Markup`, [docs/MARKUP.md](docs/MARKUP.md)) |
| `src/NT/MauiNt.Suite` | `IceTeaGroup.MAUI-NT.Suite`: the larger controls of business applications ([docs/SUITE.md](docs/SUITE.md)) |
| `src/NT/MauiNt.Accessibility` | The bridge from the drawn scene to the system's screen readers: AT-SPI2 on Linux, UI Automation on Windows, NSAccessibility on macOS, ARIA in the browser, and the tree that the Android and iOS backends give to TalkBack and VoiceOver ([docs/ACCESSIBILITY.md](docs/ACCESSIBILITY.md)). |
| `src/NT/MauiNt.Automation` | The automation API the controls publish (actions and data) for MCP, scripts and UI tests. |
| `src/NT/MauiNt.Runner` | `maui-nt`: runs, scripts, tests and screenshots applications, serves the remote backend and the MCP server. |
| `src/NT/Platform` | The NT platform layer: X11, Wayland, Windows, macOS, SDL, headless, remote (browser), WebAssembly, Android and iOS backends. |
| `samples` | MAUI NT applications: the gallery (every control under every theme) on desktop, browser, Android and iOS; the theme builder; HelloMauiNt; FluentMarkup (a page written in fluent markup, no XAML); AnimatedDialog (a pairing dialog animated with MAUI's own animation API); [CustomMaterials](samples/CustomMaterials) (materials that are not part of MAUI-NT: a wall of bricks and ribbed glass); [Orrery](samples/Orrery/README.md) (the solar system, every planet a view made of a material, behind glass); [PhotoEditor](samples/PhotoEditor/README.md) (crop, mark up, redact and frame a photo, drawn with System.Drawing.Managed) on desktop, browser, Android and iOS. |
| `eng/NT` | MAUI NT build files and tools. |
| `docs` | MAUI NT documentation. |

## Designer

MAUI-NT has its own visual XAML designer, built from the WPF-NT designer, for **Visual Studio**, **VS Code** and
**Rider**. It is in preview: it renders and edits MAUI XAML. The extensions are in the
[releases](https://github.com/iceteagroup/MAUI-NT-Designer/releases); the source is at
[iceteagroup/MAUI-NT-Designer](https://github.com/iceteagroup/MAUI-NT-Designer) (MIT license).

## Building

Needs the .NET SDK, like WPF-NT and WinForms-NT. The libraries, the NT projects, the runner and the desktop samples
build for the .NET target framework set by `_MauiDotNetTfms` in Directory.Build.props.

```sh
./build.sh                                   # the MSBuild tasks (XamlC, source generators), then MAUI-NT.slnx
dotnet test src/Controls/tests/Core.UnitTests --no-build
dotnet artifacts/bin/HelloMauiNt/Debug/net10.0/HelloMauiNt.dll
```

global.json names the SDK the build was tested with (`tools.dotnet`), together with the Arcade SDK that matches it, and
rolls forward to newer ones (`rollForward: latestFeature`). `eng/common/dotnet.sh` (Linux, macOS) and `eng\common\dotnet.cmd`
(Windows) download that SDK into `.dotnet/`, which global.json's `sdk.paths` makes the first place `dotnet` looks.

### Visual Studio (Windows)

Needs Visual Studio 2026 (.NET 10 needs it) or later. From the repository root,
in a Command Prompt or PowerShell:

```bat
.\start-vs.cmd     :: downloads the pinned SDK into .dotnet\, builds the MSBuild tasks once, opens MAUI-NT.slnx
.\build.cmd        :: the same build as build.sh, from the command line, with that SDK
```

Open the solution with `start-vs.cmd` rather than by double-clicking MAUI-NT.slnx: it starts Visual Studio with the
pinned SDK on `PATH` and as its MSBuild SDK resolver directory, and it first builds the MSBuild tasks (XamlC, source
generators) into `.buildtasks\`, which every project in the solution loads. Visual Studio locks those tasks once loaded,
so close it before running `start-vs.cmd` again, for example after a pull or a branch switch. Opening MAUI-NT.slnx
directly on a fresh clone fails with "the required MSBuild tasks are not yet built", followed by missing `ref\*.dll`
errors in the projects that depend on the failed ones.

An application is plain MAUI: a `MauiProgram.CreateMauiApp()` with `UseMauiApp<App>()`, App.xaml and the pages.
The IceTeaGroup.MAUI-NT package generates the entry point of each target (desktop, browser, Android, iOS); the NT host classes are internal. See
[docs/DRAWN.md](docs/DRAWN.md) and samples/HelloMauiNt. With the package, a project is `Microsoft.NET.Sdk` with
`<PackageReference Include="IceTeaGroup.MAUI-NT" Version="*-*" />` (or `<Project Sdk="IceTeaGroup.MAUI-NT/<version>">`;
[docs/PACKAGING.md](docs/PACKAGING.md)).

```sh
dotnet artifacts/bin/MauiNt.Runner/Debug/net10.0/maui-nt.dll run artifacts/bin/MauiNtGallery/Debug/net10.0/MauiNtGallery.dll
```

## The NT family

| Project | What it is | Website | Source |
|---|---|---|---|
| SystemDrawing-NT | System.Drawing, fully managed: the drawing engine under the other three | [systemdrawing-nt.org](https://systemdrawing-nt.org) | [iceteagroup/System.Drawing.Managed](https://github.com/iceteagroup/System.Drawing.Managed) |
| WinForms-NT | Windows Forms on every platform | [winforms-nt.org](https://winforms-nt.org) | [iceteagroup/WinForms-NT](https://github.com/iceteagroup/WinForms-NT) |
| WPF-NT | WPF on every platform | [wpf-nt.org](https://wpf-nt.org) | [iceteagroup/WPF-NT](https://github.com/iceteagroup/WPF-NT) |
| **MAUI-NT** (this repository) | .NET MAUI on every platform, every control drawn | [maui-nt.org](https://maui-nt.org) | [iceteagroup/MAUI-NT](https://github.com/iceteagroup/MAUI-NT) |

Tools for each framework:

| | WinForms-NT | WPF-NT | MAUI-NT |
|---|---|---|---|
| Visual designer | [WinForms-NT-Designer](https://github.com/iceteagroup/WinForms-NT-Designer) | [WPF-NT-Designer](https://github.com/iceteagroup/WPF-NT-Designer) | [MAUI-NT-Designer](https://github.com/iceteagroup/MAUI-NT-Designer) |
| PDF viewer | [WinForms-NT.PdfViewer](https://github.com/iceteagroup/WinForms-NT.PdfViewer) | [WPF-NT.PdfViewer](https://github.com/iceteagroup/WPF-NT.PdfViewer) | [MAUI-NT.PdfViewer](https://github.com/iceteagroup/MAUI-NT.PdfViewer) |

Benchmarks of the drawing engine: [SDM-Benchmarks](https://github.com/iceteagroup/SDM-Benchmarks).

## Authors

Created by **Gianluca Pivato** ([Ice Tea Group](https://iceteagroup.com)), developed together with **Claude**
(Anthropic's AI model). See [AUTHORS.md](AUTHORS.md).

## License

MIT, Copyright (c) Ice Tea Group LLC: see [LICENSE.txt](LICENSE.txt). MAUI-NT contains dotnet/maui's MIT sources; their
license and notices are in [THIRD-PARTY-NOTICES.TXT](THIRD-PARTY-NOTICES.TXT).
