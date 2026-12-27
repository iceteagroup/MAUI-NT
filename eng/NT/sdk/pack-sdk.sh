#!/usr/bin/env bash
# Copyright (c) Ice Tea Group LLC.
# Licensed under the MIT license.
#
# Packs IceTeaGroup.MAUI-NT, the single NuGet package of MAUI NT (docs/PACKAGING.md), from a Release build of this tree
# (./build.sh -c Release). Applications use it as their MSBuild project SDK (<Project Sdk="IceTeaGroup.MAUI-NT/<version>">);
# libraries may reference it as a package (<PackageReference Include="IceTeaGroup.MAUI-NT" />).
#
#   eng/NT/sdk/pack-sdk.sh [--version <v>] [--out <dir>] [--no-android] [--no-ios | --ios-dll <dll>]
#
# The version defaults to <base>-preview.<UTC timestamp>, the base being eng/NT/sdk/VERSION. CI packs
# <base>-ci.<run number> as a run artifact, and releases for nuget.org (.github/workflows/publish.yml).
#
# Package layout:
#   Sdk/                     Sdk.props, Sdk.targets, MauiNt.Version.props (the project SDK)
#   buildTransitive/         IceTeaGroup.MAUI-NT.props/.targets: build tasks, implicit usings, backends by target
#   buildMultiTargeting/     IceTeaGroup.MAUI-NT.targets: the outer build of a multi-targeted app (Visual Studio's start button)
#   buildTasks/              MAUI's XAML build tasks and source generators (Controls.Build.Tasks)
#   lib/net10.0/
#                            MAUI (Microsoft.Maui*, forked: drawn, no native platforms), MauiNt*, MauiNt.Platform and
#                            the desktop and remote backends, for .NET 10
#   backends/android/        MauiNt.Platform.Android.dll (built here when the android workload is installed)
#   backends/ios/            MauiNt.Platform.iOS.dll: --ios-dll, built on macOS with the ios workload (the publish
#                            workflow's iOS job); else compiled against the iOS reference assembly (eng/NT/ios)
#   backends/browser/        MauiNt.Platform.Browser.dll and its page script, native wait and build targets
#
# The NuGet dependencies (SDM, HarfBuzzSharp and its native assets, Clipper2, Microsoft.Extensions.*, and the WebView2
# backend's Microsoft.Web.WebView2) come from the Release gallery's and the WebView2 backend's deps.json of each target
# framework, as minimum versions: the NT packages float to their newest version.
set -euo pipefail
root="$(cd "$(dirname "$0")/../../.." && pwd)"
dotnet="${DOTNET:-dotnet}"
version=""
out="$root/artifacts/packages/NT"
android=1
ios=1
ios_dll=""
while [ $# -gt 0 ]; do
  case "$1" in
    --version) version="$2"; shift 2 ;;
    --out) out="$2"; shift 2 ;;
    --no-android) android=0; shift ;;
    --no-ios) ios=0; shift ;;
    --ios-dll) ios_dll="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"; shift 2 ;;
    *) echo "unknown option $1" >&2; exit 2 ;;
  esac
done
version="${version:-$(tr -d '[:space:]' < "$root/eng/NT/sdk/VERSION")-preview.$(date -u +%Y%m%d%H%M)}"
bin="$root/artifacts/bin"
# The .NET target frameworks of the libraries (Directory.Build.props _MauiDotNetTfms).
tfms="net10.0"
for tfm in $tfms; do
  gallery="$bin/MauiNtGallery/Release/$tfm"
  [ -f "$gallery/MauiNt.dll" ] || { echo "missing $gallery: run ./build.sh -c Release first" >&2; exit 1; }
done

stage="$(mktemp -d)"
trap 'rm -rf "$stage"' EXIT
mkdir -p "$stage/Sdk" "$stage/buildTransitive" "$stage/buildMultiTargeting" "$stage/buildTasks" "$stage/backends"

# lib: MAUI, MauiNt, the platform layer and the desktop and remote backends, per target framework.
for tfm in $tfms; do
  gallery="$bin/MauiNtGallery/Release/$tfm"
  mkdir -p "$stage/lib/$tfm"
  for f in "$gallery"/Microsoft.Maui*.dll "$gallery"/MauiNt*.dll "$gallery"/MauiNt.Platform*.dll; do
    case "$(basename "$f")" in MauiNtGallery*) continue ;; esac
    cp "$f" "$stage/lib/$tfm/"
    xml="${f%.dll}.xml"
    [ -f "$xml" ] && cp "$xml" "$stage/lib/$tfm/"
  done
done

# The XAML build tasks and generators (no platform folders).
find "$root/.buildtasks" -maxdepth 1 -type f \( -name '*.dll' -o -name '*.props' -o -name '*.targets' \) -exec cp {} "$stage/buildTasks/" \;
# The profiles Android's Release builds compile ahead of time with (AndroidAotProfile in Microsoft.Maui.Controls.targets).
cp "$root/src/Controls/src/Build.Tasks/nuget/buildTransitive/netstandard2.0/"*.aotprofile "$stage/buildTasks/"

# The SDK and the package's build files.
cp "$root/eng/NT/sdk/Sdk/"* "$stage/Sdk/"
cat > "$stage/Sdk/MauiNt.Version.props" <<PROPS
<Project>
  <PropertyGroup>
    <MauiNtVersion>$version</MauiNtVersion>
  </PropertyGroup>
</Project>
PROPS
cp "$root/eng/NT/sdk/buildTransitive/"* "$stage/buildTransitive/"
cp "$root/eng/NT/sdk/buildMultiTargeting/"* "$stage/buildMultiTargeting/"
# The nuget.org page, with the version of this package.
sed "s/@VERSION@/$version/g" "$root/eng/NT/sdk/nuget/README.md" > "$stage/README.md"
cp "$root/eng/NT/sdk/nuget/maui-nt-icon.png" "$stage/"

# Browser.
browser_src="$root/src/NT/Platform/MauiNt.Platform.Browser"
browser_dll="$(ls "$bin"/MauiNt.Platform.Browser/Release/net10.0/MauiNt.Platform.Browser.dll 2>/dev/null || true)"
if [ -n "$browser_dll" ]; then
  mkdir -p "$stage/backends/browser"
  cp "$browser_dll" "$stage/backends/browser/"
  cp -r "$browser_src/build" "$browser_src/wwwroot" "$browser_src/native" "$browser_src/template" "$stage/backends/browser/"
else
  echo "note: no Release MauiNt.Platform.Browser.dll; the browser backend is left out" >&2
fi

# Android.
if [ "$android" = 1 ]; then
  if "$dotnet" workload list 2>/dev/null | grep -q '^android'; then
    "$dotnet" build "$root/src/NT/Platform/MauiNt.Platform.Android" -c Release -v q -nologo ${ANDROID_HOME:+-p:AndroidSdkDirectory=$ANDROID_HOME} > /dev/null
    mkdir -p "$stage/backends/android"
    cp "$bin/MauiNt.Platform.Android/Release/net10.0-android/MauiNt.Platform.Android.dll" "$stage/backends/android/"
  else
    echo "note: no android workload; the Android backend is left out" >&2
  fi
fi

# iOS: the macOS build given with --ios-dll, else compiled against the reference assembly (the same IL).
if [ "$ios" = 1 ] && [ -n "$ios_dll" ]; then
  mkdir -p "$stage/backends/ios"
  cp "$ios_dll" "$stage/backends/ios/"
elif [ "$ios" = 1 ]; then
  ios_out="$(mktemp -d)"
  CONFIGURATION=Release IOS_COMPILE_OUT="$ios_out" "$root/eng/NT/ios/compile-check.sh" > /dev/null
  mkdir -p "$stage/backends/ios"
  cp "$ios_out/MauiNt.Platform.iOS.dll" "$stage/backends/ios/"
  rm -rf "$ios_out"
fi

# The dependencies: the packages of the Release gallery (minimum versions), one group per target framework.
groups=""
for tfm in $tfms; do
  # The gallery's packages, and the WebView2 backend's: it references Microsoft.Web.WebView2 privately (it is loaded by
  # name, on Windows only), so the gallery's deps.json does not list it, and without it a web view fails on Windows
  # ("Could not load file or assembly Microsoft.Web.WebView2.Core").
  groups+="$(python3 - "$tfm" "$bin/MauiNtGallery/Release/$tfm/MauiNtGallery.deps.json" "$bin/MauiNt.Platform.WebView2/Release/$tfm/MauiNt.Platform.WebView2.deps.json" <<'PY'
import json, sys
libs = {}
for deps in sys.argv[2:]:
    libs.update(json.load(open(deps))["libraries"])
print(f'      <group targetFramework="{sys.argv[1]}">')
for key, value in sorted(libs.items()):
    if value["type"] == "package":
        name, version = key.split("/")
        print(f'        <dependency id="{name}" version="{version}" exclude="Build,Analyzers" />')
print('      </group>')
PY
)
"
done

cat > "$stage/MAUI-NT.nuspec" <<NUSPEC
<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
  <metadata>
    <id>IceTeaGroup.MAUI-NT</id>
    <version>$version</version>
    <authors>Ice Tea Group</authors>
    <license type="expression">MIT</license>
    <description>.NET MAUI drawn on every platform: MAUI's controls and XAML rendered by MAUI NT (SDM), on the NT platform layer (X11, Wayland, Windows, macOS, SDL, headless, remote, browser, Android, iOS), with modern controls, themes, MCP automation and MAUI Essentials on NT's device layer. Use it as the project SDK: &lt;Project Sdk="IceTeaGroup.MAUI-NT/$version"&gt;.</description>
    <projectUrl>https://github.com/iceteagroup/MAUI-NT</projectUrl>
    <readme>README.md</readme>
    <icon>maui-nt-icon.png</icon>
    <tags>maui maui-nt cross-platform drawn ui</tags>
    <packageTypes>
      <packageType name="MSBuildSdk" />
      <packageType name="Dependency" />
    </packageTypes>
    <dependencies>
$groups    </dependencies>
  </metadata>
</package>
NUSPEC

# MSBuild on Windows reads Git Bash's /c/... as C:\c\...: pwd -W gives C:/... there, and fails elsewhere.
mkdir -p "$out"
out="$(cd "$out" && { pwd -W 2>/dev/null || pwd; })"

# Pack with the .NET SDK (a project that only carries the nuspec).
cat > "$stage/pack.csproj" <<PROJ
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <NuspecFile>MAUI-NT.nuspec</NuspecFile>
    <NuspecBasePath>.</NuspecBasePath>
    <IncludeBuildOutput>false</IncludeBuildOutput>
    <NoBuild>true</NoBuild>
    <PackageOutputPath>$out</PackageOutputPath>
    <NoWarn>\$(NoWarn);NU5100;NU5128;NU5129;NU5118</NoWarn>
  </PropertyGroup>
</Project>
PROJ
# One entry per file: with src="lib/**", NuGet on Windows repeats the folder in the package (lib/lib/...).
python3 - "$stage/MAUI-NT.nuspec" <<'PY'
import os, sys
from xml.sax.saxutils import quoteattr
path = sys.argv[1]
stage = os.path.dirname(path)
sources = ["README.md", "maui-nt-icon.png"]
for folder in ("lib", "Sdk", "buildTransitive", "buildMultiTargeting", "buildTasks", "backends"):
    for directory, _, names in os.walk(os.path.join(stage, folder)):
        sources += [os.path.relpath(os.path.join(directory, name), stage).replace(os.sep, "/") for name in names]
entries = "".join(f"    <file src={quoteattr(s)} target={quoteattr(s.rpartition('/')[0])} />\n" for s in sorted(sources))
text = open(path, encoding="utf-8").read()
open(path, "w", encoding="utf-8").write(text.replace("</package>", f"  <files>\n{entries}  </files>\n</package>"))
PY
"$dotnet" pack "$stage/pack.csproj" -v q -nologo > "$stage/pack.log" 2>&1 || { cat "$stage/pack.log"; exit 1; }
echo "$out/IceTeaGroup.MAUI-NT.$version.nupkg"
