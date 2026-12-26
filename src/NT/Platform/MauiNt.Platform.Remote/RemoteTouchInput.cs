// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using MauiNt.Platform.Windowing;

using MauiNt.Platform.Web;

namespace MauiNt.Platform.Remote;

/// <summary>
/// Touch screens in the page (pointer events of type "touch"), for any toolkit: the first finger is the mouse, except
/// that a finger that moves past the touch slop soon after it went down pans what is under it, and the page's fling after
/// the lift continues the pan. What scrolls there (<see cref="IPageToolkit.FindPan"/>) is panned by the rules the page
/// predicts with (docs/REMOTE.md, "Local scrolling"): from where the finger passed the slop, locked to an axis by a clear
/// first direction, by whole device pixels. Elsewhere (a map) the pan is wheel steps. A finger held still is
/// the mouse (press, drag a slider, select text). The soft keyboard is armed for a finger on something that takes text
/// (<see cref="RemoteTextInput.SetTouchTarget"/>).
/// </summary>
internal sealed class RemoteTouchInput
{
    private const double Slop = 8; // CSS pixels, both axes added
    private const int HoldMs = 150;
    private const int LongPressMs = 450; // over something that scrolls (maui-nt-remote.js: LONG_PRESS_MS)
    private const double WheelNotch = 48; // logical units per wheel step (the hosts' wheel)

    private readonly RemotePlatform _platform;
    private int _finger = -1;
    private double _downX, _downY, _lastX, _lastY;
    private int _downTime;
    private Mode _mode;
    private readonly HashSet<int> _flinging = [];
    private IPagePan? _pan; // what the finger pans, of a window of this scale; null: wheel steps
    private double _panScale;
    private bool _panX, _panY; // the axes of the pan
    private double _restX, _restY; // device pixels not scrolled yet

    private enum Mode { Undecided, Mouse, Pan }

    internal RemoteTouchInput(RemotePlatform platform) => _platform = platform;

    /// <summary>Gets the touch ups (lifts and cancels of every finger) applied so far (the page compares the keyboard calls with its own count).</summary>
    internal static int TouchUps { get; private set; }

    /// <summary>Gets whether a fling is running.</summary>
    internal bool IsFlinging => _flinging.Count > 0;

    private int _second = -1;
    private RemoteWindow? _secondWindow;

    private void SendSecond(TouchEventKind kind, double x, double y, int time)
    {
        if (_secondWindow is { } window)
        {
            window.Client.OnTouch(new TouchEvent(kind, _second, x - window.ScreenPosition.X, y - window.ScreenPosition.Y, Primary: false, time));
        }

        if (kind is TouchEventKind.Up or TouchEventKind.Cancel)
        {
            _second = -1;
            _secondWindow = null;
        }
    }

    /// <summary>A finger event of the page: kind 1 down, 0 move, 2 up, 3 cancel; device pixels of the page; the event's time (ms).</summary>
    internal void OnTouch(int kind, int id, double x, double y, bool primary, int time)
    {
        if (kind is 2 or 3)
        {
            TouchUps++;
        }

        if (kind == 1)
        {
            _flinging.Clear();
            if (_finger >= 0)
            {
                // A second finger, for pinches: it goes to the window as a finger, and the first one is the mouse where it
                // went down, unless it pans.
                if (_second < 0 && _mode is (Mode.Undecided or Mode.Mouse) && _platform.WindowAt(_downX, _downY) is { } touched)
                {
                    if (_mode == Mode.Undecided)
                    {
                        Press();
                    }

                    _second = id;
                    _secondWindow = touched;
                    SendSecond(TouchEventKind.Down, x, y, time);
                }

                return;
            }

            _finger = id;
            _downX = _lastX = x;
            _downY = _lastY = y;
            _downTime = time;
            _mode = Mode.Undecided;
            _pan = null;
            _restX = _restY = 0;
            PageKeyboard? keyboard = null;
            if (_platform.WindowAt(x, y) is { } window && Remote.Toolkit is { } toolkit)
            {
                double scale = window.Scale > 0 ? window.Scale : 1;
                var point = new System.Drawing.PointF((float)((x - window.ScreenPosition.X) / scale), (float)((y - window.ScreenPosition.Y) / scale));
                try
                {
                    keyboard = toolkit.EditableAt(window.Client, point);
                    _pan = window.IsEnabled ? toolkit.FindPan(window.Client, point) : null;
                    _panScale = scale;
                }
                catch (Exception e) when (Remote.ReportUnhandled(e))
                {
                }
            }

            RemoteTextInput.SetTouchTarget(id, keyboard);
            return;
        }

        if (id == _second)
        {
            SendSecond(kind switch { 0 => TouchEventKind.Move, 2 => TouchEventKind.Up, _ => TouchEventKind.Cancel }, x, y, time);
            return;
        }

        if (id != _finger)
        {
            return;
        }

        double slop = Slop * (_platform.Scale > 0 ? _platform.Scale : 1);
        switch (kind)
        {
            case 0:
                if (_mode == Mode.Undecided)
                {
                    int held = unchecked(time - _downTime);
                    double wayX = Math.Abs(x - _downX), wayY = Math.Abs(y - _downY);
                    if (wayX + wayY <= slop)
                    {
                        if (held >= (_pan is null ? HoldMs : LongPressMs))
                        {
                            Press();
                        }

                        return;
                    }

                    // A clear first direction locks the pan to that axis. Across what scrolls, a finger held a moment drags
                    // (a row that swipes).
                    _panX = !(wayY >= 2 * wayX);
                    _panY = !(wayX >= 2 * wayY) || !_panX;
                    bool scrolls = _pan is not null && ((_panX && _pan.Scrolls(vertical: false)) || (_panY && _pan.Scrolls(vertical: true)));
                    if (held < (scrolls ? LongPressMs : HoldMs))
                    {
                        _mode = Mode.Pan;
                        if (_pan is not null)
                        {
                            // The pan starts here.
                            _lastX = x;
                            _lastY = y;
                        }
                    }
                    else
                    {
                        Press();
                    }
                }

                if (_mode == Mode.Pan)
                {
                    Pan(x - _lastX, y - _lastY, x, y);
                }
                else
                {
                    _platform.OnTouchPointer(0, x, y, 0, time, 0);
                }

                _lastX = x;
                _lastY = y;
                break;
            default:
                if (_mode == Mode.Undecided && kind == 2)
                {
                    Press();
                }

                if (_mode == Mode.Mouse)
                {
                    _platform.OnTouchPointer(kind == 2 ? 2 : 3, x, y, 0, time, 0);
                }
                else if (_mode == Mode.Pan)
                {
                    _flinging.Add(id);
                }

                _pan?.Release();
                _platform.TouchLeave();
                _finger = -1;
                break;
        }

        void Press()
        {
            _mode = Mode.Mouse;
            _platform.OnTouchPointer(0, _downX, _downY, 0, _downTime, 0);
            _platform.OnTouchPointer(1, _downX, _downY, 0, _downTime, 0);
            _lastX = _downX;
            _lastY = _downY;
        }
    }

    /// <summary>A step of the page's fling, (dx, dy) device pixels of the page in the finger's direction.</summary>
    internal void OnFlingStep(int pointer, double dx, double dy)
    {
        if (_flinging.Contains(pointer))
        {
            Pan(dx, dy, _lastX, _lastY);
        }
    }

    // The finger moved: what is under it follows by whole device pixels, the rest kept; where the toolkit does not say what
    // scrolls, wheel steps on the window under the finger.
    private void Pan(double dx, double dy, double x, double y)
    {
        if (_pan is { } pan)
        {
            if (RemotePlatform.TraceEnabled)
            {
                RemotePlatform.Trace($"touch pan {dx:0.#},{dy:0.#}");
            }

            Axis(vertical: false, _panX ? dx : 0, ref _restX);
            Axis(vertical: true, _panY ? dy : 0, ref _restY);
            return;

            void Axis(bool vertical, double delta, ref double rest)
            {
                rest -= delta;
                double steps = Math.Floor(rest + 0.5); // as the page's Math.round
                if (delta != 0 && steps != 0)
                {
                    rest -= steps;
                    pan.Scroll(vertical, steps / _panScale);
                }
            }
        }

        if (_platform.WindowAt(x, y) is not { IsEnabled: true } window)
        {
            if (RemotePlatform.TraceEnabled)
            {
                RemotePlatform.Trace($"touch pan {dx:0.#},{dy:0.#} at {x:0},{y:0}: no window");
            }

            return;
        }

        if (RemotePlatform.TraceEnabled)
        {
            RemotePlatform.Trace($"touch pan {dx:0.#},{dy:0.#} at {x:0},{y:0} window {window.Id}");
        }

        double scale = window.Scale > 0 ? window.Scale : 1;
        PixelPoint p = window.ScreenPosition;
        window.Client.OnPointer(new PointerEvent(PointerEventKind.Wheel, x - p.X, y - p.Y, PointerButton.None, 0,
            -dx / scale / WheelNotch, dy / scale / WheelNotch, KeyModifiers.None, Environment.TickCount));
    }
}
