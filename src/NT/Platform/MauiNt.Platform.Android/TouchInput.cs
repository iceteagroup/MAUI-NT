// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System;
using Android.Views;
using MauiNt.Platform.Input;
using MauiNt.Platform.Windowing;

namespace MauiNt.Platform.Android;

/// <summary>
/// Touch input on the UI thread, for any toolkit. The first finger is the mouse, except that a finger that moves past the touch slop soon
/// after it went down pans what is under it: wheel steps to the window under the finger, so every scrollable view
/// follows, and a fling after the lift continues the pan, decelerating. A finger held still before it moves is the
/// mouse (press, drag a slider, select text); a tap is a click, two quick taps close together a double click. There is
/// no hover: the pointer leaves the window when the finger is lifted. A second finger goes to
/// the window as a finger (<see cref="IPlatformWindowClient.OnTouch"/>), for pinches, unless the first one pans; others are
/// ignored.
/// </summary>
internal sealed class TouchInput
{
    private const double TouchSlopDp = 8;
    private const int HoldMs = 150;
    private const double WheelNotch = 48; // logical units per wheel step (the hosts' wheel)
    private const int FrameMs = 16;

    private readonly AndroidPlatform _platform;
    private readonly TouchTaps _taps = new();
    private Mode _mode;
    private AndroidWindow? _window;
    private int _primaryId = -1;
    private AndroidWindow? _secondWindow;
    private int _secondId = -1;
    private double _downX, _downY, _lastX, _lastY;
    private long _downTime, _lastTime;
    private double _vx, _vy;
    private object? _fling;
    private object? _hold;
    private static int s_eventTime;

    internal TouchInput(AndroidPlatform platform) => _platform = platform;

    private enum Mode
    {
        None,
        Pending,
        Mouse,
        Panning,
    }

    /// <summary>A touch event from the view (positions in view pixels, which are screen device pixels).</summary>
    internal void OnTouch(MotionEventActions action, int actionId, TouchPointer[] pointers, long time)
    {
        s_eventTime = (int)time;
        switch (action)
        {
            case MotionEventActions.Down:
                StopFling();
                if (Find(pointers, actionId) is { Id: >= 0 } down)
                {
                    Down(down, time);
                }

                break;
            case MotionEventActions.PointerDown:
                if (Find(pointers, actionId) is { Id: >= 0 } second)
                {
                    SecondDown(second);
                }

                break;
            case MotionEventActions.Move:
                if (Find(pointers, _primaryId) is { Id: >= 0 } moved)
                {
                    Move(moved.X, moved.Y, time);
                }

                if (Find(pointers, _secondId) is { Id: >= 0 } secondMoved)
                {
                    SendSecond(TouchEventKind.Move, secondMoved);
                }

                break;
            case MotionEventActions.PointerUp:
            case MotionEventActions.Up:
                if (actionId == _secondId && Find(pointers, actionId) is { Id: >= 0 } secondUp)
                {
                    SendSecond(TouchEventKind.Up, secondUp);
                }

                if (actionId == _primaryId && Find(pointers, actionId) is { Id: >= 0 } up)
                {
                    Up(up.X, up.Y, time, cancelled: action == MotionEventActions.PointerUp && _mode != Mode.Mouse);
                }

                break;
            case MotionEventActions.Cancel:
                if (_secondId >= 0)
                {
                    SendSecond(TouchEventKind.Cancel, new TouchPointer(_secondId, 0, 0));
                }

                if (Find(pointers, _primaryId) is { Id: >= 0 } p)
                {
                    Up(p.X, p.Y, time, cancelled: true);
                }

                break;
        }
    }

    private static TouchPointer Find(TouchPointer[] pointers, int id)
    {
        foreach (TouchPointer pointer in pointers)
        {
            if (pointer.Id == id)
            {
                return pointer;
            }
        }

        return new TouchPointer(-1, 0, 0);
    }

    private void Down(TouchPointer pointer, long time)
    {
        _window = _platform.WindowAt(pointer.X, pointer.Y, out bool blocked);
        if (_window is null || blocked)
        {
            _window = null;
            _primaryId = -1;
            return;
        }

        _primaryId = pointer.Id;
        _downX = _lastX = pointer.X;
        _downY = _lastY = pointer.Y;
        _downTime = _lastTime = time;
        _vx = _vy = 0;
        _mode = Mode.Pending;

        // A finger held still is the mouse after HoldMs even when no move comes (a long press selects text).
        object? hold = null;
        hold = _platform.PostDelayed(() =>
        {
            if (ReferenceEquals(_hold, hold) && _mode == Mode.Pending)
            {
                Press();
            }
        }, HoldMs);
        _hold = hold;
    }

    // The first finger is then the mouse where it went down: the two of them pinch what is under them.
    private void SecondDown(TouchPointer pointer)
    {
        if (_secondId >= 0 || _window is not { } window || _mode is Mode.None or Mode.Panning)
        {
            return;
        }

        if (_mode == Mode.Pending)
        {
            Press();
        }

        _secondId = pointer.Id;
        _secondWindow = window;
        SendSecond(TouchEventKind.Down, pointer);
    }

    private void SendSecond(TouchEventKind kind, TouchPointer pointer)
    {
        if (_secondWindow is { } window)
        {
            PixelPoint origin = window.ScreenPosition;
            window.Client.OnTouch(new TouchEvent(kind, pointer.Id, pointer.X - origin.X, pointer.Y - origin.Y, Primary: false, s_eventTime));
        }

        if (kind is TouchEventKind.Up or TouchEventKind.Cancel)
        {
            _secondWindow = null;
            _secondId = -1;
        }
    }

    private void Move(double x, double y, long time)
    {
        if (_window is not { } window || _mode == Mode.None)
        {
            return;
        }

        if (_mode == Mode.Pending)
        {
            double slop = TouchSlopDp * _platform.Density;
            if (Math.Abs(x - _downX) <= slop && Math.Abs(y - _downY) <= slop)
            {
                if (time - _downTime >= HoldMs)
                {
                    Press();
                }

                return;
            }

            if (time - _downTime < HoldMs)
            {
                _mode = Mode.Panning;
            }
            else
            {
                Press();
            }
        }

        if (_mode == Mode.Panning)
        {
            double dt = Math.Max(1, time - _lastTime);
            _vx = (_vx + (x - _lastX) / dt) / 2;
            _vy = (_vy + (y - _lastY) / dt) / 2;
            _lastTime = time;
            Pan(window, x - _lastX, y - _lastY, x, y);
        }
        else
        {
            SendScreen(window, PointerEventKind.Move, x, y, PointerButton.None, 0);
        }

        _lastX = x;
        _lastY = y;
    }

    private void Up(double x, double y, long time, bool cancelled)
    {
        _platform.CancelDelayed(_hold);
        _hold = null;
        if (_window is not { } window)
        {
            _primaryId = -1;
            return;
        }

        if (_mode == Mode.Pending && !cancelled)
        {
            Press();
        }

        if (_mode == Mode.Mouse)
        {
            SendScreen(window, PointerEventKind.ButtonUp, x, y, PointerButton.Left, 0);
        }
        else if (_mode == Mode.Panning && !cancelled && time - _lastTime < 100)
        {
            StartFling(window, x, y, _vx, _vy);
        }

        // No hover on a touch screen: the pointer leaves when the finger is lifted.
        Send(window, PointerEventKind.Leave, 0, 0, PointerButton.None, 0);
        _window = null;
        _primaryId = -1;
        _mode = Mode.None;
    }

    // The left button goes down where the finger went down; a second tap close in time and place is a double click.
    private void Press()
    {
        if (_window is not { } window)
        {
            return;
        }

        int eventTime = s_eventTime;
        s_eventTime = (int)_downTime;
        int clicks = _taps.Press(_downTime, _downX, _downY, 24 * _platform.Density);
        _mode = Mode.Mouse;
        SendScreen(window, PointerEventKind.Move, _downX, _downY, PointerButton.None, 0);
        SendScreen(window, PointerEventKind.ButtonDown, _downX, _downY, PointerButton.Left, clicks);
        s_eventTime = eventTime;
        _lastX = _downX;
        _lastY = _downY;
    }

    private static void SendScreen(AndroidWindow window, PointerEventKind kind, double x, double y, PointerButton button, int clicks)
    {
        InputState.SetCursorPosition((int)Math.Round(x), (int)Math.Round(y));
        Send(window, kind, x - window.ScreenPosition.X, y - window.ScreenPosition.Y, button, clicks);
    }

    private static void Send(AndroidWindow window, PointerEventKind kind, double x, double y, PointerButton button, int clicks) =>
        window.Client.OnPointer(new PointerEvent(kind, x, y, button, clicks, 0, 0, KeyModifiers.None, s_eventTime) { Source = PointerSource.Touch });

    // The finger's move as wheel steps on the window (the content follows the finger).
    private static void Pan(AndroidWindow window, double dx, double dy, double x, double y)
    {
        double scale = window.Scale > 0 ? window.Scale : 1;
        PixelPoint p = window.ScreenPosition;
        window.Client.OnPointer(new PointerEvent(PointerEventKind.Wheel, x - p.X, y - p.Y, PointerButton.None, 0,
            -dx / scale / WheelNotch, dy / scale / WheelNotch, KeyModifiers.None, s_eventTime) { Source = PointerSource.Touch });
    }

    // Keeps panning after the lift (device pixels per millisecond), decelerating, one step per frame on the UI thread.
    private void StartFling(AndroidWindow window, double x, double y, double vx, double vy)
    {
        if (Math.Abs(vx) + Math.Abs(vy) < 0.3)
        {
            return;
        }

        object? handle = null;
        void Step()
        {
            if (!ReferenceEquals(_fling, handle) || window.Client is null)
            {
                return;
            }

            Pan(window, vx * FrameMs, vy * FrameMs, x, y);
            vx *= 0.95;
            vy *= 0.95;
            if (Math.Abs(vx) + Math.Abs(vy) < 0.05)
            {
                _fling = null;
                return;
            }

            handle = _platform.PostDelayed(Step, FrameMs);
            _fling = handle;
        }

        handle = _platform.PostDelayed(Step, FrameMs);
        _fling = handle;
    }

    private void StopFling()
    {
        _platform.CancelDelayed(_fling);
        _fling = null;
    }
}
