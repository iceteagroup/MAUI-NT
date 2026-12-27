# Your first MAUI-NT app

Build one small app and run it on Windows, Linux, macOS, iPhone, Android, in the browser, and on a server.
The app has two screens and only basic controls: labels, an entry, a picker, option buttons, a check box and buttons.

| The order screen | The summary screen |
|---|---|
| ![The order screen: name, drink, size, milk and a Place order button](images/linux-order.png) | ![The summary screen: Thank you, the order and a Back button](images/linux-summary.png) |

There are two ways to do it:

1. [Let an AI agent build it](#let-an-ai-agent-build-it). This is the shortest way.
2. [Build it yourself](#build-it-yourself), a few commands per target.

The finished app is in [FirstApp](FirstApp).

You need the [.NET SDK](https://dotnet.microsoft.com/download), version 10 or later, for both.

## Let an AI agent build it

[![Watch Claude build the app](images/claude-video.jpg)](videos/claude.mp4)

[Watch the video](videos/claude.mp4): Claude Code goes from an empty folder to the desktop, browser and Android app in
three requests.

Your agent can read the MAUI-NT documentation while it works, through the docs MCP server at `https://maui-nt.org/mcp`.
It is free and needs no account.

### 1. Install the project templates

```bash
dotnet new install IceTeaGroup.MAUI-NT.Templates
```

### 2. Connect your agent to the docs

Open a terminal in an empty folder and run the line for your agent.

| Agent | Connect it |
|---|---|
| Claude Code | `claude mcp add --transport http maui-nt-docs https://maui-nt.org/mcp` |
| Codex | `codex mcp add maui-nt-docs --url https://maui-nt.org/mcp` |
| GitHub Copilot CLI | `copilot mcp add --transport http maui-nt-docs https://maui-nt.org/mcp` |
| Grok Build | `grok mcp add --transport http maui-nt-docs https://maui-nt.org/mcp` |
| Antigravity | `agy mcp add --type http maui-nt-docs https://maui-nt.org/mcp` |
| OpenCode | `opencode mcp add maui-nt-docs --url https://maui-nt.org/mcp` |
| Muse Code | Save the file below as `.mcp.json` in the folder |

```json
{
  "mcpServers": {
    "maui-nt-docs": { "type": "http", "url": "https://maui-nt.org/mcp" }
  }
}
```

### 3. Tell it what to build

Start the agent in that folder and paste this:

```text
Create a MAUI-NT app named FirstApp with "dotnet new maui-nt -n FirstApp --ui markup --browser".
Look up everything about MAUI-NT with the maui-nt-docs tools.

Order screen, titled "Coffee order":
- a label and an entry for the name
- a picker for the drink: Espresso, Cappuccino, Latte, Filter coffee
- option buttons for the size: Small, Medium, Large. Medium is selected
- a check box "Add milk"
- a button "Place order". Without a name it says "Please enter your name."

Summary screen, titled "Your order":
- "Thank you!" and one sentence with the whole order
- a button "Back"

The screens must fit a phone that is 390 pixels wide.
Build it, fix every error, then run it on my desktop.
```

### 4. Ask for another target

Say where you want the app next, in the same conversation:

| Target | Ask | What your machine needs |
|---|---|---|
| Windows, Linux, macOS | `Publish the app for win-x64 so that people without .NET can run it.` (or `linux-x64`, `osx-arm64`) | Nothing more |
| Browser | `Publish the browser version and open it.` | [The browser tools](browser.md#what-you-need) |
| Android | `Add Android to the app and run it on my phone.` | [Android tools](android.md#what-you-need) |
| iPhone | `Add iOS to the app and run it in the iPhone simulator.` | [A Mac with Xcode](ios.md#what-you-need) |
| Remote | `Serve the app with maui-nt serve and open it in my browser.` | [The runner](remote.md#what-you-need) |

## Build it yourself

Pick a target. Each page has a short video, the commands and how to give the app to other people.

| Target | You need |
|---|---|
| [Windows](windows.md) | The .NET SDK |
| [Linux](linux.md) | The .NET SDK |
| [macOS](macos.md) | The .NET SDK |
| [iPhone](ios.md) | A Mac with Xcode |
| [Android](android.md) | The Android SDK, and a phone or the emulator |
| [Browser (WebAssembly)](browser.md) | The .NET SDK and its browser tools |
| [Remote (runs on a server, shows in a browser)](remote.md) | The .NET SDK and the MAUI-NT runner |

Want several targets in one app? Give the options together: `dotnet new maui-nt -n FirstApp --browser --android`.

### The code of the two pages

Every page of this tutorial asks you to add the two pages of the app. Copy these six files into the folder that has
`FirstApp.csproj`, over the ones that are there:

- [MainPage.xaml](FirstApp/FirstApp/MainPage.xaml) and [MainPage.xaml.cs](FirstApp/FirstApp/MainPage.xaml.cs), the order screen
- [SummaryPage.xaml](FirstApp/FirstApp/SummaryPage.xaml) and [SummaryPage.xaml.cs](FirstApp/FirstApp/SummaryPage.xaml.cs), the summary screen
- [AppShell.xaml](FirstApp/FirstApp/AppShell.xaml) and [App.xaml.cs](FirstApp/FirstApp/App.xaml.cs), the title and the size of the window

The `.xaml` files hold the controls and their layout, as in .NET MAUI. You can edit them by hand or with the
[visual designer](https://maui-nt.org/designer). The `.xaml.cs` files hold what the app does. This is all of it:

```csharp
async void OnPlaceOrder(object? sender, EventArgs e)
{
    string name = NameEntry.Text?.Trim() ?? "";
    if (name.Length == 0)
    {
        await DisplayAlertAsync("Coffee order", "Please enter your name.", "OK");
        NameEntry.Focus();
        return;
    }

    string size = SmallRadioButton.IsChecked ? "small" : LargeRadioButton.IsChecked ? "large" : "medium";
    string milk = MilkCheckBox.IsChecked ? "with milk" : "without milk";

    await Navigation.PushAsync(new SummaryPage($"{name}, your {size} {DrinkPicker.SelectedItem} {milk} is on its way."));
}
```
