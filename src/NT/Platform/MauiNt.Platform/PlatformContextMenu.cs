// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform;

/// <summary>An item of a menu the system draws (<see cref="IPlatformContextMenu"/>, <see cref="IPlatformTextEditMenu"/>).</summary>
public sealed class PlatformMenuItem
{
    /// <summary>Gets the text.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Gets whether the item can be chosen.</summary>
    public bool IsEnabled { get; init; } = true;

    /// <summary>Gets whether the item is a separator (Android draws a divider, UIKit starts a section).</summary>
    public bool IsSeparator { get; init; }

    /// <summary>Gets the picture as a PNG, or null.</summary>
    public byte[]? IconPng { get; init; }

    /// <summary>Gets the pixels per unit of <see cref="IconPng"/>.</summary>
    public double IconScale { get; init; } = 1;

    /// <summary>Gets the items of a sub menu, or null.</summary>
    public IReadOnlyList<PlatformMenuItem>? Children { get; init; }

    /// <summary>Gets what runs when the item is chosen; called from any thread.</summary>
    public Action? Invoked { get; init; }

    /// <summary>A separator.</summary>
    public static PlatformMenuItem Separator { get; } = new() { IsSeparator = true };
}

/// <summary>The system's context menu (see <see cref="IPlatform.ContextMenu"/>).</summary>
public interface IPlatformContextMenu
{
    /// <summary>
    /// Shows the menu at a point of <paramref name="window"/> (its logical units) with <paramref name="items"/>. Returns
    /// false when the menu cannot show now (the toolkit draws its own). Called on the UI thread.
    /// </summary>
    bool Show(IPlatformWindow window, double x, double y, IReadOnlyList<PlatformMenuItem> items);
}
