#!/usr/bin/env bash
# Regenerates src/NT/MauiNt.Modern/Markup/Generated (the generated fluent markup methods, docs/MARKUP.md) from the
# public API of MAUI's controls and of the modern controls. The generated files are deleted first: the generator
# builds MauiNt.Modern, which must not depend on the previous output.
set -euo pipefail
root="$(cd "$(dirname "$0")/../../.." && pwd)"
rm -f "$root"/src/NT/MauiNt.Modern/Markup/Generated/*.g.cs
dotnet run --project "$root/eng/NT/tools/markup-gen" -- "$root/src/NT/MauiNt.Modern/Markup/Generated"
