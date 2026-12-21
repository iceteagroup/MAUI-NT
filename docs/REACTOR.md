# NT Reactor

User interfaces for MAUI NT written as C# components with state, with no XAML and no designer file. A component's
`Render` returns a tree of nodes; when its state changes it renders again, and a reconciler changes only the
controls that differ. Package `IceTeaGroup.MAUI-NT.Reactor`, namespace `MauiNt.Reactor`, source in `src/Reactor`.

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

Every public control of MAUI NT, modern controls included, has a factory on `ReactorComponent`, so `Render` can
write `Button()` even where a `using` brings in the `Button` type. The same model, with the same core, is available
for the other stacks: `IceTeaGroup.WinForms-NT.Reactor`, `IceTeaGroup.WPF-NT.Reactor` and `IceTeaGroup.MAUI-NT.Reactor`.

## Hosting and navigation

- `builder.UseReactorApp<TComponent>()` makes the application's main page the component (a `ContentPage`, a
  `NavigationPage`, a `Shell` or a `TabbedPage` node).
- `ReactorView` is a `ContentView` that renders a component inside an existing XAML or code page.
- `Navigator.PushAsync(node)` pushes a page rendered from a component onto the current navigation stack, and
  `Navigator.PopAsync()` goes back. A `NavigationPage()` node with one child page keeps that page as its root.

## Children

`Children(...)` fills the view's natural child list: a layout's children, a `Shell`'s items and sections, a
`TabbedPage`'s pages. Single slots take `.Content(node)`: `ContentPage`, `ContentView`, `ScrollView`, `Border`. Grids
take `.Rows("Auto, *")`, `.Columns("*, *")` and `.Cell(row, column, rowSpan, columnSpan)` on the children.

Lists of data go through `.ItemsSource(items, item => node)` on any `ItemsView` (`CollectionView`, `CarouselView`): each
item is rendered by its own root inside a `DataTemplate`, so virtualization keeps working.

## Components, state and props

A component derives from `ReactorComponent` (no state), `ReactorComponent<TState>` or
`ReactorComponent<TState, TProps>`. `State` is created with `new()` on first use; `SetState(s => s.Count++)` changes it
and schedules a render. Renders are batched: several `SetState` calls in one event handler give one render, and dirty
components render parents first.

A component's state survives its parent's renders as long as the component stays at the same place in the tree (same
type, same key). Props are what the parent passes in on every render:

```csharp
public sealed class DetailsProps { public int Count { get; set; } }

public sealed class Details : ReactorComponent<DetailsState, DetailsProps>
{
    public override VisualNode Render() => Label().Text($"Count: {Props.Count}");
}

// in a parent's Render:
new Details { Props = { Count = State.Count } }
```

`OnMounted`, `OnWillUnmount` and `OnParametersChanged` can be overridden for work that goes with the component's life.

## Keys

Children are matched to the previous render by key, then by position among the unkeyed ones. Give items of a list
that can be reordered or filtered a key, so that each control keeps its own state (focus, selection, scroll):

```csharp
VerticalStackLayout().Children(State.Items.Select(item => Label().Text(item.Name).WithKey(item.Id)))
```

A child whose type changes at a place is replaced; one whose type stays is updated in place, and only the properties
that differ from the previous render are set. A property that a render no longer sets goes back to its default.

## Properties, events and defaults

The generated methods follow the stack's public API:

- one method per public settable property, named like the property (`.Margin(...)`, `.IsEnabled(false)`); a `bool`
  property's method takes `true` when called without a value;
- two methods per public event, `On{Event}(c => ...)` and `On{Event}((c, e) => ...)`, given the typed control;
- obsolete and editor-hidden members are left out, and an override gets no second method.

Bindable properties are set with `SetValue` (skipped when the view already has the value) and reset with `ClearValue`, so a style or inherited value comes back. CLR properties are reset through a public `Reset{Name}()` method, a `[DefaultValue]`, `TypeDescriptor`, or the value of a new instance, in that order.

Attached properties have a method named after their owner: `.GridRow(1)`, `.AbsoluteLayoutLayoutBounds(...)`.

Anything the generated methods do not cover can be set with `.Set(...)` (`.Set(Grid.RowProperty, 1)`, any bindable property).

## Your own controls

`[assembly: ReactorWrapper(typeof(...))]` asks the NT Reactor source generator, which comes with the package, for the
same methods for a control of the application or of a third-party library:

```csharp
using NT.Reactor;

[assembly: ReactorWrapper(typeof(MyApp.Badge))]

namespace MyApp;

public class Badge : Label
{
    public static readonly BindableProperty CountProperty = BindableProperty.Create(
        nameof(Count), typeof(int), typeof(Badge), 0);

    public int Count { get => (int)GetValue(CountProperty); set => SetValue(CountProperty, value); }

    [DefaultValue("Badge")]
    public string Caption { get; set; } = "Badge";

    public event EventHandler? CountChanged;
}
```

The generator writes `Badge()`, `.Count(...)`, `.Caption(...)` and `.OnCountChanged(...)` into the assembly's root
namespace; a global `using static` brings `Badge()` into every file. Members that a stack base class already has keep
the adapter's methods (`.Margin(...)`, `.FontSize(...)`), and a wrapped control deriving from another wrapped control gets
only its own members. Another assembly uses the factories with `using static {RootNamespace}.ReactorWrappers;`.

Errors: NTR001 (no NT Reactor adapter referenced), NTR002 (not a MAUI NT control), NTR003 (sealed with no public
parameterless constructor).

## Hot reload

The core registers a `MetadataUpdateHandler`: after a hot reload edit, every mounted root renders again, so a change
to a `Render` method shows at once, with the state kept.

## How it is built

- **The core** (components, state, the keyed reconciler, batched renders, hot reload) is framework-neutral and lives
  in [iceteagroup/Reactor-NT.Core](https://github.com/iceteagroup/Reactor-NT.Core), a submodule of this repository at
  `src/Reactor/core`. It is not a package of its own: `IceTeaGroup.MAUI-NT.Reactor` carries `NT.Reactor.dll` and the source generator.
- **The adapter** (`src/Reactor/MauiNt.Reactor`) gives the core the MAUI NT side: node creation, child slots, hosting and
  the property keys. It builds against the published `IceTeaGroup.MAUI-NT` package, like an application, not with the
  repository's own build.
- **The generated code** (`src/Reactor/MauiNt.Reactor/Generated`) is written by `src/Reactor/generate.sh` with the core's
  `tools/reactor-gen`, from the public API of the stack package (core/docs/GENERATOR.md). Run it after moving the
  adapter to a newer `IceTeaGroup.MAUI-NT` and commit the result.

Building from a clone:

```
git submodule update --init src/Reactor/core
dotnet build src/Reactor/samples/ReactorSample
```

## Sample and tests

`src/Reactor/samples/ReactorSample` is a counter, a form, a list from state, a child component with its own state and
a `[ReactorWrapper]` control, with navigation to a details page that takes props. Its `smoke.mcs` script drives it headless:

```
cd src/Reactor/samples/ReactorSample
dotnet build
MAUINT_PLATFORM=headless dotnet bin/Debug/net10.0/ReactorSample.dll --script smoke.mcs --out shots
```

The `reactor` workflow (`.github/workflows/reactor.yml`) builds the adapter, runs the script and packs `IceTeaGroup.MAUI-NT.Reactor`.
The core's own tests are in the core repository.
