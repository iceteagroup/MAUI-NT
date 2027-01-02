using System.Drawing.Imaging;

namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>
/// What the host plugs into the backend's drawing: the platform's extra canvas features (<see cref="Platform"/>) and
/// an offscreen renderer for snapshots (<see cref="Rasterizer"/>).
/// </summary>
public static class MgGraphics
{
	/// <summary>
	/// Draws a picture into a bitmap of the given pixel size, off screen: what <see cref="MgRoot.Snapshot"/> uses.
	/// Set by hosts that have an offscreen canvas (a CoreGraphics bitmap context on Apple); null otherwise.
	/// </summary>
	public static Func<RenderPicture, int, int, RenderBitmap?>? Rasterizer { get; set; }

	/// <summary>
	/// What the platform's canvas does beyond <see cref="ICanvas"/>: glyph runs, group-opacity layers, images from
	/// pixels. Null draws with <see cref="ICanvas"/> alone (glyph outlines, approximate layers, no bitmaps).
	/// </summary>
	public static IMgPlatformCanvas? Platform { get; set; }
}

/// <summary>
/// The features a platform's <see cref="ICanvas"/> has that the interface doesn't expose. Each method gets the canvas
/// being drawn on (the host's own, so it may reach the native context behind it) and returns false when it can't help:
/// the player then falls back to what <see cref="ICanvas"/> can do.
/// </summary>
public interface IMgPlatformCanvas
{
	/// <summary>
	/// Draws shaped glyphs of <paramref name="font"/> at <paramref name="positions"/> (relative to the baseline origin
	/// <paramref name="x"/>, <paramref name="y"/>) in <paramref name="color"/>, in the canvas' current transform, clip
	/// and shadow. False when the platform can't draw that font; the player fills the glyph outlines instead.
	/// </summary>
	bool DrawGlyphs(ICanvas canvas, in MgGlyphRunDraw run);

	/// <summary>
	/// Starts a transparency group: what's drawn until <see cref="EndLayer"/> is composited as one image with
	/// <paramref name="opacity"/>, <paramref name="blendMode"/> and, when given, a drop shadow. The player has saved the
	/// canvas state already. False when the platform has no layers (the player then applies the opacity to each draw).
	/// </summary>
	bool BeginLayer(ICanvas canvas, RenderRect? bounds, float opacity, RenderBlendMode blendMode, RenderDropShadowFilter? shadow);

	/// <summary>
	/// Draws a surface of glass, metal, wood, ... over what is drawn so far, and returns the brightness behind it when
	/// <paramref name="measure"/> asks for it. False when the platform can't; the player then fills the shape.
	/// </summary>
	bool DrawMaterial(ICanvas canvas, RenderRect bounds, float radius, in MgMaterialLook look, bool measure, out float? brightness)
	{
		brightness = null;
		return false;
	}

	/// <summary>Composites the group <see cref="BeginLayer"/> started.</summary>
	void EndLayer(ICanvas canvas);

	/// <summary>
	/// The offset and blur to pass to <see cref="ICanvas.SetShadow"/> for a shadow given in the picture's device pixels
	/// (y down, already through the current transform): ICanvas implementations take shadows in their own base space,
	/// which transforms don't affect (CoreGraphics: points, y up on macOS).
	/// </summary>
	(SizeF Offset, float Blur) ShadowParameters(ICanvas canvas, float dx, float dy, float blur) => (new SizeF(dx, dy), blur);

	/// <summary>
	/// Concatenates <paramref name="matrix"/> onto the current transform, in local coordinates (as SkCanvas::concat),
	/// for an ICanvas whose own ConcatenateTransform doesn't (Maui.Graphics on Android post-concatenates); false lets
	/// the player call <see cref="ICanvas.ConcatenateTransform"/>.
	/// </summary>
	bool ConcatenateTransform(ICanvas canvas, System.Numerics.Matrix3x2 matrix) => false;

	/// <summary>
	/// Copies changed pixels into a platform image <see cref="CreateImage"/> made for a bitmap of the same size (a video
	/// frame reusing its image); false makes the player create a new one.
	/// </summary>
	bool UpdateImage(Microsoft.Maui.Graphics.IImage image, RenderBitmap bitmap) => false;

	/// <summary>A platform image for pixels that will change (<see cref="UpdateImage"/>): a video frame's.</summary>
	Microsoft.Maui.Graphics.IImage? CreateMutableImage(RenderBitmap bitmap) => CreateImage(bitmap);

	/// <summary>A platform image for premultiplied RGBA pixels, drawn with <see cref="ICanvas.DrawImage"/>; null when it can't.</summary>
	Microsoft.Maui.Graphics.IImage? CreateImage(RenderBitmap bitmap);
}

/// <summary>
/// How a surface looks, for <see cref="IMgPlatformCanvas.DrawMaterial"/>: the style of System.Drawing-NT that draws it, with
/// its color and light. Nothing changes the style any more.
/// </summary>
public readonly record struct MgMaterialLook
{
	/// <summary>The style of a plate nothing shows through; null for glass.</summary>
	public SurfaceStyle? Surface { get; init; }

	/// <summary>The style of glass and everything else that shows what is behind it; null for a plate.</summary>
	public BackdropStyle? Backdrop { get; init; }

	/// <summary>Whether what is behind it shows through.</summary>
	public bool IsBackdrop => Backdrop is not null;

	/// <summary>The color of the plate, or the tint of the glass.</summary>
	public RenderColor Color => (Surface?.Color ?? Backdrop?.Tint) is { } color ? new(color.R, color.G, color.B, color.A) : new(128, 128, 128);

	/// <summary>How far it reads the picture, and draws, outside its bounds.</summary>
	public float Margin => Surface?.Margin ?? Backdrop?.Margin ?? 0;
}

/// <summary>One glyph run for <see cref="IMgPlatformCanvas.DrawGlyphs"/>.</summary>
public readonly ref struct MgGlyphRunDraw
{
	public required Typeface Typeface { get; init; }
	public required float Size { get; init; }
	public required float SkewX { get; init; }
	public required bool Embolden { get; init; }
	public required ReadOnlySpan<ushort> Glyphs { get; init; }
	public required ReadOnlySpan<RenderPoint> Positions { get; init; }
	public required float X { get; init; }
	public required float Y { get; init; }
	public required RenderColor Color { get; init; }
}
