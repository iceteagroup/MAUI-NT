[![MAUI-NT: the MAUI you know, on New Technology. Run the live demo in your browser, no install.](https://raw.githubusercontent.com/iceteagroup/MAUI-NT/main/docs/images/banner/banner-dark.svg)](https://maui-nt.org)

[Live demo](https://maui-nt.org) · [Gallery](https://maui-nt.org/gallery) · [Docs](https://maui-nt.org/docs/) · [Designer](https://maui-nt.org/designer)

# MAUI-NT.Templates

`dotnet new` project and item templates for MAUI NT. One pack holds every template for the stack; Visual Studio, VS Code (C# Dev Kit) and Rider read the same templates from the .NET template engine.

## Install

```sh
dotnet new install IceTeaGroup.MAUI-NT.Templates            # latest
dotnet new install IceTeaGroup.MAUI-NT.Templates::1.0.0-preview.18
dotnet new uninstall IceTeaGroup.MAUI-NT.Templates
```

## Project templates

| Short name | Template | Description |
|---|---|---|
| `maui-nt` | MAUI NT App | A .NET MAUI application for MAUI NT: drawn controls on Windows, macOS and Linux from one project, with optional Android, iOS and browser (WebAssembly) targets, a theme, MCP for AI agents and fluent markup. No MAUI workload needed. |
| `maui-nt-lib` | MAUI NT Class Library | A class library that references MAUI-NT: pages, views and code shared by MAUI NT apps. |
| `maui-nt-test` | MAUI NT UI Tests | An xUnit project that runs MAUI NT pages on the headless platform (HeadlessApp): clicks, typing, assertions and screenshots, on any machine. |

## Item templates

Run item templates inside a project folder; they pick up the project's root namespace.

| Short name | Template | Description |
|---|---|---|
| `maui-nt-markuppage` | MAUI NT Content Page (markup) | A content page written in fluent markup (MauiNt.Markup): layout, bindings and handlers in one C# expression, no XAML. |
| `maui-nt-markupview` | MAUI NT Content View (markup) | A content view written in fluent markup (MauiNt.Markup), no XAML. |
| `maui-nt-page` | MAUI NT Content Page | A content page (NewPage1.xaml, NewPage1.xaml.cs) that opens in the MAUI NT designer. |
| `maui-nt-pdfpage` | MAUI NT PDF Viewer Page | A page with the MAUI NT PDF viewer (view, annotate, fill and sign): adds the IceTeaGroup.MAUI-NT.PdfViewer package. |
| `maui-nt-resourcedictionary` | MAUI NT Resource Dictionary | A resource dictionary (Dictionary1.xaml, Dictionary1.xaml.cs) for styles, colors and templates. |
| `maui-nt-theme` | MAUI NT Theme | A theme definition (Themes/Theme1.theme.json, the format WPF NT shares) that extends a built-in family; apply it with ThemeMode="Themes/Theme1.theme.json". |
| `maui-nt-view` | MAUI NT Content View | A content view (NewView1.xaml, NewView1.xaml.cs): a reusable piece of a page. |

## App options

```sh
dotnet new maui-nt -n MyApp
dotnet new maui-nt -n MyApp --ui markup --browser
dotnet new maui-nt -n MyApp --android --ios --reference sdk
```

| Option | Values | Default |
|---|---|---|
| `--theme` | `Native` (follows the platform), or `Fluent`, `Material`, `iOS`, `Bootstrap`, `Breeze`, `Aero2`, `None` | `Native` |
| `--ui` | `xaml` (MainPage.xaml + code-behind) or `markup` (fluent C# markup page) | `xaml` |
| `--mcp` | `debug` calls `Application.EnableMcp()` in Debug builds only, `always` in every build, `off` never | `debug` |
| `--android`, `--ios`, `--browser` | add the platform head (Android and iOS are target frameworks of the app; browser is a separate WebAssembly project) | off |
| `--reference` | `package` (a PackageReference to the MAUI NT package) or `sdk` (an MSBuild project SDK `IceTeaGroup.MAUI-NT/<version>`) | `package` |
| `--nt-version` | the NT package version, or `float` for the newest prerelease (`*-*`) | the version this pack was built with |
| `--no-restore` | skip the restore after creating | off |

Library and test templates take `--reference`, `--nt-version` and `--no-restore`. The test template also takes `--app <path to .csproj>` to reference the app under test.

Every app includes `Properties/launchSettings.json` with profiles for the normal run, headless with MCP on, remote (browser) and MCP on, using `MAUINT_PLATFORM`, `MAUINT_MCP`, `MAUINT_REMOTE`. It also includes `.mcp.json` so AI agents can drive the running app (`maui-nt`) and look up the documentation (`maui-nt-docs`, https://maui-nt.org/mcp), and `global.json` pinning the .NET SDK.

Every Visual Basic project also includes `.vscode/settings.json` with `"debug.allowBreakpointsEverywhere": true`: VS Code allows breakpoints only in the languages a debugger extension names, and the C# extension names C# only, so this lets breakpoints be set in the project's `.vb` files.

## Visual Basic

Every template also comes in Visual Basic: pass `-lang VB`. The VB versions share the C# templates' short names and group identities, with the language tag VB, so the IDEs offer them for Visual Basic.

```sh
dotnet new maui-nt -lang VB -n MyApp
dotnet new maui-nt-page -lang VB -n CustomerPage
```

- The VB app is a desktop app (Windows, macOS, Linux): it has no `--android`, `--ios` or `--browser`, because MAUI NT generates the entry points in C# only. `MauiProgram.vb` has the desktop `Sub Main` (`MauiNt.MauiNtHost.Run(AddressOf CreateMauiApp, args)`). It takes the other options.
- XAML: MAUI compiles XAML to C# only (its source generator), so a VB page, view or dictionary loads its XAML at run time: the code-behind calls `Me.LoadFromXaml(GetType(NewPage1))`, finds named elements with `FindByName(Of Label)("StatusLabel")`, and its event handlers (`Clicked="OnCounterClicked"`) are found by name. The VB app and library projects embed their `.xaml` files (`<EmbeddedResource Include="**/*.xaml" />`) for that; a VB project of your own needs the same line.
- `Application.EnableMcp()` is a C# extension member, so VB calls it as `ApplicationMcpExtensions.EnableMcp()`.
- Fluent markup: Visual Basic picks a property over an extension method of the same name (`.Text("x")`, `.Children(...)` read the properties), so the VB markup pages set properties in `With { }`, add children with `LayoutMarkup.Children(layout, ...)` and chain the other markup methods (`OnClicked`, `Start`...).

## Versioning

The pack is released with MAUI NT, under the same version number. Each pack is stamped at build time with the MAUI NT version it was tested against, which becomes the default of `--nt-version`, so a new project restores a known-good version. Pass `--nt-version float` to follow the newest prerelease instead.

## Build and test

```sh
dotnet pack templates/MAUI-NT.Templates.csproj -c Release -p:Version=<pack version> -p:NtVersion=<MAUI NT version>
templates/test.sh [--quick] [--source <local package feed>] [--nt-version <version>]
```

`test.sh` packs the templates, installs them into a private template hive, creates every project and item template with the main option combinations, builds them with warnings as errors, runs the apps headless and runs the generated UI tests. `--quick` skips the theme matrix and the browser publish. The publish workflow runs it before packing the release.

## Editing the templates

Templates live under `content/<name>/.template.config/template.json`, the Visual Basic versions under `content/<name>-vb/`. `@NT_VERSION@` and `@PDFVIEWER_VERSION@` in any template file are replaced at pack time. IDE display names and option labels come from `ide.host.json` (Visual Studio) and `dotnetcli.host.json` (CLI long names).
