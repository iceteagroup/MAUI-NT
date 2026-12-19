// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable

using System;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform.Android;

/// <summary>
/// The input method's text on the UI thread, for any toolkit: composing text (<c>setComposingText</c>, a word the input method is still
/// guessing) is a composition of the window client (<see cref="IPlatformWindowClient.OnComposition"/>, shown underlined
/// in place); <c>finishComposingText</c> commits it as it is, <c>commitText</c> commits its result, or is typed text
/// when nothing is composed. New lines are the Enter key, deletions around the caret Backspace and Delete keys.
/// The input method sees no text of the editor (<see cref="EditorState.Exposed"/> false), so it composes word by word
/// from what it typed itself, and the region and selection edits that need the editor's text are ignored.
/// </summary>
internal sealed class AndroidIme
{
    private readonly IAndroidImeHost _host;
    private string _composing = string.Empty;
    private IPlatformWindowClient? _window;
    private int _appliedSeq;

    internal AndroidIme(IAndroidImeHost host) => _host = host;

    /// <summary>Gets whether a composition is shown.</summary>
    internal bool IsComposing => _window is not null;

    /// <summary>The keyboard focus moved: the state is sent to the main thread, ahead of the input method's restart.</summary>
    internal void Attach() => SendState();

    /// <summary>The main thread's input connection sent an edit (<paramref name="seq"/>): it ran here.</summary>
    internal void Applied(int seq)
    {
        _appliedSeq = seq;
        SendState();
    }

    /// <summary>Gets what the input method sees now (UI thread).</summary>
    internal EditorState CurrentState() => new(false, string.Empty, 0, 0, _appliedSeq, IsComposing);

    private void SendState() => _host.SendEditorState(CurrentState());

    /// <summary>The input method set the composing text.</summary>
    internal void Compose(string text, int caret = -1)
    {
        if (_window is null)
        {
            if (text.Length == 0 || _host.ActiveClient is not { } window)
            {
                return;
            }

            _window = window;
            _window.OnComposition(CompositionEvent.Start());
        }

        // A new line in composing text ends the composition at it (Enter), the rest starts a new one.
        if (text.Contains('\n', StringComparison.Ordinal))
        {
            Commit(text);
            return;
        }

        _composing = text;
        _window.OnComposition(CompositionEvent.Update(text, caret));
    }

    /// <summary>The input method committed text: the composition's result, or typed text.</summary>
    internal void Commit(string text)
    {
        IPlatformWindowClient? window = _window ?? _host.ActiveClient;
        bool composing = _window is not null;
        _window = null;
        _composing = string.Empty;
        if (window is null)
        {
            return;
        }

        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                SendKey(window, 0x0D);
            }

            if (i == 0 && composing)
            {
                window.OnComposition(CompositionEvent.Commit(lines[0]));
            }
            else if (lines[i].Length > 0)
            {
                window.OnTextInput(lines[i]);
            }
        }
    }

    /// <summary>The input method finished composing: the composition is kept as it is shown.</summary>
    internal void EndComposition()
    {
        if (_window is not null)
        {
            Commit(_composing);
        }
    }

    /// <summary>The toolkit ended the composition (focus moved): it is forgotten here.</summary>
    internal void Reset()
    {
        _window = null;
        _composing = string.Empty;
    }

    /// <summary>The input method marked existing text as the composition: not supported (it sees no text).</summary>
    internal void ComposeRegion(int start, int end, string? word = null) => EndComposition();

    /// <summary>The input method moved the caret: not supported (it sees no text).</summary>
    internal void Select(int start, int end) => EndComposition();

    /// <summary>The input method deleted text around the caret (UTF-16 code units before the caret and after it).</summary>
    internal void DeleteSurrounding(int before, int after)
    {
        EndComposition();
        if (_host.ActiveClient is not { } window)
        {
            return;
        }

        for (int i = 0; i < before; i++)
        {
            SendKey(window, 0x08);
        }

        for (int i = 0; i < after; i++)
        {
            SendKey(window, 0x2E);
        }
    }

    /// <summary>A key press and release (a virtual key) for a window.</summary>
    internal static void SendKey(IPlatformWindowClient window, int virtualKey, KeyModifiers modifiers = KeyModifiers.None)
    {
        int time = Environment.TickCount;
        window.OnKey(new KeyEvent(true, virtualKey, 0, false, modifiers, time));
        window.OnKey(new KeyEvent(false, virtualKey, 0, false, modifiers, time));
    }
}

/// <summary>What <see cref="AndroidIme"/> needs of the platform (UI thread).</summary>
internal interface IAndroidImeHost
{
    /// <summary>Gets the client of the window that has the keyboard focus, if any.</summary>
    IPlatformWindowClient? ActiveClient { get; }

    /// <summary>Sends the editor's state to the input connection (main thread).</summary>
    void SendEditorState(EditorState state);
}

/// <summary>
/// The focused editor as the input method sees it: whether its text is shown (<paramref name="Exposed"/>), the text and
/// the selection (UTF-16 offsets), the last input connection edit applied (<paramref name="Seq"/>), and whether a
/// composition is shown (<paramref name="Composing"/>).
/// </summary>
internal readonly record struct EditorState(bool Exposed, string Text, int SelectionStart, int SelectionEnd, int Seq, bool Composing = false);
