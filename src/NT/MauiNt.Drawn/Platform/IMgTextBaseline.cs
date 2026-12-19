namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>
/// A view that draws a line of text (Label, Entry, Editor, Button, the pickers): where the baseline of its first line
/// is, as it draws it. Designers align text by it (baseline snaplines).
/// </summary>
public interface IMgTextBaseline
{
	/// <summary>The baseline of the first line of text in the view's own coordinates, or null when it draws none.</summary>
	double? FirstBaseline { get; }
}

static class MgTextBaselines
{
	/// <summary>The first line's baseline of a layout drawn with its top at <paramref name="top"/>.</summary>
	public static double? Of(Text.TextLayout layout, double top) => layout.Lines.Count > 0 ? top + layout.Lines[0].Baseline : null;
}
