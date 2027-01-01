// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Drawing;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform;

/// <summary>
/// The accessibility tree of the windows on a phone or tablet (<see cref="PlatformAccessibility.Mobile"/>), as the
/// Android and iOS backends give it to TalkBack and VoiceOver. Set by the bridge (<c>MauiNt.Accessibility</c>).
/// </summary>
/// <remarks>
/// The system asks on its main thread, the scene lives on the UI thread: <see cref="GetTree"/> answers from the latest
/// tree and only waits for the first one. Actions are queued to the UI thread.
/// </remarks>
public interface IMobileAccessibility
{
    /// <summary>
    /// The tree of the topmost of <paramref name="windows"/> (visible windows' clients, bottom to top) that has one.
    /// From the first call on, changes are followed and reported (<see cref="Changed"/>).
    /// </summary>
    MobileAccessibilityTree GetTree(IReadOnlyList<IPlatformWindowClient> windows);

    /// <summary>The assistive technology went away: changes are not followed until the next <see cref="GetTree"/>.</summary>
    void Stop();

    /// <summary>What changed since the last tree (raised on the UI thread).</summary>
    event Action<MobileAccessibilityChanges>? Changed;

    /// <summary>Queues an action; false when the node is gone or doesn't have it.</summary>
    bool Perform(int id, MobileAccessibilityActions action);

    /// <summary>Queues one of the node's <see cref="MobileAccessibilityNode.CustomActions"/>, by its index.</summary>
    bool PerformCustomAction(int id, int index);

    /// <summary>Queues a slider's or stepper's new value.</summary>
    bool SetValue(int id, double value);

    /// <summary>Queues a field's new text, and where its caret goes (-1: where the field puts it).</summary>
    bool SetText(int id, string text, int caret = -1);

    /// <summary>Queues a field's selection.</summary>
    bool SetSelection(int id, int start, int end);

    /// <summary>The unit of text around an index of the node's text. Start inclusive, end exclusive.</summary>
    (int Start, int End) GetTextBoundary(int id, int index, MobileTextUnit unit);

    /// <summary>One rectangle per line that a range of the node's text covers (device pixels of the host view); none when it isn't shown.</summary>
    IReadOnlyList<RectangleF> GetTextBounds(int id, int start, int end);

    /// <summary>The index in the node's text nearest a point (device pixels of the host view), or -1.</summary>
    int GetTextIndexAt(int id, float x, float y);
}

/// <summary>A tree at one moment. Nodes are immutable; a node keeps its id while it is in the tree.</summary>
public sealed class MobileAccessibilityTree(IReadOnlyDictionary<int, MobileAccessibilityNode> nodes, IReadOnlyList<int> roots, int focused)
{
    /// <summary>Gets a tree without nodes.</summary>
    public static MobileAccessibilityTree Empty { get; } = new(new Dictionary<int, MobileAccessibilityNode>(), [], 0);

    /// <summary>Gets the nodes by id.</summary>
    public IReadOnlyDictionary<int, MobileAccessibilityNode> Nodes { get; } = nodes;

    /// <summary>Gets the ids of the top nodes, in reading order.</summary>
    public IReadOnlyList<int> Roots { get; } = roots;

    /// <summary>Gets the id of the node with the keyboard focus, or 0.</summary>
    public int Focused { get; } = focused;

    /// <summary>The nodes in reading order, parents before what they hold.</summary>
    public IEnumerable<MobileAccessibilityNode> InReadingOrder()
    {
        var pending = new Stack<int>();
        Push(Roots);
        while (pending.TryPop(out int id))
        {
            MobileAccessibilityNode node = Nodes[id];
            yield return node;
            Push(node.Children);
        }

        void Push(IReadOnlyList<int> ids)
        {
            for (int i = ids.Count - 1; i >= 0; i--)
            {
                pending.Push(ids[i]);
            }
        }
    }

    /// <summary>The node a screen reader reads at a point (device pixels of the host view): the last drawn, deepest one it stops at.</summary>
    public MobileAccessibilityNode? HitTest(float x, float y)
    {
        MobileAccessibilityNode? hit = null;
        foreach (MobileAccessibilityNode node in InReadingOrder())
        {
            if (node.IsStop && !node.IsOffscreen && node.Bounds.Contains(x, y))
            {
                hit = node;
            }
        }

        return hit;
    }
}

/// <summary>An item of a <see cref="MobileAccessibilityTree"/>.</summary>
public sealed record MobileAccessibilityNode
{
    /// <summary>The id: 1 or more.</summary>
    public required int Id { get; init; }

    /// <summary>The parent's id, or 0 at the top.</summary>
    public int ParentId { get; init; }

    public IReadOnlyList<int> Children { get; init; } = [];

    public MobileAccessibilityRole Role { get; init; }

    /// <summary>The name a screen reader says.</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>The value in words (a picker's choice, a slider's value); a field's is its <see cref="Text"/>.</summary>
    public string? Value { get; init; }

    /// <summary>The description.</summary>
    public string? Hint { get; init; }

    /// <summary>What is wrong with an invalid field's value.</summary>
    public string? Error { get; init; }

    /// <summary>What an empty field shows in place of its text.</summary>
    public string? Placeholder { get; init; }

    public string? AutomationId { get; init; }

    /// <summary>A field's or label's text; a password's is bullets. Null for the rest.</summary>
    public string? Text { get; init; }

    public int SelectionStart { get; init; }

    public int SelectionEnd { get; init; }

    /// <summary>The bounds in the host view, in device pixels. An offscreen node's are outside of what it scrolls in.</summary>
    public RectangleF Bounds { get; init; }

    /// <summary>A screen reader's cursor stops here: it has something to say or to do. The rest only holds others.</summary>
    public bool IsStop { get; init; }

    /// <summary>Scrolled out of view: <see cref="MobileAccessibilityActions.ShowOnScreen"/> brings it in.</summary>
    public bool IsOffscreen { get; init; }

    public bool IsEnabled { get; init; }

    public bool IsFocusable { get; init; }

    public bool IsFocused { get; init; }

    public bool? IsChecked { get; init; }

    public bool? IsSelected { get; init; }

    public bool? IsExpanded { get; init; }

    public bool IsPassword { get; init; }

    public bool IsMultiline { get; init; }

    public bool IsRequired { get; init; }

    public bool IsBusy { get; init; }

    /// <summary>A heading's level, or 0.</summary>
    public int HeadingLevel { get; init; }

    public (double Minimum, double Maximum, double Current)? Range { get; init; }

    /// <summary>The size of a list or grid, with the items that aren't realized.</summary>
    public (int Rows, int Columns, bool Multiple)? Collection { get; init; }

    /// <summary>The place in a list, grid or group.</summary>
    public (int Row, int Column)? CollectionItem { get; init; }

    /// <summary>Its updates are spoken: 1 after what is being said, 2 at once.</summary>
    public int LiveRegion { get; init; }

    public MobileAccessibilityActions Actions { get; init; }

    /// <summary>The names of further actions (swipe items, menu entries).</summary>
    public IReadOnlyList<string> CustomActions { get; init; } = [];

    public bool Can(MobileAccessibilityActions action) => (Actions & action) == action;
}

/// <summary>What a node is.</summary>
public enum MobileAccessibilityRole
{
    Other,
    Text,
    Header,
    Button,
    Link,
    TextField,
    SearchField,
    CheckBox,
    Switch,
    RadioButton,
    Slider,
    Stepper,
    ProgressBar,
    Image,
    ComboBox,
    Tab,
    TabList,
    MenuItem,
    List,
    ListItem,
    Grid,
    ScrollView,
    Dialog,
    Group,
}

/// <summary>What can be done with a node.</summary>
[Flags]
public enum MobileAccessibilityActions
{
    None = 0,
    Activate = 1,
    Focus = 1 << 1,
    ClearFocus = 1 << 2,
    Increment = 1 << 3,
    Decrement = 1 << 4,
    ShowMenu = 1 << 5,

    /// <summary>A page toward the end: of the node itself, or of the scroll view it is in.</summary>
    ScrollForward = 1 << 6,
    ScrollBackward = 1 << 7,
    ShowOnScreen = 1 << 8,
    Expand = 1 << 9,
    Collapse = 1 << 10,

    /// <summary>Closes the dialog, popup or modal page on top.</summary>
    Dismiss = 1 << 11,

    /// <summary><see cref="IMobileAccessibility.SetText"/> and <see cref="IMobileAccessibility.SetSelection"/>.</summary>
    SetText = 1 << 12,

    /// <summary><see cref="IMobileAccessibility.SetValue"/>.</summary>
    SetValue = 1 << 13,

    /// <summary>A page to the right or left, of the nearest scroll view around the node that scrolls sideways.</summary>
    ScrollRight = 1 << 14,
    ScrollLeft = 1 << 15,
}

/// <summary>A unit of text to read or move by.</summary>
public enum MobileTextUnit
{
    Character,
    Word,
    Line,
    Paragraph,
}

/// <summary>What changed between two trees (<see cref="IMobileAccessibility.Changed"/>).</summary>
public sealed class MobileAccessibilityChanges
{
    /// <summary>The tree as it is now.</summary>
    public required MobileAccessibilityTree Tree { get; init; }

    /// <summary>Another window, page or dialog is shown: the reader starts over. Its title is <see cref="ScreenTitle"/>.</summary>
    public bool ScreenChanged { get; init; }

    public string? ScreenTitle { get; init; }

    /// <summary>Nodes came, went or were reordered.</summary>
    public bool LayoutChanged { get; init; }

    /// <summary>Nodes moved (a scroll, an animation).</summary>
    public bool Moved { get; init; }

    /// <summary>The node the keyboard focus moved to, or 0 when it didn't move to one.</summary>
    public int Focused { get; init; }

    /// <summary>The nodes that say something else now, before and after.</summary>
    public IReadOnlyList<(MobileAccessibilityNode Before, MobileAccessibilityNode After)> Nodes { get; init; } = [];

    /// <summary>The scroll views whose content moved, and by how much (device pixels; positive toward the end).</summary>
    public IReadOnlyList<(int Id, int X, int Y)> Scrolled { get; init; } = [];

    /// <summary>After an action that scrolled a page: the page shown, and how many there are.</summary>
    public (int Page, int Pages)? ScrollPosition { get; init; }

    /// <summary>What to say. A live region's text has its node's id: Android says those by itself.</summary>
    public IReadOnlyList<(string Text, bool Assertive, int LiveRegionId)> Announcements { get; init; } = [];

    /// <summary>The node the application moves the reader's cursor to, or 0.</summary>
    public int MoveCursorTo { get; init; }
}
