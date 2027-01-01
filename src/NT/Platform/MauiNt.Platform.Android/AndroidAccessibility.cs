// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Linq;
using Android.OS;
using Android.Views;
using Android.Views.Accessibility;
using MauiNt.Platform.Windowing;
using AAction = Android.Views.Accessibility.Action;
using ARect = Android.Graphics.Rect;
using NodeAction = Android.Views.Accessibility.AccessibilityNodeInfo.AccessibilityAction;

// Obtaining nodes and events from the pools is what Android 7 to 12 have.
#pragma warning disable CS0618, CA1422

namespace MauiNt.Platform.Android;

/// <summary>
/// The accessibility tree of the windows (<see cref="PlatformAccessibility.Mobile"/>) as Android's virtual views: the
/// host view's node provider, where TalkBack, Switch Access and UI tests (uiautomator) read the drawn controls and act on
/// them, with explore by touch and the accessibility events of what changes. Main thread.
/// </summary>
internal sealed class AndroidAccessibility : AccessibilityNodeProvider
{
    private const int HostId = -1;
    private const int None = int.MinValue;

    // The actions of android.R.id that the Action enumeration doesn't name.
    private const int ActionShowOnScreen = 0x01020036;
    private const int ActionSetProgress = 0x0102003d;

    // The ids of a node's own actions: this and its index.
    private const int FirstCustomAction = 0x7E000000;

    private const MobileAccessibilityActions Scroll = MobileAccessibilityActions.ScrollForward | MobileAccessibilityActions.ScrollBackward;

    private readonly AndroidHostView _view;
    private readonly AndroidPlatform _platform;
    private readonly AccessibilityManager? _manager;
    private readonly int[] _location = new int[2];
    private IMobileAccessibility? _bridge;
    private int _accessibilityFocus = None;
    private int _hovered = None;

    // Where reading by character, word or line is in a text: a label has no caret, and a field's follows a moment later.
    private (int Id, int Start, int End, long Time) _cursor = (None, 0, 0, 0);

    internal AndroidAccessibility(AndroidHostView view, AndroidPlatform platform)
    {
        _view = view;
        _platform = platform;
        _manager = (AccessibilityManager?)view.Context!.GetSystemService(global::Android.Content.Context.AccessibilityService);
        _manager?.AddAccessibilityStateChangeListener(new StateListener(this));
        view.ImportantForAccessibility = ImportantForAccessibility.Yes;
    }

    private bool IsEnabled => _manager is { IsEnabled: true };

    /// <summary>The tree as it is now; from the first question on, its changes come as events.</summary>
    private MobileAccessibilityTree Tree()
    {
        if (PlatformAccessibility.Mobile is not { } bridge)
        {
            return MobileAccessibilityTree.Empty;
        }

        if (_bridge != bridge)
        {
            _bridge = bridge;
            bridge.Changed += OnChanged;
        }

        return bridge.GetTree(_platform.VisibleWindows.Select(w => w.Client).ToArray());
    }

    private MobileAccessibilityNode? Find(int id) => Tree().Nodes.GetValueOrDefault(id);

    /// <summary>The view is replaced (the activity was created again), or no service listens anymore.</summary>
    internal void Detach()
    {
        if (_bridge is { } bridge)
        {
            bridge.Changed -= OnChanged;
            _bridge = null;
        }
    }

    // Nodes.

    /// <inheritdoc/>
    public override AccessibilityNodeInfo? CreateAccessibilityNodeInfo(int virtualViewId)
    {
        MobileAccessibilityTree tree = Tree();
        if (virtualViewId == HostId)
        {
            AccessibilityNodeInfo host = AccessibilityNodeInfo.Obtain(_view)!;
            _view.OnInitializeAccessibilityNodeInfo(host);
            foreach (int root in tree.Roots)
            {
                host.AddChild(_view, root);
            }

            return host;
        }

        return tree.Nodes.TryGetValue(virtualViewId, out MobileAccessibilityNode? node) ? Describe(tree, node) : null;
    }

    /// <inheritdoc/>
    public override AccessibilityNodeInfo? FindFocus(NodeFocus focus)
    {
        MobileAccessibilityTree tree = Tree();
        int id = focus == NodeFocus.Accessibility ? _accessibilityFocus : tree.Focused;
        return tree.Nodes.TryGetValue(id, out MobileAccessibilityNode? node) ? Describe(tree, node) : null;
    }

    private AccessibilityNodeInfo Describe(MobileAccessibilityTree tree, MobileAccessibilityNode node)
    {
        AccessibilityNodeInfo info = AccessibilityNodeInfo.Obtain(_view, node.Id)!;
        info.PackageName = _view.Context!.PackageName;
        info.ClassName = ClassOf(node.Role, node.IsMultiline);
        tree.Nodes.TryGetValue(node.ParentId, out MobileAccessibilityNode? parent);
        if (parent is null)
        {
            info.SetParent(_view);
        }
        else
        {
            info.SetParent(_view, parent.Id);
        }

        foreach (int child in node.Children)
        {
            info.AddChild(_view, child);
        }

        _view.GetLocationOnScreen(_location);
        ARect bounds = ToRect(node.Bounds);
        info.SetBoundsInParent(parent is null ? bounds : ToRect(new(node.Bounds.X - parent.Bounds.X, node.Bounds.Y - parent.Bounds.Y, node.Bounds.Width, node.Bounds.Height)));
        info.SetBoundsInScreen(new ARect(bounds.Left + _location[0], bounds.Top + _location[1], bounds.Right + _location[0], bounds.Bottom + _location[1]));
        info.VisibleToUser = !node.IsOffscreen;
        info.ImportantForAccessibility = node.IsStop;
        DescribeText(info, node);

        info.Enabled = node.IsEnabled;
        info.Focusable = node.IsFocusable;
        info.Focused = node.IsFocused;
        info.AccessibilityFocused = node.Id == _accessibilityFocus;
        info.Selected = node.IsSelected == true;
        info.Checkable = node.IsChecked is not null;
        info.Checked = node.IsChecked == true;
        info.Password = node.IsPassword;
        info.Editable = node.Can(MobileAccessibilityActions.SetText);
        info.MultiLine = node.IsMultiline;
        info.ContentInvalid = node.Error is not null;
        info.LiveRegion = (AccessibilityLiveRegion)node.LiveRegion;
        if (node.AutomationId is { } automationId)
        {
            // UI tests find the node by it, as by the resource id of a widget.
            info.ViewIdResourceName = automationId;
        }

        if (OperatingSystem.IsAndroidVersionAtLeast(28))
        {
            info.Heading = node.HeadingLevel > 0;
        }

        if (OperatingSystem.IsAndroidVersionAtLeast(36))
        {
            info.FieldRequired = node.IsRequired;
        }

        if (node.Range is { } range)
        {
            info.SetRangeInfo(AccessibilityNodeInfo.RangeInfo.Obtain(RangeType.Float, (float)range.Minimum, (float)range.Maximum, (float)range.Current));
        }

        if (node.Role == MobileAccessibilityRole.TabList)
        {
            info.SetCollectionInfo(AccessibilityNodeInfo.CollectionInfo.Obtain(1, node.Children.Count, false, SelectionMode.Single));
        }
        else if (node.Collection is { } collection)
        {
            info.SetCollectionInfo(AccessibilityNodeInfo.CollectionInfo.Obtain(collection.Rows, collection.Columns, false, collection.Multiple ? SelectionMode.Multiple : SelectionMode.Single));
        }

        if (node.CollectionItem is { } place)
        {
            (int row, int column) = node.Role == MobileAccessibilityRole.Tab ? (0, place.Row) : place;
            info.SetCollectionItemInfo(AccessibilityNodeInfo.CollectionItemInfo.Obtain(row, 1, column, 1, node.HeadingLevel > 0, node.IsSelected == true));
        }

        AddActions(info, node);
        return info;
    }

    private static ARect ToRect(System.Drawing.RectangleF r) =>
        new((int)Math.Round(r.Left), (int)Math.Round(r.Top), (int)Math.Round(r.Right), (int)Math.Round(r.Bottom));

    private void DescribeText(AccessibilityNodeInfo info, MobileAccessibilityNode node)
    {
        string? value = node.Value;
        if (node.Role is MobileAccessibilityRole.TextField or MobileAccessibilityRole.SearchField)
        {
            // The field's text, with its name as the hint: TalkBack says both.
            string hint = Join(node.Label, node.Placeholder);
            info.Text = string.IsNullOrEmpty(node.Text) ? hint : node.Text;
            if (OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                info.HintText = hint;
                info.ShowingHintText = string.IsNullOrEmpty(node.Text);
            }
            else if (!string.IsNullOrEmpty(node.Text))
            {
                info.ContentDescription = Join(node.Label, node.Text);
            }
        }
        else if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            SetLabel(node.Label);
            info.StateDescription = value;
        }
        else
        {
            SetLabel(Join(node.Label, value));
        }

        void SetLabel(string label)
        {
            // What only holds others isn't read; its name would keep TalkBack from reading what it holds.
            if (label.Length == 0 || (!node.IsStop && node.Role != MobileAccessibilityRole.Dialog))
            {
                return;
            }

            if (node.Role is MobileAccessibilityRole.Image or MobileAccessibilityRole.Group)
            {
                info.ContentDescription = label;
            }
            else if (node.Role != MobileAccessibilityRole.Dialog)
            {
                info.Text = label;
            }
            else if (OperatingSystem.IsAndroidVersionAtLeast(28))
            {
                info.PaneTitle = label;
            }
        }

        if (!string.IsNullOrEmpty(node.Hint))
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(28))
            {
                info.TooltipText = node.Hint;
            }
            else
            {
                info.ContentDescription = Join(info.ContentDescription ?? info.Text, node.Hint);
            }
        }

        info.Error = node.Error;
        if (node.Text is { Length: > 0 } text)
        {
            info.MovementGranularities = MovementGranularity.Character | MovementGranularity.Word | MovementGranularity.Line | MovementGranularity.Paragraph;
            if (Cursor(node) is { } cursor)
            {
                info.SetTextSelection(Math.Min(cursor.Start, text.Length), Math.Min(cursor.End, text.Length));
            }
        }
    }

    private static string Join(string? a, string? b) => string.IsNullOrEmpty(a) ? b ?? string.Empty : string.IsNullOrEmpty(b) ? a : a + ", " + b;

    /// <summary>The widget that a role is like: TalkBack says what it is by its class.</summary>
    private static string ClassOf(MobileAccessibilityRole role, bool multiline) => role switch
    {
        MobileAccessibilityRole.Text or MobileAccessibilityRole.Header or MobileAccessibilityRole.Link or MobileAccessibilityRole.Tab => "android.widget.TextView",
        MobileAccessibilityRole.Button => "android.widget.Button",
        MobileAccessibilityRole.TextField or MobileAccessibilityRole.SearchField => "android.widget.EditText",
        MobileAccessibilityRole.CheckBox => "android.widget.CheckBox",
        MobileAccessibilityRole.Switch => "android.widget.Switch",
        MobileAccessibilityRole.RadioButton => "android.widget.RadioButton",
        MobileAccessibilityRole.Slider => "android.widget.SeekBar",
        MobileAccessibilityRole.ProgressBar => "android.widget.ProgressBar",
        MobileAccessibilityRole.Image => "android.widget.ImageView",
        MobileAccessibilityRole.ComboBox => "android.widget.Spinner",
        MobileAccessibilityRole.TabList => "android.widget.TabWidget",
        MobileAccessibilityRole.MenuItem => "android.view.MenuItem",
        MobileAccessibilityRole.List => "android.widget.ListView",
        MobileAccessibilityRole.Grid => "android.widget.GridView",
        MobileAccessibilityRole.ScrollView => "android.widget.ScrollView",
        MobileAccessibilityRole.Dialog => "android.app.Dialog",
        MobileAccessibilityRole.Group => "android.view.ViewGroup",
        _ => "android.view.View",
    };

    private void AddActions(AccessibilityNodeInfo info, MobileAccessibilityNode node)
    {
        info.AddAction(node.Id == _accessibilityFocus ? NodeAction.ActionClearAccessibilityFocus : NodeAction.ActionAccessibilityFocus);
        info.Clickable = Add(MobileAccessibilityActions.Activate, NodeAction.ActionClick);
        info.LongClickable = Add(MobileAccessibilityActions.ShowMenu, NodeAction.ActionLongClick);
        Add(MobileAccessibilityActions.Focus, NodeAction.ActionFocus);
        Add(MobileAccessibilityActions.ClearFocus, NodeAction.ActionClearFocus);
        // A slider steps with the actions that scroll a list.
        Add(MobileAccessibilityActions.Increment, NodeAction.ActionScrollForward);
        Add(MobileAccessibilityActions.Decrement, NodeAction.ActionScrollBackward);
        Add(MobileAccessibilityActions.ScrollForward, NodeAction.ActionScrollForward);
        Add(MobileAccessibilityActions.ScrollBackward, NodeAction.ActionScrollBackward);
        info.Scrollable = (node.Actions & Scroll) != 0;
        Add(MobileAccessibilityActions.ShowOnScreen, NodeAction.ActionShowOnScreen);
        Add(MobileAccessibilityActions.Expand, NodeAction.ActionExpand);
        Add(MobileAccessibilityActions.Collapse, NodeAction.ActionCollapse);
        info.Dismissable = Add(MobileAccessibilityActions.Dismiss, NodeAction.ActionDismiss);
        if (Add(MobileAccessibilityActions.SetText, NodeAction.ActionSetText))
        {
            info.AddAction(NodeAction.ActionSetSelection);
        }

        if (node.Can(MobileAccessibilityActions.SetValue))
        {
            info.AddAction(NodeAction.ActionSetProgress);
        }

        if (node.Text is { Length: > 0 })
        {
            info.AddAction(NodeAction.ActionNextAtMovementGranularity);
            info.AddAction(NodeAction.ActionPreviousAtMovementGranularity);
        }

        for (int i = 0; i < node.CustomActions.Count; i++)
        {
            info.AddAction(new NodeAction(FirstCustomAction + i, node.CustomActions[i]));
        }

        bool Add(MobileAccessibilityActions action, NodeAction? offered)
        {
            if (!node.Can(action) || offered is null)
            {
                return false;
            }

            info.AddAction(offered);
            return true;
        }
    }

    // Actions.

    /// <inheritdoc/>
    public override bool PerformAction(int virtualViewId, [global::Android.Runtime.GeneratedEnum] AAction action, Bundle? arguments)
    {
        if (virtualViewId == HostId)
        {
            return _view.PerformAccessibilityAction(action, arguments);
        }

        if (Find(virtualViewId) is not { } node || _bridge is not { } bridge)
        {
            return false;
        }

        switch (action)
        {
            case AAction.AccessibilityFocus:
                return SetAccessibilityFocus(node.Id);
            case AAction.ClearAccessibilityFocus:
                if (_accessibilityFocus == node.Id)
                {
                    ClearAccessibilityFocus();
                }

                return true;
            case AAction.Click:
                if (!bridge.Perform(node.Id, MobileAccessibilityActions.Activate))
                {
                    return false;
                }

                Send(node.Id, EventTypes.ViewClicked);
                return true;
            case AAction.LongClick:
                return bridge.Perform(node.Id, MobileAccessibilityActions.ShowMenu);
            case AAction.Focus:
                return bridge.Perform(node.Id, MobileAccessibilityActions.Focus);
            case AAction.ClearFocus:
                return bridge.Perform(node.Id, MobileAccessibilityActions.ClearFocus);
            case AAction.ScrollForward:
                return bridge.Perform(node.Id, node.Can(MobileAccessibilityActions.Increment) ? MobileAccessibilityActions.Increment : MobileAccessibilityActions.ScrollForward);
            case AAction.ScrollBackward:
                return bridge.Perform(node.Id, node.Can(MobileAccessibilityActions.Decrement) ? MobileAccessibilityActions.Decrement : MobileAccessibilityActions.ScrollBackward);
            case AAction.Expand:
                return bridge.Perform(node.Id, MobileAccessibilityActions.Expand);
            case AAction.Collapse:
                return bridge.Perform(node.Id, MobileAccessibilityActions.Collapse);
            case AAction.Dismiss:
                return bridge.Perform(node.Id, MobileAccessibilityActions.Dismiss);
            case (AAction)ActionShowOnScreen:
                return bridge.Perform(node.Id, MobileAccessibilityActions.ShowOnScreen);
            case (AAction)ActionSetProgress:
                return arguments is not null && bridge.SetValue(node.Id, arguments.GetFloat(AccessibilityNodeInfo.ActionArgumentProgressValue, float.NaN));
            case AAction.SetText:
                return bridge.SetText(node.Id, arguments?.GetCharSequence(AccessibilityNodeInfo.ActionArgumentSetTextCharsequence) ?? string.Empty);
            case AAction.SetSelection:
                return Select(bridge, node, arguments);
            case AAction.NextAtMovementGranularity:
                return Traverse(bridge, node, action, arguments);
            case AAction.PreviousAtMovementGranularity:
                return Traverse(bridge, node, action, arguments);
            default:
                return (int)action >= FirstCustomAction && bridge.PerformCustomAction(node.Id, (int)action - FirstCustomAction);
        }
    }

    private bool SetAccessibilityFocus(int id)
    {
        if (_accessibilityFocus == id)
        {
            // (Android asks again when it isn't sure: false says that nothing changed)
            return false;
        }

        ClearAccessibilityFocus();
        _accessibilityFocus = id;
        _view.Invalidate();
        Send(id, EventTypes.ViewAccessibilityFocused);
        return true;
    }

    private void ClearAccessibilityFocus()
    {
        int previous = _accessibilityFocus;
        _accessibilityFocus = None;
        _cursor = (None, 0, 0, 0);
        if (previous != None)
        {
            _view.Invalidate();
            Send(previous, EventTypes.ViewAccessibilityFocusCleared);
        }
    }

    // Text.

    private (int Start, int End)? Cursor(MobileAccessibilityNode node)
    {
        bool field = node.Role is MobileAccessibilityRole.TextField or MobileAccessibilityRole.SearchField;
        if (_cursor.Id == node.Id && (!field || System.Environment.TickCount64 - _cursor.Time < 1000))
        {
            return (_cursor.Start, _cursor.End);
        }

        return field ? (node.SelectionStart, node.SelectionEnd) : null;
    }

    private void SetCursor(IMobileAccessibility bridge, MobileAccessibilityNode node, int start, int end)
    {
        _cursor = (node.Id, start, end, System.Environment.TickCount64);
        if (node.Can(MobileAccessibilityActions.SetText))
        {
            bridge.SetSelection(node.Id, start, end);
        }
    }

    private bool Select(IMobileAccessibility bridge, MobileAccessibilityNode node, Bundle? arguments)
    {
        if (node.Text is not { } text || !node.Can(MobileAccessibilityActions.SetText))
        {
            return false;
        }

        // Without arguments the selection goes away: the caret stays at its end, as TextView's.
        int start = arguments?.GetInt(AccessibilityNodeInfo.ActionArgumentSelectionStartInt, -1) ?? -1;
        int end = arguments?.GetInt(AccessibilityNodeInfo.ActionArgumentSelectionEndInt, -1) ?? -1;
        if (start < 0 || end < 0)
        {
            start = end = node.SelectionEnd;
        }

        SetCursor(bridge, node, Math.Min(start, text.Length), Math.Min(end, text.Length));
        return true;
    }

    /// <summary>Reads the character, word, line or paragraph after (before) the cursor: the event says which, and the cursor moves past it.</summary>
    private bool Traverse(IMobileAccessibility bridge, MobileAccessibilityNode node, AAction action, Bundle? arguments)
    {
        if (node.Text is not { Length: > 0 } text || arguments is null)
        {
            return false;
        }

        bool forward = action == AAction.NextAtMovementGranularity;
        bool extend = arguments.GetBoolean(AccessibilityNodeInfo.ActionArgumentExtendSelectionBoolean, false);
        var granularity = (MovementGranularity)arguments.GetInt(AccessibilityNodeInfo.ActionArgumentMovementGranularityInt, 0);
        MobileTextUnit unit = granularity switch
        {
            MovementGranularity.Word => MobileTextUnit.Word,
            MovementGranularity.Line => MobileTextUnit.Line,
            MovementGranularity.Paragraph => MobileTextUnit.Paragraph,
            _ => MobileTextUnit.Character,
        };
        (int anchor, int cursor) = Cursor(node) ?? (forward ? (0, 0) : (text.Length, text.Length));
        cursor = Math.Clamp(cursor, 0, text.Length);
        if (forward ? cursor >= text.Length : cursor <= 0)
        {
            return false;
        }

        (int start, int end) = bridge.GetTextBoundary(node.Id, forward ? cursor : cursor - 1, unit);
        start = forward ? Math.Max(start, cursor) : start;
        end = forward ? end : Math.Min(end, cursor);
        int caret = forward ? end : start;
        if (end <= start)
        {
            return false;
        }

        SetCursor(bridge, node, extend ? Math.Clamp(anchor, 0, text.Length) : caret, caret);
        if (Event(node, EventTypes.ViewTextTraversedAtMovementGranularity) is { } e)
        {
            e.FromIndex = start;
            e.ToIndex = end;
            e.Action = (global::Android.AccessibilityServices.GlobalAction)(int)action;
            e.MovementGranularity = granularity;
            Send(e);
        }

        return true;
    }

    // Explore by touch.

    /// <summary>The finger explores the screen: the node under it is read.</summary>
    internal bool OnHover(MotionEvent e)
    {
        if (_manager is not { IsEnabled: true, IsTouchExplorationEnabled: true } || PlatformAccessibility.Mobile is null)
        {
            return false;
        }

        int id = e.ActionMasked == MotionEventActions.HoverExit ? None : Tree().HitTest(e.GetX(), e.GetY())?.Id ?? None;
        if (id != _hovered)
        {
            int previous = _hovered;
            _hovered = id;
            if (id != None)
            {
                Send(id, EventTypes.ViewHoverEnter);
            }

            if (previous != None)
            {
                Send(previous, EventTypes.ViewHoverExit);
            }
        }

        return true;
    }

    // Events.

    private void OnChanged(MobileAccessibilityChanges changes) => _platform.RunOnMainThread(() =>
    {
        if (_bridge is null || !IsEnabled)
        {
            return;
        }

        MobileAccessibilityTree tree = changes.Tree;
        if (_accessibilityFocus != None && !tree.Nodes.ContainsKey(_accessibilityFocus))
        {
            ClearAccessibilityFocus();
        }

        if (changes.ScreenChanged)
        {
            AccessibilityEvent screen = AccessibilityEvent.Obtain(EventTypes.WindowStateChanged)!;
            screen.PackageName = _view.Context!.PackageName;
            screen.SetSource(_view);
            screen.ClassName = _view.Class.Name;
            if (!string.IsNullOrEmpty(changes.ScreenTitle))
            {
                screen.Text!.Add(new Java.Lang.String(changes.ScreenTitle));
            }

            Send(screen);
        }

        foreach ((int id, int x, int y) in changes.Scrolled)
        {
            if (Event(tree.Nodes[id], EventTypes.ViewScrolled) is { } scrolled)
            {
                scrolled.Scrollable = true;
                if (OperatingSystem.IsAndroidVersionAtLeast(28))
                {
                    scrolled.ScrollDeltaX = x;
                    scrolled.ScrollDeltaY = y;
                }

                Send(scrolled);
            }
        }

        if (changes.ScreenChanged || changes.LayoutChanged || changes.Moved)
        {
            Send(HostId, EventTypes.WindowContentChanged, ContentChangeTypes.Subtree);
        }

        foreach ((MobileAccessibilityNode before, MobileAccessibilityNode after) in changes.Nodes)
        {
            SendChanges(before, after);
        }

        if (changes.Focused != 0)
        {
            Send(changes.Focused, EventTypes.ViewFocused);
        }

        foreach ((string text, _, int region) in changes.Announcements)
        {
            // TalkBack says a live region by its node's change.
            if (region == 0)
            {
                _view.AnnounceForAccessibility(text);
            }
        }

        if (changes.MoveCursorTo != 0)
        {
            SetAccessibilityFocus(changes.MoveCursorTo);
        }
    });

    private void SendChanges(MobileAccessibilityNode before, MobileAccessibilityNode after)
    {
        ContentChangeTypes types = ContentChangeTypes.Undefined;
        types |= before.Label != after.Label || before.Text != after.Text || (before.Value != after.Value && !OperatingSystem.IsAndroidVersionAtLeast(30)) ? ContentChangeTypes.Text : 0;
        if (OperatingSystem.IsAndroidVersionAtLeast(30) && (before.Value != after.Value || before.IsChecked != after.IsChecked))
        {
            types |= ContentChangeTypes.StateDescription;
        }

        Send(after.Id, EventTypes.WindowContentChanged, types);
        if (after.IsSelected == true && before.IsSelected == false)
        {
            Send(after.Id, EventTypes.ViewSelected);
        }

        if (after.Role is not (MobileAccessibilityRole.TextField or MobileAccessibilityRole.SearchField) || before.Text is null || after.Text is null)
        {
            return;
        }

        if (before.Text != after.Text && Event(after, EventTypes.ViewTextChanged) is { } edit)
        {
            int prefix = before.Text.AsSpan().CommonPrefixLength(after.Text);
            int suffix = 0;
            while (suffix < Math.Min(before.Text.Length, after.Text.Length) - prefix && before.Text[^(suffix + 1)] == after.Text[^(suffix + 1)])
            {
                suffix++;
            }

            edit.FromIndex = prefix;
            edit.RemovedCount = before.Text.Length - prefix - suffix;
            edit.AddedCount = after.Text.Length - prefix - suffix;
            edit.BeforeText = before.Text;
            Send(edit);
        }

        if ((before.SelectionStart, before.SelectionEnd) != (after.SelectionStart, after.SelectionEnd) && Event(after, EventTypes.ViewTextSelectionChanged) is { } selection)
        {
            selection.FromIndex = after.SelectionStart;
            selection.ToIndex = after.SelectionEnd;
            selection.ItemCount = after.Text.Length;
            Send(selection);
        }
    }

    private void Send(int id, EventTypes type, ContentChangeTypes changes = ContentChangeTypes.Undefined)
    {
        AccessibilityEvent? e;
        if (id == HostId)
        {
            e = AccessibilityEvent.Obtain(type)!;
            e.PackageName = _view.Context!.PackageName;
            e.SetSource(_view);
            e.ClassName = _view.Class.Name;
        }
        else
        {
            e = Find(id) is { } node ? Event(node, type) : null;
        }

        if (e is null)
        {
            return;
        }

        if (type == EventTypes.WindowContentChanged)
        {
            e.ContentChangeTypes = changes;
        }

        Send(e);
    }

    private AccessibilityEvent? Event(MobileAccessibilityNode node, EventTypes type)
    {
        if (!IsEnabled)
        {
            return null;
        }

        AccessibilityEvent e = AccessibilityEvent.Obtain(type)!;
        e.PackageName = _view.Context!.PackageName;
        e.SetSource(_view, node.Id);
        e.ClassName = ClassOf(node.Role, node.IsMultiline);
        e.Enabled = node.IsEnabled;
        e.Password = node.IsPassword;
        e.Checked = node.IsChecked == true;
        bool field = node.Role is MobileAccessibilityRole.TextField or MobileAccessibilityRole.SearchField;
        if ((field ? node.Text : node.Label) is { Length: > 0 } text)
        {
            e.Text!.Add(new Java.Lang.String(text));
        }

        return e;
    }

    private void Send(AccessibilityEvent e)
    {
        if (IsEnabled)
        {
            _view.Parent?.RequestSendAccessibilityEvent(_view, e);
        }
    }

    private sealed class StateListener(AndroidAccessibility owner) : Java.Lang.Object, AccessibilityManager.IAccessibilityStateChangeListener
    {
        public void OnAccessibilityStateChanged(bool enabled)
        {
            // The last service was turned off: the tree is followed again when one asks.
            if (!enabled && owner._bridge is { } bridge)
            {
                owner.Detach();
                bridge.Stop();
            }
        }
    }
}
