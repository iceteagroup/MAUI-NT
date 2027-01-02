# Themes

MAUI NT ships a theme system (`src/NT/MauiNt.Themes`) that uses **the same theme definition format as WPF NT**
(`theme.schema.json`): a definition made with either theme builder works in both.

## Built-in families

| Family | Look |
| --- | --- |
| `Fluent` | Windows 11 (WinUI 3): 4 px corners, 32 px controls, the Windows accent |
| `Material` | Material 3: pill buttons, tonal surfaces, 40 px controls |
| `iOS` | iOS / macOS: system blue, grouped backgrounds, green switches |
| `Bootstrap` | Bootstrap 5 |
| `Breeze` | KDE Plasma Breeze (from the KDE color scheme) |
| `Aero2` | Windows 10 / classic Windows |

Each has a light and a dark variant. A **theme mode** names a family and optionally a variant:

* `Fluent` follows the system's light or dark setting;
* `Fluent.Light`, `Fluent.Dark` fix the variant;
* `Native` picks the system's family (Material on Android, iOS on Apple systems, Breeze on KDE, Fluent elsewhere);
* `light` / `dark` are `Native.Light` / `Native.Dark`;
* `None` applies no theme (the drawn controls' own look);
* the path of a theme file (`Themes/Contoso.theme.json`) registers that family and applies it.

## Using a theme

The application's `ThemeMode`, as in WPF NT (`<Application ThemeMode="...">`) and WinForms NT
(`Application.SetTheme`):

```xml
<Application xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
             x:Class="MyApp.App"
             ThemeMode="Fluent">               <!-- default: Native -->
```

At run time: `Application.Current.ThemeMode = "Material.Dark";`. The environment variable `MAUINT_THEME` overrides the
startup mode (handy for screenshots: `MAUINT_THEME=Breeze.Dark`).

Custom themes: `ThemeMode="Themes/Contoso.theme.json"`, or `ThemeFamilies.Load("Contoso.theme.json")` (or
`ThemeFamilies.Register(definition)`, namespace `MauiNt.Theming`) and then `ThemeMode="Contoso"`. A definition can
`extend` a registered family and override only some palette entries, tokens or metrics. Registering the family in use
again applies it again (the theme builder's live preview does that).

## What a theme sets

Applying a theme inserts one resource dictionary first in `Application.Resources.MergedDictionaries`, so the app's own
resources and styles always win. It contains:

* `Nt.<Token>` colors and `Nt.<Token>Brush` brushes for all 76 tokens (`WindowBackground`, `Accent`, `InputBorder`,
  `DangerSoft`, ...). They switch with the variant, so bind them with `{DynamicResource Nt.Accent}`.
* Metrics: `Nt.FontFamily` (the first installed family of the theme's list), `Nt.MonospaceFontFamily`, `Nt.FontSize`,
  `Nt.SmallFontSize`, the type scale `Nt.DisplayFontSize`, `Nt.H1FontSize` ... `Nt.H6FontSize`, `Nt.LeadFontSize`,
  `Nt.CornerRadius`, `Nt.SmallCornerRadius`, `Nt.LargeCornerRadius`, `Nt.ControlHeight` and the paddings.
  A menu and the list of a `Picker` follow them too: text of `FontSize`, `MenuItemPadding` around an item, `LargeCornerRadius` at the corners, and rows no
  lower than `ControlHeight` in a list. On Android and iOS an item is never lower than 32.
* Implicit styles for Page, NavigationPage, TabbedPage, Shell, Label, Button, ImageButton, Entry, Editor, SearchBar,
  Picker, DatePicker, TimePicker, CheckBox, RadioButton, Switch, Slider, ProgressBar, ActivityIndicator, RefreshView.
* Keyed styles: `AccentButtonStyle`, `SubtleButtonStyle`, `OutlineButtonStyle`, `DangerButtonStyle`;
  `DisplayTextStyle`, `TitleLargeTextStyle`, `TitleTextStyle`, `SubtitleTextStyle`, `LeadTextStyle`, `BodyTextStyle`,
  `BodyStrongTextStyle`, `CaptionTextStyle`, `MutedTextStyle`, `LinkTextStyle`, `MonospaceTextStyle`; `CardStyle`,
  `SurfaceStyle` (Border) and `DividerStyle` (BoxView); `FloatingBarStyle`, `FloatingPanelStyle` (Border) and
  `FloatingButtonStyle` (Button), see [What floats over the content](#what-floats-over-the-content). Use them with `{DynamicResource}` so a family switch at run time
  restyles the page.

It also sets the drawn controls' own tokens (`MgTheme.Light` / `MgTheme.Dark`), so text-field boxes, pickers, menus,
tabs, focus rings and the modern controls (`MauiNt.Modern`) match.

![The sample in six themes](images/themes.png)

## What floats over the content

Toolbars, buttons and panels that float over the content take `FloatingBarStyle`, `FloatingPanelStyle` and
`FloatingButtonStyle`. The theme says what they are made of: glass in the iOS theme, a solid surface in the others, so a
page needs no second version.

```xml
<Border Style="{DynamicResource FloatingBarStyle}" HorizontalOptions="Center" VerticalOptions="End">
    <Label Text="Edit" />
</Border>
```

The theme's materials are the resources `Nt.BarMaterial` (bars and buttons) and `Nt.PanelMaterial`, its corners
`Nt.MaterialCornerRadius`: the metrics `BarMaterial`, `PanelMaterial` (`None`, `Glass`, `FrostedGlass`, `Acrylic`, `Metal`, `Wood` and
the other names of [MATERIALS.md](MATERIALS.md))
and `MaterialCornerRadius` of a theme. An application can set the materials in its own resources:

```xml
<MetalMaterial x:Key="Nt.BarMaterial" Color="Gold" />
```

To give any other view a material, in every theme, see [Materials](MATERIALS.md).

## Theme builder

`samples/MauiNtThemeBuilder` edits a theme on top of a built-in family with the whole window as the live preview
(controls, the modern controls, a dashboard, charts; light and dark): an accent with the shades derived from it,
corner radius, type size and density on the quick page, every token's light and dark color, every metric, and the
JSON it saves. The saved file extends its base family in the shared format, so it loads in MAUI NT
(`ThemeFamilies.Load`) and in WPF NT. Command line for scripted runs and screenshots: `--base Material --accent #DB2777
--radius 10 --dark --tab Colors --preview Dashboard --open file.theme.json`.

![Theme builder](images/theme-builder.png)
