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
/// The system's edit menu (<c>UIEditMenuInteraction</c> of the host view, iOS 16 and later): Cut, Copy, Paste and
/// Select All, as UIKit draws them, over a text box's selection.
/// </summary>
internal sealed class IosTextEditMenu : IPlatformTextEditMenu
{
    private readonly IosPlatform _platform;

    // Main thread.
    private UIEditMenuInteraction? _interaction;
    private CGRect _target;
    private PlatformEditActions _actions;
    private Action<PlatformEditActions>? _chosen;

    internal IosTextEditMenu(IosPlatform platform) => _platform = platform;

    public bool Show(IPlatformWindow window, double x, double y, double width, double height, PlatformEditActions actions, Action<PlatformEditActions> chosen)
    {
        if (!OperatingSystem.IsIOSVersionAtLeast(16) || window is not IosWindow host)
        {
            return false;
        }

        // The host view is the screen in points; windows are placed on it in device pixels.
        double density = _platform.Density;
        PixelPoint origin = host.ScreenPosition;
        var target = new CGRect((origin.X / density) + x, (origin.Y / density) + y, width, height);
        _platform.RunOnMainThread(() =>
        {
            _target = target;
            _actions = actions;
            _chosen = chosen;
            if (_interaction is null)
            {
                _interaction = new UIEditMenuInteraction(new MenuDelegate(this));
                _platform.View.AddInteraction(_interaction);
            }

            var configuration = UIEditMenuConfiguration.Create(null, new CGPoint(target.GetMidX(), target.Y));
            _interaction.PresentEditMenu(configuration);
        });
        return true;
    }

    public void Hide() => _platform.RunOnMainThread(() =>
    {
        if (OperatingSystem.IsIOSVersionAtLeast(16))
        {
            _interaction?.DismissMenu();
        }
    });

    private static string Localized(string key) =>
        NSBundle.FromIdentifier("com.apple.UIKit")?.GetLocalizedString(key, key, null).ToString() ?? key;

    private UIMenu CreateMenu()
    {
        var items = new List<UIMenuElement>();
        Add(items, PlatformEditActions.Cut, "Cut");
        Add(items, PlatformEditActions.Copy, "Copy");
        Add(items, PlatformEditActions.Paste, "Paste");
        Add(items, PlatformEditActions.SelectAll, "Select All");
        return UIMenu.Create(items.ToArray());
    }

    private void Add(List<UIMenuElement> items, PlatformEditActions action, string title)
    {
        if (_actions.HasFlag(action))
        {
            items.Add(UIAction.Create(Localized(title), null, null, _ => _chosen?.Invoke(action)));
        }
    }

    private sealed class MenuDelegate(IosTextEditMenu menu) : UIEditMenuInteractionDelegate
    {
        public override UIMenu? GetMenu(UIEditMenuInteraction interaction, UIEditMenuConfiguration configuration, UIMenuElement[] suggestedActions) =>
            menu.CreateMenu();

        public override CGRect GetTargetRect(UIEditMenuInteraction interaction, UIEditMenuConfiguration configuration) => menu._target;
    }
}
