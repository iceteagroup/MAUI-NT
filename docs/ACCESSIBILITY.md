# Accessibility

MAUI NT draws its controls, so the system sees one empty window: a screen reader reads nothing unless something tells it
what is drawn. The drawn scene has that information (`MgAccessibility`, `MgSemanticsMonitor` in `MauiNt.Drawn`: roles,
names, states, text, actions, from MAUI's `SemanticProperties` and `AutomationProperties` and the controls themselves). A
bridge per system hands it to the screen readers.

| System | Bridge | State |
|---|---|---|
| Linux (X11, Wayland, SDL) | AT-SPI2 over D-Bus: Orca and every libatspi client. `src/NT/MauiNt.Accessibility/AtSpi` | works on X11 |
| Windows | UI Automation (Narrator, NVDA, JAWS) | not yet: the backends call `PlatformAccessibility.Win32GetObject`, nothing sets it |
| macOS | NSAccessibility (VoiceOver) | not yet: the backend calls `PlatformAccessibility.MacOS`, nothing sets it |
| Android, iOS, browser | TalkBack, VoiceOver, ARIA | not yet |

An application does nothing to get the Linux bridge: `MauiNt` references `MauiNt.Accessibility`, and the desktop backends
load it by name with their first window (`PlatformAccessibility.EnsureDesktopBridge`). A trimmed or Native AOT application
keeps it too (`MauiNt.Trimming.props`). `MAUINT_ACCESSIBILITY=0`, or the `MauiNt.Accessibility` AppContext switch set to
`false`, turns it off. `MAUINT_ACCESSIBILITY_TRACE=1` writes what the bridge does to standard error.

What an application should do is name what has no text: `SemanticProperties.Description` on icon buttons, sliders, switches
and check boxes, or `AutomationProperties.LabeledBy` with the label beside them. `MauiNt.Automation.AccessibilityAudit`
finds the ones without (docs/TESTING.md).

## Linux: AT-SPI2

Ported from WPF NT's bridge, which reads automation peers where this one reads `MgSemanticNode`s. It uses the platform
layer's own D-Bus client: no native library, no package.

- **Start**: in the background, the application doesn't wait. The accessibility bus is `AT_SPI_BUS_ADDRESS`, or what
  `org.a11y.Bus` on the session bus answers; without one the bridge stays off.
- **Threads**: the UI thread takes snapshots of the windows' trees, the D-Bus thread answers from the latest and asks for a
  new one when the scene changed. Actions and edits are queued to the UI thread. While nobody listens for events, trees are
  read only when a client asks.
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
