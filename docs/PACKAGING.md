# Packaging: the IceTeaGroup.MAUI-NT package

MAUI NT ships as one NuGet package, `IceTeaGroup.MAUI-NT`. An application or a class
library references it as a normal package; the version floats to the newest
one unless the project pins it (the packages are published under the IceTeaGroup.* prefix on nuget.org,
formerly MAUI-NT, MAUI-NT.Runner and MAUI-NT.Templates: nuget.org reserves the Maui prefix):

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="IceTeaGroup.MAUI-NT" Version="*-*" />
  </ItemGroup>
</Project>
```

The package's `buildTransitive` targets do the rest: the XAML build tasks and
source generators, the implicit usings (MAUI's, plus `MauiNt`), the backend of
the target framework and the entry point. The package also works as the
project's MSBuild SDK, for those who prefer it (the version then goes in the
Sdk attribute or in `global.json`'s `msbuild-sdks`):

```xml
<Project Sdk="IceTeaGroup.MAUI-NT/1.0.0-preview.1">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
</Project>
```

The SDK sets `net10.0`, implicit usings and nullable, and adds the package
itself as an implicit `PackageReference` of the same version.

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

An application or a designer on .NET 10 sets
`<TargetFramework>net10.0</TargetFramework>` (or both, in `TargetFrameworks`):
the package carries every library for `net10.0` too, built with the .NET 10
`Microsoft.Extensions.*` packages, and builds with the .NET 10 SDK.

The app is plain MAUI: `MauiProgram.CreateMauiApp()` with `UseMauiApp<App>()`,
then `App.xaml` and the pages. There is no `Main`, `MainActivity` or
`AppDelegate` to write: the package generates the entry point of each target
(`buildTransitive/MauiNt.EntryPoint.targets`), the way native MAUI's
`Platforms/` folders provide it:

| Target | Generated |
| --- | --- |
| Desktop (`net10.0`) | `Main(args)`, which runs the app on the NT platform layer |
| Browser (WebAssembly) | `Main`, which loads the fonts under `wwwroot/fonts` and runs the app in the page |
| Android | the launcher activity (label from `ApplicationTitle`, theme from `MauiNtAndroidTheme`) |
| iOS | the application delegate and UIKit's `Main` |

`MauiNtProgram` names another class than `$(RootNamespace).MauiProgram`.
`MauiNtGenerateEntryPoint=false` turns it off; the app's own `Main` then calls
`MauiNt.MauiNtHost.Run(MauiProgram.CreateMauiApp, args)`.

XAML pages compile with MAUI's source generator from the package; no MAUI
workload is needed. `eng/NT/sdk/test-package.sh` builds and runs an app in
both forms against a freshly packed package.

![An app built from the package](images/package-app.png)

## What is in it

| Folder | Contents |
| --- | --- |
| `Sdk/` | `Sdk.props`, `Sdk.targets`, `MauiNt.Version.props` |
| `buildTransitive/` | `IceTeaGroup.MAUI-NT.props/.targets`: the XAML build tasks, implicit usings, backends by target |
| `buildTasks/` | MAUI's XAML build tasks and source generators |
| `lib/net10.0/` | MAUI (`Microsoft.Maui*`, drawn, no native platforms), `MauiNt*` (host, drawn handlers, SDM renderer, themes, modern controls, automation), `MauiNt.Platform` with the desktop and remote backends, for .NET 10 |
| `backends/android/` | the Android backend, referenced for `net10.0-android` |
| `backends/ios/` | the iOS backend, referenced for `net10.0-ios` |
| `backends/browser/` | the browser backend with its page script and build targets, for `Microsoft.NET.Sdk.WebAssembly` apps |

Its NuGet dependencies are SDM (`IceTeaGroup.SystemDrawing-NT`), HarfBuzzSharp with its
native assets, Clipper2 and `Microsoft.Extensions.*` (11.x for `net10.0`,
10.x for `net10.0`), as minimum versions, so the NT packages float to their
newest version. The mobile and browser backends are built for `net10.0` only.

## Building the package

```bash
./build.sh -c Release        # the upstream Controls.Xaml.UnitTests project fails in Release; the rest builds
eng/NT/sdk/pack-sdk.sh --version 1.0.0-preview.1
# artifacts/packages/NT/IceTeaGroup.MAUI-NT.1.0.0-preview.1.nupkg
```

The Android backend is packed when the `android` workload is installed. The iOS
backend is compiled against the iOS reference assembly (`eng/NT/ios/compile-check.sh`).

The version defaults to `<base>-preview.<UTC timestamp>`, the base being
`eng/NT/sdk/VERSION` (`1.0.0`). The package only needs part of the Release build:

```bash
dotnet build src/Controls/src/Build.Tasks/Controls.Build.Tasks.csproj -c Release
dotnet build samples/MauiNtGallery -c Release              # MAUI, MauiNt, the desktop and remote backends
dotnet build src/NT/Platform/MauiNt.Platform.Browser -c Release
eng/NT/sdk/pack-sdk.sh --version 0.0.0-local.1 --no-android
eng/NT/sdk/test-package.sh
```

## Published builds (nuget.org)

`.github/workflows/publish.yml` builds the parts above, packs and runs
`test-package.sh` when run by hand (Actions > Run workflow); a pushed tag
`v<version>` is a release of that version (`nuget-org` and the templates with
the same version), and a push to a branch starts nothing. The packages go to nuget.org only, never to a private feed: a run
without `nuget-org` pushes nothing and leaves them as the run's artifact
(`MAUI-NT-<version>`, kept 14 days).

- Version: the run's `version` input for a release, numbered like WinForms-NT and
  WPF-NT (`1.0.0-preview.1`, `1.0.0-preview.2`, ...); empty, it is
  `<eng/NT/sdk/VERSION>-ci.<run number>`, e.g. `1.0.0-ci.1`, `1.0.0-ci.2`: one per run, increasing (NuGet compares the run number as a number). A re-run
  of a run makes the same version, which nuget.org skips. The run's summary shows the
  version. Raise `eng/NT/sdk/VERSION` for the next base version.
- Backends: desktop, remote, browser and iOS. The Android backend needs the
  `android` workload (a large install on the runner) and is left out
  (`--no-android`); pack locally with the workload for it.
- Consumers outside this repository (the MAUI NT Designer's CI) restore a
  release from nuget.org: no credentials.
- nuget.org: with `nuget-org` checked (a release: the `version` input is required)
  the package and the runner's .NET tool `IceTeaGroup.MAUI-NT.Runner` (docs/RUNNER.md, packed by
  the same run with the same version) are pushed to
  nuget.org with trusted publishing (`NuGet/login`, no API key). The nuget.org trusted publishing policy names `iceteagroup/MAUI-NT`,
  workflow `publish.yml`, environment `nuget`; the repository variable `NUGET_USER`
  is the nuget.org account that owns it.

A release needs passing tests: run `eng/NT/test-release.sh` on Linux with everything committed and merge the record it writes
(`eng/NT/release-tests.txt`) with the pull request. A run with `nuget-org` looks for the record of exactly this source and runs no
tests itself, so any later change needs a new run. A manual run can go without in an emergency ("Publish without
tests"); a tag can not. `--no-record` only runs the tests; `eng/NT/release-tests.sh` lists them. They also compile the
Android code, for which the script needs the `android` workload (`dotnet workload install android`) and a JDK.

## Trying it from a local folder

```xml
<!-- NuGet.config next to the app -->
<configuration>
  <packageSources>
    <add key="local" value="/path/to/MAUI-NT/artifacts/packages/NT" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
```

```bash
dotnet build
maui-nt run --platform headless --do "set Name Luca" --do "click Greet" bin/Debug/net10.0/HelloNt.dll
```

Releases are pushed to nuget.org; other runs leave the package as the run's artifact (above).
