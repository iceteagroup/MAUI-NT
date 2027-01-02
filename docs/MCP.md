# MCP: driving running MAUI NT applications from an AI agent

A MAUI NT application can be inspected and driven while it runs: by an AI agent through the
[Model Context Protocol](https://modelcontextprotocol.io), by scripts, and by UI tests. The agent sees the
application's windows, dialogs, menus and elements, reads their properties and data, runs their actions, gives
them real mouse and keyboard input and takes pictures of them, on every backend, headless included.

It is the same design, the same protocol and the same tools as the other NT frameworks' MCP support, so one agent
drives them all alike.

## Contents

- [Turning it on](#turning-it-on)
- [Transport and discovery](#transport-and-discovery)
- [Tools](#tools)
- [Windows, elements and selectors](#windows-elements-and-selectors)
- [Actions](#actions)
- [Reading data](#reading-data)
- [The automation API](#the-automation-api)
- [Input](#input)
- [Dialogs](#dialogs)
- [Scripts](#scripts)
- [Options and hooks](#options-and-hooks)
- [Security](#security)
- [Design points](#design-points)

## Turning it on

```csharp
Application.EnableMcp();                          // or Application.EnableMcp(new McpOptions { Name = "orders", ReadOnly = true })
```

as in WinForms NT and WPF NT: in `MauiProgram.CreateMauiApp` or the application's constructor (`McpOptions` is in
`Microsoft.Maui.Controls`),

or, without changing the application, with the environment variable `MAUINT_MCP=1` (or `MAUINT_MCP=<name>` to
register under another name).

| Variable | |
|---|---|
| `MAUINT_MCP` | `1` or a name: the agent starts (also `MAUINT_MCP`). |
| `MAUINT_MCP_READONLY` | `1`: the tools that change something are refused (also `MAUINT_MCP_READONLY`). |
| `MAUINT_MCP_ACTIONS` | `published`: `invoke` runs only published actions, no other public methods. |
| `MAUINT_MCP_BRIDGE` | `ws://127.0.0.1:<port>/<token>`: dial back to the runner's bridge instead of serving a pipe (Android, iOS, the browser). |
| `MAUINT_MCP_DIR` | The registry directory (tests, isolated sessions). |

## Transport and discovery

The application registers itself in a per-user directory (`$XDG_RUNTIME_DIR/maui-nt/mcp`, else
`~/.local/state/maui-nt/mcp`; `%LOCALAPPDATA%\MAUI-NT\mcp` on Windows, readable by the user only) with one JSON file:
its id, name, pid, platform, `"framework": "maui-nt"`, the pipe it serves (`mauint-mcp-<pid>-<id>`), a random token,
its command line and environment (to restart it). The pipe carries JSON-RPC 2.0, one message per line: `hello`
(with the token) first, then `call {tool, args}`, `ping` and `exit`. When the application ends, the entry is removed
and an exit record (`<id>.exit.json`) keeps its exit code and the last exceptions.

The runner (`maui-nt mcp`) is the MCP server an agent talks to: it lists the applications, starts
and restarts them, and forwards each tool call to the application's pipe.

## Tools

The tools are the NT frameworks' (one table, `McpCatalog`), each with the same arguments:

| Tool | What it does |
|---|---|
| `app_info` | Backend, screens, scale, NT theme and color mode, culture, windows, the focused element, modal depth, idle. |
| `windows_list` | The windows, modal pages, dialogs (alerts, action sheets, prompts), menus and drop-downs: kind, title, bounds, z-order, owner. |
| `tree` | The element tree of a window or element: MAUI's logical tree, or with `visual` the drawn nodes. Each node: id, type, name, text, bounds, visible, enabled, checked... |
| `audit` | Accessibility issues (WCAG 2.2 AA: missing names, low contrast, small targets, keyboard reachability, images without text) in the windows or below `target`; `rules` narrows them, `min_contrast` changes the threshold. The same checks run from code with `MauiNt.Automation.AccessibilityAudit.Run(page)`. |
| `find` | Elements by selector (below). |
| `props_list`, `props_get`, `props_set` | Properties by path: `Text`, `Children.0.Text`, `SelectedItem.Name`, `(Grid.Row)`, `Margin.Left`; bindable properties included; values converted with the type's converter (`"Red"`, `"10,20"`, `true`). |
| `actions`, `invoke` | What an element can do, and running it (below). |
| `data` | The rows a control shows, a page at a time (below). |
| `mouse`, `keyboard` | Real input: move, down, up, click, double click, wheel, drag; keys (`Control+S`, `Enter`, `Shift+Tab`), text. |
| `screenshot` | A PNG of every window, one window, or one element (cropped), from what MAUI NT drew: no display needed. |
| `display` | Headless: screens, scale (a DPI change at run time) and size; every backend: the NT theme (`Fluent`, `Material.Dark`, `Native`...) and the color mode. |
| `wait` | For `ready`, `idle`, a window or its end, a property value. |
| `exceptions`, `logs` | The application's exceptions (UI loop, unhandled, unobserved tasks) with stacks, and its console output. |
| `run` | A sequence of tool calls, or a script, waiting for the UI between steps. |

The answer of an action says what it changed on screen: a dialog it opened (`modal`), windows and dialogs
`opened` and `closed`, pages `shown` and `hidden` (navigation, tabs, the flyout), and exceptions it caused
(`new_exceptions`).

## Windows, elements and selectors

The windows an agent sees are the MAUI windows, the modal pages on them (`kind: modal`), and what MAUI NT draws above
the content: alerts, action sheets and prompts (`kind: dialog`), menus (`menu`), pickers' lists and other popups
(`popup`). The topmost comes first.

Elements are:

- MAUI's elements: windows, pages, layouts, views, menu items, toolbar items, Shell items;
- the drawn nodes of the dialogs and popups (their buttons, labels and fields);
- the **parts** of drawn views that are no view of their own: a menu's items, a picker list's rows, a tab bar's
  tabs, read from the scene's semantics (what a screen reader reads). A part can be clicked and read like an element.

A selector is, in this order: an id from `tree` or `find` (`#c12`); a path (`MainPage/Orders/Save`, each part found
in the previous one); `type:ClassName` (the class or a base class); a name (`x:Name`, which MAUI keeps as `StyleId`,
or `AutomationId`); a text (a button's, a label's, an entry's, a page's title, a part's label; exact, then in any
case). Shown elements come first, the topmost window first, so `click OK` clicks the dialog's button.

## Actions

`actions` lists what an element can do, in the order `invoke` tries them, each with the JSON schema of its arguments
and where it comes from:

1. **application**: methods the application published with `[AutomationAction]`, or its own `IAutomationActions`;
2. **control**: the control's own actions;
3. **input**: `click`, `double_click`, `right_click`, `long_press`, `focus`, `scroll_into_view`, `default_action`,
   `invoke` (a button's or menu item's click without input), `command`, `close`, `menu` (`File > Export > PDF`);
4. any other public method, unless only published actions are allowed.

The actions of MAUI's controls:

| Control | Actions | Data |
|---|---|---|
| `Entry`, `Editor`, `SearchBar` | `type` (text, append), `clear`, `select_text`, `submit` | |
| `Picker` | `select` (text or index), `clear_selection` | items, selected |
| `CollectionView`, `ListView` | `select`, `select_items`, `clear_selection`, `scroll_to`, `click_item` / `tap_item`, `refresh` | the items, one column per property, selected |
| `CarouselView` | `select`, `next`, `previous`, `scroll_to`, `click_item` | the items |
| A layout with `BindableLayout.ItemsSource` | `click_item` | the items |
| `TabbedPage` | `select` (title or index) | the tabs |
| `Shell` | `navigate` (route), `select` (Item > Tab), `back`, `open_flyout`, `close_flyout` | the items, routes, the current one |
| `NavigationPage` | `back`, `to_root` | the navigation stack |
| `FlyoutPage` | `open_flyout`, `close_flyout` | |
| `CheckBox`, `Switch`, `RadioButton` | `check`, `uncheck`, `toggle` | |
| `Slider`, `Stepper` | `set_value`, `increment`, `decrement` | |
| `DatePicker`, `TimePicker` | `set_date`, `set_time` | |
| `ScrollView` | `scroll_to`, `scroll_to_start`, `scroll_to_end` | |
| `RefreshView`, `SwipeView`, `WebView` | `refresh`; `open`, `close`; `navigate`, `back`, `forward`, `reload` | |

The modern controls implement the automation interfaces themselves:

| Control | Actions | Data |
|---|---|---|
| `ChipLabel` | `click`, `close`, `set_selected` | |
| `ChipGroup` | `select`, `deselect`, `clear_selection`, `close_item` | chips, selected |
| `Avatar`, `AvatarGroup` | `click`; `click_item`, `click_more` | people, presence |
| `KpiPanel` | `click` | the series, with title, value, trend |
| `MeterBar`, `RadialGauge` | `set_value` | segments, thresholds |
| `Sparkline` | | the values, minimum, maximum, last |
| `ChartView` | `click_point` | one row per category, one column per series |
| `SegmentedButton` | `select` | the options |
| `EmptyState` | `action`, `secondary_action` | |
| `HeatmapCalendar` | `click_day` | days and values |
| `CalendarView` | `select_date`, `select_range`, `clear_selection`, `show_date`, `next`, `previous` | the days shown: selectable, selected, marks |
| `DateRangePicker` | `set_range`, `choose_preset`, `clear`, `open`, `close` | the presets with their dates |
| `ProgressStepper` | `next`, `previous`, `click_step`, `set_current` | steps, status, current |
| `ActivityTimeline` | `click_item` | the events |
| `ChatBox` | `send`, `attach_files` (what a drop does), `remove_attachment`, `stop`, `click_suggestion`, `click_tool`, `click_link`, `click_attachment`, `scroll_to_message` | Sender, Time, Text, Status; the title, the input, its attachments, suggestions, who is typing, tools (`chat`) |
| `SceneView` | `turn`, `pan`, `zoom`, `reset_view` | |
| `MarkdownView`, `HtmlView` | `click_link`, `select_text` | Text (a row per line); links (`formatted text`) |
| `TreeView` (IceTeaGroup.MAUI-NT.Suite) | `expand`, `collapse`, `expand_all`, `collapse_all`, `scroll_to`, `select`, `clear_selection`, `activate`, `set_checked`, `rename`, `move`, `filter` | the nodes that show: path, text, level, expanded, checked, selected (`tree`) |

Every modern control also has `click_part`, a click on one of its drawn parts by name.

## Reading data

`data` answers with `columns`, `rows` (the texts and values as shown), `count`, `offset`, `returned` and `more`, a page
at a time (`offset`, `limit` up to 1000), only some `columns` when asked, and the underlying `values` with
`values: true`. When a control has several sources (published data, its own, the list behind `ItemsSource`), the
answer lists them as `sources` and `source` picks one.

## The automation API

`MauiNt.Automation` (no dependencies) is the API an application or a control library publishes with, the same as the other NT
frameworks':

```csharp
public partial class OrdersPage : ContentPage
{
    [AutomationAction("Marks the order as shipped and notifies the customer.")]
    public void ShipOrder(int orderNumber, string shipper) { ... }

    [AutomationData("The orders shown, newest first.")]
    public IList<Order> Orders => _orders;
}
```

`IAutomationActions` (actions known only at run time) and `IAutomationData` (rows a control draws itself) are
implemented by the modern controls and by any element of the application. `AutomationException` reports what an
action cannot do (an item out of range) as the tool's error rather than as a failure of the application.

## Input

Input is real: pointer, wheel, key and text events go to the window's host exactly as the platform backend gives
them (device pixels, Win32 virtual keys), so they take the way of a user's input: hit testing, gestures, focus,
the keyboard shortcuts, the text field's editing. A click on an element scrolls the scroll views around it first,
then presses and releases in its middle; whatever is there gets it (a dialog covering it, for one). An element that is
not shown is clicked without input (a button's `Clicked` and `Command`, a toggle).

## Dialogs

MAUI has no nested message loops: `DisplayAlertAsync`, `DisplayActionSheetAsync`, `DisplayPromptAsync` and modal
pages show and return a task. An action that opens one answers once the work it queued ran, with the dialog in
`modal` (its title, message, field and buttons) and `pending` (what awaits it continues when it closes); the next
calls address the dialog: `click Delete`, `keyboard text=...`, `keyboard keys=Enter`.

File dialogs (`FilePicker`, `MediaPicker`) are MAUI NT's own drawn dialog while an agent drives the application or a
script of its command line runs, as an agent can't work the system's. The `MauiNt.Mcp.NativeDialogs` switch
(`MAUINT_MCP_NATIVEDIALOGS=true`) keeps the system's ([NATIVE-UI.md](NATIVE-UI.md)).

## Scripts

Every MAUI NT application runs scripts from its own command line, without the runner:

```
App --script smoke.mcs --out shots/       # a script file
App --do "click Save" --do "expect-title Saved" --shot after.png
App --script tour.mcs --stay              # keep running afterwards
```

`--timeout <s>` (default 120) ends a run that hangs (exit code 5); a failed step gives exit code 3; each failure and a
summary go to the standard error (`maui-nt: script: 12 steps passed`). The commands, one per line (`#` comments):

```
# Open the controls, fill the form, answer the dialog, take a picture.
click Standard controls
set type:Entry Luca
select Country Japan
expect Japan SelectedIndex 3
click AlertButton
expect-window Delete file
click Cancel
expect-text DialogResult Kept
shot $OUT/controls.png
```

`click`, `doubleclick`, `click-at <target> <x> <y>`, `menu File > Open`, `type <text>`, `key <keys>`,
`set <target> <text>`, `select <target> <item>`, `expect <target> <path> <value>`, `expect-text`,
`expect-title`, `expect-window`, `expect-no-window`, `print <target> <path>`, `shot <file>`, `wait <ms>`,
`wait-for <target> <path> <value>`, `close [window]`, `exit`. The MCP tool `run` runs the same language.

## Options and hooks

`McpOptions` sets the name, read-only mode, published actions only, and two hooks: `BeforeCall` sees every tool call
(its tool, arguments and client) and may refuse it or answer it itself; `AfterCall` sees its result, error and
duration (an audit log).

## Security

The pipe is the current user's only (`PipeOptions.CurrentUserOnly`), the registry directory is readable by the user
only, and every connection must first present the entry's random token. Read-only mode refuses every tool that
changes something; `PublishedActionsOnly` limits `invoke` to the actions the application published.

## Design points

- **One protocol for every NT framework.** The catalog, the wire, the registry, the script language and the automation
  API are shared sources; the engine underneath is MAUI's: elements, bindable properties, MAUI NT's drawn
  scene and its semantics.
- **No nested loops.** Requests run on MAUI NT's UI loop; an action answers when the work it queued has run, and
  idle means no queued work and every window's last change drawn (animations: three more frames).
- **Pictures without a display.** Screenshots are the frames MAUI NT drew, so headless runs and CI get the same
  pictures as a desktop.
- **Parts.** Menus, picker lists and tab bars are drawn, not views; the scene's semantics (MAUI NT's accessibility
  tree) name their items, which makes them targets like any element.
