# Remote backend: a MAUI NT application on a server, shown in a web browser

The remote backend (src/NT/Platform/MauiNt.Platform.Remote) runs the application on a server and
shows it in any web browser over a WebSocket. The application is unchanged: its drawn MAUI views are rendered on the
server by SDM, the frames go to the page as tiles, and the page sends the mouse, keyboard, touch, clipboard, files and
its screen back. There is no native code in the browser and none in the application: the page is three scripts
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
  quickly after it went down pans what is under it, as wheel steps, so every scrollable MAUI view follows, and the
  page runs the fling after the lift.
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
| `Shutdown` | `Application.Quit()` when the page's session ends |

## Settings

`MAUINT_REMOTE` (the address, or `unix:<path>`), `MAUINT_REMOTE_TOKEN`, `MAUINT_REMOTE_KEEP`, `MAUINT_REMOTE_LEAVE`,
`MAUINT_REMOTE_WAIT`, `MAUINT_REMOTE_MAX_UPLOAD`, `MAUINT_REMOTE_CLIENT_KEY` (`required`, `optional`, `off`),
`MAUINT_REMOTE_PAGE_MODE=0` (the main window floats), `MAUINT_REMOTE_TOUCH_UI` (force touch-first on or off),
`MAUINT_REMOTE_TRACE=1` and `MAUINT_REMOTE_STATS=1` (logs). `maui-nt serve` passes the `MAUINT_REMOTE_*` variables of
its environment to the sessions.

## Scrolling and touch

The server draws every scroll and maps touch to the mouse and the wheel.
