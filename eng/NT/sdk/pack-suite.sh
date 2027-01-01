#!/usr/bin/env bash
# Copyright (c) Ice Tea Group LLC.
# Licensed under the MIT license.
#
# Builds and packs IceTeaGroup.MAUI-NT.Suite (src/NT/MauiNt.Suite, docs/SUITE.md): the larger controls of business
# applications as an add-on to the MAUI-NT package of the same version, which it depends on. The controls are drawn, so
# one net10.0 assembly serves every platform.
#
#   pack-suite.sh [--version <v>] [--out <dir>]
#
# Default version: 0.1.0-dev; default output: artifacts/packages/NT.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../../.." && pwd)"
project="$root/src/NT/MauiNt.Suite"
id=IceTeaGroup.MAUI-NT.Suite
version="0.1.0-dev" out="$root/artifacts/packages/NT"
while [ $# -gt 0 ]; do
  case "$1" in
    --version) version="$2"; shift 2 ;;
    --out) out="$2"; shift 2 ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

dotnet build "$project" -c Release -nologo -v q
bin="$root/artifacts/bin/MauiNt.Suite/Release/net10.0"

# The package's files: the assembly, its translations, the README and the icon.
pkg="$work/package"
lib="$pkg/lib/net10.0"
mkdir -p "$lib"
cp "$bin/MauiNt.Suite.dll" "$bin/MauiNt.Suite.xml" "$lib/"
for satellite in "$bin"/*/MauiNt.Suite.resources.dll; do
  culture="$(basename "$(dirname "$satellite")")"
  mkdir -p "$lib/$culture"
  cp "$satellite" "$lib/$culture/"
done
cp "$project/README.md" "$pkg/README.md"
cp "$root/eng/NT/sdk/nuget/maui-nt-icon.png" "$pkg/maui-nt-icon.png"

cat > "$work/$id.nuspec" <<XML
<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
  <metadata minClientVersion="5.0">
    <id>$id</id>
    <version>$version</version>
    <title>MAUI-NT Suite</title>
    <authors>Gianluca Pivato, Ice Tea Group</authors>
    <owners>IceTeaGroup</owners>
    <copyright>Copyright (c) Ice Tea Group LLC</copyright>
    <description>The larger controls of business applications for MAUI-NT. TreeView: nodes in XAML or from items, loading on demand, check boxes, search, sorting, text editing, drag and drop, templates, keyboard, touch and screen readers, with 100,000 nodes and more. TreeDataGrid: a tree with columns or a flat table, with sorting, filtering, editing and moving of rows. LookupBox: a field that takes one or several items of a list or a tree, with search. Drawn, themed, on Windows, Linux, macOS, Android, iOS and in the browser.</description>
    <summary>Larger controls for MAUI-NT applications: a tree view, a tree with columns and a lookup field.</summary>
    <license type="expression">MIT</license>
    <projectUrl>https://github.com/iceteagroup/MAUI-NT</projectUrl>
    <repository type="git" url="https://github.com/iceteagroup/MAUI-NT" />
    <readme>README.md</readme>
    <icon>maui-nt-icon.png</icon>
    <tags>MAUI MAUI-NT controls TreeView TreeDataGrid LookupBox tree grid combobox Windows Linux macOS Android iOS WebAssembly</tags>
    <requireLicenseAcceptance>false</requireLicenseAcceptance>
    <dependencies>
      <group targetFramework="net10.0">
        <dependency id="IceTeaGroup.MAUI-NT" version="$version" exclude="Build,Analyzers" />
      </group>
    </dependencies>
  </metadata>
  <files>
    <file src="**" />
  </files>
</package>
XML

# The packing project lives outside the repository so that the repository's Directory.Build.props/targets do not apply.
mkdir -p "$work/pack"
cat > "$work/pack/$id.csproj" <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <IncludeBuildOutput>false</IncludeBuildOutput>
    <NoBuild>true</NoBuild>
    <NuspecFile>$work/$id.nuspec</NuspecFile>
    <NuspecBasePath>$pkg</NuspecBasePath>
    <NoWarn>\$(NoWarn);NU5100;NU5128</NoWarn>
  </PropertyGroup>
</Project>
XML
mkdir -p "$out"
dotnet pack "$work/pack/$id.csproj" -c Release -o "$out" -nologo -v:q
echo "$id $version -> $out"
ls -la "$out/$id.$version.nupkg"
