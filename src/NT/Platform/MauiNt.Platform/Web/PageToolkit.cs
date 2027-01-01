// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Drawing;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform.Web;

/// <summary>What a page's input asks the soft keyboard for: inputmode, enterkeyhint, autocapitalize, and whether it is a password.</summary>
public readonly record struct PageKeyboard(string Mode, string Hint, string Capitalize, bool Password = false);

/// <summary>An element that takes text: its visible bounds (logical units of its window's client area) and its keyboard.</summary>
public readonly record struct PageTextArea(RectangleF Bounds, PageKeyboard Keyboard);

/// <summary>
/// Something in a window that scrolls (a page, a panel, a list), in logical units of the window's client area: its id
/// (stable while it lives), what shows of its content, its offsets and the largest ones (0 on an axis it does not
/// scroll), and the parts of it where the wheel or a finger does something else. <paramref name="TurnsWheel"/>: the
/// vertical wheel scrolls it sideways. <paramref name="Indicators"/>: the scroll bars drawn over the content.
/// <paramref name="Snap"/>: the distance between the offsets it settles on after a finger (0: anywhere).
/// </summary>
public sealed record PageScrollArea(int Id, RectangleF Bounds, PointF Position, SizeF Max, bool TurnsWheel, List<RectangleF> Others, List<RectangleF> Indicators, double Snap = 0)
{
	/// <summary>The scroll bars whose thumb a mouse drags.</summary>
	public IReadOnlyList<PageScrollBar> Bars { get; init; } = [];
}

/// <summary>A scroll bar of a <see cref="PageScrollArea"/>: where its thumb runs and where it is.</summary>
public sealed record PageScrollBar(bool Vertical, RectangleF Track, RectangleF Thumb);

/// <summary>
/// What a finger pans (<see cref="IPageToolkit.FindPan"/>): the scrolling elements under the point where it went down. Each
/// axis stays with the innermost one that could scroll when it first moved, until the gesture and its fling end.
/// </summary>
public interface IPagePan
{
    /// <summary>Whether something under the finger scrolls on an axis (whether or not it is at its end).</summary>
    bool Scrolls(bool vertical);

    /// <summary>Scrolls an axis by <paramref name="delta"/> logical units (positive: towards the end); false when all are at their end.</summary>
    bool Scroll(bool vertical, double delta);

    /// <summary>The finger lifted (the steps of its fling follow): what settles on a page may do so.</summary>
    void Release()
    {
    }
}

/// <summary>
/// The UI toolkit that runs on a backend whose screen is a web page (the remote backend, the browser backend): what the
/// backend asks of the elements in its windows without knowing their framework (MAUI NT's host implements it). Called on
/// the UI thread. Set <see cref="PageToolkit.Current"/> before the first window.
/// </summary>
public interface IPageToolkit
{
    /// <summary>Adds the visible elements that take text in a window's content (its client, the size in logical units).</summary>
    void CollectTextAreas(IPlatformWindowClient client, SizeF size, List<PageTextArea> areas);

    /// <summary>The keyboard of the element at a point of a window's client area (logical units), or null when it takes no text.</summary>
    PageKeyboard? EditableAt(IPlatformWindowClient client, PointF point);

    /// <summary>The keyboard of the focused element, or null when it takes no text.</summary>
    PageKeyboard? FocusedKeyboard { get; }

    /// <summary>Adds what scrolls in a window's content as it was last drawn, outer before inner (none: the backend's page scrolls nothing itself).</summary>
    void CollectScrollAreas(IPlatformWindowClient client, SizeF size, List<PageScrollArea> areas)
    {
    }

    /// <summary>What a finger that goes down at a point of a window's client area (logical units) pans; null: nothing, or an element that takes the finger itself.</summary>
    IPagePan? FindPan(IPlatformWindowClient client, PointF point) => null;

    /// <summary>Raised when the focus moved (the backend shows or hides the soft keyboard).</summary>
    event Action? FocusChanged;

    /// <summary>Brings the focused element into view (the soft keyboard made the page smaller).</summary>
    void BringFocusedIntoView();

    /// <summary>Ends the application, as its user closing it would.</summary>
    void Shutdown();
}

/// <summary>The toolkit of the page backends (<see cref="IPageToolkit"/>).</summary>
public static class PageToolkit
{
    /// <summary>Gets or sets the toolkit; null: the backends run without it (no soft keyboard hints; the process ends at the end).</summary>
    public static IPageToolkit? Current { get; set; }
}

/// <summary>
/// The focused text field as a page's invisible text field mirrors it (<see cref="IPageTextMirror"/>), in logical units of
/// its window's client area: where the unscrolled text starts to the content's right and bottom edges, the text, the
/// selection (<paramref name="Backward"/>: the caret is at its start), the font, the line height and the scroll offsets.
/// </summary>
public readonly record struct PageTextField(
    RectangleF Area,
    string Text,
    int SelectionStart,
    int SelectionEnd,
    bool Backward,
    bool Multiline,
    bool ReadOnly,
    bool RightToLeft,
    string FontFamily,
    float FontSize,
    float LineHeight,
    float ScrollX,
    float ScrollY);

/// <summary>
/// A toolkit whose focused text field the page backends mirror on a phone or tablet (<see cref="NativeUI.TextSelection"/>):
/// an invisible text field lies over it, the browser's long press, selection handles and edit menu work on it, and its
/// edits, selection and scroll come back here (<see cref="PageTextMirror"/>). Called on the UI thread.
/// </summary>
public interface IPageTextMirror
{
    /// <summary>Gets the focused text field and its window's client, or null (none, or a password field).</summary>
    (IPlatformWindowClient Client, PageTextField Field)? FocusedTextField { get; }

    /// <summary>Raised when the focused text field may have changed (the focus, its text, selection, scroll or place: after a frame).</summary>
    event Action? TextFieldChanged;

    /// <summary>The user replaced the text from <paramref name="start"/> to <paramref name="end"/> with <paramref name="text"/>.</summary>
    void EditTextField(int start, int end, string text);

    /// <summary>The user selected from <paramref name="anchor"/> to <paramref name="caret"/>.</summary>
    void SelectTextField(int anchor, int caret);

    /// <summary>The user scrolled the field to these offsets (logical units).</summary>
    void ScrollTextField(float x, float y);
}

/// <summary>
/// The page backends' side of <see cref="IPageTextMirror"/>: sends the focused field's state to the page (setTextMirror in
/// the page's script) when it changed, and applies the page's edits, selections and scrolls. The page's text has "\n"
/// where the field has "\r\n"; the state carries how many of the page's edits and selections were applied (the page
/// keeps its own text while later ones are on their way).
/// </summary>
public static class PageTextMirror
{
    /// <summary>Finds the page window of a window client: its id and CSS pixels per logical unit.</summary>
    public delegate bool Locate(IPlatformWindowClient client, out int window, out double css);

    /// <summary>Sends the state to the page: window, numbers, text, font family (numbers: [0] when there is none).</summary>
    public delegate void Send(int window, double[] values, string text, string fontFamily);

    private static IPageTextMirror? s_mirror;
    private static Locate? s_locate;
    private static Send? s_send;
    private static Func<bool>? s_touch;
    private static bool s_always;
    private static bool s_shown;
    private static int s_window;
    private static int s_ack;
    private static double[]? s_values;
    private static string? s_text;
    private static string? s_font;
    private static string s_fieldText = string.Empty;

    /// <summary>
    /// Gets or sets whether the field is there on every device: assistive technologies read the text and the caret of
    /// the focused text field from it (the browser backend's accessibility).
    /// </summary>
    public static bool Always
    {
        get => s_always;
        set
        {
            if (s_always != value)
            {
                s_always = value;
                Update();
            }
        }
    }

    /// <summary>Follows the toolkit's focused text field (UI thread); <paramref name="touch"/>: whether the page is a phone or tablet now.</summary>
    public static void Register(IPageToolkit? toolkit, Locate locate, Send send, Func<bool> touch)
    {
        if (toolkit is not IPageTextMirror mirror)
        {
            return;
        }

        if (ReferenceEquals(mirror, s_mirror))
        {
            // Another page shows the application now (a window that is shown remotely a second time): it knows no field yet.
            s_locate = locate;
            s_send = send;
            s_touch = touch;
            s_shown = false;
            s_values = null;
            return;
        }

        if (s_mirror is not null)
        {
            s_mirror.TextFieldChanged -= Update;
        }

        s_mirror = mirror;
        s_locate = locate;
        s_send = send;
        s_touch = touch;
        mirror.TextFieldChanged += Update;
    }

    /// <summary>Sends the focused field's state when it changed (UI thread).</summary>
    public static void Update()
    {
        if (s_mirror is not { } mirror)
        {
            return;
        }

        if ((!s_always && (NativeUI.TextSelection != NativeUIMode.Native || s_touch?.Invoke() != true))
            || mirror.FocusedTextField is not { } focused || !s_locate!(focused.Client, out int window, out double css))
        {
            Hide();
            return;
        }

        PageTextField f = focused.Field;
        string text = f.Text.Replace("\r\n", "\n", StringComparison.Ordinal);
        double[] values =
        [
            1, Math.Round(f.Area.X * css), Math.Round(f.Area.Y * css), Math.Round(f.Area.Width * css), Math.Round(f.Area.Height * css),
            ToMirrorIndex(f.Text, f.SelectionStart), ToMirrorIndex(f.Text, f.SelectionEnd), f.Backward ? 1 : 0, f.Multiline ? 1 : 0,
            f.Multiline ? 1 : 0, f.ReadOnly ? 1 : 0, f.RightToLeft ? 1 : 0, Math.Round(f.FontSize * css * 100) / 100,
            Math.Round(f.LineHeight * css * 100) / 100, Math.Round(f.ScrollX * css), Math.Round(f.ScrollY * css), s_ack,
        ];
        s_fieldText = f.Text;
        if (s_shown && window == s_window && text == s_text && f.FontFamily == s_font && values.AsSpan().SequenceEqual(s_values))
        {
            return;
        }

        if (s_shown && window != s_window)
        {
            s_send!(s_window, [0], string.Empty, string.Empty);
        }

        s_shown = true;
        s_window = window;
        s_values = values;
        s_text = text;
        s_font = f.FontFamily;
        s_send!(window, values, text, f.FontFamily);
    }

    private static void Hide()
    {
        if (s_shown)
        {
            s_shown = false;
            s_values = null;
            s_send!(s_window, [0], string.Empty, string.Empty);
        }
    }

    /// <summary>The page's field: the text from <paramref name="start"/> to <paramref name="end"/> became <paramref name="text"/> (page indices).</summary>
    public static void OnEdit(int start, int end, string text)
    {
        s_ack++;
        s_values = null;
        if (s_shown && s_mirror is { } mirror)
        {
            int from = FromMirrorIndex(s_fieldText, start);
            mirror.EditTextField(from, Math.Max(from, FromMirrorIndex(s_fieldText, end)), text);
        }

        Update();
    }

    /// <summary>The page's field selected from <paramref name="anchor"/> to <paramref name="caret"/> (page indices).</summary>
    public static void OnSelect(int anchor, int caret)
    {
        s_ack++;
        s_values = null;
        if (s_shown && s_mirror is { } mirror)
        {
            mirror.SelectTextField(FromMirrorIndex(s_fieldText, anchor), FromMirrorIndex(s_fieldText, caret));
        }

        Update();
    }

    /// <summary>The page's field was scrolled (CSS pixels).</summary>
    public static void OnScroll(double x, double y)
    {
        if (s_shown && s_mirror is { } mirror && mirror.FocusedTextField is { } focused && s_locate!(focused.Client, out _, out double css) && css > 0)
        {
            mirror.ScrollTextField((float)(x / css), (float)(y / css));
        }
    }

    private static int ToMirrorIndex(string text, int index)
    {
        index = Math.Clamp(index, 0, text.Length);
        int pairs = 0;
        for (int i = 0; i < index; i++)
        {
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                pairs++;
            }
        }

        return index - pairs;
    }

    private static int FromMirrorIndex(string text, int index)
    {
        int i = 0;
        for (int m = 0; m < index && i < text.Length; m++)
        {
            i += text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 2 : 1;
        }

        return i;
    }
}
