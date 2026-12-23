[![MAUI-NT: the MAUI you know, on New Technology. Run the live demo in your browser, no install.](https://raw.githubusercontent.com/iceteagroup/MAUI-NT/main/docs/images/banner/banner-dark.svg)](https://maui-nt.org)

[Live demo](https://maui-nt.org) · [Gallery](https://maui-nt.org/gallery) · [Docs](https://maui-nt.org/docs/) · [Designer](https://maui-nt.org/designer)

# MAUI-NT

**.NET MAUI, every control drawn, everywhere.** The .NET Multi-platform App UI you know, rebuilt from the MIT sources of
dotnet/maui, on **Linux, macOS, Windows, Android, iOS and in the browser (WebAssembly)**. MAUI's native handlers are
replaced by drawn ones: every control, dialog and popup is drawn by MAUI-NT with
[SystemDrawing-NT](https://www.nuget.org/packages/IceTeaGroup.SystemDrawing-NT), on the NT platform layer shared with WinForms-NT
and WPF-NT. No WinUI, UIKit or Android views: the same look and behaviour on every platform.

![The MAUI NT gallery's dashboard: KPI cards, a column chart, a pie chart, an activity timeline and resource meters](https://raw.githubusercontent.com/iceteagroup/MAUI-NT/main/docs/images/modern/dashboard.png)

- **Plain MAUI.** MauiProgram.CreateMauiApp() with UseMauiApp&lt;App&gt;(), App.xaml and your pages, compiled by
  MAUI's own XAML build tasks and source generators; no MAUI workload needed. The package generates the entry point of
  each target: no Main, MainActivity or AppDelegate to write.
- **Every platform from one package.** X11, Wayland, Windows, macOS and SDL windows on the desktop, Android and
  iOS/iPadOS apps, a page in the browser (WebAssembly), a headless backend for tests and screenshots, and a remote
  backend that runs the application on a server and shows it in any web browser.
- **Themes.** Fluent, Material, Bootstrap, Breeze, Aero2, iOS and Android, light and dark, switchable at run time, plus
  your own themes made with the theme builder.
- **Modern controls.** Charts, gauges, KPI panels, Kanban, Gantt, scheduler, org chart, map, query builder, command
  palette and more, and fluent markup for pages written in C# without XAML.
- **MAUI Essentials** on NT's device layer, and **MCP**: AI agents, scripts and UI tests can see and drive a running
  application on every backend.

![HelloMauiNt in six themes, light and dark](https://raw.githubusercontent.com/iceteagroup/MAUI-NT/main/docs/images/themes.png)

## Quick start

Use the package as the project SDK:

```xml
<Project Sdk="IceTeaGroup.MAUI-NT/@VERSION@">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
</Project>
```

The SDK sets net10.0, implicit usings and nullable, and references the package itself. The application is plain MAUI:

```csharp
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        return builder.Build();
    }
}
```

```sh
dotnet run      # the same build on Linux, macOS and Windows
```

Or put the version in a global.json next to the solution and write &lt;Project Sdk="IceTeaGroup.MAUI-NT"&gt;:

```json
{ "msbuild-sdks": { "IceTeaGroup.MAUI-NT": "@VERSION@" } }
```

A Microsoft.NET.Sdk project (and any class library) can reference it as a normal package instead:

```xml
<PackageReference Include="IceTeaGroup.MAUI-NT" Version="*-*" />
```

- **Android, iOS:** a small head project for net10.0-android or net10.0-ios that compiles the shared sources; the
  package generates the launcher activity or the application delegate.
- **Browser:** a Microsoft.NET.Sdk.WebAssembly head project; needs the wasm-tools workload and a browser with
  JavaScript Promise Integration (current Chrome and Edge).

![The MAUI NT gallery's standard controls in Chromium, on the WebAssembly backend](https://raw.githubusercontent.com/iceteagroup/MAUI-NT/main/docs/images/wasm-gallery.png)

## The runner

The [maui-nt tool](https://www.nuget.org/packages/IceTeaGroup.MAUI-NT.Runner) runs an application on any backend and theme,
inspects it, serves it to web browsers and is the MCP server AI agents drive it with: maui-nt run MyApp.dll.

Documentation: [packaging](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/PACKAGING.md),
[themes](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/THEMES.md),
[modern controls](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/MODERN.md),
[Android](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/ANDROID.md),
[iOS](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/IOS.md),
[WebAssembly](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/WASM.md),
[remote](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/REMOTE.md),
[MCP](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/MCP.md)

Website: [maui-nt.org](https://maui-nt.org) · Source: [GitHub](https://github.com/iceteagroup/MAUI-NT)
· License: [MIT](https://github.com/iceteagroup/MAUI-NT/blob/main/LICENSE.txt), with dotnet/maui's notices in
[THIRD-PARTY-NOTICES.TXT](https://github.com/iceteagroup/MAUI-NT/blob/main/THIRD-PARTY-NOTICES.TXT)

Created by Gianluca Pivato (Ice Tea Group), developed together with Claude (Anthropic's AI model). Copyright (c) Ice Tea Group LLC, MIT license.
