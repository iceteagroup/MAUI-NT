#!/usr/bin/env bash
# Copyright (c) Ice Tea Group LLC.
# Licensed under the MIT license.
#
# Builds and packs IceTeaGroup.MAUI-NT.AI (src/NT/MauiNt.AI, Device.AI): the on-device language model as an add-on to
# the MAUI-NT package of the same version, which it depends on.
#
#   pack-ai.sh [--controls <dir>] [--ios] [--no-android] [--stage <dir> [--stage-only]] [--version <v>] [--out <dir>]
#   pack-ai.sh --from-stage <dir> [--from-stage <dir>...] [--version <v>] [--out <dir>]
#
# The first form builds: MAUI's Microsoft.Maui.Controls.dll comes from --controls (default: the Release build of this
# tree, artifacts/bin/Controls.Core/Release/net10.0). net10.0 and Android are built (the android workload; not with
# --no-android); --ios builds iOS too (macOS with Xcode and the ios workload: Xcode builds the Swift bridge). --stage writes the built
# files there (lib/<tfm>/...) and --stage-only stops before packing: CI builds Android on Linux and iOS on macOS, then
# packs both stages with --from-stage. A package without iOS has no iOS folder: iOS applications then get the net10.0
# assembly, where Device.AI is not supported. ANDROID_SDK_ROOT, when set, is passed as AndroidSdkDirectory.
# Default version: 0.1.0-dev; default output: artifacts/packages/NT.
set -euo pipefail

here="$(cd "$(dirname "$0")" && pwd)"
root="$(cd "$here/../../.." && pwd)"
project="$root/src/NT/MauiNt.AI"
id=IceTeaGroup.MAUI-NT.AI
controls="$root/artifacts/bin/Controls.Core/Release/net10.0" build=true ios=false android=true stage="" stageOnly=false fromStages=() version="0.1.0-dev" out="$root/artifacts/packages/NT"
while [ $# -gt 0 ]; do
  case "$1" in
    --controls) controls="$(cd "$2" && pwd)"; shift 2 ;;
    --ios) ios=true; shift ;;
    --no-android) android=false; shift ;;
    --stage) stage="$2"; shift 2 ;;
    --stage-only) stageOnly=true; shift ;;
    --from-stage) fromStages+=("$(cd "$2" && pwd)"); build=false; shift 2 ;;
    --version) version="$2"; shift 2 ;;
    --out) out="$2"; shift 2 ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

if $build; then
  [ -n "$stage" ] || stage="$work/stage"
  mkdir -p "$stage"; stage="$(cd "$stage" && pwd)"
  dotnet build "$project" -c Release -nologo -v q -p:MauiNtControlsDir="$controls" -p:NtAIiOS=$ios -p:NtAIAndroid=$android \
    ${ANDROID_SDK_ROOT:+-p:AndroidSdkDirectory=$ANDROID_SDK_ROOT}
  bin="$root/artifacts/bin/MauiNt.AI/Release"
  mkdir -p "$stage/lib/net10.0"
  cp "$bin/net10.0/MauiNt.AI.dll" "$bin/net10.0/MauiNt.AI.xml" "$stage/lib/net10.0/"
  if $android; then
    mkdir -p "$stage/lib/net10.0-android36.0"
    # The Java bridge (Android/NTAIBridge.java) and ML Kit GenAI Prompt (Google's Maven repository, not bound):
    # applications add the aars as Android libraries, with their manifests (AICore's permission and package query).
    cp "$bin/net10.0-android/MauiNt.AI.dll" "$bin/net10.0-android/MauiNt.AI.xml" "$bin/net10.0-android/MauiNt.AI.aar" \
      "$bin"/net10.0-android/genai-*.aar "$stage/lib/net10.0-android36.0/"
  fi
  if $ios; then
    mkdir -p "$stage/lib/net10.0-ios26.0"
    # The NTAI framework (iOS/Native/NTAI, the Swift bridge to Foundation Models) that Xcode built with the assembly.
    cp "$bin/net10.0-ios/MauiNt.AI.dll" "$bin/net10.0-ios/MauiNt.AI.xml" "$bin/net10.0-ios/MauiNt.AI.resources.zip" \
      "$stage/lib/net10.0-ios26.0/"
  fi
  fromStages+=("$stage")
  if $stageOnly; then
    echo "$id: staged in $stage"
    exit 0
  fi
fi

# The package's files: the stages merged, the README and the icon.
pkg="$work/package"
mkdir -p "$pkg"
for s in "${fromStages[@]}"; do cp -r "$s/." "$pkg/"; done
cp "$project/README.md" "$pkg/README.md"
cp "$root/eng/NT/sdk/nuget/iceteagroup-icon.png" "$pkg/iceteagroup-icon.png"

# The dependencies of each target framework in the package (the Java libraries ML Kit needs: those of the project).
python3 - "$project/MauiNt.AI.csproj" "$pkg" "$id" "$version" > "$work/$id.nuspec" <<'PY'
import os, re, sys
csproj, pkg, id, version = sys.argv[1:5]
text = open(csproj, encoding="utf-8").read()
java = re.findall(r'<PackageReference Include="(Xamarin\.[^"]+)" Version="([^"]+)" />', text)
ai = re.search(r'<PackageReference Include="Microsoft\.Extensions\.AI\.Abstractions" Version="([^"]+)" />', text).group(1)
def dep(i, v): return f'        <dependency id="{i}" version="{v}" exclude="Build,Analyzers" />\n'
groups = ""
for tfm in sorted(os.listdir(os.path.join(pkg, "lib"))):
    deps = dep("IceTeaGroup.MAUI-NT", version) + dep("Microsoft.Extensions.AI.Abstractions", ai)
    if tfm.startswith("net10.0-android"):
        deps += "".join(dep(i, v) for i, v in java)
    groups += f'      <group targetFramework="{tfm}">\n{deps}      </group>\n'
print(f'''<?xml version="1.0" encoding="utf-8"?>
<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">
  <metadata minClientVersion="5.0">
    <id>{id}</id>
    <version>{version}</version>
    <title>MAUI-NT AI</title>
    <authors>Gianluca Pivato, Ice Tea Group</authors>
    <owners>IceTeaGroup</owners>
    <copyright>Copyright (c) Ice Tea Group LLC</copyright>
    <description>Device.AI for MAUI-NT: the on-device language model of the phone or tablet (Gemini Nano on Android, Apple Intelligence on iOS) as a Microsoft.Extensions.AI IChatClient. No cloud service, no API key. Status, model download, one-line questions, streaming and the IChatClient API.</description>
    <summary>The on-device language model (Gemini Nano, Apple Intelligence) for MAUI-NT applications.</summary>
    <license type="expression">MIT</license>
    <projectUrl>https://github.com/iceteagroup/MAUI-NT</projectUrl>
    <repository type="git" url="https://github.com/iceteagroup/MAUI-NT" />
    <readme>README.md</readme>
    <icon>iceteagroup-icon.png</icon>
    <tags>MAUI MAUI-NT Android iOS AI LLM on-device Gemini-Nano Apple-Intelligence Foundation-Models Microsoft.Extensions.AI IChatClient</tags>
    <requireLicenseAcceptance>false</requireLicenseAcceptance>
    <dependencies>
{groups}    </dependencies>
  </metadata>
  <files>
    <file src="**" />
  </files>
</package>''')
PY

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
