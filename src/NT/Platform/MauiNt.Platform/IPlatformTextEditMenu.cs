// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform;

/// <summary>The actions of a text edit menu.</summary>
[Flags]
public enum PlatformEditActions
{
    /// <summary>None.</summary>
    None = 0,

    /// <summary>Cut the selection.</summary>
    Cut = 1,

    /// <summary>Copy the selection.</summary>
    Copy = 2,

    /// <summary>Paste.</summary>
    Paste = 4,

    /// <summary>Select all the text.</summary>
    SelectAll = 8,
}

/// <summary>The system's floating edit menu of text (see <see cref="IPlatform.TextEditMenu"/>).</summary>
public interface IPlatformTextEditMenu
{
    /// <summary>
    /// Shows (or moves) the menu next to a selection of <paramref name="window"/> (its position and size in the window's
    /// logical units) with <paramref name="actions"/>. <paramref name="chosen"/> gets the action picked, from any thread.
    /// Returns false when the menu cannot show now (the toolkit draws its own). Called on the UI thread.
    /// </summary>
    bool Show(IPlatformWindow window, double x, double y, double width, double height, PlatformEditActions actions, Action<PlatformEditActions> chosen);

    /// <summary>
    /// Shows the menu with <paramref name="items"/> (an app's own, such as the items of a context flyout) after the
    /// actions. Returns false when the menu cannot show them (the toolkit draws its own).
    /// </summary>
    bool Show(IPlatformWindow window, double x, double y, double width, double height, PlatformEditActions actions, IReadOnlyList<PlatformMenuItem> items, Action<PlatformEditActions> chosen)
        => items.Count == 0 && Show(window, x, y, width, height, actions, chosen);

    /// <summary>Hides the menu.</summary>
    void Hide();
}
