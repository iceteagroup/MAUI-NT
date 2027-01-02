# Accessibility

MAUI NT draws its controls, so the system sees one empty window: a screen reader reads nothing unless something tells it
what is drawn. The drawn scene has that information (`MgAccessibility`, `MgSemanticsMonitor` in `MauiNt.Drawn`: roles,
names, states, text, actions, from MAUI's `SemanticProperties` and `AutomationProperties` and the controls themselves). A
bridge per system hands it to the screen readers.

| System | Bridge | State |
|---|---|---|
| Linux (X11, Wayland, SDL) | AT-SPI2 over D-Bus: Orca and every libatspi client. `src/NT/MauiNt.Accessibility/AtSpi` | works on X11 |
| Windows | UI Automation: Narrator, NVDA, JAWS and UI test tools. `src/NT/MauiNt.Accessibility/UiAutomation` | `UiaCheck` passes on Windows 11, not yet heard with a screen reader |
| macOS | NSAccessibility: VoiceOver and other clients of the accessibility API. `src/NT/MauiNt.Accessibility/MacOS` | `AccessibilityCheck --mac` passes on macOS 27, not yet heard with a screen reader |
| Android | A node provider: TalkBack, Switch Access and uiautomator. `src/NT/MauiNt.Accessibility/Mobile`, `AndroidAccessibility` in the backend | uiautomator reads the gallery in an emulator (Android 15), not yet heard with TalkBack |
| iOS | UIAccessibility: VoiceOver, Voice Control and XCUITest. `src/NT/MauiNt.Accessibility/Mobile`, `IosAccessibility` in the backend | the check inside the gallery passes in the simulator (iOS 26), not yet heard with VoiceOver |
| Browser | ARIA elements over the canvas of the page, on request: every screen reader the browser serves. `src/NT/MauiNt.Accessibility/Browser` | works in Chromium, not yet heard with a screen reader |

An application does nothing to get its system's bridge: `MauiNt` references `MauiNt.Accessibility`, and the backends
load it by name with their first window (`PlatformAccessibility.EnsureDesktopBridge`). A trimmed or Native AOT application
keeps it too (`MauiNt.Trimming.props`). `MAUINT_ACCESSIBILITY=0`, or the `MauiNt.Accessibility` AppContext switch set to
`false`, turns it off. `MAUINT_ACCESSIBILITY_TRACE=1` writes what the bridge does to standard error.

What an application should do is name what has no text: `SemanticProperties.Description` on icon buttons, sliders, switches
and check boxes, or `AutomationProperties.LabeledBy` with the label beside them. `MauiNt.Automation.AccessibilityAudit`
finds the ones without (docs/TESTING.md).

All bridges are an `AccessibilityBridge`: the UI thread takes snapshots of the windows' trees, the system's threads answer
from the latest and ask for a new one when the scene changed, actions and edits are queued to the UI thread, and events are
the differences between two snapshots.

## The modern controls

The controls of `MauiNt.Modern` (docs/MODERN.md) draw themselves, so each says what it is and names its parts
(`Common/ModernSemantics.Controls.cs`), on every system above:

- A segmented button is a group of radio buttons, a chip group radio buttons or check boxes, a gauge or a meter a progress bar
  with its text, a rating a slider, a color picker four sliders (saturation, brightness, hue, opacity) and its presets.
- A chart is a list with one item per category ("Jan: North 4, South 1"); above 60 categories each series is summed up
  instead. A sparkline is summed up too, and a heatmap lists the days that
  have a value, or the months when there are more than 31 such days and no handler for a click on one.
- The board, the schedule, the Gantt and org charts, the timeline, the approval trail, the steps and the comparison read as
  headings, items and buttons. An item that only informs is a text; one whose click the application handles can be activated.
- A toast is spoken as it appears, and an info bar when its text changes while it is up.

`SemanticProperties.Description` replaces a control's name, also that of a `NumericUpDown`, whose field takes it. A drawing of
your own (a subclass of `ModernView`, a `GraphicsView`) has no role: describe it the same way.
`samples/FluentMarkup/ModernSemanticsChecks.cs` (`--headless-test`) checks them, except the suggestion list.

Each control whose parts react to a click is one stop of the Tab key. Inside it the arrow keys go to the part in their direction
(and select it, among radio buttons), `Home` and `End` to the first and the last one, `Enter` and the space bar click it. On a
rating, and to the side on a slider of the color picker, the arrow keys set the value.

On a closed `Picker` the up and down arrow keys, `Home` and `End` select another item without opening the list, as in a combo
box on Windows. In the open list they only move, and `Enter` selects. Orca says the item in both.

What a drag does works without one: on a card of the board, Ctrl (Command on macOS) and Left or Right move it to the next column,
on a task of the Gantt chart by a day. Screen readers with custom actions (Orca, VoiceOver, TalkBack) offer to move a card to any
column, and a task by a day or a week. When the application handles `SchedulerView.SlotClicked`, the free hours of the schedule
are buttons.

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

## macOS: NSAccessibility

- **Start**: the Cocoa backend's content views ask `PlatformAccessibility.MacOS` for their children, the element at a point
  and the focused element. Until a client asks for a window, nothing is read or followed.
- **Threads**: AppKit asks on the main thread, which is the UI thread. An element holds a node's id and answers from the
  latest snapshot; actions are queued, so a button that opens a modal dialog doesn't hold the client.
- **Elements** are a subclass of `NSAccessibilityElement`, defined at run time through the backend's own Objective-C calls: no
  binding, and Native AOT has it. Unnamed layouts are left out, with their content in their place.
- **Roles** are AppKit's: static text (its text is the value), headings with their level, switches as a check box with the
  switch subrole, password fields as secure text fields, lists, tables, tab groups, menus, dialogs. AppKit says them in the
  user's language.
- **Actions**: press, increment, decrement, show menu, cancel, scroll into view, custom actions (swipe items), and setting the
  focus, the selection, the expanded state, a number or a field's text.
- **Alerts** are the system's own `NSAlert` unless `MAUINT_DIALOGS=Nt`, and have its accessibility.
- **Text**: a field answers for characters, lines, ranges, the selection and the place of each on the screen, in UTF-16 units
  as AppKit counts them. A password is bullets.
- **Notifications**: focus, values, titles, expanded, selected text and children, menus that open or close, layout changes,
  destroyed elements, and announcements for `SemanticScreenReader.Announce` and live regions.

### Checking it

`eng/NT/a11y/AccessibilityCheck` runs inside `samples/HelloMauiNt` and asks the elements what AppKit asks them for VoiceOver.
It needs no permission. On macOS (the first line once in a fresh clone):

```
dotnet build src/Controls/src/Build.Tasks/Controls.Build.Tasks.csproj
dotnet build samples/HelloMauiNt
dotnet build eng/NT/a11y/AccessibilityCheck
artifacts/bin/AccessibilityCheck/Debug/net10.0/AccessibilityCheck --mac artifacts/bin/HelloMauiNt/Debug/net10.0/HelloMauiNt
```

It doesn't cover the notifications, which only a client hears. By hand: start VoiceOver (Cmd+F5) and Tab through an
application, or look at its tree in Xcode's Accessibility Inspector.

### Not yet

- **Listening to it** with VoiceOver, and the SDL backend, which doesn't ask the bridge.
- Items of a list that aren't realized are not in the tree. Text attributes (fonts, colors), and text ranges on labels.
- `SetSemanticFocus`: NSAccessibility has no request that moves VoiceOver's cursor.

## Android and iOS

The system asks on its main thread, and the application's UI thread is another one. The bridge (`MobileBridge`) therefore gives
the backends an immutable tree (`PlatformAccessibility.Mobile`, `IMobileAccessibility`): the main thread answers from the latest,
waits only for the first, and for the geometry of text at most 250 ms. Until a service asks, nothing is read or followed.

- **Android**: the host view is an `AccessibilityNodeProvider`. Nodes have the class name of the widget that they are like,
  which TalkBack says as the role, with states, ranges, headings, list positions, errors, hints and custom actions. Explore by
  touch, scrolling lists and pages, moving through text by character, word, line and paragraph, selecting and setting it, and
  events for all that changes. A scroll view holds only what it shows; TalkBack scrolls it for more.
- **iOS**: the host view's `accessibilityElements`, in reading order, with traits, values, hints and custom actions (from iOS 18
  on also the expanded state). Content that was scrolled out of view is in the list and comes into view when VoiceOver reaches it.
  Sliders and steppers are adjustable, three fingers scroll a page, a scrub closes the dialog on top. The rotor moves through a
  field's text through `UITextInput`.
- **Both**: while a dialog or modal page is up, only that is there, and opening it is a screen change. Announcements, live regions
  and `SetSemanticFocus` (it moves the reader's cursor) work.

### Checking it

The same project without `--mac` checks the bridge on any system: it runs the sample on the headless platform and reads and drives
the trees that the Android and iOS backends get.

```
artifacts/bin/AccessibilityCheck/Debug/net10.0/AccessibilityCheck artifacts/bin/HelloMauiNt/Debug/net10.0/HelloMauiNt
```

That doesn't cover the backends' own half, from that tree to the system's API. On Android `eng/NT/android/emulator-tour.sh` (the
"MAUI NT Android" workflow) saves what uiautomator reads from the gallery. On iOS the gallery checks its elements itself, asking
them what UIKit asks them for VoiceOver, prints the results and ends:

```
dotnet build samples/MauiNtGallery.iOS -c Release -r iossimulator-arm64 -p:AccessibilityCheck=true
xcrun simctl install booted artifacts/bin/MauiNtGallery.iOS/Release/net10.0-ios/iossimulator-arm64/MauiNtGallery.app
xcrun simctl launch --console-pty booted com.icetea.mauint.gallery
```

By hand: turn on TalkBack or VoiceOver and swipe through the gallery, or use Xcode's Accessibility Inspector for the simulator.

### Not yet

- **Listening to it** with TalkBack and VoiceOver. On iOS a switch and a text field take their traits from UIKit, which has none
  without a client, so those were not seen. On Android the actions, text and events were
  only checked on the bridge's side.
- Items of a list that aren't realized come only as it scrolls.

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
