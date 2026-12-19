# UI tests of your application

`MauiNt.Testing.HeadlessApp` runs your app on the headless platform: no display, no window manager, the same pixels on
every machine, in any test framework. Input goes through the window as a desktop delivers it, so hit testing, gestures,
commands, focus, bindings and drawing run as they do for a user.

```csharp
using MauiNt.Testing;

[Fact]
public void GreetsTheUser()
{
    using var app = HeadlessApp.Start(MauiProgram.CreateMauiApp);   // starts the app once, later calls join it
    app.Type("NameEntry", "Linus");               // x:Name or AutomationId; focuses, types a key at a time
    app.Click("OkButton");                        // or app.Click(element)
    Assert.Equal("Hello, Linus", app.Find<Label>("Status").Text);
    app.Press("Ctrl+S");                          // keys on the focused element of the newest window
    app.WaitUntil(() => viewModel.IsSaved);       // runs the UI loop until true
    File.WriteAllBytes("main.png", app.Screenshot());
}

[Fact]
public void EditsACustomer()
{
    using var app = HeadlessApp.Start(MauiProgram.CreateMauiApp);
    var window = app.Show(new CustomerPage(new CustomerViewModel()));   // closed when app is disposed
    ...
}
```

| Member | What it does |
| --- | --- |
| `Start(createMauiApp)` | The first call of the process starts the app and waits for its first window; later calls join it. |
| `Show(page)` | Opens a window with a page; it closes when the instance is disposed. |
| `Find(name)`, `Find<T>(name)` | An element of a shown window by x:Name or AutomationId (the newest window first). |
| `Click`, `DoubleClick` | Pointer input at the middle of an element (or at a point of it). |
| `Type(element, text)`, `Press(keys)` | Keyboard input: text a key at a time; keys such as `Enter`, `Alt+F4`, `Shift+Tab`. |
| `DoEvents()`, `WaitUntil(condition, timeout)` | Runs pending work: input, layout, bindings, dispatched actions, timers, drawing. |
| `Screenshot(window)` | The window's frame drawn now, as PNG bytes. |
| `Windows`, `Application` | The shown windows and the MAUI application. |

MAUI starts once per process, on the thread of the first `Start`: run the UI tests of an assembly one after the other on
that thread (xUnit: `[assembly: CollectionBehavior(DisableTestParallelization = true)]`). An exception a handler throws
on the UI thread is thrown again by the call that ran it, so the test fails with it.

The accessibility audit fits the same tests:

```csharp
Assert.DoesNotContain(MauiNt.Automation.AccessibilityAudit.Run(page),
    i => i.Severity == MauiNt.Automation.AccessibilitySeverity.Error);
```

`samples/FluentMarkup` runs these calls with `dotnet FluentMarkup.dll --headless-test`.
