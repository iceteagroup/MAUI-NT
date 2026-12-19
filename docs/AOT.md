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
