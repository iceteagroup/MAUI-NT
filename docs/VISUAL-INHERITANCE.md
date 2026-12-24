# Visual inheritance

A class that is defined in XAML can derive from another class that is defined in XAML. The derived page or view shows
the content of the base class, changes it and adds to it. In Microsoft's MAUI the derived XAML can only replace the
content: an element with a name of the base class fails at run time. WPF NT has the same feature with the same rules
(iceteagroup/WPF-NT, docs/VISUAL-INHERITANCE.md).

```xml
<!-- BasePage.xaml -->
<ContentPage x:Class="App.BasePage" ...>
    <Grid x:Name="root" x:FieldModifier="protected" RowDefinitions="*,Auto">
        <VerticalStackLayout x:Name="content" x:FieldModifier="protected" />
        <HorizontalStackLayout x:Name="buttons" x:FieldModifier="protected" Grid.Row="1">
            <Button x:Name="ok" x:FieldModifier="protected" Text="OK" Clicked="OnOk" />
            <Button x:Name="cancel" x:FieldModifier="protected" Text="Cancel" Clicked="OnCancel" />
        </HorizontalStackLayout>
    </Grid>
</ContentPage>

<!-- CustomerPage.xaml: the base class is the root element -->
<local:BasePage x:Class="App.CustomerPage" xmlns:local="clr-namespace:App" ... Title="Customer">
    <Button x:Name="ok" Text="Save" Clicked="OnSave" />
    <HorizontalStackLayout x:Name="buttons">
        <Button x:Name="help" Text="Help" x:ChildIndex="0" />
    </HorizontalStackLayout>
    <VerticalStackLayout x:Name="content">
        <Entry x:Name="name" />
    </VerticalStackLayout>
</local:BasePage>
```

## Rules

- **An element with the name of an inherited element is that element.** What the XAML sets on it is applied to the
  existing object; nothing is created. It may be written directly in the root element or where it is in the base class.
- **It keeps its place** when it is written under the root or another inherited element. Written in a **new** element, it
  moves there.
- **New children are added** after the inherited ones. `x:ChildIndex` gives a position among the siblings, counted from
  0, for new and for inherited elements; past the end it means last. The positions are set in document order, when all
  elements have their parent. It works in layouts, `FormattedString`, `TabbedPage`, Shell, menus and toolbar items.
- **Handlers are added**: the handler of the base class runs first, then the one of the derived class. A handler is
  looked up in the class of its XAML, so both classes can have a private method with the same name.
- **Resources are added**: a key of the derived class hides the same key of the base class for look-ups from then on.
  A `StaticResource` in the XAML of the base class keeps the value it found.
- **Other content replaces**: content without the name of an inherited element, in a page or another element that has
  one child, takes the place of the inherited content, as setting `Content` does.
- **The type stays**: a different element type is an error (MAUIX2025, XC0069 in XamlC). A base type is allowed.
- **Access** follows the field, and MAUI's fields are **private** by default: a base class needs
  `x:FieldModifier="protected"` (or `internal`, `public`) on what derived classes change. A private element is an error
  (MAUIX2024). In a library, where the compiler doesn't see private fields, the name fails when the page is created.
- There can be several levels, classes written in code between them, and a base class in a library.
- Each class calls its own `InitializeComponent`, in its constructor, as usual. The classes can use different inflators.

Not supported: a derived class can't remove inherited elements or empty an inherited collection; names in templates,
styles and resources aren't inherited; `x:ChildIndex` does nothing in a template; a `ResourceDictionary` class can't
change what it derives from. XAML incremental hot reload doesn't patch a class that changes inherited elements: an edit
of its XAML shows when the page is created again.

## How it works

The three inflators work on the same node tree. `src/Controls/src/Xaml/InheritedElementsPass.cs`, which all of them
run before they create the values, marks the inherited elements and takes those that stay in place out of the properties
that the inflator sets. The inflators then use the field of the base class instead of a new object:

- the source generator in `src/Controls/src/SourceGen/InheritedMarkup.cs`. It also leaves the inherited names out of
  the generated fields, for all inflators. The fields of base classes in the same project come from their XAML, because
  they are generated in the same step.
- XamlC in `src/Controls/src/Build.Tasks/InheritedElements.cs`
- the runtime inflator in `src/Controls/src/Xaml/XamlLoader.Inheritance.cs`. In a designer, where the root is an instance
  of the base class, private elements are found too, with an error.

`src/Controls/src/Xaml/VisualInheritance.cs` has the few things that the generated code calls: taking an element out of
its parent, `x:ChildIndex` and the resources. Classes that don't derive from a XAML class get the same code as before.

Tests: `src/Controls/tests/Xaml.UnitTests/VisualInheritance`, for each inflator of the base and the derived class.
