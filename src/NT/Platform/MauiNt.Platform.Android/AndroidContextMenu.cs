// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using Android.Views;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform.Android;

/// <summary>
/// Android's own context menu, as <c>View.showContextMenu(x, y)</c> of the host view builds it: a popup where the view
/// was pressed on Android 7 and later, a dialog before. Separators start a group, which Android 9 and later draw a
/// divider for; items have no pictures, as Android's context menus have none (.NET MAUI's context flyouts do the same).
/// </summary>
internal sealed class AndroidContextMenu : IPlatformContextMenu
{
    private readonly AndroidPlatform _platform;

    internal AndroidContextMenu(AndroidPlatform platform) => _platform = platform;

    public bool Show(IPlatformWindow window, double x, double y, IReadOnlyList<PlatformMenuItem> items)
    {
        if (window is not AndroidWindow host || items.Count == 0)
        {
            return false;
        }

        double scale = host.Scale;
        float viewX = host.ScreenPosition.X + (float)(x * scale);
        float viewY = host.ScreenPosition.Y + (float)(y * scale);
        _platform.RunOnMainThread(() =>
        {
            var view = _platform.View;

            // The menu is built while showContextMenu runs; the listener (which makes a view long-clickable) is only
            // there meanwhile.
            bool wasLongClickable = view.LongClickable;
            view.SetOnCreateContextMenuListener(new MenuBuilder(items));
            try
            {
                if (OperatingSystem.IsAndroidVersionAtLeast(24))
                {
                    view.ShowContextMenu(viewX, viewY);
                }
                else
                {
                    view.ShowContextMenu();
                }
            }
            finally
            {
                view.SetOnCreateContextMenuListener(null);
                view.LongClickable = wasLongClickable;
            }
        });
        return true;
    }

    /// <summary>
    /// Adds items to a menu, from group <paramref name="group"/> on: a separator starts a new group, sub menus hold their
    /// children (or, without <paramref name="subMenus"/>, the children follow in the menu itself).
    /// </summary>
    internal static void Write(IMenu menu, IReadOnlyList<PlatformMenuItem> items, ref int nextId, ref int group, ref int order, bool subMenus = true, Action<IMenuItem, PlatformMenuItem>? onItem = null)
    {
        foreach (var item in items)
        {
            if (item.IsSeparator)
            {
                group++;
                continue;
            }

            if (item.Children is { } children)
            {
                if (!subMenus)
                {
                    Write(menu, children, ref nextId, ref group, ref order, subMenus: false, onItem);
                    continue;
                }

                var sub = menu.AddSubMenu(group, nextId++, order++, item.Text);
                if (sub is null)
                {
                    continue;
                }

                sub.Item?.SetEnabled(item.IsEnabled);
                int subGroup = 1;
                int subOrder = 0;
                Write(sub, children, ref nextId, ref subGroup, ref subOrder);
                if (OperatingSystem.IsAndroidVersionAtLeast(28))
                {
                    sub.SetGroupDividerEnabled(true);
                }

                continue;
            }

            var added = menu.Add(group, nextId++, order++, item.Text);
            if (added is null)
            {
                continue;
            }

            added.SetEnabled(item.IsEnabled);
            if (onItem is not null)
            {
                onItem(added, item);
            }
            else if (item.Invoked is { } invoked)
            {
                added.SetOnMenuItemClickListener(new ClickListener(invoked));
            }
        }
    }

    private sealed class MenuBuilder(IReadOnlyList<PlatformMenuItem> items) : Java.Lang.Object, View.IOnCreateContextMenuListener
    {
        public void OnCreateContextMenu(IContextMenu? menu, View? v, IContextMenuContextMenuInfo? menuInfo)
        {
            if (menu is null)
            {
                return;
            }

            int id = 1000;
            int group = 1;
            int order = 0;
            Write(menu, items, ref id, ref group, ref order);
            if (OperatingSystem.IsAndroidVersionAtLeast(28))
            {
                menu.SetGroupDividerEnabled(true);
            }
        }
    }

    internal sealed class ClickListener(Action invoked) : Java.Lang.Object, IMenuItemOnMenuItemClickListener
    {
        public bool OnMenuItemClick(IMenuItem item)
        {
            invoked();
            return true;
        }
    }
}
