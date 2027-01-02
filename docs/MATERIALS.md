# Materials

Any view can be made of a material in place of its background: glass, metal, wood, leather and
others. WinForms-NT and WPF-NT have the
same materials with the same names.

```xml
<Border Nt.Material="Glass" StrokeShape="RoundRectangle 23">...</Border>
<Button Nt.Material="Metal" Text="Start" />
<Grid Nt.CornerRadius="12">
    <Nt.Material>
        <FrostedGlassMaterial Blur="12" />
    </Nt.Material>
</Grid>
```

```csharp
toolbar.Material = new GlassMaterial();
details.Material = new FrostedGlassMaterial { Blur = 12 };
side.Material = new AcrylicMaterial { Tint = Colors.White.WithAlpha(0.5f) };
header.Material = new MetalMaterial { Color = Colors.Gold, Finish = MetalFinish.Polished };
card.Material = new LeatherMaterial { Stitched = true };
footer.Material = null; // its own background
```

The types are in `Microsoft.Maui.Controls`, so XAML needs no prefix. `Material` is a property that the class `Nt` adds to
`View` (C# 14); in older C#, call `Nt.SetMaterial(view, material)`. The names in XAML are
`Glass`, `FrostedGlass`, `Acrylic`, `Metal`, `Wood`, `CarbonFiber`, `Leather`, `Paper`, `Stone`, `Plastic`, `Soft`,
`Holographic` and `None`. Styles can set `Nt.Material` too.

![Metal, wood, carbon fiber, leather, paper, stone, plastic, soft and holographic surfaces](images/materials/opaque.webp)

| Material | Looks like | Light or dark |
| --- | --- | --- |
| `GlassMaterial` | clear glass that bends what is behind its edge, for everything that floats over the content | follows what is behind it |
| `FrostedGlassMaterial` | a `GlassMaterial` with more blur and tint, for panels with a lot of text | as the theme |
| `AcrylicMaterial` | a strong blur and a tint, flat, without the edge and the light of glass | as the theme |
| `MetalMaterial` | a brushed or polished plate | as its color |
| `WoodMaterial` | a board with its grain; oak, or walnut, ash and others with a color | as its color |
| `CarbonFiberMaterial` | woven fiber under a clear coat | as its color |
| `LeatherMaterial` | a fine grain, with a seam along the edge on request | as its color |
| `PaperMaterial` | a slightly rough, matte sheet | as its color |
| `StoneMaterial` | marble with veins, slate or concrete | as its color |
| `PlasticMaterial` | glossy or matte plastic | as its color |
| `SoftMaterial` | a surface of the color of what it lies on, raised or pressed in | as its color |
| `HolographicMaterial` | a foil that shines in all colors | as its color |

Nothing shows through the materials from `MetalMaterial` on (`OpaqueMaterial`); glass and acrylic are a `BackdropMaterial`.

| Property | Of | Default | Meaning |
| --- | --- | --- | --- |
| `Tint` | glass, acrylic | its own | the color over what is behind; `Transparent` for none |
| `TintOpacity` | glass, acrylic | that of the tint | 0 (clear) to 1 (solid), with the light or dark tint of the material too |
| `Appearance` | glass, acrylic | `Automatic` | `Light` and `Dark` fix it |
| `Blur` | glass, acrylic | 3, 8 (frosted), 20 (acrylic) | in units |
| `Refraction` | glass | 0.8 | how far the edge bends the picture: 0 not at all, 1 a lot |
| `Thickness` | glass | 15 | the width of the bent edge, in units |
| `Highlight` | all but acrylic | 0.85 | the light on the rim, 0 to 1 |
| `Saturation` | glass | 1.35 | of what is behind; 1 keeps it |
| `Color` | all but glass, acrylic | null, its own | any color; that of what it lies on for `SoftMaterial` |
| `Finish` | metal | `Brushed` | `MetalFinish.Polished` mirrors a horizon |
| `Finish` | plastic | `Glossy` | `PlasticFinish.Matte` has no reflection |
| `Kind` | stone | `Marble` | `StoneKind.Slate` and `StoneKind.Concrete` |
| `Stitched` | leather | `false` | a seam along the edge |
| `Pressed` | soft | `false` | pressed in, not raised |

Views can share a material, as a resource. To change a property of it repaints all of them.

## Materials of your own

A material is two classes: a style of System.Drawing-NT, which draws it, and a small class of MAUI-NT, which a view can have.
`Color`, `Highlight`, `Tint`, the shadow, black or white text and the solid surface come with the base classes.

```csharp
class BrickStyle : SurfaceStyle
{
    protected override Color DefaultColor => Color.Firebrick;

    protected override void Paint(Graphics graphics, GraphicsPath shape, RectangleF bounds, float cornerRadius) { ... }
}

class BrickMaterial : OpaqueMaterial
{
    public static readonly BindableProperty MortarProperty =
        BindableProperty.Create(nameof(Mortar), typeof(Color), typeof(BrickMaterial), Colors.LightGray);

    public Color Mortar { get => (Color)GetValue(MortarProperty); set => SetValue(MortarProperty, value); }

    protected override SurfaceStyle CreateStyle() => new BrickStyle { JointColor = ... };
}
```

```xml
<Border>
  <Nt.Material><local:BrickMaterial Color="Gray" /></Nt.Material>
</Border>
```

A material that shows what is behind the view derives from `BackdropMaterial`, and its style from `BackdropStyle`. Its
`Paint` gets a copy of the picture behind the view, and runs whenever something behind it changes: keep it fast. It
follows what is behind it (light or dark) unless `Appearance` fixes that. Derive from `GlassMaterial` instead to change
only the settings of glass.

Return a new style from `CreateStyle` every time. [samples/CustomMaterials](../samples/CustomMaterials) has the bricks and
ribbed glass. The same style works in WinForms-NT and WPF-NT; only the small material class is another one there.

![A card of bricks, and ribbed glass over a text](images/materials/custom.png)

## Which views

Layouts, `Border`, `ContentView`, `Button`, `Label` and the other views that draw a background. The corners are those of the
view: the `StrokeShape` of a `Border` (a round rectangle or an ellipse), the `CornerRadius` of a `Button`, and
`Nt.CornerRadius` on the others. A `Border` still draws its `Stroke`.

## What is on a material

- Labels, radio buttons and the text of a button with a material are black or white with it, unless they have a color of
  their own. Others take the color from `{DynamicResource Nt.MaterialForeground}`, which each view with a material has in
  its resources.
- `Nt.IsMaterialDark` is a bindable property that tells whether the surface is dark now, for images and triggers. Glass
  changes with a short fade, at once with reduced motion.

## When it is solid

Materials show in every theme. Glass and acrylic are a solid surface in the theme's color, with a line around it:

- with increased contrast (macOS and iOS) or high contrast (Windows, Linux); the others too;
- with reduced transparency (macOS and iOS: Reduce transparency; Windows: transparency effects off; a browser's
  `prefers-reduced-transparency`);
- with `Nt.PreferSolid`, which is on by default over a remote connection: a picture that moves behind glass costs about
  twice the data there.

`Nt.IsMaterialActive` tells which it is.

## Limits

Use glass for what floats over the content, not for the content, and do not put glass on glass. The bars of
`NavigationPage`, `TabbedPage` and `Shell` are beside the content, with nothing behind them, and stay solid.

The styles of the themes for toolbars, buttons and panels that float over the content, with the material the theme has for
them, are in [THEMES.md](THEMES.md#what-floats-over-the-content). `samples/FluentMarkup/MaterialChecks.cs` checks the
materials; `samples/PhotoEditor` uses them, and `samples/Orrery` is a page made of them.
