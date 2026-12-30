// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;

namespace MauiNt.Platform;

/// <summary>Whether a feature uses the platform's own user interface or MAUI NT's, drawn by the toolkit.</summary>
public enum NativeUIMode
{
    /// <summary>The platform's user interface where it has one, else MAUI NT's.</summary>
    Native = 0,

    /// <summary>MAUI NT's user interface, drawn by the toolkit, everywhere.</summary>
    Nt = 1,
}

/// <summary>Whose files the file dialogs of the remote backend show.</summary>
public enum NativeUIRemoteFiles
{
    /// <summary>The user's: an open dialog uploads files from the user's device, a save dialog downloads the file.</summary>
    Client = 0,

    /// <summary>The server's: MAUI NT's own dialogs over the server's file system, for trusted users.</summary>
    Server = 1,
}

/// <summary>
/// The switches that choose between the platform's user interface and MAUI NT's (docs/NATIVE-UI.md). WinForms-NT,
/// MAUI NT and WPF NT have the same switches. Each one is read, the first time it is used, from a property set in code,
/// else the <c>MauiNt.&lt;Feature&gt;</c> AppContext switch (a <c>RuntimeHostConfigurationOption</c> in the project),
/// else the <c>MAUINT_&lt;FEATURE&gt;</c> environment variable, else its default. The values are not case sensitive; an
/// unknown value is the default.
/// </summary>
public static class NativeUI
{
    private const string SwitchPrefix = "MauiNt.";
    private const string VariablePrefix = "MAUINT_";

    private static NativeUIMode? s_dialogs;
    private static NativeUIMode? s_dateTimePicker;
    private static NativeUIMode? s_textSelection;
    private static NativeUIMode? s_contextMenu;
    private static string? s_webView;
    private static NativeUIRemoteFiles? s_remoteFiles;
    private static bool? s_mcpNativeDialogs;
    private static bool? s_webViewSandbox;

    /// <summary>
    /// File dialogs (the platform's on Windows, macOS, the XDG desktop portal on Linux, Android, iOS, the browser's file
    /// chooser in the browser and remote backends) and DisplayAlert (the system's alert on macOS, Android and iOS; drawn
    /// on Windows), or MAUI NT's.
    /// <c>MauiNt.Dialogs</c>, <c>MAUINT_DIALOGS</c>; <see cref="NativeUIMode.Native"/> by default.
    /// </summary>
    public static NativeUIMode Dialogs
    {
        get => s_dialogs ??= ReadMode("Dialogs");
        set => s_dialogs = value;
    }

    /// <summary>
    /// The date and time pickers of a phone or tablet: the system's (Android, iOS) or a phone browser's own, or MAUI
    /// NT's drawn calendar and clock. Desktops and desktop browsers always show the drawn ones.
    /// <c>MauiNt.DateTimePicker</c>, <c>MAUINT_DATETIMEPICKER</c>; <see cref="NativeUIMode.Native"/> by default.
    /// </summary>
    public static NativeUIMode DateTimePicker
    {
        get => s_dateTimePicker ??= ReadMode("DateTimePicker");
        set => s_dateTimePicker = value;
    }

    /// <summary>
    /// Text selection by touch: the platform's selection handles and edit menu, or MAUI NT's. <c>MauiNt.TextSelection</c>,
    /// <c>MAUINT_TEXTSELECTION</c>; <see cref="NativeUIMode.Native"/> by default. A long press selects the word and shows
    /// handles (drawn by MAUI NT); the edit menu is the system's where the platform has one
    /// (<see cref="IPlatform.TextEditMenu"/>: Android's floating text toolbar, iOS's edit menu), else MAUI NT's. In a phone
    /// or tablet browser (WebAssembly, remote) the browser's own, on an invisible text field over the focused field
    /// (<see cref="Web.PageTextMirror"/>).
    /// </summary>
    public static NativeUIMode TextSelection
    {
        get => s_textSelection ??= ReadMode("TextSelection");
        set => s_textSelection = value;
    }

    /// <summary>
    /// The context menus of <c>FlyoutBase.ContextFlyout</c> (MAUI NT only): the system's context menu on Android and iOS
    /// (17.4 and later; <see cref="IPlatform.ContextMenu"/>), as .NET MAUI shows them there, or MAUI NT's drawn menu.
    /// Other platforms always draw it. <c>MauiNt.ContextMenu</c>, <c>MAUINT_CONTEXTMENU</c>; <see cref="NativeUIMode.Native"/>
    /// by default.
    /// </summary>
    public static NativeUIMode ContextMenu
    {
        get => s_contextMenu ??= ReadMode("ContextMenu");
        set => s_contextMenu = value;
    }

    /// <summary>
    /// The web engine of <c>WebView</c> and <c>HybridWebView</c>: <c>Native</c> (the default, the platform's) or an
    /// engine by name (<c>WebKitGTK</c>, <c>Headless</c>, <c>None</c>). <c>MauiNt.WebView</c>, <c>MAUINT_WEBVIEW</c>.
    /// </summary>
    public static string WebView
    {
        get => s_webView ??= Read("WebView") is { Length: > 0 } engine ? engine : "Native";
        set => s_webView = string.IsNullOrEmpty(value) ? "Native" : value;
    }

    /// <summary>
    /// Whose files the file dialogs of the remote backend show: the user's (<see cref="NativeUIRemoteFiles.Client"/>, the
    /// default: an open dialog uploads files from the user's device, a save dialog downloads the file the application
    /// writes) or the server's (<see cref="NativeUIRemoteFiles.Server"/>, MAUI NT's own dialogs over the server's file
    /// system, for trusted users of an internal tool). <c>MauiNt.RemoteFiles</c>, <c>MAUINT_REMOTEFILES</c>. Read when
    /// the remote platform starts.
    /// </summary>
    public static NativeUIRemoteFiles RemoteFiles
    {
        get => s_remoteFiles ??= Enum.TryParse(Read("RemoteFiles"), ignoreCase: true, out NativeUIRemoteFiles files) && Enum.IsDefined(files) ? files : NativeUIRemoteFiles.Client;
        set => s_remoteFiles = value;
    }

    /// <summary>
    /// Whether the dialogs keep the platform's while an MCP agent drives the application (docs/MCP.md).
    /// <c>MauiNt.Mcp.NativeDialogs</c>, <c>MAUINT_MCP_NATIVEDIALOGS</c>; <see langword="false"/> by default: while an
    /// agent drives the application, or a script of its command line runs, the file dialogs are MAUI NT's own.
    /// </summary>
    public static bool McpNativeDialogs
    {
        get => s_mcpNativeDialogs ??= Read("Mcp.NativeDialogs") is { } value && (value == "1" || bool.TryParse(value, out bool on) && on);
        set => s_mcpNativeDialogs = value;
    }

    /// <summary>
    /// Whether WebKitGTK, the web engine on Linux, runs web pages in its sandbox (bubblewrap): <see langword="false"/> by
    /// default, as WebKitGTK 4.1's own default. The sandbox needs unprivileged user namespaces, which Ubuntu 24.04 does not
    /// allow: where it cannot start, web views then fail with an error that says so (docs/NATIVE-UI.md). Set it before the
    /// first web view. The system web views of Windows, macOS, iOS and Android always have their own sandbox.
    /// <c>MauiNt.WebViewSandbox</c>, <c>MAUINT_WEBVIEWSANDBOX</c>.
    /// </summary>
    public static bool WebViewSandbox
    {
        get => s_webViewSandbox ??= Read("WebViewSandbox") is { } value && (value == "1" || bool.TryParse(value, out bool on) && on);
        set => s_webViewSandbox = value;
    }

    private static NativeUIMode ReadMode(string feature)
        => Enum.TryParse(Read(feature), ignoreCase: true, out NativeUIMode mode) && Enum.IsDefined(mode) ? mode : NativeUIMode.Native;

    /// <summary>The AppContext switch of <paramref name="feature"/>, else its environment variable.</summary>
    private static string? Read(string feature)
    {
        object? data = AppContext.GetData(SwitchPrefix + feature);
        string? value = data as string ?? (data is bool flag ? (flag ? "true" : "false") : null);
        return (value ?? Environment.GetEnvironmentVariable(VariablePrefix + feature.Replace('.', '_').ToUpperInvariant()))?.Trim();
    }
}
