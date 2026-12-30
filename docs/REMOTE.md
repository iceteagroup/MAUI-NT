# Remote backend: a MAUI NT application on a server, shown in a web browser

The remote backend (src/NT/Platform/MauiNt.Platform.Remote) runs the application on a server and
shows it in any web browser over a WebSocket. The application is unchanged: its drawn MAUI views are rendered on the
server by SDM, the frames go to the page as tiles, and the page sends the mouse, keyboard, touch, clipboard, files and
its screen back. There is no native code in the browser and none in the application: the page is a few scripts
(client/), served by the application itself or by `maui-nt serve`.

MAUI NT's host references the backend, so every MAUI NT application ships it. It is never chosen by default: a
desktop application runs on its desktop backend unless asked.

## Use it

One application, one browser (development):

```bash
MAUINT_PLATFORM=remote MAUINT_REMOTE=127.0.0.1:8090 dotnet App.dll    # then open http://127.0.0.1:8090/
```

Many browsers, each with its own instance (production), with `maui-nt serve`:

```bash
maui-nt serve App.dll                                  # http://127.0.0.1:8080/
maui-nt serve --host 0.0.0.0 --token auto --cert site.pfx App.dll
maui-nt serve --app /crm=Crm.dll --app /sales=Sales.dll  # several applications, one server
```

| Option | Meaning |
| --- | --- |
| `--port <n>`, `--host <address>` | where to listen (8080, 127.0.0.1) |
| `--token <secret>` | the page needs `?token=<secret>`; `auto` prints a new one; needed off loopback unless `--insecure` |
| `--cert <file.pfx>`, `--cert-password` | HTTPS and WSS |
| `--keep <minutes>` | how long a session waits for its browser after a lost connection (10) |
| `--leave <seconds>` | how long a session waits after its page was closed or reloaded (10) |
| `--max-sessions <n>` | sessions at the same time (20) |
| `--app /path=<App>` | serve an application under a path; repeat for more |

`serve` starts each session as `maui-nt run` would, with `MAUINT_PLATFORM=remote` and the backend on a Unix domain
socket only this user can open, and relays the browser's WebSocket to it. TLS, the token and the limits stay in
`serve`: the application never listens on the network. A browser that reloads or reconnects returns to its session,
which it proves with a key it made (Web Crypto) and the session bound itself to.

## What the page does

- **Mouse and keyboard**: as on a desktop backend, including double clicks, the wheel, capture, keyboard shortcuts,
  composition (IME) and the clipboard both ways.
- **Touch** (phones, tablets): a finger is the mouse (tap, press and drag a slider, select text); a finger that moves
  quickly after it went down pans what is under it, and the page runs the fling after the lift ("Scrolling and touch").
- **The soft keyboard**: MAUI NT tells the backend which drawn view takes text (`IRemoteToolkit`,
  src/NT/MauiNt/NtRemoteToolkit.cs). The page opens the phone's keyboard when a tap lifts on an `Entry`, `Editor` or
  `SearchBar` that is enabled and not read-only, with the keyboard its MAUI `Keyboard` asks for (numeric, telephone,
  e-mail, URL, text), and the focused field is scrolled into view when the keyboard makes the page smaller.
- **Windows and dialogs**: the main window is the page; other windows float on it with a frame the page draws.
  MAUI's alerts, action sheets, prompts, pickers and menus are drawn overlays, so they work unchanged.
- **Files**: the backend's file dialogs upload from the user's computer (open) and download to it (save).
  `MAUINT_REMOTEFILES=Server` (`NativeUI.RemoteFiles`, [NATIVE-UI.md](NATIVE-UI.md)) shows MAUI NT's own dialogs over
  the server's files instead, for trusted users of an internal tool.
- **Screen**: the page's size, pixel ratio, dark mode and reduced motion are the application's screen and settings.
- **MCP**: a served session takes part in MCP like any other (`maui-nt run --mcp` or `MAUINT_MCP=1` in serve's
  environment), so agents can drive and screenshot remote sessions.

## The toolkit interface

The backend is toolkit-neutral in MAUI NT. What it needs from the application goes through
`MauiNt.Platform.Remote.IRemoteToolkit`, which MAUI NT's host sets as `Remote.Toolkit` before its first window:

| Member | MAUI NT |
| --- | --- |
| `CollectTextAreas` | the visible text fields of a window, clipped by the scroll views around them |
| `EditableAt` | the text field under a finger, or none (a button or other input view stops the search) |
| `FocusedKeyboard`, `FocusChanged` | the focused text field's keyboard, raised when the focus moves to or from one |
| `BringFocusedIntoView` | scrolls every `ScrollView` around the focused field |
| `CollectScrollAreas` | what scrolls in a window as its last frame shows it, for the page's local scrolling |
| `FindPan` | what a finger that went down at a point pans: the scroll views and editors there, innermost first |
| `Shutdown` | `Application.Quit()` when the page's session ends |

## Settings

`MAUINT_REMOTE` (the address, or `unix:<path>`), `MAUINT_REMOTE_TOKEN`, `MAUINT_REMOTE_KEEP`, `MAUINT_REMOTE_LEAVE`,
`MAUINT_REMOTE_WAIT`, `MAUINT_REMOTE_MAX_UPLOAD`, `MAUINT_REMOTE_CLIENT_KEY` (`required`, `optional`, `off`),
`MAUINT_REMOTE_PAGE_MODE=0` (the main window floats), `MAUINT_REMOTE_TOUCH_UI` (force touch-first on or off),
`MAUINT_REMOTE_TRACE=1` and `MAUINT_REMOTE_STATS=1` (logs). `maui-nt serve` passes the `MAUINT_REMOTE_*` variables of
its environment to the sessions.

## Scrolling and touch

The wheel or a finger over a `ScrollView`, `CollectionView`, `ListView`, `CarouselView`, multiline `Editor` or another view that scrolls moves it in the page
at once, before the server answers, as RDP moves the pixels it has and then paints what came in. The server's frames then
bring the rows that came in.

`remote-scroll.js` and `RemoteFrames.Regions.cs` (the wire format) are the same in WinForms-NT, WPF NT and MAUI NT: change
them in all three. What differs (when a press becomes a pan, the release velocity, the curve of a fling) is in the rules
each remote client gives the script, so each stack flings as it does on the desktop.

- **The regions.** With its pixels, a frame carries what scrolls in the window when it or the input applied changed
  (operation 5, `RemoteFrames.ScrollRegion`, collected by `RemoteScrollRegions` from `CollectScrollAreas`): the viewport,
  the position and the largest position (device pixels), the axes, what a wheel notch scrolls, whether the vertical wheel
  scrolls it sideways, and the parts of it where another view takes the wheel or the finger (sliders, pickers).
- **The prediction.** An event goes to the server as before. The page also finds the region the server will scroll and
  moves the pixels it has: smoothly under the wheel (a notch in about 100 ms), with the finger under a finger.
- **The strip that came in.** What the server has not sent yet has the region's background color at first (the most
  common color in it), so nothing flickers on a fast link; when its rows are later than 150 ms (`LATE_MS`) it shimmers, a
  light that crosses the region, until they come (a plain tint with reduced motion). RDP shows the old pixels twice there.
- **What stays in place.** Headers and frozen columns are parts of the region that move on one axis or not at all; scroll
  indicators drawn over the content are drawn again where they are.
- **Under a finger** the page and `RemoteTouchInput` have the same rules: a press becomes a pan after 8 CSS pixels unless
  the finger was held still 450 ms, a clear first direction locks the axis, and the pan stays with the innermost view at
  the point that could scroll that way. After the lift the page runs the fling and sends each step to the server, which
  applies it as it applied the finger's moves: one curve.
- **A carousel** (`RegionFlags.Pages`) turns the page in the page itself: after the lift it goes on to the next page when the
  finger was faster than 300 units a second, else to the nearest, with the curve of the desktop's snap, and sends the steps
  as a fling's. The server settles on that page 400 ms after the last step. A looping carousel's position goes on past its
  last item for the page (`MgItemsView.PageOffset`), where the view itself starts over.
- **A dragged scroll bar.** An area says where the thumbs of the scroll bars it shows are and where they run
  (`PageScrollArea.Bars`): the page moves the thumb with the mouse and the content with it, at the same share of the track.
  A `SEQ` event (25) after the mouse move numbers it. The scroll views take no scroll keys, so there are none to predict.
- **The focused editor on a phone or tablet** lies under the browser's own text field, which scrolls by itself, at once: the
  page moves the editor's pixels to the field's position (`onTextScroll`) and sends it (`TEXTSCROLL`, numbered); the server's
  position goes to the field only after it rested for a second (`MIRROR_REST_MS`).
  A finger elsewhere may take the focus from the field, which the page learns a round trip later: until then (at most a
  second) the browser's field lets taps through (`suspendMirror`), so a quick tap back on the field reaches the server and
  the keyboard stays open.
- **Reconciliation.** Events carry a sequence number, and each frame says the last one applied. The page shows the frame's
  position plus its own scrolls the frame does not include yet, so a wrong guess lasts one round trip. A scroll no frame
  acknowledges is forgotten after four times the measured acknowledgement time (0.5 to 4 s).
- Where nothing scrolls by a region (a view that scrolls itself), a pan becomes wheel steps and the server's frames show it.
- Not predicted: the snap of a carousel after the wheel (the server's), calendars and maps, and touchpad momentum beyond what the wheel events say.

## A window of a running application

`NtRemoteWindow` (`MauiNt`) hands a window that is open on the computer over to a page, and takes it back. It is the same window with the same page: what is typed and open stays, and the application goes on. An application that is normally on the screen can thus be used from a phone for a while.

```csharp
var elsewhere = new NtRemoteWindow(window)          // once, on the UI thread
{
    AwayTitle = "The window is on your phone.",     // what the computer shows meanwhile; a press there brings the window back
    AwayHint = "Click here to bring it back.",
};
elsewhere.Changed += (_, _) => …;                   // it went, or it is back

// in the application's own web server, once it knows who is asking:
if (await NtRemoteWindow.PageFileAsync(path) is { } file) …          // the page and its scripts, and /app/
await elsewhere.ServeAsync(webSocket, cancel);                       // the WebSocket the page opens at /ws of its address; ends when the window is back
```

- **The application decides who may connect.** Nothing listens by itself, and there is no token: whoever is given a WebSocket has the window, with all that can be done in it. Serve it on loopback, or over an encrypted connection to somebody you know.
- **It comes back** by a press, a key or the window's close button on the computer, by `TakeBack()`, when the page is gone (there is no waiting for it to connect again), and when another page asks for it.
- **A HybridWebView** goes along: while the window is away it is an `<iframe>` of the page that loads the application's packaged files from `/app/` (`PageFileAsync` has them only while the window is away, and not above the folder of the view). Its page starts anew there, and again when the window is back, so the
  application sends it what it has to show, as at its first start. Messages, `EvaluateJavaScriptAsync` and `InvokeJavaScriptAsync` work as at home.
- **A WebView** stays on the computer where the system draws it in a window of its own (Windows, macOS). Where it is drawn into the canvas (Linux) it is seen in the page as well.
- **File dialogs** are about the computer's files and are MAUI NT's own while the window is away. `PickFilesThereAsync` asks for files of the page's user instead, such as a photo of their phone, and gives the paths of the copies, which are removed when the application ends.
- `OpenUri` opens a link in the page's browser, and `IsTouchPage` says whether it is a phone's or a tablet's.
