// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Linq;
using CoreGraphics;
using Foundation;
using ObjCRuntime;
using UIKit;

// UIKit accepts nil for these positions and ranges ("none"): the bindings declare them non-null.
#pragma warning disable CS8766

namespace MauiNt.Platform.iOS;

/// <summary>
/// A field's text for VoiceOver (the element's <c>accessibilityTextInputResponder</c>): UITextInput over the accessibility
/// tree, so that the rotor moves the caret by character, word and line and selects, as in a UITextField. Typing goes through
/// <see cref="IosTextInputView"/>, which has the keyboard; its document isn't the field's text.
/// </summary>
internal sealed class IosAccessibilityText : UIResponder, IUITextInput
{
    private readonly IosAccessibility _owner;
    private readonly IosAccessibilityElement _element;
    private UITextInputStringTokenizer? _tokenizer;
    private NSObject? _inputDelegate;

    internal IosAccessibilityText(IosAccessibility owner, IosAccessibilityElement element)
    {
        _owner = owner;
        _element = element;
    }

    private MobileAccessibilityNode Node => _element.Node;

    private string Text => Node.Text ?? string.Empty;

    /// <summary>Tells VoiceOver that the field's text or selection changed.</summary>
    internal void NotifyChanged(bool text)
    {
        _inputDelegate?.PerformSelector(new Selector(text ? "textWillChange:" : "selectionWillChange:"), this);
        _inputDelegate?.PerformSelector(new Selector(text ? "textDidChange:" : "selectionDidChange:"), this);
    }

    private static int Offset(UITextPosition? position) => (position as IosTextPosition)?.Offset ?? 0;

    private (int Start, int End) Clamp(UITextRange? range)
    {
        if (range is not IosTextRange r)
        {
            return (0, 0);
        }

        int length = Text.Length;
        return (Math.Clamp(Math.Min(r.From, r.To), 0, length), Math.Clamp(Math.Max(r.From, r.To), 0, length));
    }

    private (int Start, int End) Unit(int index, MobileTextUnit unit) => _owner.Bridge?.GetTextBoundary(Node.Id, index, unit) ?? (index, index);

    // Edits (dictation, the rotor's actions): the field gets its new text.

    /// <inheritdoc/>
    [Export("hasText")]
    public bool HasText => Text.Length > 0;

    /// <inheritdoc/>
    [Export("insertText:")]
    public void InsertText(string text) => Replace(Node.SelectionStart, Node.SelectionEnd, text);

    /// <inheritdoc/>
    [Export("deleteBackward")]
    public void DeleteBackward()
    {
        int start = Node.SelectionStart;
        if (start == Node.SelectionEnd && start > 0)
        {
            start = Unit(start - 1, MobileTextUnit.Character).Start;
        }

        Replace(start, Node.SelectionEnd, string.Empty);
    }

    private void Replace(int start, int end, string? text)
    {
        string before = Text;
        start = Math.Clamp(start, 0, before.Length);
        end = Math.Clamp(end, start, before.Length);
        text ??= string.Empty;
        _owner.Bridge?.SetText(Node.Id, string.Concat(before.AsSpan(0, start), text, before.AsSpan(end)), start + text.Length);
    }

    /// <inheritdoc/>
    [Export("textInRange:")]
    public string TextInRange(UITextRange range)
    {
        (int start, int end) = Clamp(range);
        return Text[start..end];
    }

    /// <inheritdoc/>
    [Export("replaceRange:withText:")]
    public void ReplaceText(UITextRange range, string text)
    {
        (int start, int end) = Clamp(range);
        Replace(start, end, text);
    }

    /// <inheritdoc/>
    public UITextRange? SelectedTextRange
    {
        [Export("selectedTextRange")]
        get => new IosTextRange(Node.SelectionStart, Node.SelectionEnd);
        [Export("setSelectedTextRange:")]
        set
        {
            (int start, int end) = Clamp(value);
            _owner.Bridge?.SetSelection(Node.Id, start, end);
        }
    }

    // Compositions belong to the keyboard.

    /// <inheritdoc/>
    public UITextRange? MarkedTextRange
    {
        [Export("markedTextRange")]
        get => null;
    }

    /// <inheritdoc/>
    public NSDictionary? MarkedTextStyle
    {
        [Export("markedTextStyle")]
        get;
        [Export("setMarkedTextStyle:")]
        set;
    }

    /// <inheritdoc/>
    [Export("setMarkedText:selectedRange:")]
    public void SetMarkedText(string? markedText, NSRange selectedRange)
    {
    }

    /// <inheritdoc/>
    [Export("unmarkText")]
    public void UnmarkText()
    {
    }

    // Positions.

    /// <inheritdoc/>
    public UITextPosition BeginningOfDocument
    {
        [Export("beginningOfDocument")]
        get => new IosTextPosition(0);
    }

    /// <inheritdoc/>
    public UITextPosition EndOfDocument
    {
        [Export("endOfDocument")]
        get => new IosTextPosition(Text.Length);
    }

    /// <inheritdoc/>
    [Export("textRangeFromPosition:toPosition:")]
    public UITextRange GetTextRange(UITextPosition fromPosition, UITextPosition toPosition) => new IosTextRange(Offset(fromPosition), Offset(toPosition));

    /// <inheritdoc/>
    [Export("positionFromPosition:offset:")]
    public UITextPosition? GetPosition(UITextPosition fromPosition, nint offset)
    {
        long index = Offset(fromPosition) + (long)offset;
        return index < 0 || index > Text.Length ? null : new IosTextPosition((int)index);
    }

    /// <inheritdoc/>
    [Export("positionFromPosition:inDirection:offset:")]
    public UITextPosition? GetPosition(UITextPosition fromPosition, UITextLayoutDirection inDirection, nint offset)
    {
        if (inDirection is UITextLayoutDirection.Left or UITextLayoutDirection.Right)
        {
            return GetPosition(fromPosition, inDirection == UITextLayoutDirection.Right ? offset : -offset);
        }

        // As many lines up or down, in the same column.
        int index = Offset(fromPosition);
        (int start, int end) = Unit(index, MobileTextUnit.Line);
        int column = index - start;
        for (nint i = 0; i < offset; i++)
        {
            bool down = inDirection == UITextLayoutDirection.Down;
            if (down ? end >= Text.Length : start <= 0)
            {
                return null;
            }

            (start, end) = Unit(down ? end : start - 1, MobileTextUnit.Line);
        }

        int last = end > start && end < Text.Length ? end - 1 : end;
        return new IosTextPosition(Math.Min(start + column, last));
    }

    /// <inheritdoc/>
    [Export("comparePosition:toPosition:")]
    public NSComparisonResult ComparePosition(UITextPosition first, UITextPosition second) => (NSComparisonResult)Offset(first).CompareTo(Offset(second));

    /// <inheritdoc/>
    [Export("offsetFromPosition:toPosition:")]
    public nint GetOffsetFromPosition(UITextPosition fromPosition, UITextPosition toPosition) => Offset(toPosition) - Offset(fromPosition);

    /// <inheritdoc/>
    [Export("positionWithinRange:farthestInDirection:")]
    public UITextPosition GetPositionWithinRange(UITextRange range, UITextLayoutDirection direction) =>
        direction is UITextLayoutDirection.Left or UITextLayoutDirection.Up ? range.Start : range.End;

    /// <inheritdoc/>
    [Export("characterRangeByExtendingPosition:inDirection:")]
    public UITextRange GetCharacterRange(UITextPosition byExtendingPosition, UITextLayoutDirection direction)
    {
        int index = Offset(byExtendingPosition);
        bool back = direction is UITextLayoutDirection.Left or UITextLayoutDirection.Up;
        if (back ? index <= 0 : index >= Text.Length)
        {
            return new IosTextRange(index, index);
        }

        return back ? new IosTextRange(Unit(index - 1, MobileTextUnit.Character).Start, index) : new IosTextRange(index, Unit(index, MobileTextUnit.Character).End);
    }

    /// <inheritdoc/>
    [Export("baseWritingDirectionForPosition:inDirection:")]
    public NSWritingDirection GetBaseWritingDirection(UITextPosition forPosition, UITextStorageDirection direction) => NSWritingDirection.Natural;

    /// <inheritdoc/>
    [Export("setBaseWritingDirection:forRange:")]
    public void SetBaseWritingDirectionforRange(NSWritingDirection writingDirection, UITextRange range)
    {
    }

    // Geometry, in the host view's points.

    private CGRect[] Rects(int start, int end) => _owner.Bridge?.GetTextBounds(Node.Id, start, end).Select(_owner.ToPoints).ToArray() ?? [];

    private int IndexAt(CGPoint point) =>
        Math.Max(0, _owner.Bridge?.GetTextIndexAt(Node.Id, (float)((double)point.X * _owner.Scale), (float)((double)point.Y * _owner.Scale)) ?? 0);

    /// <inheritdoc/>
    [Export("firstRectForRange:")]
    public CGRect GetFirstRectForRange(UITextRange range)
    {
        (int start, int end) = Clamp(range);
        return Rects(start, end) is [var first, ..] ? first : CGRect.Null;
    }

    /// <inheritdoc/>
    [Export("caretRectForPosition:")]
    public CGRect GetCaretRectForPosition(UITextPosition? position)
    {
        int index = Math.Clamp(Offset(position), 0, Text.Length);
        return Rects(index, index) is [var caret, ..] ? caret
            // At the edge of the character before it.
            : index > 0 && Rects(index - 1, index) is [.., var before] ? new CGRect(before.Right, before.Y, 1, before.Height)
            : _element.AccessibilityFrameInContainerSpace;
    }

    /// <inheritdoc/>
    [Export("closestPositionToPoint:")]
    public UITextPosition GetClosestPositionToPoint(CGPoint point) => new IosTextPosition(IndexAt(point));

    /// <inheritdoc/>
    [Export("closestPositionToPoint:withinRange:")]
    public UITextPosition GetClosestPositionToPoint(CGPoint point, UITextRange withinRange)
    {
        (int start, int end) = Clamp(withinRange);
        return new IosTextPosition(Math.Clamp(IndexAt(point), start, end));
    }

    /// <inheritdoc/>
    [Export("characterRangeAtPoint:")]
    public UITextRange GetCharacterRangeAtPoint(CGPoint point)
    {
        (int start, int end) = Unit(IndexAt(point), MobileTextUnit.Character);
        return new IosTextRange(start, end);
    }

    /// <inheritdoc/>
    [Export("selectionRectsForRange:")]
    public UITextSelectionRect[] GetSelectionRects(UITextRange range)
    {
        (int start, int end) = Clamp(range);
        CGRect[] rects = Rects(start, end);
        return rects.Select((r, i) => (UITextSelectionRect)new SelectionRect(r, i == 0, i == rects.Length - 1)).ToArray();
    }

    /// <inheritdoc/>
    public UIView TextInputView
    {
        [Export("textInputView")]
        get => _owner.View;
    }

    /// <inheritdoc/>
    public NSObject? WeakInputDelegate
    {
        [Export("inputDelegate")]
        get => _inputDelegate;
        [Export("setInputDelegate:")]
        set => _inputDelegate = value;
    }

    /// <summary>Gets UIKit's words, sentences, lines and paragraphs of the text.</summary>
    public NSObject WeakTokenizer
    {
        [Export("tokenizer")]
        get => _tokenizer ??= new UITextInputStringTokenizer(this);
    }

    private sealed class SelectionRect(CGRect rect, bool first, bool last) : UITextSelectionRect
    {
        public override CGRect Rect => rect;

        public override NSWritingDirection WritingDirection => NSWritingDirection.Natural;

        public override bool ContainsStart => first;

        public override bool ContainsEnd => last;

        public override bool IsVertical => false;
    }
}
