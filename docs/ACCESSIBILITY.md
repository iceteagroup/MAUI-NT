# Accessibility

MAUI NT draws its controls, so the system sees one empty window: a screen reader reads nothing unless something tells it
what is drawn. The drawn scene has that information (`MgAccessibility`, `MgSemanticsMonitor` in `MauiNt.Drawn`: roles,
names, states, text, actions, from MAUI's `SemanticProperties` and `AutomationProperties` and the controls themselves). A
bridge per system hands it to the screen readers.

| System | Bridge | State |
|---|---|---|
| Linux (X11, Wayland, SDL) | AT-SPI2 over D-Bus: Orca and every libatspi client. `src/NT/MauiNt.Accessibility/AtSpi` | works on X11 |
| Windows | UI Automation: Narrator, NVDA, JAWS and UI test tools. `src/NT/MauiNt.Accessibility/UiAutomation` | `UiaCheck` passes on Windows 11, not yet heard with a screen reader |
| macOS | NSAccessibility (VoiceOver) | not yet: the backend calls `PlatformAccessibility.MacOS`, nothing sets it |
| Browser | ARIA elements over the canvas of the page, on request: every screen reader the browser serves. `src/NT/MauiNt.Accessibility/Browser` | works in Chromium, not yet heard with a screen reader |
| Android, iOS | TalkBack, VoiceOver | not yet |

An application does nothing to get its system's bridge: `MauiNt` references `MauiNt.Accessibility`, and the desktop backends
load it by name with their first window (`PlatformAccessibility.EnsureDesktopBridge`). A trimmed or Native AOT application
keeps it too (`MauiNt.Trimming.props`). `MAUINT_ACCESSIBILITY=0`, or the `MauiNt.Accessibility` AppContext switch set to
`false`, turns it off. `MAUINT_ACCESSIBILITY_TRACE=1` writes what the bridge does to standard error.

What an application should do is name what has no text: `SemanticProperties.Description` on icon buttons, sliders, switches
and check boxes, or `AutomationProperties.LabeledBy` with the label beside them. `MauiNt.Automation.AccessibilityAudit`
finds the ones without (docs/TESTING.md).

The bridges are `AccessibilityBridge`s: the UI thread takes snapshots of the windows' trees, the system's threads answer
from the latest and ask for a new one when the scene changed, actions and edits are queued to the UI thread, and events are
the differences between two snapshots.

## Linux: AT-SPI2

Ported from WPF NT's bridge, which reads automation peers where this one reads `MgSemanticNode`s. It uses the platform
layer's own D-Bus client: no native library, no package.

- **Start**: in the background, the application doesn't wait. The accessibility bus is `AT_SPI_BUS_ADDRESS`, or what
  `org.a11y.Bus` on the session bus answers; without one the bridge stays off.
- **Threads**: the D-Bus thread answers. While nobody listens for events, trees are read only when a client asks.
- **Tree**: the application (named after its entry assembly), its windows, and each window's nodes. While a dialog or modal
  page is up, its window holds only that. Content scrolled out of view is in the tree without the `showing` state; a
  virtualized list has the items it has realized, with their place in the whole list (`posinset`, `setsize`).
- **Interfaces**: Accessible, Component (extents, hit test, focus, scroll into view), Action (click, toggle, select,
  expand, collapse, context menu, dismiss, and custom actions such as swipe items), Text and EditableText, Value, Selection,
  Table and TableCell, and the cache.
- **Text offsets** are Unicode characters, as AT-SPI counts them, not UTF-16 units. A password is bullets and can only be
  replaced whole.
- **Events**: focus (also the highlighted entry of an open menu or picker list), states, names, descriptions, values, text,
  caret and selection, children, windows. `SemanticScreenReader.Announce` and live regions
  (`MgSemanticProperties.LiveSetting`) are announcements.

### Checking it

`eng/NT/atspi/atspi-e2e.sh` runs `samples/HelloMauiNt` on Xvfb with a real accessibility bus and registry, and
`atspi-check.py` reads and drives it through pyatspi, the library Orca uses. It takes another executable as its argument, a
Native AOT one for example. On Ubuntu it needs `apt-get install dbus at-spi2-core python3-pyatspi xvfb`. By hand: start Orca
(Super+Alt+S in GNOME) and Tab through an application, or look at its tree in accerciser.

### Not yet

- Wayland and SDL start the same bridge, but were not run with it. Wayland doesn't tell a window its position, so extents
  relative to the screen are relative to the window there.
- The day the keyboard is on in an open calendar, and the column of a time picker, are not reported as focused.
- A list's `Collection` size: Orca says how many items are realized ("List with 8 items"), then each item's place.
- Text attributes (fonts, colors), links inside a label, table headers.
- `SetSemanticFocus`: AT-SPI has no request that moves a screen reader's cursor.

## Windows: UI Automation

- **Start**: the Win32 and SDL backends hand `WM_GETOBJECT` to `PlatformAccessibility.Win32GetObject`, which returns the
  window's provider. Until a client asks for a window, nothing is read or followed.
- **COM**: the provider interfaces are source-generated (`GeneratedComInterface`), so trimmed and Native AOT
  applications have them. A provider holds a node's id, and reads the latest snapshot.
- **Threads**: UI Automation calls the providers on its own threads. Events are raised on a thread of the bridge's, because
  raising one can wait for the client.
- **Tree**: the window, whose handle adds the title bar, and its nodes, with runtime ids that stay the same. Unnamed layouts
  are only in the raw view.
- **Patterns**: Invoke, Toggle, Value, RangeValue, ExpandCollapse, Selection and SelectionItem, Grid and GridItem,
  ScrollItem, Window (dialogs), Text and Text2 with ranges (fields), and the context menu
  (`IRawElementProviderSimple2`).
- **Properties** beyond the usual ones: heading level, landmark, live setting, place in the set, required and invalid,
  dialog, `LabeledBy`. The help text is the description, else the placeholder. A password's value is empty, and its text is
  bullets.
- **Events**: focus (also the highlighted entry of an open menu or picker list), properties, structure, text and its
  selection, selected items, menus and dialogs that open or close, live regions, and notifications for
  `SemanticScreenReader.Announce` (Windows 10, version 1709, or later).

### Checking it

`eng/NT/uia/UiaCheck` starts `samples/HelloMauiNt` and reads and drives it. On Windows (the first line once in a fresh clone,
it builds the XAML compiler that the sample needs):

```
dotnet build src/Controls/src/Build.Tasks/Controls.Build.Tasks.csproj
dotnet publish samples/HelloMauiNt -f net10.0 -r win-x64 --self-contained -o hello
dotnet publish eng/NT/uia/UiaCheck -r win-x64 --self-contained -o uiacheck
uiacheck\UiaCheck.exe hello\HelloMauiNt.exe
uiacheck\UiaCheck.exe --inside hello\HelloMauiNt.exe
```

The first run is a UI Automation client, as a screen reader is. The second runs inside the application and calls the
providers' COM interfaces without a client. By hand: start Narrator (Ctrl+Win+Enter) or NVDA and Tab through an application,
or look at its tree in Accessibility Insights or Inspect.

Both pass on Windows 11, and the first also with the sample trimmed and as Native AOT, on the Win32 and the SDL backend.
Structure events are not covered: the sample's tree doesn't change during the check.

It also runs under Wine 9.0 (with a font in `C:\windows\Fonts`). Wine's client can read the tree and the properties, but it
has no patterns, no focus and no hit test, and it received none of the events: the first run skips those there and lists
them. The second run covers them, except for the events, whose calls were read in Wine's log
(`WINEDEBUG=trace+uiautomation`).

### Not yet

- **Listening to it** with Narrator, NVDA and JAWS.
- An open menu has no name of its own, only its entries have one.
- The Scroll pattern: a list scrolls by its items (ScrollItem). Items that aren't realized are not in the tree.
- Text attributes other than read-only, and the Text pattern on labels.
- Custom actions (swipe items). The day the keyboard is on in an open calendar, and the column of a time picker.
- `SetSemanticFocus`: UI Automation has no request that moves a screen reader's cursor.

## Browser: ARIA

A page's window is a canvas. `AriaBridge` puts a transparent element with an ARIA role over each node, so that screen
readers, the browser's own accessibility tree and test tools find a check box where a check box is drawn.

- **Start**: a page cannot know whether a screen reader runs, and the trees cost time with every change, so by default the
  elements are made on request. The first element of the page is a button that only assistive technologies find, "Turn on
  accessibility"; the browser remembers the choice (`localStorage`). `BrowserApplication.Accessibility =
  BrowserAccessibilityMode.Always` (before the application runs) turns it on from the start, `Never` leaves it out, as do
  `MAUINT_ACCESSIBILITY=0` (`?env.MAUINT_ACCESSIBILITY=0`) and the AppContext switch. The bridge is loaded when it is
  turned on for the first time.
- **Elements**: `AriaMapping` maps the roles, with names, hints, values, states, headings, landmarks, and the place in a
  set. A grid's cells get the rows ARIA wants around them. A list whose items can be selected is a `listbox`, unless its
  items hold more than their text. `AriaDocument` sends only the elements that changed.
- **Focus**: the element of the focused view (or the highlighted entry of an open menu or list) has the focus of the page,
  so a screen reader follows the keyboard. The keys go to MAUI as before.
- **Text fields**: the page's hidden text field lies over the focused Entry or Editor with its text, caret and selection
  (what a phone uses for its selection handles, `PageTextMirror`). A password has a password field of its own; its text
  never gets into the page.
- **Actions**: a click of an assistive technology focuses the view and activates it; a focus moves MAUI's focus. The mouse
  and the finger go to the canvas as before.
- **Dialogs** are ARIA dialogs, and the page behind them is not in the tree. `SemanticScreenReader.Announce` and live
  regions are spoken through two live regions of the page.

### Checking it

```
dotnet publish samples/MauiNtGallery.Browser -c Release -p:GalleryAot=false
node eng/NT/wasm/accessibility.js artifacts/bin/MauiNtGallery.Browser/Release/net10.0/publish/wwwroot
```

It reads what Chromium gives to assistive technologies and drives the gallery through it, with and without JavaScript
Promise Integration (it needs Playwright).

### Not yet

- **Listening to it** with NVDA, JAWS, VoiceOver and TalkBack.
- Items that aren't realized have no element. An element scrolled out of view is brought into view by a click or a focus,
  not by reading it.
- Custom actions (swipe items), the context menu, and `SetSemanticFocus`.
- Applications shown through the remote backend have no elements in the page.
