// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using UIKit;
using MauiNt.Devices;

namespace MauiNt.Platform.iOS;

/// <summary>The battery (<c>UIDevice</c>; the simulator has none) and the idle timer that turns the screen off. Main thread.</summary>
internal sealed class IosPower : IPlatformPower
{
    public bool KeepScreenOn
    {
        get => UIApplication.SharedApplication.IdleTimerDisabled;
        set => UIApplication.SharedApplication.IdleTimerDisabled = value;
    }

    public PlatformBattery? ReadBattery()
    {
        UIDevice device = UIDevice.CurrentDevice;
        device.BatteryMonitoringEnabled = true;
        UIDeviceBatteryState state = device.BatteryState;
        return state == UIDeviceBatteryState.Unknown || device.BatteryLevel < 0 ? null
            : new PlatformBattery(device.BatteryLevel, state == UIDeviceBatteryState.Charging, state == UIDeviceBatteryState.Full, state != UIDeviceBatteryState.Unplugged);
    }
}
