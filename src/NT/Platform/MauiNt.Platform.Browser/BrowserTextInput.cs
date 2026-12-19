// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Drawing;

using MauiNt.Platform.Web;

namespace MauiNt.Platform.Browser;

/// <summary>
/// The soft keyboard of phones and tablets in the page (docs/REMOTE.md, "Input"), through the toolkit
/// (<see cref="PageToolkit.Current"/>): shown for the focused element that takes text, hidden otherwise. A mobile browser
/// opens the keyboard only for a focus made inside the user's gesture: when a finger goes down the backend tells the page
/// whether what is under it takes text, and the page focuses its input for the keyboard when that finger is lifted. When the visible part of the page gets smaller the focused element is brought into view.
/// </summary>
internal static class BrowserTextInput
{
    private static IPageToolkit? s_registered;
    private static double s_pageHeight;

    /// <summary>Follows the toolkit's focus (UI thread, once).</summary>
    internal static void Register()
    {
        IPageToolkit? toolkit = PageToolkit.Current;
        if (toolkit is null || ReferenceEquals(toolkit, s_registered))
        {
            return;
        }

        s_registered = toolkit;
        toolkit.FocusChanged += OnFocusChanged;
    }

    private static void OnFocusChanged()
    {
        if (PageToolkit.Current is not { } toolkit)
        {
            return;
        }

        PageKeyboard? kind = toolkit.FocusedKeyboard;
        if (BrowserPlatform.TraceEnabled)
        {
            BrowserPlatform.Trace($"keyboard focus: {(kind is { } k ? k.Mode : "no keyboard")}");
        }

        BrowserInterop.SetKeyboard(kind is not null, kind?.Mode ?? string.Empty, kind?.Hint ?? string.Empty, kind?.Capitalize ?? string.Empty);
    }

    /// <summary>Tells the page what the finger now down (pointer id) is on: something that takes text (its keyboard), or not (null).</summary>
    internal static void SetTouchTarget(int id, PageKeyboard? kind) =>
        BrowserInterop.SetTouchTarget(id, kind is not null, kind?.Mode ?? string.Empty, kind?.Hint ?? string.Empty);

    /// <summary>The page's visible height changed (CSS pixels): when it got smaller the focused element is brought into view.</summary>
    internal static void PageHeightChanged(double height)
    {
        double previous = s_pageHeight;
        s_pageHeight = height;
        if (previous > 0 && height < previous && PageToolkit.Current is { FocusedKeyboard: not null } toolkit)
        {
            toolkit.BringFocusedIntoView();
        }
    }
}
