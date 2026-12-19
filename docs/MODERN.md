# Modern controls

The modern controls of Wisej.NET, as the NT frameworks have them, for MAUI:
assembly `MauiNt.Modern` (`src/NT/MauiNt.Modern`), namespace `MauiNt.Modern`, mapped into MAUI's default XAML
namespace, so they are used without a prefix like MAUI's own controls (`<KpiPanel/>`, `<ChartView/>`). They are
also under `http://schemas.iceteagroup.com/maui-nt/modern` (prefix `m`). Every MAUI NT application references them
through the host (`MauiNt`).

## Approach

* **Self-drawn.** Each control is a `GraphicsView` that draws itself with Microsoft.Maui.Graphics (`ModernView`): one
  look on every backend, measured from its content, hover and press tracked per part (chips, segments, slices,
  steps), tooltips with the value under the pointer.
* **Names and palette.** Control, property, event and palette names follow the other NT frameworks, so the same
  palette resource (`"ChipLabel.Success"`, `"KpiPanel.Background"`, ...) restyles a control in all three. Where MAUI
  already has a type with the name, the control is renamed: Wisej's `Stepper` is `ProgressStepper` (MAUI's `Stepper` is
  a numeric up/down) and its layout property is `Arrangement`; `Timeline` is `ActivityTimeline` as in MAUI NT; KPI
  panels' `Visual` is `Indicator` (MAUI's `VisualElement.Visual`).
* **Colors.** `ModernTheme.Get(element, name, light, dark, token)`: a `Color` or `SolidColorBrush` resource with the
  palette name, on the control, a parent or the application, wins; otherwise the applied NT theme's token
  (`Accent`, `Success`, `MutedForeground`, `ViewBackground`, ...), so the controls follow Fluent, Material, iOS,
  Bootstrap, Breeze and Aero2 in light and dark; without a theme, the Wisej defaults. Controls redraw when the theme or
  the variant changes.

## Controls

| Group | Controls |
| --- | --- |
| Visual | `ChipLabel`, `ChipGroup`, `Avatar`, `AvatarGroup`, `SegmentedButton`, `MeterBar`, `RadialGauge`, `Sparkline`, `KpiPanel`, `HeatmapCalendar`, `ChartView` (line, spline, area, column, bar, stacked column and bar, pie, donut, scatter), `EmptyState` |
| Workflow | `ProgressStepper` (horizontal, bars, vertical), `ActivityTimeline`, `KanbanBoard`, `GanttView`, `SchedulerView` |
| Visual (structure) | `OrgChart` |
| Feedback | `InfoBar`, `Notifications` (toasts over the window: `Notifications.Show(this, "Saved", severity: InfoBarSeverity.Success)`) |
| Inputs | `RatingControl` (halves, hover preview, read-only), `ColorPicker` (saturation and value square, hue and alpha bars, hex, presets), `NumericUpDown` (clamped, rounded, formatted), `AutoSuggestBox` (suggestions from `ItemsSource` or `SuggestionsRequested`) |
| Business | `ActionCard`, `ApprovalTrail` (approve and reject the pending step), `DiffViewer` (two versions of a record, field by field, with revert), `DropZone` (files dropped from the system or picked, with type, size and count limits), `QueryBuilder` (field, operator and value rows; `Matches`, `Filter`), `MapView` (OpenStreetMap or any tile URL, pins, clusters, pan and zoom) |
| Navigation | `CommandPalette` (a searchable list of commands over the window; every word must match title, category or keywords) |
| Common | `ModernOverlay` (shows a view over an element's window, modal or not), `SuggestionList` (the drawn list of the last two) |

Every control publishes its actions and data to automation (docs/MCP.md): `maui-nt mcp invoke City set_text Mi`,
`maui-nt mcp invoke City choose Milan`, `maui-nt mcp read CommandPaletteList`. The content of an overlay (a suggestion
list, the palette, the toasts) is in the tree as its elements, like the page's.

Every NT modern control is here, except those MAUI already has (navigation bars and
tabs are Shell's, breadcrumbs and tree views are left to the application).

Files dragged from the system reach the view under the pointer that implements `IMgFileDropTarget` (DropZone does).

The gallery sample (`samples/MauiNtGallery`) shows every control under every theme (`MAUINT_GALLERY_PAGE=Charts`
opens a page, `MAUINT_THEME=Material.Dark` picks a theme).

![Visual](images/modern/visual.png)
![Charts](images/modern/charts.png)
![Dashboard in six themes](images/modern/dashboard-themes.png)
![Inputs: the command palette](images/modern/inputs.png)
![Business controls](images/modern/business.png)
![Map](images/modern/map.png)
