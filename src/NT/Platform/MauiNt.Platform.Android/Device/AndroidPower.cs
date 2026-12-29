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

    internal AndroidPower(AndroidDevice device) => _device = device;

    public bool KeepScreenOn
    {
        get => _keepScreenOn;
        set
        {
            _keepScreenOn = value;
            _device.Platform.RunOnMainThread(() => _device.Platform.View.KeepScreenOn = value);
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
