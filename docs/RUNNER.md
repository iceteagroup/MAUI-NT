# maui-nt, the MAUI NT runner

`maui-nt` (src/NT/MauiNt.Runner) runs, inspects, drives and serves MAUI NT applications. It is a small
framework-dependent .NET program that needs nothing of MAUI NT to build: it shares the MCP protocol with the agent
inside MAUI NT (src/NT/MauiNt/Mcp/Protocol) and the remote backend's HTTP and WebSocket code
(src/NT/Platform/MauiNt.Platform.Remote/Transport) as linked source files. It speaks the NT frameworks' MCP protocol, so one
agent setup drives them all.

```
maui-nt run [options] <app> [arguments]   run an application on any backend
maui-nt check <app> [--json]              what it is built with, its backends, what will not run
maui-nt serve [options] <app>             serve it to web browsers (docs/REMOTE.md)
maui-nt mcp                               the MCP server for AI agents (docs/MCP.md)
maui-nt mcp <tool> [arguments]            any MCP tool from the command line
maui-nt version
```

`<app>` is `App.dll`, its apphost, its output folder, or its project folder or `.csproj` (built first, Debug unless
`-c Release`).

## Build and install

A release is on nuget.org as the .NET tool **IceTeaGroup.MAUI-NT.Runner** (command `maui-nt`), with the version of the MAUI-NT
package it belongs to:

```bash
dotnet tool install -g IceTeaGroup.MAUI-NT.Runner --prerelease
```

From this repository:

```bash
dotnet build src/NT/MauiNt.Runner                      # artifacts/bin/MauiNt.Runner/Debug/net10.0/maui-nt.dll
dotnet pack src/NT/MauiNt.Runner -p:MauiNtRunnerTool=true -c Release
dotnet tool install -g IceTeaGroup.MAUI-NT.Runner --add-source artifacts/packages/Release/NonShipping
```

## maui-nt run

Starts the application with the environment the options describe and waits for it; the exit code is the
application's (or 3 when a script step failed).

| Option | Meaning |
| --- | --- |
| `--platform <name>` | `headless`, `x11`, `wayland`, `sdl`, `windows`, `macos`, `remote` (sets `MAUINT_PLATFORM`) |
| `--theme <mode>` | `Fluent`, `Material`, `iOS`, `Bootstrap`, `Breeze`, `Aero2`, `Native`, with `.Light` or `.Dark` (`MAUINT_THEME`) |
| `--scale <n>`, `--screen <WxH>` | the headless backend's device scale and virtual screen |
| `--culture <name>` | the application's culture |
| `--mcp`, `--mcp=<name>` | turns MCP on (`MAUINT_MCP`) so agents can attach |
| `--script <file>`, `--do "<command>"` | runs a script inside the application once it is idle (docs/MCP.md, Scripts) |
| `--shot <png>`, `--out <dir>`, `--stay`, `--timeout <s>` | a screenshot at the end, where outputs go, keep running, time limit |
| `-e NAME=value` | any environment variable |
| `-c <configuration>` | the configuration a project is built with |

```bash
maui-nt run --theme Material.Dark samples/MauiNtGallery
maui-nt run --platform headless --do "click Charts" --do "print type:ChartView Title" --shot charts.png MauiNtGallery.dll
```

## maui-nt check

Reads the application's assemblies without running it and reports the .NET frameworks it asks for, the MAUI NT and
MAUI versions it was built with, the NT backends it ships (Headless, X11, Wayland, Windows, MacOS, Sdl, Remote),
whether it has the themes and the modern controls, whether MCP is on, and the native libraries it P/Invokes. A
platform-specific build (net10.0-android, -ios, -maccatalyst, -windows) or a missing MAUI NT host is an error: exit
code 1. `--json` prints the same as JSON.

```
MauiNtGallery  (artifacts/bin/MauiNtGallery/Debug/net10.0/MauiNtGallery.dll)
  frameworks        Microsoft.NETCore.App 11.0.0
  MAUI NT           11.0.20   MAUI 11.0.20
  backends          Headless, X11, Wayland, Windows, MacOS, Sdl, Remote
  themes, modern    yes, yes
  MCP               MAUINT_MCP=1 turns it on
  native libraries  libc (HarfBuzzSharp.dll), libHarfBuzzSharp (HarfBuzzSharp.dll)
  OK      runs on MAUI NT 11.0.20 with the Headless, X11, Wayland, Windows, MacOS, Sdl, Remote backends
```

## maui-nt mcp

Without arguments, the MCP server on standard input and output (`claude mcp add maui-nt -- maui-nt mcp`). With a tool
name, the same tool from a shell; results are JSON, `--raw` prints the tool's own JSON. See docs/MCP.md for the
tools.

```bash
maui-nt mcp launch MauiNtGallery.dll --platform headless
maui-nt mcp list
maui-nt mcp invoke "Standard controls" click
maui-nt mcp set type:Entry Text "From the CLI"
maui-nt mcp screenshot -o shot.png
maui-nt mcp terminate
```

## maui-nt serve

Serves the application to web browsers, one process per browser (docs/REMOTE.md).

## Exit codes

| Code | Meaning |
| --- | --- |
| 0 | done (or the application's own exit code for `run`) |
| 1 | `check` found an error; an MCP tool failed |
| 2 | wrong command line |
| 3 | a script step failed |
| 6 | `mcp`: no such application |
| 125 | the machine lacks something (a .NET runtime, a display, a free port) |
| 126 | not a MAUI NT application, or a platform-specific build |
| 127 | the application was not found |
