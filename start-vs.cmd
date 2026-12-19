@echo off
setlocal
rem Opens MAUI-NT.slnx in Visual Studio with the .NET SDK pinned in global.json.
rem
rem  1. Downloads that SDK into .dotnet\ on first use (no machine-wide install of that exact version needed).
rem  2. Builds the MSBuild tasks (XamlC, source generators) into .buildtasks\: the solution's
rem     projects load them, and Visual Studio locks them once it has, so they are built here,
rem     outside Visual Studio. Close Visual Studio before running this script again.
rem  3. Starts Visual Studio with that SDK on PATH and as its MSBuild SDK resolver directory.
rem
rem Needs Visual Studio 2022 version 17.14 or later, or Visual Studio 2026 (the .NET 10 SDK's minimum MSBuild version).
cd /d "%~dp0"
call "%~dp0eng\common\dotnet.cmd" --version >nul || (echo Could not install the .NET SDK from global.json into .dotnet\ & exit /b 1)

set "DOTNET_ROOT=%~dp0.dotnet"
set "DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR=%DOTNET_ROOT%"
set "DOTNET_MULTILEVEL_LOOKUP=0"
set "PATH=%DOTNET_ROOT%;%PATH%"

rem Every time, so a pull or a branch switch never leaves Visual Studio with missing or stale tasks;
rem when nothing changed it is an incremental build of a few seconds.
echo Building the MSBuild tasks (XamlC, source generators)...
dotnet build src\Controls\src\Build.Tasks\Controls.Build.Tasks.csproj -nologo -v q || (
  echo.
  echo Building the MSBuild tasks failed. If Visual Studio is open on this repository, close it, wait for it
  echo to exit completely ^(it locks the tasks^), and run start-vs.cmd again.
  exit /b 1
)
for %%F in (Microsoft.Maui.Core.props Microsoft.Maui.Core.targets Microsoft.Maui.Core.After.targets Microsoft.Maui.Controls.Build.Tasks.props Microsoft.Maui.Controls.Build.Tasks.targets Microsoft.Maui.Controls.Build.Tasks.dll) do (
  if not exist "%~dp0.buildtasks\%%F" (echo The build did not produce .buildtasks\%%F. & exit /b 1)
)

start "" "%~dp0MAUI-NT.slnx"
