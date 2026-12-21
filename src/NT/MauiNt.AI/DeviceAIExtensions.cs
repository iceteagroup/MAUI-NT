// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable

using MauiNt.Devices;

// In MAUI's namespace, as Device itself: a MAUI file uses Device.AI with no using.
namespace Microsoft.Maui.Controls;

/// <summary>Adds <c>Device.AI</c> to <see cref="Device"/> (the IceTeaGroup.MAUI-NT.AI package).</summary>
public static class DeviceAIExtensions
{
    extension(Device)
    {
        /// <summary>The on-device language model (Gemini Nano on Android, Apple Intelligence on iOS) as an <c>IChatClient</c>.</summary>
        public static DeviceAI AI => DeviceAI.Current;
    }
}
