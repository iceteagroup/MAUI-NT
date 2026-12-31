// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using MauiNt.Platform.Web;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform.Browser;

/// <summary>When assistive technologies (screen readers) are served in the page (<see cref="BrowserApplication.Accessibility"/>).</summary>
public enum BrowserAccessibilityMode
{
    /// <summary>
    /// When the user asks for it: a page cannot know whether a screen reader runs, so the first element of the page is a
    /// button, "Turn on accessibility", that only assistive technologies find. The browser remembers the choice.
    /// </summary>
    OnRequest,

    /// <summary>From the start.</summary>
    Always,

    /// <summary>Never: assistive technologies find nothing in the page.</summary>
    Never,
}

/// <summary>
/// The page's side of accessibility (docs/ACCESSIBILITY.md, "Browser"; maui-nt.js, "Accessibility") for MAUI NT's ARIA
/// bridge (<c>MauiNt.Accessibility</c>), which is loaded when accessibility is turned on for the first time.
/// </summary>
internal sealed class BrowserAccessibility : IPageAccessibility
{
    private BrowserPlatform? _platform;

    internal static BrowserAccessibility Instance { get; } = new();

    public bool IsEnabled { get; private set; }

    public event Action? EnabledChanged;

    public event Action<int, int, bool>? Performed;

    /// <summary>Tells the page when to serve assistive technologies (it answers with an event when it does).</summary>
    internal void Start(BrowserPlatform platform)
    {
        if (_platform is not null)
        {
            return;
        }

        _platform = platform;
        PlatformAccessibility.Page = this;
        BrowserInterop.AccessibilityStart((int)(PlatformAccessibility.IsDisabled ? BrowserAccessibilityMode.Never : BrowserApplication.Accessibility));
    }

    /// <summary>An A11Y event of the page: kind (0 turned on or off, 1 activate, 2 focus), then on or the window, the node.</summary>
    internal void OnEvent(int kind, int target, int node)
    {
        if (kind != 0)
        {
            Performed?.Invoke(target, node, kind == 1);
            return;
        }

        IsEnabled = target != 0;
        if (IsEnabled)
        {
            PlatformAccessibility.EnsureDesktopBridge();
        }

        PageTextMirror.Always = IsEnabled;
        EnabledChanged?.Invoke();
    }

    public bool TryGetWindow(IPlatformWindowClient client, out int window, out double css, out bool blocked)
    {
        BrowserWindow? found = _platform?.FindWindow(client);
        window = found?.Id ?? 0;
        css = found is { Scale: > 0 } && _platform!.Scale > 0 ? found.Scale / _platform.Scale : 1;
        blocked = found is { IsEnabled: false };
        return found is not null;
    }

    public void Update(int window, string changes) => BrowserInterop.AccessibilityUpdate(window, changes);

    public void SetFocus(int window, int node) => BrowserInterop.AccessibilityFocus(window, node);

    public void SetBlocked(int window, bool blocked) => BrowserInterop.AccessibilityBlocked(window, blocked);

    public void Remove(int window) => BrowserInterop.AccessibilityRemove(window);

    public void Announce(string text, bool assertive) => BrowserInterop.AccessibilityAnnounce(text, assertive);
}
