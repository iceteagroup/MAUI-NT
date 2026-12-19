// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Drawing;

using MauiNt.Platform.Web;

namespace MauiNt.Platform.Remote;

/// <summary>
/// The soft keyboard of phones and tablets in the page (docs/REMOTE.md, "Input"), through the toolkit
/// (<see cref="Remote.Toolkit"/>): shown for the focused element that takes text, hidden otherwise. A mobile browser
/// opens the keyboard only for a focus made inside the user's gesture: when a finger goes down the backend tells the page
/// whether what is under it takes text, and each window tells the page where its elements that take text are, so the
/// page decides on the lift itself. When the visible part of the page gets smaller the focused element is brought into view.
/// </summary>
internal static class RemoteTextInput
{
    private static IPageToolkit? s_registered;
    private static double s_pageHeight;

    /// <summary>Where a window's elements that take text are: x, y, width, height each (CSS pixels of its canvas), and inputmode, enterkeyhint each.</summary>
    internal readonly record struct TextAreas(int[] Rects, string[] Modes)
    {
        internal static readonly TextAreas None = new([], []);

        internal bool SameAs(TextAreas other) => Rects.AsSpan().SequenceEqual(other.Rects) && Modes.AsSpan().SequenceEqual(other.Modes);
    }

    /// <summary>Follows the toolkit's focus (UI thread, once).</summary>
    internal static void Register()
    {
        IPageToolkit? toolkit = Remote.Toolkit;
        if (toolkit is null || ReferenceEquals(toolkit, s_registered))
        {
            return;
        }

        s_registered = toolkit;
        toolkit.FocusChanged += OnFocusChanged;
    }

    private static void OnFocusChanged()
    {
        if (RemoteInterop.Remote is null || Remote.Toolkit is not { } toolkit)
        {
            return;
        }

        PageKeyboard? kind = toolkit.FocusedKeyboard;
        if (RemotePlatform.TraceEnabled)
        {
            RemotePlatform.Trace($"keyboard focus: {(kind is { } k ? k.Mode : "no keyboard")}");
        }

        RemoteInterop.SetKeyboard(kind is not null, kind?.Mode ?? string.Empty, kind?.Hint ?? string.Empty, kind?.Capitalize ?? string.Empty, RemoteTouchInput.TouchUps);
    }

    /// <summary>Tells the page, for each window whose list changed, where its elements that take text are (UI thread, at a frame's commit).</summary>
    internal static void UpdateTextAreas(RemotePlatform platform)
    {
        if (!platform.IsUiThread || Remote.Toolkit is not { } toolkit)
        {
            return;
        }

        var found = new List<PageTextArea>();
        foreach (RemoteWindow window in platform.Windows)
        {
            if (window.IsDisposed)
            {
                continue;
            }

            TextAreas areas = TextAreas.None;
            if (window.IsVisible && window.IsEnabled)
            {
                double scale = window.Scale > 0 ? window.Scale : 1;
                double css = platform.Scale > 0 ? scale / platform.Scale : 1;
                found.Clear();
                try
                {
                    toolkit.CollectTextAreas(window.Client, new SizeF((float)(window.ClientSize.Width / scale), (float)(window.ClientSize.Height / scale)), found);
                }
                catch (Exception e) when (Remote.ReportUnhandled(e))
                {
                }

                if (found.Count > 0)
                {
                    var rects = new List<int>();
                    var modes = new List<string>();
                    foreach (PageTextArea area in found)
                    {
                        RectangleF b = area.Bounds;
                        if (b.Width < 1 || b.Height < 1)
                        {
                            continue;
                        }

                        int left = (int)Math.Floor(b.Left * css), top = (int)Math.Floor(b.Top * css);
                        rects.AddRange([left, top, (int)Math.Ceiling(b.Right * css) - left, (int)Math.Ceiling(b.Bottom * css) - top]);
                        modes.AddRange([area.Keyboard.Mode, area.Keyboard.Hint]);
                    }

                    areas = rects.Count == 0 ? TextAreas.None : new TextAreas([.. rects], [.. modes]);
                }
            }

            if (!areas.SameAs(window.TextAreas))
            {
                window.TextAreas = areas;
                RemoteInterop.SetTextAreas(window.Id, areas.Rects, areas.Modes);
            }
        }
    }

    /// <summary>Tells the page what the finger now down (pointer id) is on: something that takes text (its keyboard), or not (null).</summary>
    internal static void SetTouchTarget(int id, PageKeyboard? kind) =>
        RemoteInterop.SetTouchTarget(id, kind is not null, kind?.Mode ?? string.Empty, kind?.Hint ?? string.Empty);

    /// <summary>The page's visible height changed (CSS pixels): when it got smaller the focused element is brought into view.</summary>
    internal static void PageHeightChanged(double height)
    {
        double previous = s_pageHeight;
        s_pageHeight = height;
        if (previous > 0 && height < previous && Remote.Toolkit is { FocusedKeyboard: not null } toolkit)
        {
            toolkit.BringFocusedIntoView();
        }
    }
}
