// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using MauiNt.Platform.Windowing;

using MauiNt.Platform.Web;

namespace MauiNt.Platform.Browser;

/// <summary>
/// Touch screens in the page (pointer events of type "touch"), for any toolkit: the first finger is the mouse, except
/// that a finger that moves past the touch slop soon after it went down pans what is under it (wheel steps, so every
/// scrollable view follows), and a fling after the lift continues the pan (the page's own steps on the remote backend; here the velocity of the last moves, decelerated). A finger held still is the mouse
/// (press, drag a slider, select text). The soft keyboard is armed for a finger on something that takes text
/// (<see cref="BrowserTextInput.SetTouchTarget"/>).
/// </summary>
internal sealed class BrowserTouchInput
{
    private const double Slop = 8; // CSS pixels
    private const int HoldMs = 150;
    private const double WheelNotch = 48; // logical units per wheel step (the hosts' wheel)

    private readonly BrowserPlatform _platform;
    private int _finger = -1;
    private double _downX, _downY, _lastX, _lastY;
    private int _downTime;
    private Mode _mode;
    private readonly HashSet<int> _flinging = [];

    private enum Mode { Undecided, Mouse, Pan }

    internal BrowserTouchInput(BrowserPlatform platform) => _platform = platform;

    /// <summary>Gets the touch ups (lifts and cancels of every finger) applied so far (the page compares the keyboard calls with its own count).</summary>
    internal static int TouchUps { get; private set; }

    /// <summary>Gets whether a fling is running.</summary>
    internal bool IsFlinging => _flinging.Count > 0;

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
            _downTime = _lastTime = time;
            _vx = _vy = 0;
            _mode = Mode.Undecided;
            PageKeyboard? keyboard = null;
            if (_platform.WindowAt(x, y) is { } window && PageToolkit.Current is { } toolkit)
            {
                double scale = window.Scale > 0 ? window.Scale : 1;
                try
                {
                    keyboard = toolkit.EditableAt(window.Client, new System.Drawing.PointF((float)((x - window.ScreenPosition.X) / scale), (float)((y - window.ScreenPosition.Y) / scale)));
                }
                catch (Exception e) when (BrowserApplication.ReportUnhandled(e))
                {
                }
            }

            BrowserTextInput.SetTouchTarget(id, keyboard);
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
                    if (Math.Abs(x - _downX) <= slop && Math.Abs(y - _downY) <= slop)
                    {
                        if (unchecked(time - _downTime) >= HoldMs)
                        {
                            Press();
                        }

                        return;
                    }

                    if (unchecked(time - _downTime) < HoldMs)
                    {
                        _mode = Mode.Pan;
                    }
                    else
                    {
                        Press();
                    }
                }

                if (_mode == Mode.Pan)
                {
                    int dt = Math.Max(1, unchecked(time - _lastTime));
                    _vx = (x - _lastX) / dt;
                    _vy = (y - _lastY) / dt;
                    _lastTime = time;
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
                    StartFling(id);
                }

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

    private int _second = -1;
    private BrowserWindow? _secondWindow;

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

    /// <summary>A step of a fling, (dx, dy) device pixels of the page in the finger's direction.</summary>
    internal void OnFlingStep(int pointer, double dx, double dy)
    {
        if (_flinging.Contains(pointer))
        {
            Pan(dx, dy, _lastX, _lastY);
        }
    }

    // The fling after a pan: the velocity of the last moves, decelerated, one step per 16 ms through the platform's events.
    private double _vx, _vy;
    private int _lastTime;

    private void PostDelayed(Action action) =>
        System.Threading.Tasks.Task.Delay(16).ContinueWith(_ => _platform.Post(action), System.Threading.Tasks.TaskScheduler.Default);

    private void StartFling(int id)
    {
        double vx = _vx, vy = _vy;
        if (Math.Abs(vx) + Math.Abs(vy) < 0.3)
        {
            return;
        }

        void Step()
        {
            if (!_flinging.Contains(id))
            {
                return;
            }

            OnFlingStep(id, vx * 16, vy * 16);
            vx *= 0.95;
            vy *= 0.95;
            if (Math.Abs(vx) + Math.Abs(vy) < 0.05)
            {
                _flinging.Remove(id);
                return;
            }

            PostDelayed(Step);
        }

        PostDelayed(Step);
    }

    // The finger's move as wheel steps on the window under it (the content follows the finger).
    private void Pan(double dx, double dy, double x, double y)
    {
        if (_platform.WindowAt(x, y) is not { IsEnabled: true } window)
        {
            if (BrowserPlatform.TraceEnabled)
            {
                BrowserPlatform.Trace($"touch pan {dx:0.#},{dy:0.#} at {x:0},{y:0}: no window");
            }

            return;
        }

        if (BrowserPlatform.TraceEnabled)
        {
            BrowserPlatform.Trace($"touch pan {dx:0.#},{dy:0.#} at {x:0},{y:0} window {window.Id}");
        }

        double scale = window.Scale > 0 ? window.Scale : 1;
        PixelPoint p = window.ScreenPosition;
        window.Client.OnPointer(new PointerEvent(PointerEventKind.Wheel, x - p.X, y - p.Y, PointerButton.None, 0,
            -dx / scale / WheelNotch, dy / scale / WheelNotch, KeyModifiers.None, Environment.TickCount));
    }
}
