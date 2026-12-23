[![MAUI-NT: the MAUI you know, on New Technology. Run the live demo in your browser, no install.](https://raw.githubusercontent.com/iceteagroup/MAUI-NT/main/docs/images/banner/banner-dark.svg)](https://maui-nt.org)

[Live demo](https://maui-nt.org) · [Gallery](https://maui-nt.org/gallery) · [Docs](https://maui-nt.org/docs/) · [Designer](https://maui-nt.org/designer)

# IceTeaGroup.MAUI-NT.Reactor

NT Reactor for [MAUI NT](https://maui-nt.org): applications written as C# components with state, no XAML. A
component's `Render` returns a tree of nodes; changing the state renders it again, and a reconciler changes only the
MAUI NT views that differ.

```csharp
using MauiNt.Reactor;
using NT.Reactor;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp() => MauiApp.CreateBuilder().UseReactorApp<Counter>().Build();
}

public sealed class CounterState { public int Count { get; set; } }

public sealed class Counter : ReactorComponent<CounterState>
{
    public override VisualNode Render() =>
        ContentPage().Content(
            VerticalStackLayout().Padding(new Thickness(24)).Children(
                Label().Text($"Count: {State.Count}").FontSize(24),
                Button().Text("+1").OnClicked(_ => SetState(s => s.Count++))));
}
```

Every public element of MAUI NT and its modern controls has a factory (`Button()`, `CollectionView()`, `Shell()`), a
method per property (`.Text(...)`, `.IsEnabled(false)`), two per event (`.OnClicked(b => ...)`) and one per attached
property (`.GridRow(1)`). `Navigator.PushAsync(component)` pushes a page rendered from a component. The same model
is available for WinForms NT (`IceTeaGroup.WinForms-NT.Reactor`) and WPF NT (`IceTeaGroup.WPF-NT.Reactor`).

Your own and third-party controls get the same methods from `[assembly: ReactorWrapper(typeof(MyControl))]`: the
package includes a source generator that writes them at compile time.
