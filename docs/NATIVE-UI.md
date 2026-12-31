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
| `WebView` | `MauiNt.WebView` | `MAUINT_WEBVIEW` | `Native`, an engine name | The web engine of `WebView` and `HybridWebView`. `Native`: WKWebView on macOS and iOS and Android's WebView, placed over the window; WebKitGTK on Linux, whose frames MAUI NT draws and which gets the view's input ([input of a page on Linux](#web-pages-on-linux)). In the browser and remote backends, an iframe over the window (a page of another origin is only shown, as the browser allows; `HybridWebView` shows a placeholder there). On Windows, Microsoft Edge WebView2 placed over the window (it needs the WebView2 runtime, preinstalled on Windows 10 and 11, and an `[STAThread]` `Main`, which the generated entry point has). An engine name picks it: `WebKitGTK`, `Headless` (for tests), `None` |
| `WebViewSandbox` | `MauiNt.WebViewSandbox` | `MAUINT_WEBVIEWSANDBOX` | `false`, `true` | Whether WebKitGTK (Linux) runs web pages in its sandbox ([the sandbox](#webkits-sandbox)). Set it before the first web view. The system web views of Windows, macOS, iOS and Android always have their own sandbox |
| `RemoteFiles` | `MauiNt.RemoteFiles` | `MAUINT_REMOTEFILES` | `Client`, `Server` | Remote backend: `Client` uploads from and downloads to the user's device; `Server` shows MAUI NT's dialogs over the server's file system, for trusted users of an internal tool ([REMOTE.md](REMOTE.md)) |
| `McpNativeDialogs` | `MauiNt.Mcp.NativeDialogs` | `MAUINT_MCP_NATIVEDIALOGS` | `false`, `true` | While an MCP agent drives the application, or a script of its command line runs, the file dialogs and alerts are MAUI NT's own (an agent can't work a system dialog). `true` keeps the platform's ([MCP.md](MCP.md)) |

Apps can show an open, save or folder dialog themselves with `await MauiNt.Essentials.NtFileDialogs.ShowAsync(new PlatformFileDialogRequest { Kind = ... })` (paths, none when cancelled): the platform's, else MAUI NT's drawn one. `window.GetNativeHandle()` (`MauiNt.NtWindowExtensions`) gives a shown window's HWND (Windows), NSWindow (macOS) or X11 window id (X11), else zero.

`HybridWebView` has the web view's own operations, so an application needs no reflection to reach the engine (Native AOT trims what only reflection uses): `AddUserScript(id, source)` and `RemoveUserScript(id)` (a script that runs in every frame before the page's own, from the next page load on), `Navigate(url)` (an absolute address, such as a local server's, instead of `DefaultFile`), `SetZoom(1.25)` and `SetBackgroundColor(Colors.Transparent)`. Called before the view is shown, they apply to its first page. A page of another origin can't call .NET; `MAUINT_HYBRIDWEBVIEW_ORIGINS` allows a development server's. Android's zoom scales the text only, Windows draws a partly transparent background opaque, and macOS only tells a transparent background from an opaque one. Where the page is drawn into the window (WebKitGTK), Tab moves the focus on to the window's next view; a page that needs the key itself, such as a code editor, gets it with `((MgNativeViewHost)view.Handler.PlatformView).AcceptsTab = true`. The system's own web views have the keyboard themselves.

`WebView.PermissionRequested` and `HybridWebView.PermissionRequested` (MAUI NT only, not part of .NET MAUI) let the application allow or deny what a page asks for: see [permissions of a web page](#permissions-of-a-web-page).

`WebView.Cookies` and the engine's cookies are kept the same. What the application adds, changes or takes out goes to the engine before the next page is asked for, the first one too, and what the site sets, changes or deletes is in the container when `Navigated` is raised. If both changed a cookie, the application's value counts. The web views of an application share the engine's cookies, also those without a container. In the browser the property has no effect: a page can't reach the cookies of its frames. Android tells names and values only, so a cookie that comes from the site has the page's host and `/` as its domain and path there.

`EvaluateJavaScriptAsync` takes scripts of any number of lines. A script can declare the same `let`, `const` or `class` as an earlier one, for example when it runs a second time. What stays for later scripts of the page differs: `WebView` runs a script inside `eval`, so its `let`, `const` and `class` end with it, except on Android. There the script runs in the page itself, so what the first script declares stays, and a script that declares it again runs in a block of its own and leaves the first value as it is. Use `var` or `window.name = value` for a value that later scripts need, on every platform. On Android a script that starts with a string, such as `'use strict'`, isn't run again in a block: put its declarations in a function. `HybridWebView.EvaluateJavaScriptAsync` does the same on Android.

Menus, tooltips, drop-downs, dialogs and modal pages lie over a page that is drawn into the window as over anything else. The system's own web views (WebView2, WKWebView) are above everything the window draws, so they hide while something covers them, and the window shows the page's picture in its place until it is over (Android and iOS have no picture: the place is empty). A tooltip hides only a page it lies over. For a layer of the application's own page, such as a command palette, the application says so: `((MgNativeViewHost)view.Handler.PlatformView).MakesWay = true` while it is shown.

See also [the desktop window](#the-desktop-window) and [selectable text](#selectable-text) below.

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

## Web pages on Linux

MAUI NT draws WebKitGTK's page into the window, so it passes the window's input on to it, beyond the mouse and the keyboard:

- **Input methods** (Chinese, Japanese, Korean, and dead keys): the page shows the composition and gets its `composition` and `input` events; the candidate window opens at the page's caret.
- **Touch** (X11, XInput 2.2): the page gets touch events, and scrolls, zooms with two fingers and opens its context menu on a long press by itself. Elsewhere in the window the fingers are MAUI NT's.
- **Drops from other applications**: files, links, text and HTML arrive as the page's `dragenter`, `dragover`, `dragleave` and `drop`, and in its text fields. WebKitGTK gives a page's script no dropped files (`dataTransfer.files` is empty, see [WebKit bug 271957](https://webkit.org/b/271957)); an `<input type="file">` takes them.
- **Drags the page starts** (`draggable` elements, links, pictures, selected text) move within the window, to the page or another web view. They don't leave the window, selected text is always copied, and the page gets its `drag` and `dragend`.

### WebKit's sandbox

WebKitGTK can run web pages in a sandbox made with bubblewrap (`bwrap`), which keeps the user's files and the network from a page that breaks out of the engine. It is off by default, as in WebKitGTK 4.1 itself, so that web views work on every distribution. `NativeUI.WebViewSandbox = true` (or `MauiNt.WebViewSandbox`, `MAUINT_WEBVIEWSANDBOX=1`), set before the first web view, turns it on for the application: consider it when the application shows pages it does not control.

The sandbox needs unprivileged user namespaces. Ubuntu 24.04 does not allow them (AppArmor, `kernel.apparmor_restrict_unprivileged_userns`), and WebKit then ends the whole process. MAUI NT tests the sandbox first and shows the reason and what to do in the view's place. Ubuntu's own profile allows it, once per computer:

```sh
sudo apt install apparmor-profiles
sudo cp /usr/share/apparmor/extra-profiles/bwrap-userns-restrict /etc/apparmor.d/
sudo apparmor_parser -r /etc/apparmor.d/bwrap-userns-restrict
```

## Permissions of a web page

`WebView.PermissionRequested` and `HybridWebView.PermissionRequested` are additions of MAUI NT, not part of .NET MAUI. They let the application allow or deny what a page asks for: the clipboard (`navigator.clipboard.read`), the microphone and the camera (`getUserMedia`), the location, notifications. They work as `CoreWebView2.PermissionRequested` does in WinForms NT and WPF NT.

```csharp
webView.PermissionRequested += async (_, e) =>
{
    if (e.Uri != "https://editor.example.com/")
        return;                                     // Default: the engine decides
    if (e.PermissionKind == WebViewPermissionKind.ClipboardRead)
        e.State = WebViewPermissionState.Allow;
    else if (e.PermissionKind is WebViewPermissionKind.Microphone or WebViewPermissionKind.Camera)
    {
        var deferral = e.GetDeferral();
        e.State = await DisplayAlertAsync("Editor", $"Allow the {e.PermissionKind}?", "Allow", "Don't allow")
            ? WebViewPermissionState.Allow : WebViewPermissionState.Deny;
        deferral.Complete();
    }
};
```

- The event is raised on the UI thread, with the page's origin in `Uri` (`app://0.0.0.1/` for the application's own page of a `HybridWebView`). The answer is read when the handlers return, or when the deferral completes (on any thread). Each request is answered once; closing the view denies those that wait.
- Without a handler, or with `State` left at `Default`, the engine does what it does without the event.
- A page that asks for the microphone and the camera together raises `Microphone`, then, if that was allowed, `Camera`: it gets them only if both are allowed.
- A page asks only from a secure address (https, `localhost` or the application's own page of a `HybridWebView`): not the HTML of an `HtmlWebViewSource`.

| Platform | Raised for | `Default` | What to know |
|---|---|---|---|
| Linux (WebKitGTK) | clipboard, microphone, camera, location, notifications | denies | The clipboard needs WebKitGTK 2.42 or later (earlier versions deny it without asking) and a user gesture: call `navigator.clipboard.read()` in a click handler. The page's scripts stand still until the request is answered, so don't wait for the page. A page may read what it copied itself without a request. The microphone and the camera need GStreamer's capture plugins (`gstreamer1.0-plugins-good`, `-bad` on Debian and Ubuntu). For a request of an `<iframe>`, `Uri` is the top page's: WebKitGTK doesn't tell the frame's |
| Windows (WebView2) | what Edge asks for | Edge's prompt | An answer of the application isn't saved in the profile: it is asked again the next time |
| macOS (WKWebView) | microphone, camera (macOS 12 and later) | WebKit's prompt | `Info.plist` needs `NSMicrophoneUsageDescription` and `NSCameraUsageDescription`: macOS ends an application that captures without them, and asks the user once for the application as well. WebKit has no public API for the clipboard: it decides itself (it shows its Paste button) |
| Android | microphone, camera | denies | The application needs the matching Android permission too |
| iOS, browser, remote | nothing | the engine or the browser decides | |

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

## The desktop window

`Window.Closing` is raised when the user or the system asks to close a window (its close button, Alt+F4, the taskbar), before it closes. A
handler that sets `Cancel` keeps it open: ask about unsaved work, and close it with `Application.CloseWindow` after the answer.
`Application.CloseWindow` and `Application.Quit` are the application's own and don't raise it. A web page that is left raises it too, and the
browser then asks with its own words. The end of a Windows session is not asked about.

`MauiNt.NtWindow` has the rest of a desktop window, as attached properties of `Window` and a few methods:

| Member | What it does |
| --- | --- |
| `State` | `Normal`, `Minimized` or `Maximized`. It follows the user (`Window.PropertyChanged` says when) and moves the window when it is set |
| `TitleBarView` | A view of the window's page that is its title bar: the page has the whole window, and the system drags, maximizes and snaps it by that view. What takes a press in the view keeps it: a view that is focusable, has a gesture or handles the pointer itself |
| `MaximizeButton` | The view in the title bar that Windows 11 shows its snap layouts over |
| `HasTitleBar` | Whether the platform gave the title bar over (read-only; `Window.PropertyChanged` says when): not in a browser or on a phone, where the application leaves its window buttons out |
| `RequestClose(window)` | Closes as the close button does, so `Window.Closing` can call it off |
| `Hide(window)`, `Show(window)` | Off the screen and the taskbar while the application goes on, and back (a tray icon) |

```csharp
NtWindow.SetTitleBarView(window, bar);
NtWindow.SetMaximizeButton(window, maximize);
close.Clicked += (_, _) => NtWindow.RequestClose(window);
window.Closing += (_, e) => e.Cancel = document.IsDirty && !confirmed;
```

macOS keeps its three window buttons over the left end of the title bar; leave them about 78 units. Elsewhere the application draws its own.
Windows keeps the invisible resize border and the shadow at the left, right and bottom; on Linux the window is resized by 5 units inside its
edges. `Application.ActivateWindow` brings a window to the front and restores a minimized one.

.NET MAUI's own `Window.TitleBar` works on the desktops too: the `TitleBar` control is drawn above the page, its menu bar and its modal
pages, at least 32 units high, and is the caption, without a line of code. MAUI NT draws the minimize, maximize and close buttons over its
end on Windows and Linux (`Window.IsMinimizable` and `Window.IsMaximizable` set to `false` disable them there); macOS keeps its own. Buttons,
fields, views with a gesture and the application's `PassthroughElements` take their press, and the window is dragged on the rest. With
`TitleBar.IsVisible` set to `false` the page has the whole window, and its top 32 units are the caption. `NtWindow.TitleBarView` wins when a
window has both, and `NtWindow.HasTitleBar` is only about that one. A browser and a phone ignore it, as .NET MAUI does.

## Selectable text

`MgText.IsSelectable` (attached, on a `Label`, with one style or with spans) lets the mouse or a pen select the label's text;
`MgText.IsSelectionScope` on a view around several of them lets one selection run over all of them in reading order.

| | |
| --- | --- |
| Drag, double click, triple click | by character, by word, the whole label; a drag after a double or triple click goes on in that unit |
| Shift and a click | extends |
| Ctrl+C, Ctrl+A, Escape (⌘ on Apple platforms) | copies, selects the scope, lets go |
| Secondary click on what is selected | Copy and Select All |

Labels one under another are copied as lines, and labels side by side with a tab between them. A label with a tap gesture is still tapped by a
click. Text that is only written on (an answer that is streamed) keeps its selection; any other change of a selected label lets go of it, and
so does a list that takes a selected row out of the window. A touch scrolls, as before. `MgRoot.SelectedText` is the selected text.
