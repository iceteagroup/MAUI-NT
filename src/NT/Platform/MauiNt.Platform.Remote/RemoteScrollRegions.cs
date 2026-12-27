// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using MauiNt.Platform.Web;

namespace MauiNt.Platform.Remote;

/// <summary>
/// The scroll regions of the remote backend's windows (docs/REMOTE.md, "Local scrolling"): what the toolkit says scrolls
/// in a window (<see cref="IPageToolkit.CollectScrollAreas"/>: pages, panels, lists, editors, carousels, all by pixels), in device pixels,
/// for the page to scroll ahead of the server under the wheel and a finger.
/// </summary>
internal static class RemoteScrollRegions
{
    /// <summary>The logical units a wheel notch scrolls (the hosts' wheel).</summary>
    internal const double WheelStep = 48;

    /// <summary>The regions of a window as it was just drawn, for a surface of this size (UI thread); null on another thread.</summary>
    internal static RemoteFrames.ScrollRegion[]? Collect(RemoteWindow window, int width, int height)
    {
        if (window.IsDisposed || Remote.Toolkit is not { } toolkit)
        {
            return null;
        }

        double scale = window.Scale > 0 ? window.Scale : 1;
        var areas = new List<PageScrollArea>();
        try
        {
            toolkit.CollectScrollAreas(window.Client, new SizeF((float)(width / scale), (float)(height / scale)), areas);
        }
        catch (Exception e) when (Remote.ReportUnhandled(e))
        {
            return null;
        }

        return [.. areas.Select(area => Region(area, scale))];
    }

    private static RemoteFrames.ScrollRegion Region(PageScrollArea area, double scale)
    {
        // A pan or the wheel at the end of one goes on to the one around it.
        RemoteFrames.RegionFlags flags = RemoteFrames.RegionFlags.ChainsHorizontally | RemoteFrames.RegionFlags.ChainsVertically
            | (area.Max.Width > 0 ? RemoteFrames.RegionFlags.Horizontal : 0)
            | (area.Max.Height > 0 ? RemoteFrames.RegionFlags.Vertical : 0)
            | (area.TurnsWheel ? RemoteFrames.RegionFlags.TurnsWheel : 0)
            | (area.Snap > 0 ? RemoteFrames.RegionFlags.Pages : 0);
        return new RemoteFrames.ScrollRegion(
            area.Id,
            Rectangle.FromLTRB(Pixels(area.Bounds.Left), Pixels(area.Bounds.Top), Pixels(area.Bounds.Right), Pixels(area.Bounds.Bottom)),
            new Point(Pixels(area.Position.X), Pixels(area.Position.Y)),
            new Point(Pixels(area.Max.Width), Pixels(area.Max.Height)),
            flags)
        {
            Wheel = area.Max.Height > 0 ? (float)(WheelStep * scale) : 0,
            WheelX = area.Max.Width > 0 ? (float)(WheelStep * scale) : 0,
            Line = (float)(area.Snap * scale),
            Fixed = [.. area.Indicators.Select(Outward)],
            Bars = [.. area.Bars.Select(b => new RemoteFrames.ScrollBarPart(b.Vertical, Outward(b.Track), Outward(b.Thumb)))],
            Opaque = [.. area.Others.Select(Outward)],
        };

        Rectangle Outward(RectangleF r) => Rectangle.FromLTRB(
            (int)Math.Floor(r.Left * scale), (int)Math.Floor(r.Top * scale), (int)Math.Ceiling(r.Right * scale), (int)Math.Ceiling(r.Bottom * scale));

        int Pixels(float logical) => (int)Math.Round(logical * scale);
    }
}
