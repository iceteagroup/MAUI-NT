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
| Chat | `ChatBox` (a conversation with formatted messages, tools and controls of the application, and an input), `MarkdownView`, `HtmlView`; not in Wisej; see [below](#chatbox-markdownview-and-htmlview) |
| Navigation | `CommandPalette` (a searchable list of commands over the window; every word must match title, category or keywords) |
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
