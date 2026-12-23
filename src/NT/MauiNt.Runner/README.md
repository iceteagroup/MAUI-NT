[![MAUI-NT: the MAUI you know, on New Technology. Run the live demo in your browser, no install.](https://raw.githubusercontent.com/iceteagroup/MAUI-NT/main/docs/images/banner/banner-dark.svg)](https://maui-nt.org)

[Live demo](https://maui-nt.org) · [Gallery](https://maui-nt.org/gallery) · [Docs](https://maui-nt.org/docs/) · [Designer](https://maui-nt.org/designer)

# MAUI-NT.Runner

**Run, inspect, script, serve and drive MAUI NT applications from the command line.** maui-nt starts an application
built with [MAUI-NT](https://www.nuget.org/packages/IceTeaGroup.MAUI-NT) on any backend, theme and scale, checks what it was
built with without running it, serves it to web browsers, and is the MCP server AI agents drive it with.

![The MAUI NT gallery's standard controls page in the Fluent theme: buttons, text input, selection and range controls](https://raw.githubusercontent.com/iceteagroup/MAUI-NT/main/docs/images/remote-browser.png)

## Quick start

```sh
dotnet tool install -g IceTeaGroup.MAUI-NT.Runner --prerelease
maui-nt run MyApp.dll                          # or its folder, or its project (built first)
maui-nt run --platform x11 --theme Material.Dark MyApp.dll
maui-nt check MyApp.dll                        # frameworks, backends, themes, MCP, native libraries
maui-nt serve MyApp.dll                        # http://127.0.0.1:8080/, one instance per browser
maui-nt version
```

- **run:** the options go before the application; what follows it is passed to the application. --platform headless,
  x11, wayland, sdl, windows, macos or remote; --theme Fluent, Material, iOS, Bootstrap, Breeze, Aero2 or Native, with
  .Light or .Dark; --scale and --screen for the headless backend; --culture; -e NAME=value; -c Release for a project.
  The exit code is the application's.
- **Scripts and screenshots:** --do "&lt;command&gt;" or --script &lt;file&gt; run inside the application once it is
  idle, --shot writes a PNG at the end:

```sh
maui-nt run --platform headless --do "click Greet" --shot greet.png MyApp.dll
```

- **serve:** --port, --host, --token (auto prints a new one), --cert for HTTPS, --max-sessions, and --app /path=App.dll
  to serve several applications from one server. TLS, the token and the limits stay in the runner: the application
  never listens on the network.

## AI agents (MCP)

maui-nt mcp is a Model Context Protocol server: an agent lists the running MAUI NT applications, starts them, reads
their windows, dialogs and elements, sets properties, runs actions, types and clicks, and takes screenshots, on every
backend, headless included. The same tools work from a shell.

```sh
claude mcp add maui-nt -- maui-nt mcp          # register it with an agent
maui-nt mcp launch MyApp.dll --platform headless
maui-nt mcp list
maui-nt mcp set type:Entry Text "From the CLI"
maui-nt mcp screenshot -o shot.png
maui-nt mcp terminate
```

![A rename prompt over the gallery's standard controls page: MAUI dialogs are drawn, so agents and scripts see and answer them](https://raw.githubusercontent.com/iceteagroup/MAUI-NT/main/docs/images/mcp-prompt.png)

- **Platforms:** Linux, macOS and Windows; a framework-dependent .NET tool (one package for every platform) that runs on
  the newest .NET of the machine (.NET 10 or later).
- **What runs:** framework-dependent MAUI NT applications built for net10.0. A platform-specific build (net10.0-android,
  -ios, -maccatalyst, -windows) or an application without MAUI NT is reported by maui-nt check, which exits with 1.

Website: [maui-nt.org](https://maui-nt.org) · Documentation:
[RUNNER.md](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/RUNNER.md),
[REMOTE.md](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/REMOTE.md),
[MCP.md](https://github.com/iceteagroup/MAUI-NT/blob/main/docs/MCP.md)
· License: [MIT](https://github.com/iceteagroup/MAUI-NT/blob/main/LICENSE.txt)

Created by Gianluca Pivato (Ice Tea Group), developed together with Claude (Anthropic's AI model). Copyright (c) Ice Tea Group LLC, MIT license.
