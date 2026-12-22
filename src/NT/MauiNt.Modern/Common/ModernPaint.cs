// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

/// <summary>Drawing for the controls whose font the application can set (the formatted texts and the ChatBox).</summary>
internal static class ModernPaint
{
	internal static Color Fade(Color color, bool enabled) => enabled ? color : ModernTheme.WithOpacity(color, 0.5);

	internal static RectF F(Rect r) => new((float)r.X, (float)r.Y, (float)r.Width, (float)r.Height);

	internal static void Fill(ICanvas canvas, Color color, Rect r, double radius = 0)
	{
		if (r.Width <= 0 || r.Height <= 0)
			return;
		canvas.FillColor = color;
		if (radius > 0)
			canvas.FillRoundedRectangle(F(r), (float)Math.Min(radius, Math.Min(r.Width, r.Height) / 2));
		else
			canvas.FillRectangle(F(r));
	}

	/// <summary>An outline inside the rectangle.</summary>
	internal static void Stroke(ICanvas canvas, Color color, Rect r, double radius = 0, double width = 1)
	{
		r = r.Inflate(-width / 2, -width / 2);
		if (r.Width <= 0 || r.Height <= 0)
			return;
		canvas.StrokeColor = color;
		canvas.StrokeSize = (float)width;
		canvas.DrawRoundedRectangle(F(r), (float)Math.Clamp(radius - (width / 2), 0, Math.Min(r.Width, r.Height) / 2));
	}

	internal static void Line(ICanvas canvas, Color color, Point from, Point to, double width = 1)
	{
		canvas.StrokeColor = color;
		canvas.StrokeSize = (float)width;
		canvas.DrawLine((float)from.X, (float)from.Y, (float)to.X, (float)to.Y);
	}

	static void Polyline(ICanvas canvas, Color color, double width, params ReadOnlySpan<Point> points)
	{
		var path = new PathF();
		path.MoveTo((float)points[0].X, (float)points[0].Y);
		foreach (var point in points[1..])
			path.LineTo((float)point.X, (float)point.Y);
		canvas.StrokeColor = color;
		canvas.StrokeSize = (float)width;
		canvas.StrokeLineCap = LineCap.Round;
		canvas.StrokeLineJoin = LineJoin.Round;
		canvas.DrawPath(path);
		canvas.StrokeLineCap = LineCap.Butt;
		canvas.StrokeLineJoin = LineJoin.Miter;
	}

	/// <summary>A check mark centered in the rectangle.</summary>
	internal static void Check(ICanvas canvas, Color color, Rect r, double width)
	{
		var s = Math.Min(r.Width, r.Height);
		double x = r.X + ((r.Width - s) / 2), y = r.Y + ((r.Height - s) / 2);
		Polyline(canvas, color, width, new Point(x + (s * 0.2), y + (s * 0.52)), new Point(x + (s * 0.42), y + (s * 0.74)), new Point(x + (s * 0.8), y + (s * 0.3)));
	}

	/// <summary>Two sheets: copy.</summary>
	internal static void Copy(ICanvas canvas, Color color, Rect r)
	{
		double u = r.Width / 16, x = r.X, y = r.Y;
		Polyline(canvas, color, 1.2 * u, new Point(x + (5.5 * u), y + (5.5 * u)), new Point(x + (13.5 * u), y + (5.5 * u)), new Point(x + (13.5 * u), y + (13.5 * u)), new Point(x + (5.5 * u), y + (13.5 * u)), new Point(x + (5.5 * u), y + (5.5 * u)));
		Polyline(canvas, color, 1.2 * u, new Point(x + (3.5 * u), y + (10.5 * u)), new Point(x + (2.5 * u), y + (10.5 * u)), new Point(x + (2.5 * u), y + (2.5 * u)), new Point(x + (10.5 * u), y + (2.5 * u)), new Point(x + (10.5 * u), y + (3.5 * u)));
	}

	/// <summary>A sheet with a folded corner: a file.</summary>
	internal static void Document(ICanvas canvas, Color color, Rect r, double width)
	{
		var s = Math.Min(r.Width, r.Height);
		double x = r.X + ((r.Width - (s * 0.76)) / 2), y = r.Y + ((r.Height - s) / 2), w = s * 0.76, fold = s * 0.26;
		Polyline(canvas, color, width, new Point(x + w - fold, y), new Point(x, y), new Point(x, y + s), new Point(x + w, y + s), new Point(x + w, y + fold), new Point(x + w - fold, y), new Point(x + w - fold, y + fold), new Point(x + w, y + fold));
	}

	/// <summary>A bar filled up to <paramref name="value"/> (0 to 1), from the side where text begins.</summary>
	internal static void Progress(ICanvas canvas, Rect r, double value, Color track, Color bar, bool rightToLeft)
	{
		Fill(canvas, track, r, r.Height / 2);
		if (value <= 0)
			return;
		var width = Math.Min(r.Width, Math.Max(r.Height, r.Width * value));
		Fill(canvas, bar, new Rect(rightToLeft ? r.Right - width : r.X, r.Y, width, r.Height), r.Height / 2);
	}

	/// <summary>An image that fills the rectangle; its edges are cut where the proportions differ.</summary>
	internal static void ImageCover(ICanvas canvas, RenderImage image, Rect r, double radius)
	{
		var scale = Math.Max(r.Width / Math.Max(1, image.Width), r.Height / Math.Max(1, image.Height));
		double w = image.Width * scale, h = image.Height * scale;
		canvas.SaveState();
		var clip = new PathF();
		clip.AppendRoundedRectangle(F(r), (float)radius);
		canvas.ClipPath(clip);
		canvas.DrawImage(new MgGraphicsImage(image), (float)(r.X + ((r.Width - w) / 2)), (float)(r.Y + ((r.Height - h) / 2)), (float)w, (float)h);
		canvas.RestoreState();
	}

	// Text.

	internal static IFont Font(string? family, int weight = FontWeights.Regular) =>
		new Microsoft.Maui.Graphics.Font(string.IsNullOrEmpty(family) ? ModernTheme.FontFamily : family, weight);

	internal static Size Measure(string? text, string? family, double size, int weight = FontWeights.Regular, double maxWidth = double.PositiveInfinity)
	{
		if (string.IsNullOrEmpty(text))
			return new Size(0, Math.Ceiling(size * 1.25));
		var measured = MgGraphicsCanvas.Measure(text, Font(family, weight), (float)size, (float)maxWidth);
		return new Size(Math.Ceiling(measured.Width), Math.Ceiling(measured.Height));
	}

	/// <summary>Draws one line in the middle of the height, shortened with an ellipsis when it is too long.</summary>
	internal static void Text(ICanvas canvas, string? text, string? family, double size, Rect bounds, Color color, int weight = FontWeights.Regular, HorizontalAlignment align = HorizontalAlignment.Left)
	{
		if (string.IsNullOrEmpty(text) || bounds.Width <= 0)
			return;
		var width = Measure(text, family, size, weight).Width;
		if (width > bounds.Width + 1)
			text = Ellipsize(text, family, size, weight, bounds.Width);
		canvas.Font = Font(family, weight);
		canvas.FontSize = (float)size;
		canvas.FontColor = color;
		// A little wider, so that a rounded measure does not break the line.
		var x = align switch { HorizontalAlignment.Center => bounds.X - 1, HorizontalAlignment.Right => bounds.X - 2, _ => bounds.X };
		canvas.DrawString(text, (float)x, (float)bounds.Y, (float)bounds.Width + 2, (float)bounds.Height, align, VerticalAlignment.Center);
	}

	/// <summary>Draws text on as many lines as it needs.</summary>
	internal static void Paragraph(ICanvas canvas, string text, string? family, double size, Rect bounds, Color color, HorizontalAlignment align)
	{
		canvas.Font = Font(family);
		canvas.FontSize = (float)size;
		canvas.FontColor = color;
		canvas.DrawString(text, (float)bounds.X, (float)bounds.Y, (float)bounds.Width + 1, (float)bounds.Height, align, VerticalAlignment.Center);
	}

	static string Ellipsize(string text, string? family, double size, int weight, double width)
	{
		int low = 0, high = text.Length;
		while (low < high)
		{
			var middle = (low + high + 1) / 2;
			if (Measure(text[..middle] + "…", family, size, weight).Width <= width)
				low = middle;
			else
				high = middle - 1;
		}
		if (low > 0 && char.IsHighSurrogate(text[low - 1]))
			low--;
		return text[..low].TrimEnd() + "…";
	}

	/// <summary>The view of a template for an item, with the item as its binding context.</summary>
	internal static View? CreateView(this DataTemplate template, object item)
	{
		var content = (template is DataTemplateSelector selector ? selector.SelectTemplate(item, null!) : template)?.CreateContent();
		if (content is not View view)
			return null;
		view.BindingContext = item;
		return view;
	}
}
