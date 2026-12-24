// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform.X11;

/// <summary>The fingers on a window (pure logic): which is the primary one, and the window it moves by its custom chrome.</summary>
internal sealed class X11Touch
{
    // The smallest window a finger resizes to (device pixels).
    private const int MinimumSize = 64;

    private readonly HashSet<int> _down = new();
    private int? _primary;
    private PlatformHitTest _chrome = PlatformHitTest.Client;
    private double _startX;
    private double _startY;
    private PixelRect _start;

    /// <summary>Gets whether the primary finger went down on the window's custom chrome.</summary>
    internal bool IsOnChrome => _chrome != PlatformHitTest.Client;

    /// <summary>A finger went down: it is the primary one when no other is down.</summary>
    internal void Begin(int id)
    {
        if (_down.Count == 0)
        {
            _primary = id;
            _chrome = PlatformHitTest.Client;
        }

        _down.Add(id);
    }

    internal bool IsPrimary(int id) => _primary == id;

    /// <summary>Forgets a finger that was lifted.</summary>
    internal void End(int id, TouchEventKind kind)
    {
        if (kind != TouchEventKind.Up)
        {
            return;
        }

        _down.Remove(id);
        if (_primary == id)
        {
            _primary = null;
            _chrome = PlatformHitTest.Client;
        }
    }

    /// <summary>The primary finger went down on the caption or a border of the window at <paramref name="frame"/> (root coordinates).</summary>
    internal void StartChrome(PlatformHitTest hit, double rootX, double rootY, PixelRect frame)
    {
        _chrome = hit;
        _startX = rootX;
        _startY = rootY;
        _start = frame;
    }

    /// <summary>Where the window is now that the finger is at a point of the screen.</summary>
    internal PixelRect Frame(double rootX, double rootY)
    {
        int dx = (int)Math.Round(rootX - _startX), dy = (int)Math.Round(rootY - _startY);
        if (_chrome == PlatformHitTest.Caption)
        {
            return new PixelRect(_start.X + dx, _start.Y + dy, _start.Width, _start.Height);
        }

        int left = _start.X, top = _start.Y, right = _start.X + _start.Width, bottom = _start.Y + _start.Height;
        if (_chrome is PlatformHitTest.Left or PlatformHitTest.TopLeft or PlatformHitTest.BottomLeft)
        {
            left = Math.Min(left + dx, right - MinimumSize);
        }

        if (_chrome is PlatformHitTest.Top or PlatformHitTest.TopLeft or PlatformHitTest.TopRight)
        {
            top = Math.Min(top + dy, bottom - MinimumSize);
        }

        if (_chrome is PlatformHitTest.Right or PlatformHitTest.TopRight or PlatformHitTest.BottomRight)
        {
            right = Math.Max(right + dx, left + MinimumSize);
        }

        if (_chrome is PlatformHitTest.Bottom or PlatformHitTest.BottomLeft or PlatformHitTest.BottomRight)
        {
            bottom = Math.Max(bottom + dy, top + MinimumSize);
        }

        return new PixelRect(left, top, right - left, bottom - top);
    }
}
