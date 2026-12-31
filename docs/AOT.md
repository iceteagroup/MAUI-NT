# Native AOT

Status: **works**, from a spike on `samples/FluentMarkup` (Linux x64, .NET 11.0.100-rc.3 SDK).

Set `PublishAot` in the application's project, not on the command line: a global `-p:PublishAot=true` reaches MAUI's
netstandard2.0 projects and fails with NETSDK1207.

```xml
<PropertyGroup>
  <PublishAot>true</PublishAot>
</PropertyGroup>
```

```sh
dotnet publish samples/FluentMarkup -c Release -r linux-x64
```

Result: a **31 MB** native binary, **99** trim/AOT warnings. `FluentMarkup --check` (the markup checks) and
`FluentMarkup --headless-test` (HeadlessApp, accessibility, hot reload and telemetry checks) both pass in the native
binary.

## What it took

- **Typed bindings keep the source type's properties** (`[DynamicallyAccessedMembers]` on `TSource`). Without it the
  trimmer removes the view model's properties and three binding checks fail: MAUI's `Binding` finds the property by
  reflection at run time. With typed bindings the compiler sees which type is bound, so prefer
  `.Bind((Customer c) => c.Name)` over `.Bind("Name")` in AOT applications (or use MAUI's compiled bindings).

## What is left

The 99 warnings are mostly MAUI's own (XAML loading at run time, `Binding` with string paths); MAUI already documents
the AOT-safe subset (compiled bindings, XAML compilation). The NT layer adds few: the MCP agent's reflection, which is
a development tool.

## The backends

The NT platform layer loads its backends by name (`PlatformServices`: `MAUINT_PLATFORM`, or the display it finds), so
the trimmer dropped every backend nothing references, and a Native AOT application had only the headless one
("MAUINT_PLATFORM=X11, but MauiNt.Platform.X11.dll is not next to the application"). `MauiNt.Trimming.props` (in the
package's `buildTransitive`, and imported by the samples) roots the target system's backends whole when `PublishAot`
or `PublishTrimmed` is set: X11, Wayland and SDL on Linux, Windows and WebView2 on Windows, macOS and SDL on macOS, and
the remote backend everywhere, and on all but the browser the accessibility bridge
(docs/ACCESSIBILITY.md). With it a Native AOT application runs on X11, Wayland, Win32 or Cocoa, not only
headless: a small drawn window is a 36 MB binary that shows its first frame on X11 in about 55 ms and runs in about
48 MB.

