// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using static MauiNt.Platform.Web.WebKitGtk.WebKitApi;

namespace MauiNt.Platform.Web.WebKitGtk;

/// <summary>
/// The page's input method: a <c>WebKitInputMethodContext</c> that MAUI NT's window feeds. WebKit's own context asks GTK's
/// input method modules, which never see a key here (the view is in an offscreen window, and the window the user types
/// into is the toolkit's): the toolkit's window has the input method, and its composition is handed on. The other way,
/// WebKit tells where the caret is (the candidate window goes there) and when the page ended the composition.
/// Used on the GTK thread.
/// </summary>
internal sealed unsafe class WebKitGtkInputMethod
{
    // WebKitInputMethodContextClass, a public structure: GObjectClass (136 bytes), five signal slots, then these.
    private const int SetEnablePreeditSlot = 176;
    private const int GetPreeditSlot = 184;
    private const int FilterKeyEventSlot = 192;
    private const int NotifyFocusInSlot = 200;
    private const int NotifyFocusOutSlot = 208;
    private const int NotifyCursorAreaSlot = 216;
    private const int NotifySurroundingSlot = 224;
    private const int ResetSlot = 232;

    private static readonly Dictionary<nint, WebKitGtkInputMethod> s_contexts = new();
    private static nuint s_type;
    private static uint s_started;
    private static uint s_changed;
    private static uint s_finished;
    private static uint s_committed;

    private readonly nint _context;
    private readonly Action<int, int, int, int> _caretMoved;
    private readonly Action _reset;
    private string _text = "";
    private int _caret;

    internal WebKitGtkInputMethod(nint webView, Action<int, int, int, int> caretMoved, Action reset)
    {
        _caretMoved = caretMoved;
        _reset = reset;
        _context = g_object_new_with_properties(ContextType(), 0, null, null);
        s_contexts[_context] = this;
        webkit_web_view_set_input_method_context(webView, _context);
    }

    /// <summary>Shows the input method's text at the caret, underlined; empty text ends the composition without text.</summary>
    internal void SetComposition(string text, int caret)
    {
        if (text.Length == 0)
        {
            if (_text.Length > 0)
            {
                _text = "";
                Emit(s_finished, null);
            }

            return;
        }

        if (_text.Length == 0)
        {
            Emit(s_started, null);
        }

        _text = text;
        _caret = Math.Clamp(caret, 0, text.Length);
        Emit(s_changed, null);
    }

    /// <summary>Enters the text the input method composed (the page's <c>compositionend</c>).</summary>
    internal void Commit(string text)
    {
        _text = "";
        Emit(s_committed, text);
    }

    internal void Dispose()
    {
        s_contexts.Remove(_context);
        g_object_unref(_context);
    }

    private static nuint ContextType()
    {
        if (s_type == 0)
        {
            nuint parent = webkit_input_method_context_get_type();
            GTypeQuery size;
            g_type_query(parent, &size);
            fixed (byte* name = Utf8("MauiNtInputMethodContext"))
            {
                s_type = g_type_register_static_simple(parent, name, size.ClassSize, (nint)(delegate* unmanaged<nint, nint, void>)&InitClass, size.InstanceSize, 0, 0);
            }

            s_started = Signal("preedit-started", parent);
            s_changed = Signal("preedit-changed", parent);
            s_finished = Signal("preedit-finished", parent);
            s_committed = Signal("committed", parent);
        }

        return s_type;
    }

    private static uint Signal(string signal, nuint type)
    {
        fixed (byte* name = Utf8(signal))
        {
            return g_signal_lookup(name, type);
        }
    }

    // g_signal_emit is variadic: g_signal_emitv takes the instance and the parameter as values.
    private void Emit(uint signal, string? text)
    {
        GValue* values = stackalloc GValue[2];
        values[0] = default;
        values[1] = default;
        g_value_init(&values[0], s_type);
        g_value_set_object(&values[0], _context);
        if (text is not null)
        {
            g_value_init(&values[1], 16 << 2); // G_TYPE_STRING
            fixed (byte* t = Utf8(text))
            {
                g_value_set_string(&values[1], t);
            }
        }

        g_signal_emitv(values, signal, 0, null);
        g_value_unset(&values[0]);
        if (text is not null)
        {
            g_value_unset(&values[1]);
        }
    }

    [UnmanagedCallersOnly]
    private static void InitClass(nint type, nint data)
    {
        *(nint*)(type + SetEnablePreeditSlot) = (nint)(delegate* unmanaged<nint, int, void>)&SetEnablePreedit;
        *(nint*)(type + GetPreeditSlot) = (nint)(delegate* unmanaged<nint, nint*, nint*, uint*, void>)&GetPreedit;
        *(nint*)(type + FilterKeyEventSlot) = (nint)(delegate* unmanaged<nint, nint, int>)&FilterKeyEvent;
        *(nint*)(type + NotifyFocusInSlot) = (nint)(delegate* unmanaged<nint, void>)&NotifyFocus;
        *(nint*)(type + NotifyFocusOutSlot) = (nint)(delegate* unmanaged<nint, void>)&NotifyFocus;
        *(nint*)(type + NotifyCursorAreaSlot) = (nint)(delegate* unmanaged<nint, int, int, int, int, void>)&NotifyCursorArea;
        *(nint*)(type + NotifySurroundingSlot) = (nint)(delegate* unmanaged<nint, nint, uint, uint, uint, void>)&NotifySurrounding;
        *(nint*)(type + ResetSlot) = (nint)(delegate* unmanaged<nint, void>)&Reset;
    }

    [UnmanagedCallersOnly]
    private static void SetEnablePreedit(nint context, int enabled)
    {
    }

    // WebKit frees the text; without underlines it underlines all of it.
    [UnmanagedCallersOnly]
    private static void GetPreedit(nint context, nint* text, nint* underlines, uint* cursorOffset)
    {
        s_contexts.TryGetValue(context, out WebKitGtkInputMethod? self);
        if (text != null)
        {
            fixed (byte* t = Utf8(self?._text ?? ""))
            {
                *text = g_strdup(t);
            }
        }

        if (underlines != null)
        {
            *underlines = 0;
        }

        if (cursorOffset != null)
        {
            *cursorOffset = (uint)(self?._caret ?? 0);
        }
    }

    // The keys that reach the view are those the input method left.
    [UnmanagedCallersOnly]
    private static int FilterKeyEvent(nint context, nint keyEvent) => 0;

    [UnmanagedCallersOnly]
    private static void NotifyFocus(nint context)
    {
    }

    [UnmanagedCallersOnly]
    private static void NotifyCursorArea(nint context, int x, int y, int width, int height)
    {
        if (s_contexts.TryGetValue(context, out WebKitGtkInputMethod? self))
        {
            self._caretMoved(x, y, width, height);
        }
    }

    [UnmanagedCallersOnly]
    private static void NotifySurrounding(nint context, nint text, uint length, uint cursor, uint selection)
    {
    }

    [UnmanagedCallersOnly]
    private static void Reset(nint context)
    {
        if (s_contexts.TryGetValue(context, out WebKitGtkInputMethod? self))
        {
            self._text = "";
            self._reset();
        }
    }
}
