#!/usr/bin/env bash
# Builds MAUI NT: the MSBuild tasks (XamlC, source generators) first, then the solution, whose XAML projects use them.
set -euo pipefail
cd "$(dirname "$0")"
dotnet build src/Controls/src/Build.Tasks/Controls.Build.Tasks.csproj "$@"
dotnet build MAUI-NT.slnx "$@"
