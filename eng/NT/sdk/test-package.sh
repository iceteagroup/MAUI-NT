#!/usr/bin/env bash
# Copyright (c) Ice Tea Group LLC.
# Licensed under the MIT license.
#
# Builds and runs a small MAUI app outside the repository against the newest package in artifacts/packages/NT
# (eng/NT/sdk/pack-sdk.sh), in both forms: Microsoft.NET.Sdk with <PackageReference Include="IceTeaGroup.MAUI-NT" Version="*-*" />
# (the recommended one) and <Project Sdk="IceTeaGroup.MAUI-NT/<version>">. The app is plain MAUI (MauiProgram, App.xaml with
# ThemeMode, a XAML page, Application.EnableMcp); each run must start headless and quit cleanly.
#
#   eng/NT/sdk/test-package.sh [--keep]
set -euo pipefail
root="$(cd "$(dirname "$0")/../../.." && pwd)"
dotnet="${DOTNET:-dotnet}"
feed="$root/artifacts/packages/NT"
# In NuGet.config, a path that NuGet on Windows understands (C:/..., not Git Bash's /c/...).
[ ! -d "$feed" ] || feed="$(cd "$feed" && { pwd -W 2>/dev/null || pwd; })"
package="$(ls -t "$feed"/IceTeaGroup.MAUI-NT.[0-9]*.nupkg 2>/dev/null | head -1)"
[ -n "$package" ] || { echo "no package in $feed: run eng/NT/sdk/pack-sdk.sh" >&2; exit 1; }
version="$(basename "$package" .nupkg)"; version="${version#IceTeaGroup.MAUI-NT.}"
work="$(mktemp -d)"
[ "${1:-}" = "--keep" ] || trap 'rm -rf "$work"' EXIT
export NUGET_PACKAGES="$work/packages"

write_app() {
  local dir="$1"
  mkdir -p "$dir"
  cat > "$dir/NuGet.config" <<XML
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
XML
  cat > "$dir/MauiProgram.cs" <<'CS'
namespace PackageApp;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		Application.EnableMcp();
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();
		return builder.Build();
	}
}
CS
  cat > "$dir/App.xaml" <<'XML'
<?xml version="1.0" encoding="utf-8" ?>
<Application xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             x:Class="PackageApp.App"
             ThemeMode="Material" />
XML
  cat > "$dir/App.xaml.cs" <<'CS'
namespace PackageApp;

public partial class App : Application
{
	public App() => InitializeComponent();

	protected override Window CreateWindow(IActivationState? activationState) => new(new MainPage()) { Title = "Package app" };
}
CS
  cat > "$dir/MainPage.xaml" <<'XML'
<?xml version="1.0" encoding="utf-8" ?>
<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml"
             x:Class="PackageApp.MainPage">
  <VerticalStackLayout Padding="24" Spacing="12">
    <Label Text="Hello from the MAUI-NT package" FontSize="24" />
    <Button x:Name="Greet" Text="Greet" Clicked="OnGreet" />
  </VerticalStackLayout>
</ContentPage>
XML
  cat > "$dir/MainPage.xaml.cs" <<'CS'
namespace PackageApp;

public partial class MainPage : ContentPage
{
	public MainPage() => InitializeComponent();

	void OnGreet(object? sender, EventArgs e) => Greet.Text = "Hello!";
}
CS
}

run_app() {
  local name="$1" dir="$work/$1"
  echo "== $name"
  "$dotnet" build "$dir" -v q -nologo -p:RootNamespace=PackageApp
  MAUINT_PLATFORM=headless "$dotnet" "$dir/bin/Debug/net10.0/PackageApp.dll" --do "click Greet" --do "expect Greet Text Hello!" --do "shot $work/$name.png"
}

write_app "$work/package-reference"
cat > "$work/package-reference/PackageApp.csproj" <<XML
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
XML
run_app package-reference

write_app "$work/project-sdk"
cat > "$work/project-sdk/PackageApp.csproj" <<XML
<Project Sdk="IceTeaGroup.MAUI-NT/$version">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
</Project>
XML
run_app project-sdk

echo "package test: OK ($version)"
