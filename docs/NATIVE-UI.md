# Native UI switches

Some features can use the platform's own user interface (the system dialogs, the browser's file chooser) or MAUI NT's,
drawn by the toolkit. The `NativeUI` class (`MauiNt.Platform`) holds one switch per feature. WinForms-NT, MAUI NT and
WPF NT have the same switches, with the prefix `WinFormsNt`, `MauiNt` or `WpfNt`.

Each switch is read the first time it is used, from:

1. the `NativeUI` property, set in code before the feature is used;
2. else the AppContext switch `MauiNt.<Feature>` (a `RuntimeHostConfigurationOption` in the project);
3. else the environment variable `MAUINT_<FEATURE>`;
4. else the default.

Values are not case sensitive; an unknown value is the default.

| Property | AppContext switch | Environment variable | Values (default first) | What it does in MAUI NT |
| --- | --- | --- | --- | --- |
| `Dialogs` | `MauiNt.Dialogs` | `MAUINT_DIALOGS` | `Native`, `Nt` | The file dialogs of `FilePicker` and `MediaPicker`: the system's on Windows, macOS, Linux (the XDG desktop portal), Android and iOS, the browser's file chooser in the browser and remote backends. `DisplayAlert`: the system's alert on macOS (`NSAlert`), Android (`AlertDialog`) and iOS (`UIAlertController`) with the alert's own button texts; MAUI NT's drawn dialog on Windows (as .NET MAUI's in-window ContentDialog) and where the platform has none. Action sheets and prompts are always MAUI NT's |
| `DateTimePicker` | `MauiNt.DateTimePicker` | `MAUINT_DATETIMEPICKER` | `Native`, `Nt` | `DatePicker` and `TimePicker` on a phone or tablet: the system pickers in the Android and iOS apps, the browser's own in a phone or tablet browser (WASM and remote; the drawn ones when the browser refuses to open its picker). Desktops and desktop browsers always show the drawn calendar and clock. `Nt` keeps the drawn ones everywhere |
| `TextSelection` | `MauiNt.TextSelection` | `MAUINT_TEXTSELECTION` | `Native`, `Nt` | A long press in a text box selects the word and shows handles, drawn by MAUI NT everywhere. The edit menu (Cut, Copy, Paste, Select all) is the system's on Android (floating text toolbar, Android 6+) and iOS (edit menu, iOS 16+); elsewhere, or with `Nt`, MAUI NT draws it (Undo, Cut, Copy, Paste, Delete, Select All, as the right-click menu and the text boxes of WinForms NT and WPF NT; in the browser its Paste reads the system clipboard first, and the browser may ask once). Phone and tablet browsers (WASM, remote): an invisible text field lies over the focused text field (not a password), so the browser's own long press, selection handles and edit menu work; its edits and selection go to the field |
| `ContextMenu` | `MauiNt.ContextMenu` | `MAUINT_CONTEXTMENU` | `Native`, `Nt` | MAUI NT only. The menu of `FlyoutBase.ContextFlyout`: Android's own context menu (where the view was pressed on Android 7+, no pictures) and UIKit's menu on iOS 17.4+ (file and font pictures), as .NET MAUI shows them; MAUI NT's drawn menu elsewhere, on earlier iOS versions, or with `Nt`. The items of a flyout that applies to a text box join the system's edit menu (`TextSelection`). When and which menus open is the same either way: see [Context flyouts](#context-flyouts) |
| `WebView` | `MauiNt.WebView` | `MAUINT_WEBVIEW` | `Native`, an engine name | The web engine of `WebView` and `HybridWebView`. `Native`: WKWebView on macOS and iOS and Android's WebView, placed over the window; WebKitGTK on Linux, whose frames MAUI NT draws and which gets the view's input. In the browser and remote backends, an iframe over the window (a page of another origin is only shown, as the browser allows; `HybridWebView` shows a placeholder there). On Windows, Microsoft Edge WebView2 placed over the window (it needs the WebView2 runtime, preinstalled on Windows 10 and 11, and an `[STAThread]` `Main`, which the generated entry point has). An engine name picks it: `WebKitGTK`, `Headless` (for tests), `None` |
| `RemoteFiles` | `MauiNt.RemoteFiles` | `MAUINT_REMOTEFILES` | `Client`, `Server` | Remote backend: `Client` uploads from and downloads to the user's device; `Server` shows MAUI NT's dialogs over the server's file system, for trusted users of an internal tool ([REMOTE.md](REMOTE.md)) |
| `McpNativeDialogs` | `MauiNt.Mcp.NativeDialogs` | `MAUINT_MCP_NATIVEDIALOGS` | `false`, `true` | While an MCP agent drives the application, or a script of its command line runs, the file dialogs and alerts are MAUI NT's own (an agent can't work a system dialog). `true` keeps the platform's ([MCP.md](MCP.md)) |

Apps can show an open, save or folder dialog themselves with `await MauiNt.Essentials.NtFileDialogs.ShowAsync(new PlatformFileDialogRequest { Kind = ... })` (paths, none when cancelled): the platform's, else MAUI NT's drawn one. `window.GetNativeHandle()` (`MauiNt.NtWindowExtensions`) gives a shown window's HWND (Windows), NSWindow (macOS) or X11 window id (X11), else zero.

`HybridWebView` has the web view's own operations, so an application needs no reflection to reach the engine (Native AOT trims what only reflection uses): `AddUserScript(id, source)` and `RemoveUserScript(id)` (a script that runs in every frame before the page's own, from the next page load on), `Navigate(url)` (an absolute address, such as a local server's, instead of `DefaultFile`), `SetZoom(1.25)` and `SetBackgroundColor(Colors.Transparent)`. Called before the view is shown, they apply to its first page. A page of another origin can't call .NET; `MAUINT_HYBRIDWEBVIEW_ORIGINS` allows a development server's. Android's zoom scales the text only, Windows draws a partly transparent background opaque, and macOS only tells a transparent background from an opaque one.

In a project file:

```xml
<ItemGroup>
  <RuntimeHostConfigurationOption Include="MauiNt.Dialogs" Value="Nt" />
  <RuntimeHostConfigurationOption Include="MauiNt.RemoteFiles" Value="Server" />
</ItemGroup>
```

In code, before the application starts:

```csharp
MauiNt.Platform.NativeUI.Dialogs = MauiNt.Platform.NativeUIMode.Nt;
```

## Context flyouts

`FlyoutBase.ContextFlyout` opens on any view, as in .NET MAUI since dotnet/maui#40482 (and #41332), with each platform's
rules (`MgContextFlyouts` in `MauiNt.Drawn`):

| | Windows, Linux, other browsers | iOS, macOS, browsers on Apple devices | Android |
| --- | --- | --- | --- |
| Opens with | secondary click, touch or pen long press, Shift+F10, the menu key | secondary click, long press | secondary click, long press, holding Enter or the D-pad center on a focused control |
| Which menu | the element's, or its closest ancestor's | the element's, or its closest ancestor's | the element's, then its ancestors' |
| A long press on a view with a long-press or drag gesture | the gesture | the menu | the gesture |
| Text boxes (Entry, Editor, SearchBar) | their own flyout replaces the text menu | keep their long press (selection); the flyout items follow the text actions in the edit menu and the secondary-click menu | the same, with the items before the text actions in the secondary-click menu |
| Pictures (file and font images) | shown | shown | none |

The menu reads the items each time it opens. Disabled and input transparent elements, and flyouts with only separators,
open none. Like .NET MAUI: the MSBuild property `MauiEnableMobileContextFlyouts` set to `false` turns the menus off on
iOS and Android and the text menu items on Apple and Android; the AppContext switch
`Microsoft.Maui.RuntimeFeature.IsAndroidContextFlyoutKeyTrackingEnabled` set to `false` stops held keys from opening
them on Android.
