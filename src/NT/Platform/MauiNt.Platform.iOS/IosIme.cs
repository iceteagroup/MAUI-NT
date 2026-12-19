// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform.iOS;

/// <summary>
/// The keyboard's text on the UI thread, as the toolkit compositions (<see cref="IPlatformWindowClient.OnComposition"/>):
/// marked text (<c>setMarkedText:selectedRange:</c>: kana or pinyin before conversion, a dead key's accent) is a
/// composition, shown underlined in place in text boxes with the toolkit's <c>TextInputStart</c>/<c>TextInputUpdate</c>
/// events; <c>unmarkText</c> commits it as it is, <c>insertText:</c> commits its result (<c>TextInput</c>), or is typed
/// text when nothing is marked. New lines are the Enter key.
/// </summary>
internal sealed class IosIme
{
    private readonly IosPlatform _platform;
    private string _composing = string.Empty;
    private IosWindow? _window;

    internal IosIme(IosPlatform platform) => _platform = platform;

    /// <summary>Gets whether a composition is shown.</summary>
    internal bool IsComposing => _window is not null;

    /// <summary>Starts following the toolkit (UI thread, once the toolkit runs).</summary>
    internal void Initialize()
    {
    }

    /// <summary>The input method set the composing (marked) text, with the caret in it (-1: at its end).</summary>
    internal void Compose(string text, int caret = -1)
    {
        if (_window is null)
        {
            if (text.Length == 0 || _platform.ActiveWindow is not { } window)
            {
                return;
            }

            _window = window;
            _window.Client.OnComposition(CompositionEvent.Start());
        }

        // A new line in composing text ends the composition at it (Enter), the rest starts a new one.
        if (text.Contains('\n', StringComparison.Ordinal))
        {
            Commit(text);
            return;
        }

        _composing = text;
        _window.Client.OnComposition(CompositionEvent.Update(text, caret));
    }

    /// <summary>The input method committed text: the composition's result, or typed text.</summary>
    internal void Commit(string text)
    {
        IosWindow? window = _window ?? _platform.ActiveWindow;
        bool composing = _window is not null;
        _window = null;
        _composing = string.Empty;
        if (window is null)
        {
            return;
        }

        // A new line is the Enter key; the rest is text.
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                IosPlatform.SendKey(window, 0x0D);
            }

            if (i == 0 && composing)
            {
                window.Client.OnComposition(CompositionEvent.Commit(lines[0]));
            }
            else if (lines[i].Length > 0)
            {
                window.Client.OnTextInput(lines[i]);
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

    /// <summary>The input method deleted text around the caret.</summary>
    internal void DeleteSurrounding(int before, int after)
    {
        EndComposition();
        if (_platform.ActiveWindow is not { } window)
        {
            return;
        }

        for (int i = 0; i < before; i++)
        {
            IosPlatform.SendKey(window, 0x08);
        }

        for (int i = 0; i < after; i++)
        {
            IosPlatform.SendKey(window, 0x2E);
        }
    }
}
