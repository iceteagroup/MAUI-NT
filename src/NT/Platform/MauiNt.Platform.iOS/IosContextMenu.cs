// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using CoreGraphics;
using Foundation;
using MauiNt.Platform.Windowing;
using UIKit;

namespace MauiNt.Platform.iOS;

/// <summary>
/// UIKit's own menu (<c>UIMenu</c>) where the view was pressed, opened by a small transparent button on the host view
/// (<c>UIButton.PerformPrimaryAction</c>, iOS 17.4 and later), as .NET MAUI opens a context flyout programmatically.
/// Separators start an inline section; file and font pictures are shown. Earlier iOS versions draw MAUI NT's menu.
/// </summary>
internal sealed class IosContextMenu : IPlatformContextMenu
{
    private readonly IosPlatform _platform;

    // Main thread.
    private MenuButton? _button;

    internal IosContextMenu(IosPlatform platform) => _platform = platform;

    public bool Show(IPlatformWindow window, double x, double y, IReadOnlyList<PlatformMenuItem> items)
    {
        if (!OperatingSystem.IsIOSVersionAtLeast(17, 4) || window is not IosWindow host || items.Count == 0)
        {
            return false;
        }

        // The host view is the screen in points; windows are placed on it in device pixels.
        double density = _platform.Density;
        PixelPoint origin = host.ScreenPosition;
        var point = new CGPoint((origin.X / density) + x, (origin.Y / density) + y);
        _platform.RunOnMainThread(() =>
        {
            _button?.RemoveFromSuperview();
            var button = new MenuButton(this, new CGRect(point.X - 1, point.Y - 1, 2, 2))
            {
                Menu = CreateMenu(items),
                ShowsMenuAsPrimaryAction = true,
                PreferredMenuElementOrder = UIContextMenuConfigurationElementOrder.Fixed,
                AccessibilityElementsHidden = true,
            };
            _button = button;
            _platform.View.AddSubview(button);
            button.PerformPrimaryAction();
        });
        return true;
    }

    private void Closed(MenuButton button)
    {
        if (ReferenceEquals(_button, button))
        {
            _button = null;
        }

        button.RemoveFromSuperview();
    }

    /// <summary>The items as a UIKit menu: separators split it into inline sections.</summary>
    internal static UIMenu CreateMenu(IReadOnlyList<PlatformMenuItem> items)
    {
        var sections = new List<UIMenuElement>();
        var current = new List<UIMenuElement>();
        bool split = false;
        foreach (var item in items)
        {
            if (item.IsSeparator)
            {
                if (current.Count > 0)
                {
                    sections.Add(UIMenu.Create(string.Empty, null, UIMenuIdentifier.None, UIMenuOptions.DisplayInline, current.ToArray()));
                    current.Clear();
                }

                split = true;
                continue;
            }

            current.Add(CreateElement(item));
        }

        if (!split)
        {
            return UIMenu.Create(current.ToArray());
        }

        if (current.Count > 0)
        {
            sections.Add(UIMenu.Create(string.Empty, null, UIMenuIdentifier.None, UIMenuOptions.DisplayInline, current.ToArray()));
        }

        return UIMenu.Create(sections.ToArray());
    }

    private static UIMenuElement CreateElement(PlatformMenuItem item)
    {
        var image = Image(item);
        if (item.Children is { } children)
        {
            return UIMenu.Create(item.Text, image, UIMenuIdentifier.None, (UIMenuOptions)0, CreateMenu(children).Children);
        }

        var invoked = item.Invoked;
        var action = UIAction.Create(item.Text, image, null, _ => invoked?.Invoke());
        if (!item.IsEnabled)
        {
            action.Attributes = UIMenuElementAttributes.Disabled;
        }

        return action;
    }

    private static UIImage? Image(PlatformMenuItem item)
    {
        if (item.IconPng is not { Length: > 0 } png)
        {
            return null;
        }

        using var data = NSData.FromArray(png);
        return UIImage.LoadFromData(data, (System.Runtime.InteropServices.NFloat)item.IconScale);
    }

    private sealed class MenuButton(IosContextMenu owner, CGRect frame) : UIButton(frame)
    {
        public override void WillEnd(UIContextMenuInteraction interaction, UIContextMenuConfiguration configuration, IUIContextMenuInteractionAnimating? animator)
        {
            base.WillEnd(interaction, configuration, animator);
            if (animator is not null)
            {
                animator.AddCompletion(() => owner.Closed(this));
            }
            else
            {
                BeginInvokeOnMainThread(() => owner.Closed(this));
            }
        }
    }
}
