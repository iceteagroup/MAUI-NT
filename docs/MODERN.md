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
| Inputs | `RatingControl` (halves, hover preview, read-only), `ColorPicker` (saturation and value square, hue and alpha bars, hex, presets), `NumericUpDown` (clamped, rounded, formatted), `AutoSuggestBox` (suggestions from `ItemsSource` or `SuggestionsRequested`), `CalendarView` (months with a day, a range or any days selected) and `DateRangePicker` (a field with a range); see [below](#calendarview-and-daterangepicker) |
| Business | `ActionCard`, `ApprovalTrail` (approve and reject the pending step), `DiffViewer` (two versions of a record, field by field, with revert), `DropZone` (files dropped from the system or picked, with type, size and count limits), `QueryBuilder` (field, operator and value rows; `Matches`, `Filter`), `MapView` (OpenStreetMap or any tile URL, pins, clusters, pan and zoom) |
| Chat | `ChatBox` (a conversation with formatted messages, tools and controls of the application, and an input), `MarkdownView`, `HtmlView`; not in Wisej; see [below](#chatbox-markdownview-and-htmlview) |
| Scenes | `SceneView` (a 3D model, a plan or any drawing that the user turns, moves and zooms); not in Wisej; see [below](#sceneview) |
| Navigation | `CommandPalette` (a searchable list of commands over the window; every word must match title, category or keywords) |
| Animation | `Motion` (CSS-style animations and transitions for any view); see [below](#motion) |
| Common | `ModernOverlay` (shows a view over an element's window, modal or not), `SuggestionList` (the drawn list of the last two) |

Every control publishes its actions and data to automation (docs/MCP.md): `maui-nt mcp invoke City set_text Mi`,
`maui-nt mcp invoke City choose Milan`, `maui-nt mcp read CommandPaletteList`. The content of an overlay (a suggestion
list, the palette, the toasts) is in the tree as its elements, like the page's.

Every NT modern control is here, except those MAUI already has (navigation bars and
tabs are Shell's, breadcrumbs and tree views are left to the application).

Files dragged from the system reach the view under the pointer that implements `IMgFileDropTarget` (DropZone and ChatBox do).

The gallery sample (`samples/MauiNtGallery`) shows every control under every theme (`MAUINT_GALLERY_PAGE=Charts`
opens a page, `MAUINT_THEME=Material.Dark` picks a theme).

![Visual](images/modern/visual.png)
![Charts](images/modern/charts.png)
![Dashboard in six themes](images/modern/dashboard-themes.png)
![Inputs: the command palette](images/modern/inputs.png)
![Business controls](images/modern/business.png)
![Map](images/modern/map.png)

## SceneView

`SceneView` shows a `System.Drawing.Scene`: a drawing that the user turns, moves and zooms. The scene draws, and its view
(`Scene.View`) has the camera and what the mouse, the fingers and the keys do; the control only passes them on. It is in
MauiNt.Modern and needs no other package.

A scene of your own draws in its own units and says how large it is. It gets moving, zooming, throwing and clicks without
more code (the gallery's page "Scenes"):

```csharp
sealed class FloorPlan : System.Drawing.Scene
{
	protected override RectangleF ContentBounds => new(0, 0, 1200, 800);
	protected override void Draw(Graphics graphics, RectangleF visible) { /* the rooms */ }
	protected override object? HitTest(PointF point) => _rooms.Find(r => r.Bounds.Contains(point));
}

var view = new SceneView { Scene = new FloorPlan(), HeightRequest = 400 };
view.ItemClicked += (s, e) => Open((Room)e.Item);
```

A 3D model takes the package `IceTeaGroup.SystemDrawing-NT.3D`, whose `Scene3D` is a `Scene` too (`samples/Scenes3D`):

```csharp
view.Scene = Scene3D.Load("chair.glb");                      // glTF, OBJ, STL, 3MF, USDZ
((Scene3D.View)view.View!).AutoTurnSpeed = 20;               // degrees per second
```

- Dragging with the left button or one finger turns a 3D scene and moves a flat one; the right or the middle button, or
  Shift with the left one, moves both. The wheel zooms to the mouse, two fingers move and zoom, and a page around the
  control doesn't scroll. The arrow keys turn or move, + and - zoom, Home shows the whole scene again. `AllowTurn`,
  `AllowPan` and `AllowZoom` switch these off.
- The control makes a view for each scene it gets (`View`) and disposes it; it never disposes the scene. One scene can be
  in several controls, each with its own view. Call `Scene.Invalidate()` after you changed the scene.
- A scene that wants another camera or other input overrides `Scene.CreateView` and returns its own `Scene.View`.

## Motion

CSS-style animations for any view, pages included (`src/NT/MauiNt.Modern/Motion`), with the syntax, presets and rules of
WPF NT's Motion. A view gets them through attached properties that take a `MotionAnimation` or a CSS-like shorthand.
MAUI's own animations (`FadeToAsync`, `ScaleToAsync`, ...) are unchanged beside them.

```xml
<Border Motion.Enter="fade-in-up 400ms ease-out" Motion.Exit="fade-out 200ms" />  <!-- also when it is removed -->
<Button Text="Save" Motion.Hover="pulse 600ms infinite" Motion.Press="press" />
<Image Source="gear.png" Motion.Animation="spin 1s linear infinite" />  <!-- Motion.Trigger: Loaded -->
<Border Motion.Transition="Opacity 200ms ease-out, BackgroundColor 150ms" />

<!-- Keyframes of your own -->
<Border Motion.TransformOrigin="0.5,1">
  <Motion.Hover>
    <MotionAnimation Duration="600ms" Iterations="infinite" Direction="Alternate" Easing="cubic-bezier(.2,.9,.3,1.4)">
      <MotionKeyframe At="0" Scale="1" />
      <MotionKeyframe At="0.5" Scale="1.06" Y="-10%" Easing="ease-out" />
      <MotionKeyframe At="1" Scale="1" Rotate="2" />
    </MotionAnimation>
  </Motion.Hover>
</Border>
```

```csharp
MotionResult result = await card.AnimateAsync("shake");          // Completed, Stopped (or replaced) or Skipped
await panel.AnimateAsync(MotionPresets.FadeOut.With(duration: TimeSpan.FromMilliseconds(120)));
card.Motion().Pause(); card.Motion().Resume(); card.Motion().Seek(TimeSpan.FromMilliseconds(150)); card.Motion().Stop();
await card.Motion().RemoveAsync();                               // plays the exit, then removes it from its parent

var wiggle = new MotionAnimation { Duration = TimeSpan.FromMilliseconds(500), Easing = MotionEasing.Spring(170, 12) }
    .Add(new MotionKeyframe(0) { X = MotionLength.Percent(-10) })
    .Add(new MotionKeyframe(1) { X = 0 });
MotionPresets.Register("wiggle", wiggle);                        // now "wiggle 300ms" works in XAML too
```

- **Shorthand** (CSS `animation`): `name duration easing delay iterations direction fill`, in any order; the first time is
  the duration, the second the delay: `"pop 300ms cubic-bezier(.2,.9,.3,1.4) 100ms both"`, `"shake steps(4) 2"`,
  `"bounce 1s spring(170, 12)"`. The name is a preset (`fadeInUp` works too), and what is left out keeps the preset's value.
- **Easings**: `linear`, `ease`, `ease-in`, `ease-out`, `ease-in-out`, `cubic-bezier(...)`, `steps(...)`, `spring(stiffness, damping)`.
  A `MotionEasing` converts to a MAUI `Easing`.
- **When they play**: `Enter` when the view comes into a window or is shown again; `Exit` before it is hidden; `Hover`, `Press` and
  `Focus` (the focus in it) while that lasts, then the view settles back in 150 ms; `Animation` on its `Trigger`
  (`Loaded`, `Unloaded`, `Visible`, `Hidden`, `Hover`, `Press`, `Focus`, `Manual`).
- **One at a time**: a new animation stops the one before. A press comes before the focus, and that before the hover; an enter or an
  exit isn't interrupted by them.
- **Exits**: a view whose `IsVisible` becomes false stays shown and keeps its place, without input, until its exit has played.
  A view that is removed from its parent is gone from the layout at once, and a picture of it plays the exit where it was
  (`Motion.ExitOnRemove="False"` turns that off).
- **Transitions** (CSS `transition`): `property duration [easing] [delay]`, comma separated. Numbers, `Thickness`, `CornerRadius`, `Point`,
  `Color` and solid brushes. Bindings, styles and visual states that set the property stay in place; a property with a two-way
  binding changes at once. In a trimmed or native application, name less usual properties in code:
  `new MotionTransition(Border.StrokeThicknessProperty, duration)`.
- **Drawing only**: transforms and opacity apply over the view's own `TranslationX`, `Scale`, `Opacity`, ..., which keep
  their values. Nothing is laid out, and only the area the view covers is redrawn. (A transition of `WidthRequest` or `Margin` does lay out.)
- **Reduced motion**: when the system asks for it, enters and exits become a fade of at most 150 ms, or change at once when
  they don't fade; hover, press, focus, attention seekers and endless animations don't play.
  `Motion.RespectReducedMotion="False"` opts a view and what is in it out.

| Group | Presets |
| --- | --- |
| Fades | `fade-in`, `fade-out`, `fade-in-up`, `-down`, `-left`, `-right`, `fade-out-up`, `-down`, `-left`, `-right` |
| Slides | `slide-in-up`, `-down`, `-left`, `-right`, `slide-out-up`, `-down`, `-left`, `-right` (by the view's own size) |
| Zooms | `zoom-in`, `zoom-out`, `pop`, `press` |
| Attention | `pulse`, `heartbeat`, `bounce`, `shake`, `head-shake`, `wobble`, `tada`, `flash`, `jello`, `spin`, `flip-x`, `flip-y` |
| Rotations and flips | `rotate-in`, `rotate-out`, `flip-in-x`, `flip-in-y` |
| Windows and dialogs | `window-open`, `window-close`, `dialog-in`, `dialog-out`, `sheet-in`, `sheet-out` |

Keyframes and curves follow animate.css (MIT). Frames at 0, 1/6, ..., 6/6 of the duration:

![Entrances](images/modern/motion-entrances.png)
![Attention seekers](images/modern/motion-attention.png)

Different from WPF NT: 3D rotations (`RotateX`, `RotateY`, the `flip-*` presets) are drawn without perspective, there is no `Blur`, and a `Window`
is not animated itself; its page is. A `CollectionView` reuses the views of its items, so a new item that takes over a view may not play its enter.

Tests: `samples/FluentMarkup/MotionChecks.cs` (`--headless-test`).

## CalendarView and DateRangePicker

`CalendarView` is a calendar on the page, `DateRangePicker` a field that opens one. MAUI's `DatePicker` stays the control for one day in a form.

```xml
<CalendarView SelectedDate="{Binding Day}" ShowWeekNumbers="True" />
<CalendarView SelectionMode="SingleRange" SelectedRange="{Binding Stay}" MonthCount="2" BlackoutDates="{Binding Booked}" />
<DateRangePicker SelectedRange="{Binding Period}" MaximumDate="{Binding Today}" />
```

- **Selection**: `SelectionMode` has WPF's names. Each mode has its property: `SelectedDate` (`SingleDate`), `SelectedRange` (`SingleRange`),
  `SelectedDates` (`MultipleRange`, where a click selects a day or deselects it). `SelectedDatesChanged` occurs for all three. A `DateRange` has
  `Start`, `End` and `Days`, and is written `2026-03-02/2026-03-06` in XAML. `SelectedRange` never holds half a range: it changes with the last day.
- **Limits**: `MinimumDate`, `MaximumDate`, `MaxSelectionCount`; `BlackoutDates` are taken, a range can't go over them; `IsDateEnabled`
  (`day => day.DayOfWeek != DayOfWeek.Sunday`) refuses a day as the first or the last one, and a range can go over it.
- **Marks**: a `CalendarSpecialDate` in `SpecialDates` gives a day a dot, or a `Caption` under its number (a price, a count). Its `Text` is the tooltip,
  and what a screen reader reads.
- **Months**: `MonthCount` months show side by side, as many as there is room for: two on a desktop, one on a phone. The title goes to the months of the year
  and the years of the decade (`DisplayMode`).
- **Pointer**: two clicks or a drag of the mouse select a range. A finger that swipes to the side turns the page, one that moves up or down scrolls the page around the calendar.
  The wheel turns the page while the calendar has the focus.
- **Keyboard**: the arrows, Home and End, PageUp and PageDown (a year with Ctrl), Enter or Space to select, Shift and an arrow for a range, Ctrl+Up and
  Ctrl+Down between days, months and years. Escape gives up a range that is not complete.
- **Cultures**: names, the first day of the week, the week numbers and the calendar itself (Buddhist, Persian, Hijri, Hebrew) are the culture's, or those of
  `Culture` and `FirstDayOfWeek`. Dates in the API are always `DateTime`.
- **DateRangePicker**: `Presets` are the ranges beside the calendar ("Last 7 days"), each a name and a function of today; ones outside the limits are not offered.
  `Calendar` is the calendar that opens, for everything the picker has no property for: `picker.Calendar.BlackoutDates`. F4, Alt+Down or Enter open it, Delete takes the dates away.
- **Colors**: palette names `CalendarView.Selected`, `SelectedText`, `Range`, `Today`, `Hover`, `Text`, `Muted` and `DateRangePicker.Background`, `Border`, `Focus`, `Text`, `Preset`.

![CalendarView and DateRangePicker](images/modern/calendar.png)

## ChatBox, MarkdownView and HtmlView

`MarkdownView` and `HtmlView` show formatted text; `ChatBox` shows a conversation made of it and an input. SDM
(`System.Drawing.Markup`, IceTeaGroup.SystemDrawing-NT 4.2.1-beta.6 or later) reads, lays out and draws the text; the
controls add selection, links, controls inside the text, scrolling, theme colors and automation. No MAUI NT assembly
has SDM's types in its API.

```xml
<MarkdownView Text="{Binding Notes}" LinkClick="OpenLink" />
<HtmlView Html="{Binding Invoice}" StyleSheet="h1 { font-size: 20px }" />
```

- The text takes the font and color of the theme, or `FontFamily`, `FontSize` and `TextColor` of the control. `StyleSheet` is CSS of the application on top of it.
- The control loads and opens nothing: `ImageLoading` occurs for each image source (set `Image`, or call `SetImage`
  later), `LinkClick` for a link.
- `BlockTemplates` puts controls in the text: ` ```chart ` in Markdown and `<object name="chart">` in HTML become the
  control of the template `chart`, which gets the block's text (`MarkupBlock`).
- `CodeHighlighter` colors code: the function gets the language (`cs` for ` ```cs `) and the code, and returns the parts
  that look different (`MarkupHighlight`), or null. There are no rules for any language in the control.
- `TagHandlers` shows tags of the application, in HTML and inside Markdown:
  `view.TagHandlers["mention"] = tag => MarkupTagContent.FromText("@" + tag.Text, "color: teal")`. `FromContent` keeps
  what is in the tag, `FromHtml` shows HTML, and `FromObject` shows the control of the template in `BlockTemplates` with
  the name of the tag, in the line or as a block; the template gets the data of the function in `MarkupBlock.Data`.
- `MarkdownView.AppendText` adds text as it arrives, from any thread. Only the end of the document is read again.
- The user selects with the mouse, the keyboard or a long press (`IsTextSelectionEnabled`), and copies; `Select`, `SelectedText`.

`ChatBox` knows nothing about where messages come from or go to: a colleague, a service, a log, a program.

```csharp
chat.User = me;
chat.MessageSent += (s, e) => service.Post(e.Message);           // the user sent something

ChatBoxMessage answer = chat.Messages.Add(anna);                  // an empty message ...
await foreach (string text in service.ReadAsync())
{
    answer.AppendText(text);                                      // ... that grows, from any thread
}

chat.CanAttach = true;                                            // add button, drop and paste of files
chat.AttachmentAdding += (s, e) => e.Cancel |= e.Attachment.Length > 25_000_000;

chat.Tools.Add(new ChatBoxTool("Urgent") { Kind = ChatBoxToolKind.Toggle });
chat.Tools.Add(new ChatBoxTool("Copy") { Placement = ChatBoxToolPlacement.Message });
chat.PartTemplates["approval"] = part => new ApprovalCard { BindingContext = part.Data };
answer.Parts.Add(new ChatBoxPart("approval", order));             // a control between the texts of a message
```

- **Messages** have a sender, a time, a status and parts: text (Markdown, plain or HTML), attachments, and parts of
  the application's own types with a control for each (`PartTemplates`; `BlockTemplates` for controls inside the text).
  `Messages.ToJson` and `LoadJson` keep a conversation.
- **Sending**: `MessageSending` (change it or cancel), the message in `Messages`, then `MessageSent`. Enter sends and
  Shift+Enter starts a line (`SendOnEnter`). With `IsBusy` the send button is a stop button (`StopClick`).
- **Selection** goes from one message into the next, with the mouse, Shift and a click, and Shift and the arrow keys. Ctrl+A
  selects the whole conversation. What is copied has each text on lines of its own.
- **Tools** are buttons, toggles or menus in the header, beside the input or under each message. Toggles under messages
  keep their state in `ChatBoxMessage.CheckedTools`.
- **Attachments**: with `CanAttach` the message box has an add button (the platform's file picker), files can be dropped
  anywhere on the control, and files and pictures pasted into the input, where the platform has them. `AllowedExtensions` limits them. `AttachmentAdding` occurs
  for each file and can refuse it. The files wait in `Attachments`, shown above the text with a thumbnail or their size
  and a remove button, and go with the next message. The control uploads nothing: the application reads the content with
  `ChatBoxAttachmentPart.OpenRead`, and sets `Progress` and `Error`, from any thread. The message cannot be sent while a
  file is loading or has an error. `FromFile` and `FromBytes` make attachments in code.
- **Suggestions** and `TypingUsers` are collections.
- **Scrolling**: the list follows its end until the user scrolls up. `LoadOlder` occurs at the first message;
  `Messages.InsertOlder` adds above it and the view stays where it is.
- **Regions**: `Header`, `InputArea` and `EmptyView` (with templates) replace a whole region, `IsReadOnly` removes the
  input, and `Send(text)` sends from a replaced one.
- **Colors**: palette names `ChatBox.*` and `Markdown.*`; without them the colors of the applied theme.

Messages out of view are laid out and not drawn. Code is shown without syntax colors.

![ChatBox, light](images/modern/chatbox-light.png)
![ChatBox, dark](images/modern/chatbox-dark.png)
