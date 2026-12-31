// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Linq;
using CoreGraphics;
using Foundation;
using UIKit;

namespace MauiNt.Platform.iOS;

/// <summary>
/// The accessibility tree of the windows (<see cref="PlatformAccessibility.Mobile"/>) as UIAccessibility elements: the
/// host view's <c>accessibilityElements</c>, one after the other as they are read, where VoiceOver, Voice Control and UI
/// tests (XCUITest) find the drawn controls and act on them. Main thread.
/// </summary>
internal sealed class IosAccessibility
{
    private readonly IosHostView _view;
    private readonly IosPlatform _platform;
    private readonly Dictionary<int, IosAccessibilityElement> _elements = new();
    private IMobileAccessibility? _bridge;

    internal IosAccessibility(IosHostView view, IosPlatform platform)
    {
        _view = view;
        _platform = platform;
        UIView.Notifications.ObserveVoiceOverStatusDidChange((_, _) =>
        {
            // Without VoiceOver nobody follows the tree, until someone asks for it again (a UI test).
            if (!UIAccessibility.IsVoiceOverRunning && _bridge is { } bridge)
            {
                bridge.Changed -= OnChanged;
                _bridge = null;
                bridge.Stop();
            }
        });
    }

    internal IMobileAccessibility? Bridge => _bridge;

    internal IosHostView View => _view;

    /// <summary>The elements, in reading order; from the first question on, the changes are told to VoiceOver.</summary>
    internal NSObject[] Elements()
    {
        if (PlatformAccessibility.Mobile is not { } bridge)
        {
            return [];
        }

        if (_bridge != bridge)
        {
            _bridge = bridge;
            bridge.Changed += OnChanged;
        }

        return Update(bridge.GetTree(_platform.VisibleWindows.Select(w => w.Client).ToArray()));
    }

    // The elements of a tree: a node keeps its element.
    private NSObject[] Update(MobileAccessibilityTree tree)
    {
        var elements = new List<NSObject>();
        foreach (MobileAccessibilityNode node in tree.InReadingOrder())
        {
            if (!node.IsStop)
            {
                continue;
            }

            if (!_elements.TryGetValue(node.Id, out IosAccessibilityElement? element))
            {
                element = new IosAccessibilityElement(this, node);
                _elements[node.Id] = element;
            }

            element.Show(node);
            elements.Add(element);
        }

        foreach (int gone in _elements.Keys.Where(id => !tree.Nodes.TryGetValue(id, out MobileAccessibilityNode? node) || !node.IsStop).ToList())
        {
            _elements.Remove(gone);
        }

        Tree = tree;
        return elements.ToArray();
    }

    internal MobileAccessibilityTree Tree { get; private set; } = MobileAccessibilityTree.Empty;

    /// <summary>A rectangle of the tree in the view's points.</summary>
    internal CGRect ToPoints(System.Drawing.RectangleF bounds)
    {
        double scale = Scale;
        return new CGRect(bounds.X / scale, bounds.Y / scale, bounds.Width / scale, bounds.Height / scale);
    }

    internal double Scale => Math.Max(1.0, _platform.Density);

    /// <summary>The element that VoiceOver moved to and that is being scrolled into view, or 0.</summary>
    internal int Revealing { get; set; }

    /// <summary>VoiceOver's scrub: closes the dialog on top.</summary>
    internal bool Escape() =>
        Tree.InReadingOrder().LastOrDefault(n => n.Can(MobileAccessibilityActions.Dismiss)) is { } dialog
        && _bridge?.Perform(dialog.Id, MobileAccessibilityActions.Dismiss) == true;

    private void OnChanged(MobileAccessibilityChanges changes) => _platform.RunOnMainThread(() =>
    {
        if (_bridge is null)
        {
            return;
        }

        if (changes.ScreenChanged || changes.LayoutChanged || changes.Moved || changes.Nodes.Count > 0 || changes.Focused != 0)
        {
            Update(changes.Tree);
        }

        foreach ((MobileAccessibilityNode before, MobileAccessibilityNode after) in changes.Nodes)
        {
            if (before.Text != after.Text || before.SelectionStart != after.SelectionStart || before.SelectionEnd != after.SelectionEnd)
            {
                _elements.GetValueOrDefault(after.Id)?.TextInput?.NotifyChanged(before.Text != after.Text);
            }
        }

        int target = changes.MoveCursorTo != 0 ? changes.MoveCursorTo : changes.Focused != 0 ? changes.Focused : changes.Moved ? Revealing : 0;
        if (changes.Moved)
        {
            Revealing = 0;
        }

        if (changes.ScreenChanged)
        {
            // VoiceOver starts at the focused field, or at the first element.
            UIAccessibility.PostNotification(UIAccessibilityPostNotification.ScreenChanged, _elements.GetValueOrDefault(changes.Focused));
        }
        else if (_elements.GetValueOrDefault(target) is { } element)
        {
            UIAccessibility.PostNotification(UIAccessibilityPostNotification.LayoutChanged, element);
        }
        else if (changes.LayoutChanged)
        {
            UIAccessibility.PostNotification(UIAccessibilityPostNotification.LayoutChanged, null);
        }

        if (changes.ScrollPosition is var (page, pages))
        {
            UIAccessibility.PostNotification(UIAccessibilityPostNotification.PageScrolled, new NSString($"{page} / {pages}"));
        }

        foreach ((string text, bool assertive, _) in changes.Announcements)
        {
            var attributes = NSDictionary<NSString, NSObject>.FromObjectsAndKeys(
                [NSNumber.FromBoolean(!assertive)], [UIView.SpeechAttributeQueueAnnouncement]);
            UIAccessibility.PostNotification(UIAccessibilityPostNotification.Announcement, new NSAttributedString(text, attributes));
        }
    });
}

/// <summary>A node of the tree, as VoiceOver reads it and acts on it.</summary>
internal sealed class IosAccessibilityElement : UIAccessibilityElement
{
    // What VoiceOver knows a switch and a text field by has no name of its own: the controls' traits have it.
    private static readonly Lazy<ulong> s_switchTraits = new(() => (ulong)new UISwitch().AccessibilityTraits);
    private static readonly Lazy<ulong> s_fieldTraits = new(() => (ulong)new UITextField().AccessibilityTraits);

    private readonly IosAccessibility _owner;
    private MobileAccessibilityNode _node;

    internal IosAccessibilityElement(IosAccessibility owner, MobileAccessibilityNode node)
        : base(owner.View)
    {
        _owner = owner;
        _node = node;
        IsAccessibilityElement = true;
    }

    internal MobileAccessibilityNode Node => _node;

    /// <summary>The field's text for VoiceOver's rotor (<c>accessibilityTextInputResponder</c> doesn't keep it).</summary>
    internal IosAccessibilityText? TextInput { get; private set; }

    internal void Show(MobileAccessibilityNode node)
    {
        bool actionsChanged = AccessibilityCustomActions is null ? node.CustomActions.Count > 0 : !_node.CustomActions.SequenceEqual(node.CustomActions);
        _node = node;
        bool field = node.Role is MobileAccessibilityRole.TextField or MobileAccessibilityRole.SearchField;
        AccessibilityLabel = node.Label;
        AccessibilityValue = field ? (string.IsNullOrEmpty(node.Text) ? node.Placeholder : node.Text)
            : node.Role == MobileAccessibilityRole.Switch ? (node.IsChecked == true ? "1" : "0")
            : node.Value;
        AccessibilityHint = string.IsNullOrEmpty(node.Error) ? node.Hint : string.IsNullOrEmpty(node.Hint) ? node.Error : node.Error + ", " + node.Hint;
        AccessibilityIdentifier = node.AutomationId;
        AccessibilityTraits = TraitsOf(node);
        AccessibilityFrameInContainerSpace = _owner.ToPoints(node.Bounds);
        if (actionsChanged)
        {
            AccessibilityCustomActions = node.CustomActions.Select((name, i) => new UIAccessibilityCustomAction(name, new Func<UIAccessibilityCustomAction, bool>(_ => _owner.Bridge?.PerformCustomAction(_node.Id, i) == true))).ToArray();
        }

        if (field && !node.IsPassword)
        {
            TextInput ??= new IosAccessibilityText(_owner, this);
        }
    }

    private static ulong TraitsOf(MobileAccessibilityNode node)
    {
        ulong traits = node.Role switch
        {
            MobileAccessibilityRole.Switch => s_switchTraits.Value,
            MobileAccessibilityRole.TextField => s_fieldTraits.Value,
            MobileAccessibilityRole.SearchField => s_fieldTraits.Value | (ulong)UIAccessibilityTrait.SearchField,
            MobileAccessibilityRole.Header => (ulong)UIAccessibilityTrait.Header,
            MobileAccessibilityRole.Link => (ulong)UIAccessibilityTrait.Link,
            MobileAccessibilityRole.Image => (ulong)UIAccessibilityTrait.Image,
            MobileAccessibilityRole.Text => (ulong)UIAccessibilityTrait.StaticText,
            MobileAccessibilityRole.ProgressBar => (ulong)UIAccessibilityTrait.UpdatesFrequently,
            MobileAccessibilityRole.Slider or MobileAccessibilityRole.Stepper => (ulong)UIAccessibilityTrait.Adjustable,
            _ => 0,
        };
        // A text or an image can be a button, too.
        if (node.Can(MobileAccessibilityActions.Activate)
            && node.Role is not (MobileAccessibilityRole.Switch or MobileAccessibilityRole.TextField or MobileAccessibilityRole.SearchField or MobileAccessibilityRole.Link)
            || node.Role is MobileAccessibilityRole.Button)
        {
            traits |= (ulong)UIAccessibilityTrait.Button;
        }

        // A check box and a radio button say that they are on as a selected button does.
        if (node.IsSelected == true || (node.IsChecked == true && node.Role != MobileAccessibilityRole.Switch))
        {
            traits |= (ulong)UIAccessibilityTrait.Selected;
        }

        if (!node.IsEnabled)
        {
            traits |= (ulong)UIAccessibilityTrait.NotEnabled;
        }

        return traits;
    }

    private bool Perform(MobileAccessibilityActions action) => _node.Can(action) && _owner.Bridge?.Perform(_node.Id, action) == true;

    /// <summary>A double tap.</summary>
    [Export("accessibilityActivate")]
    public bool Activate() => Perform(MobileAccessibilityActions.Activate);

    /// <summary>A swipe up on a slider or stepper.</summary>
    [Export("accessibilityIncrement")]
    public void Increment() => Perform(MobileAccessibilityActions.Increment);

    /// <summary>A swipe down on a slider or stepper.</summary>
    [Export("accessibilityDecrement")]
    public void Decrement() => Perform(MobileAccessibilityActions.Decrement);

    /// <summary>A swipe with three fingers: the content follows them.</summary>
    [Export("accessibilityScroll:")]
    public bool Scroll(UIAccessibilityScrollDirection direction) => Perform(direction switch
    {
        UIAccessibilityScrollDirection.Left => MobileAccessibilityActions.ScrollRight,
        UIAccessibilityScrollDirection.Right => MobileAccessibilityActions.ScrollLeft,
        UIAccessibilityScrollDirection.Down or UIAccessibilityScrollDirection.Previous => MobileAccessibilityActions.ScrollBackward,
        _ => MobileAccessibilityActions.ScrollForward,
    });

    /// <summary>A scrub with two fingers.</summary>
    [Export("accessibilityPerformEscape")]
    public bool Escape() => _owner.Escape();

    /// <summary>VoiceOver moved here: what is scrolled out of view comes into view.</summary>
    [Export("accessibilityElementDidBecomeFocused")]
    public void DidBecomeFocused()
    {
        if (_node.IsOffscreen && Perform(MobileAccessibilityActions.ShowOnScreen))
        {
            _owner.Revealing = _node.Id;
        }
    }

    /// <summary>Expanded (1) or collapsed (2), which VoiceOver says from iOS 18 on; 0 for what doesn't open anything.</summary>
    [Export("accessibilityExpandedStatus")]
    public nint ExpandedStatus => _node.IsExpanded switch { true => 1, false => 2, null => 0 };

    /// <summary>The text that VoiceOver's rotor moves through by character, word and line.</summary>
    [Export("accessibilityTextInputResponder")]
    public NSObject? TextInputResponder => TextInput;
}
