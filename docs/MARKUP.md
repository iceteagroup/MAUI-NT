# Fluent markup

MAUI user interfaces written as C# expressions instead of XAML, in the style of C# Markup
(CommunityToolkit.Maui.Markup): the layout, the bindings, the styles and the event handlers in one expression that
reads like the tree it builds. Namespace `MauiNt.Markup`, in MauiNt.Modern (`src/NT/MauiNt.Modern/Markup`), which
every MAUI NT application references: nothing to install, one using to opt in. XAML and markup mix freely.

WinForms-NT (`System.Windows.Forms.Markup`, iceteagroup/WinForms-NT docs/MARKUP.md) and WPF NT
(`System.Windows.Controls.Markup`, iceteagroup/WPF-NT docs/MARKUP.md) have their own layers with the same method names
where the frameworks share a concept (cells, alignment, bindings, styles, themes): markup reads alike on the three
stacks. Each layer is written for its framework and its controls; no code is shared.

```csharp
using MauiNt.Markup;
using static MauiNt.Markup.GridSize;

new Grid()
    .Columns(Auto, Star)
    .Rows(Auto, Auto, Star)
    .Children(
        new Label().Text("Name").Cell(0, 0).CenterVertical(),
        new Entry().Bind(nameof(Customer.Name)).Cell(0, 1),
        new CheckBox().Bind(nameof(Customer.Vip)).Cell(1, 1),
        new Button().Text("Save").BindCommand(nameof(CustomerViewModel.Save)).Cell(2, 1).End().Top())
    .DataContext(viewModel);
```

![samples/FluentMarkup](images/markup/fluent-markup-light.png)

samples/FluentMarkup: a customer editor and a small dashboard (modern controls included), the application and the page
in markup (`Program.cs` with its own `Main`, `MainPage.cs`, no XAML), light and [dark](images/markup/fluent-markup-dark.png).
`FluentMarkup --check` runs the checks of the layer (`MarkupChecks.cs`) in the started application, headless, and
exits with 0 when they pass.

## CommunityToolkit.Maui.Markup

The toolkit has methods with some of the same names (`Bind`, `BindCommand`, `Row`, `Column`, `Center`, `Font`,
`Bold`, `Text`...). The two do not conflict unless a file imports both namespaces; then the calls are ambiguous. Use
one of the two per file (or per project). Differences from the toolkit: every property, collection and event has a
method (generated, below), the modern controls included; grid sizes are `Columns(Auto, Star)` on the grid rather than
`Columns.Define(...)`; `Margin` and `Padding` take numbers directly (the toolkit's `Margins`/`Paddings`).

## How it works

Every method is an extension method on `T`, constrained to the type that has the property, and returns the element
it was called on, as `T`: `new Label().Text("OK")` is still a `Label`, so the chain keeps going and the result goes
where a `Label` is expected. A method can have the name of a property (`Text`, `Margin`, `Value`): C# looks for an
extension method when a property is called like a method.

Two parts:

- **Generated** (`Markup/Generated/*.g.cs`, by `eng/NT/tools/markup-gen.sh`): for every public element of
  `Microsoft.Maui.Controls` and `Microsoft.Maui.Controls.Shapes` and every modern control and item model
  (`MauiNt.Modern`),
  - a setter per settable property: `.Text("OK")`, `.Value(42)`, `.TextColor(Colors.Red)`, `.ItemsSource(rows)`;
    a `bool` setter defaults to `true` (`.IsPassword()`, `.ShowDot()`);
  - an adder per get-only collection property (a collection the element owns): `.Children(a, b)`,
    `.Items("Red", "Green")` (picker), `.Series(...)`, `.Thresholds(...)`, `.GestureRecognizers(...)`; a settable
    collection (`ItemsSource`, `Categories`) has its setter only;
  - two helpers per event: `.OnClicked(b => ...)` (the element, typed) and, when the event has its own arguments,
    `.OnValueChanged((slider, e) => ...)`. A lambda or a method (`.OnClicked(SaveClicked)` with
    `void SaveClicked(Button b)`).

  Obsolete and editor-hidden members are left out, and so are brushes, geometries, styles, triggers, behaviors and
  effects. Run `eng/NT/tools/markup-gen.sh` after adding or changing public properties or events.
- **Hand-written** (`Markup/*.cs`): what needs more than a property, below.

## The methods

| Group | Methods | Notes |
|---|---|---|
| Any object | `Assign(out var x)`, `Invoke(x => ...)` | keep a reference; run any code in the chain |
| Size | `Size(w, h)`, `Size(s)`, `Width(w)`, `Height(h)`, `MinimumSize(w, h)`, `MaximumSize(w, h)` | the size requests (`WidthRequest`...) |
| Spacing | `Margin(all)`, `Margin(horizontal, vertical)`, `Margin(left, top, right, bottom)`, the same for `Padding` | `Padding` sets the element's own padding property (layouts, `Border`, `Label`, `Button`, pages) |
| Colors and fonts | `Background(Color)`, `Foreground(Color)`, `Font(family, size, bold, italic)`, `Bold()`, `Italic()` | `Background` is `BackgroundColor`, `Foreground` the `TextColor`; the generated `Background(Brush)` too |
| Tooltip | `ToolTip("text")` | `ToolTipProperties.Text` |
| Children and taps | `Children(IEnumerable<IView>)`, `OnClick(...)` on buttons, `OnTapped(...)` on any view | the generated `Children(...)`, `Content(...)`; `OnClick` is `OnClicked` with the name of the other stacks |
| Grid | `Rows(...)`, `Columns(...)` on a `Grid`; `Row(r)`, `Row(r, span)`, `Column(c)`, `Column(c, span)`, `RowSpan(n)`, `ColumnSpan(n)`, `Cell(row, column)` | sizes: `GridSize` |
| Alignment | `Center()`, `CenterHorizontal()`, `CenterVertical()`, `Fill()`, `FillHorizontal()`, `FillVertical()`, `Start()`, `End()`, `Top()`, `Bottom()`, `CenterContent()` (labels) | `HorizontalOptions` and `VerticalOptions`; they combine: `.End().Bottom()` |
| Bindings | `Bind(path)`, `Bind(property, path)`, `BindCommand(path)`, `DataContext(x)` | and the generated `BindingContext(x)`; below |
| Styles | `Style<T>` | the generated `.Style(style)` takes it; below |
| Themes | `Themed((e, dark) => ...)`, `AppTheme(property, light, dark)`, `DynamicResource(property, key)` | below |

MAUI has no dock panel: there are no `DockTop()`... methods (WinForms-NT and WPF NT have them).

### Grid sizes

`GridSize` is `Auto`, `Star` or `Stars(n)` or a number of device-independent units (an `int` or a `double` converts,
and so does a `GridLength`). With `using static MauiNt.Markup.GridSize;`, `.Columns(Auto, Star, Stars(2), 120)`.
`Cell` takes the row first, as grid coordinates do. The cells are attached properties (`Grid.Row`...), set before the
view is in the grid.

### Bindings

MAUI bindings (`SetBinding`) to the binding context (`BindingContext`, inherited; `.DataContext(x)` sets it with the
name the other stacks use) or to a source.

- `.Bind(path)` binds the element's default property: `Text` (labels, entries, editors, search bars, spans),
  `IsChecked` (check boxes, radio buttons), `IsToggled` (switches), `Value` (sliders, steppers, the modern gauges,
  `KpiPanel`, `NumericUpDown`), `SelectedItem` (pickers), `Date` and `Time`, `Progress`, `Source` (images),
  `IsRunning`, `ItemsSource` (collection views), else the first of `Value`, `Text`, `IsChecked`, `SelectedItem`,
  `ItemsSource`, `Content` the type has (`MarkupExtensions.DefaultBindingProperty`).
- `.Bind(property, path)` binds another property: `.Bind(VisualElement.IsVisibleProperty, nameof(Customer.Vip))`.
- Options, by name: `source:` binds to an object instead of the binding context; `convert:` and `convertBack:` convert
  the values (`Func<object?, object?>`), or `converter:` (an `IValueConverter`) and `converterParameter:`; `format:`
  is the `StringFormat` (`"{0:N0} €"`); `mode:` as in MAUI.
- `.BindCommand(path, parameter)` binds the `Command` of a button, an image button, a menu item, a gesture...

### Typed bindings

The path can be a lambda instead of a string: the compiler checks it, and renaming the property renames the binding.

```csharp
new TextBox().Bind((Customer c) => c.Name)                     // = .Bind("Name")
new Label().Bind((Order o) => o.Customer.City)                  // = .Bind("Customer.City")
new CheckBox().Bind(CheckBox.IsCheckedProperty, (Customer c) => c.Vip)
new Button().BindCommand((CustomerViewModel vm) => vm.Save)    // any ICommand, e.g. CommunityToolkit.Mvvm's IRelayCommand
```

The lambda is never called. The compiler passes its text (`[CallerArgumentExpression]`) and the path is read from it
(`BindingPath.FromLambda`), so there is no expression tree and no reflection: nothing for the trimmer or Native AOT to
keep. Write the lambda in the call, as a chain of properties from its parameter (`?.` and `!` are allowed; calls, casts
and indexers are not: use a string path for those). The other parameters are those of the string overloads. The three
NT stacks have the same methods.


### Hot reload

A page or content view that writes its content in `Build()` and implements `IMarkupView` is rebuilt when hot reload
(`dotnet watch`, Visual Studio's or Rider's Hot Reload) applies a code change: its content is cleared and `Build()`
runs again on the UI thread, so a change to the layout, a style or a handler shows without restarting. The view model
stays, and the bindings connect to it again.

```csharp
sealed class MainPage : ContentPage, IMarkupView
{
    readonly CustomerViewModel _customer = new();

    public MainPage() => Build();

    public void Build() => this.DataContext(_customer).Content(new VerticalStackLayout().Children(
        new Entry().Bind((CustomerViewModel c) => c.Name),
        new Button().Text("Save").BindCommand((CustomerViewModel vm) => vm.SaveCommand)));
}
```

`MarkupHotReload.Updated` is raised after each rebuild; `MarkupHotReload.Rebuild(view)` rebuilds a view by hand.

### MVVM with CommunityToolkit.Mvvm

The recommended view model is [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/)'s:
its source generators write the properties with change notification and the commands, with no reflection, so the view
model trims and compiles ahead of time like the typed bindings do. `samples/FluentMarkup` uses it.

```csharp
// <PackageReference Include="CommunityToolkit.Mvvm" Version="8.4.2" />
public sealed partial class CustomerViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CreditUse))]
    public partial decimal CreditUsed { get; set; }

    public double CreditUse => ...;

    [RelayCommand]                      // generates SaveCommand
    private void Save() => ...;
}

new Entry().Bind((CustomerViewModel c) => c.Name),
new Button().Text("Save").BindCommand((CustomerViewModel vm) => vm.SaveCommand),
```

### Styles

`Style<T>` builds a MAUI `Style` with target type `T` from setters (`(property, value)` pairs), `Set`, `SetResource`
(a dynamic resource: a theme token such as `"Nt.Accent"`), `BasedOn` and `ApplyToDerivedTypes`; it converts to
`Style`.

```csharp
static readonly Style<Label> FieldLabel = new(
    (View.VerticalOptionsProperty, LayoutOptions.Center),
    (View.MarginProperty, new Thickness(0, 6, 12, 6)));

new Label().Text("Name").Style(FieldLabel);
```

An element's `Style` replaces the theme's implicit style for its type (docs/THEMES.md: the NT themes style the MAUI
controls implicitly); base the style on it or set a few values directly (`.Foreground(...)`, `.Bold()`) to keep it.

### Themes

- `.Themed((element, dark) => ...)` runs now and whenever the NT theme or its light or dark variant changes
  (the theme applied, `Application.RequestedThemeChanged`), with whether it is dark. The element is held weakly.
- `.AppTheme(property, light, dark)` is MAUI's `SetAppTheme`; `.DynamicResource(property, "Nt.Accent")` follows a theme
  token (docs/THEMES.md).
- The theme itself: `Application.ThemeMode` (`"Fluent"`, `"Fluent.Dark"`, docs/THEMES.md), `Application.UserAppTheme`. The modern
  controls follow it by their palette names (docs/MODERN.md).

## The same markup on WinForms-NT and WPF NT

| MAUI NT | WinForms-NT | WPF NT |
|---|---|---|
| `Grid` + `Rows`/`Columns`/`Cell` | `TableLayoutPanel` + the same methods | `Grid` + the same methods |
| `Children(...)`, `Content(...)`, `Text(...)` | `Children(...)` (`Controls`), `Text(...)` | `Children(...)`, `Content(...)`, `Text(...)` |
| `Background`, `Foreground` (`Color`) | `Background`, `Foreground` (`System.Drawing.Color`) | `Background`, `Foreground` (`Color` or `Brush`) |
| `HorizontalOptions`/`VerticalOptions` | anchors | `HorizontalAlignment`/`VerticalAlignment` |
| none (no dock panel) | `DockTop()`... (`DockStyle`) | `DockTop()`... (`DockPanel`) |
| `Bind(path)` with `DataContext(...)`/`BindingContext(...)` | `Bind(path)` with `DataContext(...)` (Windows Forms bindings) | `Bind(path)` with `DataContext(...)` (WPF bindings) |
| `Style<T>` (a MAUI `Style`) | `Style<T>` (setters as code) | `Style<T>` (a WPF `Style`) |
| `Themed((e, dark) => ...)` | `Themed((c, dark) => ...)` | `Themed((e, dark) => ...)` |
| `OnClicked(...)` (and `OnClick`), every event | `OnClick(...)`, every event | `OnClick(...)`, every event |
