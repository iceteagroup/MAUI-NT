#!/usr/bin/env bash
# Copyright (c) Ice Tea Group LLC.
# Licensed under the MIT license.
#
# Compiles the iOS platform backend (src/NT/Platform/MauiNt.Platform.iOS) on a machine without the iOS workload
# (Linux): a plain net10.0 library with the same sources, referencing the iOS reference assembly (Microsoft.iOS.dll
# from the Microsoft.iOS.Ref package on nuget.org, downloaded once into artifacts/ios-ref) and the desktop build of
# MauiNt.Platform. It only type-checks (no registrar, no AOT): the real build runs on macOS (docs/IOS.md).
#
#   eng/NT/ios/compile-check.sh [extra .cs files and .dll references...]
#
# For example the iOS gallery's own code against the desktop build of MAUI NT:
#   eng/NT/ios/compile-check.sh samples/MauiNtGallery.iOS/*.cs artifacts/bin/MauiNt/Debug/net10.0/*.dll ...
#
# IOS_REF_PACKAGE and IOS_REF_VERSION choose the reference package (default: the newest Microsoft.iOS.Ref.net10.0_27.2).
# CONFIGURATION: the desktop build to reference (Debug). IOS_COMPILE_OUT=<dir>: a Release build of the backend is
# copied there (eng/NT/sdk/pack-sdk.sh).
set -euo pipefail
root="$(cd "$(dirname "$0")/../../.." && pwd)"
dotnet="${DOTNET:-dotnet}"
config="${CONFIGURATION:-Debug}"
package="${IOS_REF_PACKAGE:-Microsoft.iOS.Ref.net10.0_27.2}"
version="${IOS_REF_VERSION:-}"
cache="$root/artifacts/ios-ref/$package"
if [ ! -f "$cache/Microsoft.iOS.dll" ]; then
  mkdir -p "$cache"
  id="$(echo "$package" | tr '[:upper:]' '[:lower:]')"
  if [ -z "$version" ]; then
    version="$(curl -fsSL "https://api.nuget.org/v3-flatcontainer/$id/index.json" | python3 -c 'import json, sys; print(json.load(sys.stdin)["versions"][-1])')"
  fi
  echo "downloading $package $version"
  curl -fsSL -o "$cache/package.nupkg" "https://api.nuget.org/v3-flatcontainer/$id/$version/$id.$version.nupkg"
  python3 -c 'import sys, zipfile
z = zipfile.ZipFile(sys.argv[1])
name = next(n for n in z.namelist() if n.startswith("ref/") and n.endswith("/Microsoft.iOS.dll"))
open(sys.argv[2], "wb").write(z.read(name))' "$cache/package.nupkg" "$cache/Microsoft.iOS.dll"
  rm -f "$cache/package.nupkg"
fi

platform_dll="$root/artifacts/bin/MauiNt.Platform/$config/net10.0/MauiNt.Platform.dll"
if [ ! -f "$platform_dll" ]; then
  echo "missing $platform_dll: build MAUI-NT.slnx first" >&2
  exit 1
fi

# Outside the repository: its Directory.Build.props (Arcade) must not apply.
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
extra=""
for f in "$@"; do
  full="$(cd "$(dirname "$f")" && pwd)/$(basename "$f")"
  case "$f" in
    *.dll) extra="$extra<Reference Include=\"$full\" />" ;;
    *) extra="$extra<Compile Include=\"$full\" />" ;;
  esac
done
src="$root/src/NT/Platform/MauiNt.Platform.iOS"
cat > "$work/IosCompileCheck.csproj" <<PROJ
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Library</OutputType>
    <AssemblyName>MauiNt.Platform.iOS</AssemblyName>
    <Nullable>enable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <NoWarn>\$(NoWarn);CA1416;CA1422;CS1591</NoWarn>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="$src/*.cs;$src/Device/*.cs" />
    <Compile Include="$root/src/NT/Platform/MauiNt.Platform/Devices/DeviceLinks.cs" />
    $extra
    <Reference Include="$cache/Microsoft.iOS.dll" />
    <Reference Include="$platform_dll" />
    <!-- Device.AI (Device/IosAI.cs): IChatClient, which MauiNt.Platform references. -->
    <PackageReference Include="Microsoft.Extensions.AI.Abstractions" Version="10.4.1" />
  </ItemGroup>
</Project>
PROJ
if [ -n "${IOS_COMPILE_OUT:-}" ]; then
  # A Release build whose MauiNt.Platform.iOS.dll is kept (eng/NT/sdk/pack-sdk.sh packs it).
  "$dotnet" build "$work/IosCompileCheck.csproj" -c Release -nologo -v:q -clp:NoSummary -p:OutDir="$work/out/"
  mkdir -p "$IOS_COMPILE_OUT"
  cp "$work/out/MauiNt.Platform.iOS.dll" "$IOS_COMPILE_OUT/"
else
  "$dotnet" build "$work/IosCompileCheck.csproj" -nologo -v:q -clp:NoSummary
fi
echo "iOS compile check: OK"
