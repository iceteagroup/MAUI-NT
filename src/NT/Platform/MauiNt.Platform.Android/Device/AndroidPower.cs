// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Android.Content;
using Android.OS;
using MauiNt.Devices;

namespace MauiNt.Platform.Android;

/// <summary>The battery (the system's last broadcast) and the flag of the application's view that keeps the screen on.</summary>
internal sealed class AndroidPower : IPlatformPower
{
    private readonly AndroidDevice _device;
    private bool _keepScreenOn;

    internal AndroidPower(AndroidDevice device)
    {
        _device = device;

        // The window of another activity does not have the flag.
        device.Platform.ViewAttached += () => KeepScreenOn = _keepScreenOn;
    }

    public bool KeepScreenOn
    {
        get => _keepScreenOn;
        set
        {
            _keepScreenOn = value;

            // The window's flag, as .NET MAUI's, and not the view's: when a link or a notification resumes the activity, Android writes
            // the view's wish into the window's own flags, where it stays after the view gave it up.
            _device.Platform.RunOnMainThread(() =>
            {
                if (value)
                {
                    _device.Platform.CurrentActivity?.Window?.AddFlags(global::Android.Views.WindowManagerFlags.KeepScreenOn);
                }
                else
                {
                    _device.Platform.CurrentActivity?.Window?.ClearFlags(global::Android.Views.WindowManagerFlags.KeepScreenOn);
                }
            });
        }
    }

    public PlatformBattery? ReadBattery()
    {
        // Without a receiver it only answers the last broadcast, which stays.
        using var filter = new IntentFilter(Intent.ActionBatteryChanged);
        using Intent? battery = _device.Context.RegisterReceiver(null, filter);
        int level = battery?.GetIntExtra(BatteryManager.ExtraLevel, -1) ?? -1;
        int scale = battery?.GetIntExtra(BatteryManager.ExtraScale, -1) ?? -1;
        if (battery is null || level < 0 || scale <= 0)
        {
            return null;
        }

        var status = (BatteryStatus)battery.GetIntExtra(BatteryManager.ExtraStatus, (int)BatteryStatus.Unknown);
        return new PlatformBattery((double)level / scale, status == BatteryStatus.Charging, status == BatteryStatus.Full, battery.GetIntExtra(BatteryManager.ExtraPlugged, 0) != 0);
    }
}
