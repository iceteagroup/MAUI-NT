// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using Android.Views;
using MauiNt.Platform.Windowing;
using ARect = Android.Graphics.Rect;

namespace MauiNt.Platform.Android;

/// <summary>
/// Android's floating text toolbar (<c>ActionMode.TYPE_FLOATING</c> of the host view, Android 6 and later): Cut, Copy,
/// Paste and Select all, as the platform draws them, over a text box's selection.
/// </summary>
internal sealed class AndroidTextEditMenu : IPlatformTextEditMenu
{
    private readonly AndroidPlatform _platform;

    // Main thread.
    private ActionMode? _mode;
    private ARect _contentRect = new();
    private PlatformEditActions _actions;
    private Action<PlatformEditActions>? _chosen;
    private IReadOnlyList<PlatformMenuItem> _items = Array.Empty<PlatformMenuItem>();
    private readonly Dictionary<int, PlatformMenuItem> _itemIds = new();

    internal AndroidTextEditMenu(AndroidPlatform platform) => _platform = platform;

    public bool Show(IPlatformWindow window, double x, double y, double width, double height, PlatformEditActions actions, Action<PlatformEditActions> chosen)
        => Show(window, x, y, width, height, actions, Array.Empty<PlatformMenuItem>(), chosen);

    /// <summary>The toolbar with an app's items (a context flyout's) after the text actions, as plain text actions.</summary>
    public bool Show(IPlatformWindow window, double x, double y, double width, double height, PlatformEditActions actions, IReadOnlyList<PlatformMenuItem> items, Action<PlatformEditActions> chosen)
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(23) || window is not AndroidWindow host)
        {
            return false;
        }

        double scale = host.Scale;
        var rect = new ARect(
            host.ScreenPosition.X + (int)Math.Floor(x * scale),
            host.ScreenPosition.Y + (int)Math.Floor(y * scale),
            host.ScreenPosition.X + (int)Math.Ceiling((x + width) * scale),
            host.ScreenPosition.Y + (int)Math.Ceiling((y + height) * scale));
        _platform.RunOnMainThread(() =>
        {
            _contentRect = rect;
            _chosen = chosen;
            if (_mode is not null && actions == _actions && items.Count == 0 && _items.Count == 0)
            {
                _mode.InvalidateContentRect();
                return;
            }

            _actions = actions;
            _items = items;
            _mode?.Finish();
            _mode = _platform.View.StartActionMode(new ToolbarCallback(this), ActionModeType.Floating);
        });
        return true;
    }

    public void Hide() => _platform.RunOnMainThread(() =>
    {
        _mode?.Finish();
        _mode = null;
    });

    private sealed class ToolbarCallback(AndroidTextEditMenu menu) : ActionMode.Callback2
    {
        public override bool OnCreateActionMode(ActionMode? mode, IMenu? items)
        {
            if (items is null)
            {
                return false;
            }

            int order = 0;
            if (menu._actions.HasFlag(PlatformEditActions.Cut))
            {
                items.Add(0, global::Android.Resource.Id.Cut, order++, global::Android.Resource.String.Cut);
            }

            if (menu._actions.HasFlag(PlatformEditActions.Copy))
            {
                items.Add(0, global::Android.Resource.Id.Copy, order++, global::Android.Resource.String.Copy);
            }

            if (menu._actions.HasFlag(PlatformEditActions.Paste))
            {
                items.Add(0, global::Android.Resource.Id.Paste, order++, global::Android.Resource.String.Paste);
            }

            if (menu._actions.HasFlag(PlatformEditActions.SelectAll))
            {
                items.Add(0, global::Android.Resource.Id.SelectAll, order++, global::Android.Resource.String.SelectAll);
            }

            // The app's items follow, in a group of their own, without pictures or sub menus.
            menu._itemIds.Clear();
            int id = 1000;
            int group = 1;
            AndroidContextMenu.Write(items, menu._items, ref id, ref group, ref order, subMenus: false, (item, source) => menu._itemIds[item.ItemId] = source);
            return true;
        }

        public override bool OnPrepareActionMode(ActionMode? mode, IMenu? items) => false;

        public override bool OnActionItemClicked(ActionMode? mode, IMenuItem? item)
        {
            if (item is not null && menu._itemIds.TryGetValue(item.ItemId, out var own))
            {
                if (own.IsEnabled)
                {
                    own.Invoked?.Invoke();
                }

                mode?.Finish();
                return true;
            }

            PlatformEditActions action = item?.ItemId switch
            {
                global::Android.Resource.Id.Cut => PlatformEditActions.Cut,
                global::Android.Resource.Id.Copy => PlatformEditActions.Copy,
                global::Android.Resource.Id.Paste => PlatformEditActions.Paste,
                global::Android.Resource.Id.SelectAll => PlatformEditActions.SelectAll,
                _ => PlatformEditActions.None,
            };
            if (action == PlatformEditActions.None)
            {
                return false;
            }

            menu._chosen?.Invoke(action);
            if (action != PlatformEditActions.SelectAll)
            {
                mode?.Finish();
            }

            return true;
        }

        public override void OnDestroyActionMode(ActionMode? mode)
        {
            if (ReferenceEquals(menu._mode, mode))
            {
                menu._mode = null;
            }
        }

        public override void OnGetContentRect(ActionMode? mode, View? view, ARect? outRect) => outRect?.Set(menu._contentRect);
    }
}
