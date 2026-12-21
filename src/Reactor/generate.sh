#!/usr/bin/env bash
# Regenerates MauiNt.Reactor/Generated (the property and event keys, the fluent methods and the factories, docs/REACTOR.md)
# from the public API of the IceTeaGroup.MAUI-NT package the adapter builds against. Needs a checkout of
# iceteagroup/NT-Reactor (the generator, tools/reactor-gen): next to this repository, or NT_REACTOR=<folder>.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
reactor="${NT_REACTOR:-$here/../../../NT-Reactor}"
# Restore the adapter so that the package is in the NuGet cache, then read its lib folder.
dotnet restore "$here/MauiNt.Reactor" >/dev/null
version="$(sed -n 's:.*<MauiNtPackageVersion[^>]*>\(.*\)</MauiNtPackageVersion>.*:\1:p' "$here/Directory.Build.props" | head -1)"
packages="${NUGET_PACKAGES:-$HOME/.nuget/packages}"
lib="$packages/iceteagroup.maui-nt/$version/lib/net10.0"
dotnet run --project "$reactor/tools/reactor-gen" -- --stack maui --lib "$lib" --out "$here/MauiNt.Reactor/Generated"
