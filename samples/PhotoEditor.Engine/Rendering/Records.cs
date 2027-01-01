// Copyright (c) 2026 James Montemagno.
// Licensed under the MIT license (TinyClips/LICENSE).

// Two records from Tiny Clips files that are not used here (ScreenshotBackgroundDecoder.cs and DraftLibrary.cs).

namespace TinyClips.Core.Editing
{
	public sealed record ScreenshotBackgroundPixels(byte[] BgraPixels, int Width, int Height);
}

namespace TinyClips.Photo
{
	public sealed record PhotoLook(ScreenshotLookStyle Style, double? DefaultSide = null);
}
