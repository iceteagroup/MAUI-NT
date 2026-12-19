// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable

using System;

namespace MauiNt.Devices;

/// <summary>
/// <c>Device.BarcodeScanner</c> with System.Drawing.Managed's bitmaps (the module itself is in Microsoft.Maui.Controls,
/// which does not reference System.Drawing).
/// </summary>
public static class BarcodeScannerExtensions
{
    /// <summary>
    /// The luminance of a <see cref="System.Drawing.Bitmap"/> (System.Drawing.Managed; ITU-R BT.601 weights; transparent
    /// pixels are white), for <see cref="DeviceBarcodeScanner.Decoder"/>.
    /// </summary>
    public static BarcodeLuminanceImage GetLuminanceImage(this DeviceBarcodeScanner scanner, System.Drawing.Bitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(scanner);
        return FromBitmap(bitmap);
    }

    /// <summary>Reads a picture file (<c>DeviceBarcodeScanner.DecodeImageAsync</c>).</summary>
    internal static BarcodeLuminanceImage FromFile(string path)
    {
        using System.Drawing.Bitmap bitmap = new(path);
        return FromBitmap(bitmap);
    }

    static BarcodeLuminanceImage FromBitmap(System.Drawing.Bitmap bitmap)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        int width = bitmap.Width;
        int height = bitmap.Height;
        System.Drawing.Imaging.BitmapData data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, width, height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            byte[] pixels = new byte[data.Stride * height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            return BarcodeLuminanceImage.FromBgra32(pixels, width, height, data.Stride);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }
}
