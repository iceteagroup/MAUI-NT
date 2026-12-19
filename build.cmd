@echo off
setlocal
rem Builds MAUI NT on Windows, like build.sh: the MSBuild tasks (XamlC, source generators) first,
rem then MAUI-NT.slnx. The .NET SDK pinned in global.json ("tools": "dotnet") is downloaded into
rem .dotnet\ on first use, so no machine-wide install of that exact version is needed. Extra arguments go to
rem both "dotnet build" calls, for example:  build.cmd -c Release
cd /d "%~dp0"
call "%~dp0eng\common\dotnet.cmd" --version >nul || (echo Could not install the .NET SDK from global.json into .dotnet\ & exit /b 1)
set "DOTNET_ROOT=%~dp0.dotnet"
set "DOTNET_MULTILEVEL_LOOKUP=0"
set "PATH=%DOTNET_ROOT%;%PATH%"
dotnet build src\Controls\src\Build.Tasks\Controls.Build.Tasks.csproj %* || exit /b 1
dotnet build MAUI-NT.slnx %*
exit /b %ErrorLevel%
