// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using MauiNt.Platform.Windowing;
using static MauiNt.Platform.Web.WebKitGtk.WebKitApi;

namespace MauiNt.Platform.Web.WebKitGtk;

/// <summary>
/// One drag over a page. The toolkit's window is the system's drop target, so the drag is replayed to the offscreen view as
/// GDK drag events, as its pointer input is: WebKit then runs the page's <c>dragenter</c>, <c>dragover</c> and <c>drop</c>
/// (trusted events, with files the page can read) and its own drops into text fields. GDK creates drag contexts only for
/// the system's drags, so this one is a type of its own, whose answers (the action the page chose) come here instead
/// of going to another application. Used on the GTK thread.
/// </summary>
internal sealed unsafe class WebKitGtkDrop
{
    // GdkDragContextClass and GdkDragContext: private structures that GTK 3's ABI keeps. Their sizes are checked before
    // they are used; a GDK where they differ has no drops into pages.
    private const uint ClassSize = 296;
    private const uint InstanceSize = 112;
    private const int GetSelectionSlot = 144;
    private const int DragStatusSlot = 160;
    private const int DropReplySlot = 184;
    private const int DropFinishSlot = 192;
    private const int DisplayField = 32;
    private const int TargetsField = 72;
    private const int ActionsField = 80;
    private const int SuggestedActionField = 84;
    private const int ActionField = 88;

    private const string TextTarget = "text/plain;charset=utf-8";
    private const string HtmlTarget = "text/html";
    private const string UriListTarget = "text/uri-list";
    private const string UrlTarget = "_NETSCAPE_URL";

    private static readonly Dictionary<nint, WebKitGtkDrop> s_drops = new();
    private static nuint s_type;
    private static bool s_unsupported;
    private static nint s_owner;
    private static nint s_selection;
    private static WebKitGtkDrop? s_current;

    private readonly Dictionary<string, byte[]> _data = new();
    private readonly Action<PlatformDragEffects> _answer;
    private readonly nint _context;

    private WebKitGtkDrop(PlatformWebDragData data, PlatformDragEffects allowed, Action<PlatformDragEffects> answer)
    {
        _answer = answer;
        HasHtml = data.Html is not null;
        if (data.Files.Count > 0 || data.Uris.Count > 0)
        {
            var list = new StringBuilder();
            foreach (string file in data.Files)
            {
                list.Append(new Uri(file).AbsoluteUri).Append("\r\n");
            }

            foreach (string uri in data.Uris)
            {
                list.Append(uri).Append("\r\n");
            }

            _data[UriListTarget] = Encoding.UTF8.GetBytes(list.ToString());
            if (data.Files.Count == 0)
            {
                _data[UrlTarget] = Encoding.UTF8.GetBytes(data.Uris[0] + "\n" + (data.Text ?? data.Uris[0]));
            }
        }

        if (data.Text is not null)
        {
            _data[TextTarget] = Encoding.UTF8.GetBytes(data.Text);
        }

        if (data.Html is not null)
        {
            _data[HtmlTarget] = Encoding.UTF8.GetBytes(data.Html);
        }

        _context = g_object_new_with_properties(s_type, 0, null, null);
        s_drops[_context] = this;
        *(nint*)(_context + DisplayField) = gdk_display_get_default();
        nint targets = 0;
        foreach (string target in _data.Keys)
        {
            targets = g_list_append(targets, Atom(target));
        }

        *(nint*)(_context + TargetsField) = targets;
        *(int*)(_context + ActionsField) = ToGdk(allowed);
        *(int*)(_context + SuggestedActionField) = (allowed & PlatformDragEffects.Copy) != 0 ? 2 : (allowed & PlatformDragEffects.Move) != 0 ? 4 : 8;
    }

    /// <summary>Gets whether the drag holds HTML (a system that reads the data at the drop tells it only then).</summary>
    internal bool HasHtml { get; }

    /// <summary>Starts a drag, or null when this GDK cannot replay one or the data has nothing a page takes.</summary>
    /// <param name="data">What is dragged.</param>
    /// <param name="allowed">The effects its source allows.</param>
    /// <param name="answer">Gets the effect the page chose, after each move.</param>
    internal static WebKitGtkDrop? Create(PlatformWebDragData data, PlatformDragEffects allowed, Action<PlatformDragEffects> answer) =>
        !data.IsEmpty && EnsureType() ? new WebKitGtkDrop(data, allowed, answer) : null;

    /// <summary>Moves the drag over the window's point (device pixels), drops it there or takes it away.</summary>
    internal void Send(int type, nint window, double x, double y)
    {
        s_current = this;

        // GdkEventDND: context 24, time 32, x_root 36, y_root 38 (the offscreen window is at 0,0).
        nint ev = gdk_event_new(type);
        *(nint*)(ev + 8) = g_object_ref(window);
        *(sbyte*)(ev + 16) = 1;
        *(nint*)(ev + 24) = g_object_ref(_context);
        *(uint*)(ev + 32) = (uint)Environment.TickCount;
        *(short*)(ev + 36) = (short)Math.Clamp(Math.Round(x), short.MinValue, short.MaxValue);
        *(short*)(ev + 38) = (short)Math.Clamp(Math.Round(y), short.MinValue, short.MaxValue);
        gdk_event_set_device(ev, gdk_seat_get_pointer(gdk_display_get_default_seat(gdk_display_get_default())));
        gtk_main_do_event(ev);
        gdk_event_free(ev);
    }

    internal void Release()
    {
        s_drops.Remove(_context);
        g_object_unref(_context);
    }

    private static int ToGdk(PlatformDragEffects effects) =>
        ((effects & PlatformDragEffects.Copy) != 0 ? 2 : 0) | ((effects & PlatformDragEffects.Move) != 0 ? 4 : 0) | ((effects & PlatformDragEffects.Link) != 0 ? 8 : 0);

    private static nint Atom(string name)
    {
        fixed (byte* n = Utf8(name))
        {
            return gdk_atom_intern(n, 0);
        }
    }

    private static bool EnsureType()
    {
        if (s_type != 0 || s_unsupported)
        {
            return s_type != 0;
        }

        nuint parent = gdk_drag_context_get_type();
        GTypeQuery size;
        g_type_query(parent, &size);
        if (size.ClassSize != ClassSize || size.InstanceSize != InstanceSize || !OwnSelection())
        {
            s_unsupported = true;
            return false;
        }

        fixed (byte* name = Utf8("MauiNtDragContext"))
        {
            s_type = g_type_register_static_simple(parent, name, ClassSize, (nint)(delegate* unmanaged<nint, nint, void>)&InitClass, InstanceSize, 0, 0);
        }

        return s_type != 0;
    }

    // WebKit reads the data as a selection. An owner in this process answers it directly. The selection has a name of its
    // own, so that it takes XdndSelection from no other application's drag; GDK's Wayland backend knows only the standard
    // names, and there this one stays inside the process.
    private static bool OwnSelection()
    {
        s_owner = gtk_invisible_new();
        gtk_widget_realize(s_owner);
        s_selection = Atom("MAUINT_PAGE_DND");
        if (gtk_selection_owner_set(s_owner, s_selection, 0) == 0)
        {
            s_selection = Atom("XdndSelection");
            if (gtk_selection_owner_set(s_owner, s_selection, 0) == 0)
            {
                return false;
            }
        }

        foreach (string target in new[] { TextTarget, HtmlTarget, UriListTarget, UrlTarget })
        {
            gtk_selection_add_target(s_owner, s_selection, Atom(target), 0);
        }

        fixed (byte* name = Utf8("selection-get"))
        {
            g_signal_connect_data(s_owner, name, (nint)(delegate* unmanaged<nint, nint, uint, uint, nint, void>)&OnSelectionGet, 0, 0, 0);
        }

        return true;
    }

    [UnmanagedCallersOnly]
    private static void OnSelectionGet(nint widget, nint selection, uint info, uint time, nint data)
    {
        nint target = gtk_selection_data_get_target(selection);
        foreach (KeyValuePair<string, byte[]> entry in s_current?._data ?? [])
        {
            if (Atom(entry.Key) == target)
            {
                fixed (byte* bytes = entry.Value)
                {
                    byte empty = 0;
                    gtk_selection_data_set(selection, target, 8, bytes == null ? &empty : bytes, entry.Value.Length);
                }

                return;
            }
        }
    }

    [UnmanagedCallersOnly]
    private static void InitClass(nint type, nint data)
    {
        *(nint*)(type + GetSelectionSlot) = (nint)(delegate* unmanaged<nint, nint>)&GetSelection;
        *(nint*)(type + DragStatusSlot) = (nint)(delegate* unmanaged<nint, int, uint, void>)&DragStatus;
        *(nint*)(type + DropReplySlot) = (nint)(delegate* unmanaged<nint, int, uint, void>)&DropReply;
        *(nint*)(type + DropFinishSlot) = (nint)(delegate* unmanaged<nint, int, uint, void>)&DropReply;
    }

    [UnmanagedCallersOnly]
    private static nint GetSelection(nint context) => s_selection;

    [UnmanagedCallersOnly]
    private static void DragStatus(nint context, int action, uint time)
    {
        *(int*)(context + ActionField) = action;
        if (s_drops.TryGetValue(context, out WebKitGtkDrop? drop))
        {
            drop._answer(action switch
            {
                2 => PlatformDragEffects.Copy,
                4 => PlatformDragEffects.Move,
                8 => PlatformDragEffects.Link,
                _ => PlatformDragEffects.None,
            });
        }
    }

    [UnmanagedCallersOnly]
    private static void DropReply(nint context, int accepted, uint time)
    {
    }
}
