// Copyright (c) 2026 James Montemagno. Ported to System.Drawing.Managed by Ice Tea Group LLC.
// Licensed under the MIT license (TinyClips/LICENSE).

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace TinyClips.Photo;

/// <summary>
/// The text of labels, callouts and steps: measured, wrapped and drawn by SDM, which shapes it, finds fonts for the characters a
/// font lacks and draws emoji in color.
/// </summary>
public static class PhotoText
{
	static readonly Lock Gate = new();
	static readonly Bitmap Page = Gdi.Canvas(1, 1);
	static readonly Graphics Ruler = Gdi.Open(Page);

	public static AnnotationSnapshot Place(AnnotationSnapshot mark, PointD center, PixelRect visible)
	{
		if (mark.Tool == EditTool.Text)
		{
			var b = MeasurePlain(mark).Bounds;
			return mark with { Bounds = PhotoTools.Centered(center, b.Width, b.Height) };
		}
		var mutable = PhotoTools.Mutable(mark);
		if (!CalloutLayout.TryPlace(mutable, new(center.X - visible.X, center.Y - visible.Y),
			visible.Width, visible.Height, Measure, NaturalWidth(mutable))) throw new TextFitException();
		return ScreenshotCropFrame.Translate(mutable.CaptureSnapshot(), visible.X, visible.Y);
	}

	public static AnnotationSnapshot Edit(AnnotationSnapshot before, AnnotationSnapshot after, PhotoScene scene)
	{
		var v = scene.Visible;
		var local = ScreenshotCropFrame.Translate(after, -v.X, -v.Y);
		var mark = PhotoTools.Mutable(local);
		// Reflow around the user's edited body and tip, in the visible frame used by new placement.
		var anchor = before with { Bounds = local.Bounds, Points = local.Points, Rotation = local.Rotation };
		RectD? area = scene.Expands ? new(-v.Width, -v.Height, v.Width * 3, v.Height * 3) : null;
		if (!CalloutLayout.TryFinishEdit(mark, anchor, mark.TextShape, v.Width, v.Height,
			Measure, label => label.Bounds = MeasurePlain(label.CaptureSnapshot()).Bounds, NaturalWidth, area))
			throw new TextFitException();
		return ScreenshotCropFrame.Translate(mark.CaptureSnapshot(), v.X, v.Y);
	}

	public static AnnotationSnapshot MeasurePlain(AnnotationSnapshot mark)
	{
		using var text = new Typesetter(mark);
		var lines = text.Lines(double.PositiveInfinity);
		double width = Math.Max(1, Math.Ceiling(lines.Max(l => l.Width)));
		return mark with { Bounds = mark.Bounds with { Width = width, Height = Math.Ceiling(lines.Count * text.LineHeight) } };
	}

	static double NaturalWidth(ScreenshotAnnotation mark) => MeasurePlain(mark.CaptureSnapshot()).Bounds.Width;

	static CalloutMeasurement? Measure(ScreenshotAnnotation mark, double width)
	{
		var textWidth = CalloutGeometry.TextArea(new(0, 0, width, width), mark.CalloutShape, mark.TextBoxStyle).Width;
		if (textWidth < 1) return null;
		using var text = new Typesetter(mark.CaptureSnapshot());
		var lines = text.Lines(textWidth);
		var widest = lines.Max(l => l.Width);
		if (widest > textWidth + .01) return null;
		return new(Math.Max(mark.CalloutMinimumHeight, Math.Ceiling(CalloutGeometry.BodyExtent(
			text.LineHeight * lines.Count, mark.CalloutShape, mark.TextBoxStyle))), default,
			lines.Count > mark.Text.Split('\n').Length, widest, lines.Count);
	}

	internal static AnnotationSnapshot FitCallout(AnnotationSnapshot mark)
	{
		var measure = Measure(PhotoTools.Mutable(mark), mark.Bounds.Width) ?? throw new TextFitException();
		return mark with { Bounds = mark.Bounds with { Height = measure.Height }, UsesCalloutSoftWrap = measure.UsesSoftWrap };
	}

	internal static void Draw(Graphics g, AnnotationSnapshot mark, RectD area, bool fit = false)
	{
		using var text = new Typesetter(mark);
		var lines = text.Lines(mark.Tool == EditTool.Callout ? area.Width : double.PositiveInfinity);
		var width = lines.Max(l => l.Width);
		var height = text.LineHeight * lines.Count;
		var scale = fit ? (float)Math.Min(area.Width / Math.Max(1, width), area.Height / height) : 1;
		var saved = g.Save();
		g.TranslateTransform((float)area.Center.X, (float)area.Center.Y);
		g.ScaleTransform(scale, scale);
		var top = -height / 2;
		using var brush = new SolidBrush(mark.Color.F());
		using var pen = new Pen(mark.Color.F(), (float)(mark.FontSize / 18));
		foreach (var line in lines)
		{
			var x = mark.Tool == EditTool.Text ? (float)(-area.Width / 2) : -line.Width / 2;
			var y = top + text.Baseline;
			if (mark.Underline) g.DrawLine(pen, x, y + pen.Width, x + line.Width, y + pen.Width);
			if (mark.Strikethrough) g.DrawLine(pen, x, y - text.LineHeight / 4, x + line.Width, y - text.LineHeight / 4);
			if (line.Text.Length > 0) g.DrawString(line.Text, text.Font, brush, x, y - text.Ascent, text.Format);
			top += text.LineHeight;
		}
		g.Restore(saved);
	}

	readonly record struct Line(string Text, float Width);

	sealed class Typesetter : IDisposable
	{
		readonly AnnotationSnapshot _mark;

		public Font Font { get; }
		public StringFormat Format { get; }
		public float LineHeight { get; }
		public float Ascent { get; }

		/// <summary>From the top of a line to its baseline.</summary>
		public float Baseline { get; }

		public Typesetter(AnnotationSnapshot mark)
		{
			_mark = mark;
			var style = (mark.Bold ? FontStyle.Bold : 0) | (mark.Italic ? FontStyle.Italic : 0);
			var size = (float)mark.FontSize;
			Font = mark.FontFamily switch
			{
				"sans-serif" => new(FontFamily.GenericSansSerif, size, style, GraphicsUnit.Pixel),
				"serif" => new(FontFamily.GenericSerif, size, style, GraphicsUnit.Pixel),
				"monospace" => new(FontFamily.GenericMonospace, size, style, GraphicsUnit.Pixel),
				var name => new(name, size, style, GraphicsUnit.Pixel),
			};
			Format = new(StringFormat.GenericTypographic);
			Format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
			var family = Font.FontFamily;
			var em = size / family.GetEmHeight(style);
			Ascent = family.GetCellAscent(style) * em;
			var descent = family.GetCellDescent(style) * em;
			LineHeight = Math.Max(size * 1.22f, Ascent + descent);
			Baseline = (LineHeight + Ascent - descent) / 2;
		}

		Line Shape(string s)
		{
			if (s.Length == 0) return new(s, 0);
			lock (Gate) return new(s, Ruler.MeasureString(s, Font, PointF.Empty, Format).Width);
		}

		public List<Line> Lines(double width)
		{
			List<Line> result = [];
			foreach (var paragraph in _mark.Text.ReplaceLineEndings("\n").Split('\n'))
			{
				var line = Shape(paragraph);
				if (line.Width <= width || paragraph.Length == 0) { result.Add(line); continue; }
				int[] edges = [.. StringInfo.ParseCombiningCharacters(paragraph), paragraph.Length];
				for (var start = 0; start < edges.Length - 1;)
				{
					int end = start + 1, limit = edges.Length;
					while (end + 1 < limit)
					{
						var i = (limit + end) / 2;
						if (Shape(paragraph[edges[start]..edges[i]]).Width <= width) end = i;
						else limit = i;
					}
					if (end < edges.Length - 1)
						for (var i = end; i > start; i--)
							if (char.IsWhiteSpace(paragraph[edges[i]])) { end = i; break; }
					result.Add(Shape(paragraph[edges[start]..edges[end]].TrimEnd()));
					start = end;
					while (start < edges.Length - 1 && char.IsWhiteSpace(paragraph[edges[start]])) start++;
				}
			}
			return result;
		}

		public void Dispose()
		{
			Font.Dispose();
			Format.Dispose();
		}
	}
}

public sealed class TextFitException() : Exception("The text does not fit.");
