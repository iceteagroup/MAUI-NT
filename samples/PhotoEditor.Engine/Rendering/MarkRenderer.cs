// Copyright (c) 2026 James Montemagno. Ported to System.Drawing.Managed by Ice Tea Group LLC.
// Licensed under the MIT license (TinyClips/LICENSE).

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace TinyClips.Photo;

/// <summary>Draws one mark, in source pixels.</summary>
internal static class MarkRenderer
{
	public static void Draw(Graphics g, Layer layer)
	{
		var m = layer.Mark;
		var bounds = m.Bounds.F();
		var saved = g.Save();
		if (m.IsRotated)
		{
			var center = m.Bounds.Center.F();
			g.TranslateTransform(center.X, center.Y);
			g.RotateTransform((float)m.Rotation);
			g.TranslateTransform(-center.X, -center.Y);
		}
		switch (m.Tool)
		{
			case EditTool.Arrow or EditTool.Line or EditTool.Pen:
				DrawStroke(g, m);
				break;
			case EditTool.Shape or EditTool.Rectangle or EditTool.Ellipse:
				DrawShape(g, m);
				break;
			case EditTool.Counter:
				using (var fill = new SolidBrush(m.Color.F())) g.FillEllipse(fill, bounds);
				PhotoText.Draw(g, m with { Text = m.Number.ToString(), Color = m.TextColor, Bold = true },
					PhotoTools.Centered(m.Bounds.Center, bounds.Width * .74, bounds.Height * .68), fit: true);
				break;
			case EditTool.Emoji:
				PhotoText.Draw(g, m with { Bold = false, Color = InkColor.Black }, m.Bounds, fit: true);
				break;
			case EditTool.Text or EditTool.Callout:
				DrawLabel(g, m);
				break;
			case EditTool.Pointer:
				DrawPointer(g, m);
				break;
			case EditTool.Image:
				DrawImage(g, m, layer.Image ?? throw new InvalidDataException("Missing overlay."));
				break;
		}
		g.Restore(saved);
	}

	static void DrawImage(Graphics g, AnnotationSnapshot m, PhotoAsset image)
	{
		var bounds = m.Bounds.F();
		var look = m.ImageAppearance;
		if (look.DropShadow.Enabled)
		{
			using var shape = Gdi.Rounded(bounds, look.CornerRadius);
			Shadow(g, shape, look.DropShadow.OffsetX, look.DropShadow.OffsetY, look.DropShadow.Blur, look.DropShadow.Opacity * look.Opacity);
		}
		using var pixels = image.Bitmap();
		if (look.Opacity >= 1)
		{
			g.BlitRounded(pixels, bounds, look.CornerRadius);
			return;
		}
		// The corners in the image's own pixels, then the whole at the opacity.
		using var rounded = Gdi.Canvas(image.Width, image.Height);
		using (var inner = Gdi.Open(rounded))
			inner.BlitRounded(pixels, new(0, 0, image.Width, image.Height), look.CornerRadius * image.Width / Math.Max(1, bounds.Width));
		g.Blit(rounded, bounds, look.Opacity);
	}

	static void Shadow(Graphics g, GraphicsPath shape, double x, double y, double blur, double opacity)
	{
		var color = System.Drawing.Color.FromArgb(Gdi.Alpha(opacity), 0, 0, 0);
		ImageEffects.DropShadow(g, shape, color, (float)blur * .5f, new PointF((float)x, (float)y));
	}

	static void Poly(GraphicsPath path, IReadOnlyList<PointD> points, bool closed = true)
	{
		if (points.Count < 2) return;
		path.StartFigure();
		path.AddLines(points.Select(p => p.F()).ToArray());
		if (closed) path.CloseFigure();
	}

	/// <summary>A brush for the gradient over the bounds; the first and last colors go on past its ends.</summary>
	public static Brush? Gradient(AnnotationGradient? gradient, RectangleF bounds, AnnotationSnapshot? mark = null)
	{
		if (gradient is null) return null;
		var width = Math.Max(1, bounds.Width);
		var height = Math.Max(1, bounds.Height);
		var ends = ScreenshotGradientMath.Endpoints(gradient.Angle ?? 45, width, height);
		PointF Pixel(PointD p) => new((float)(bounds.Left + p.X * width), (float)(bounds.Top + p.Y * height));
		var start = Pixel(ends.Start);
		var end = Pixel(ends.End);
		if (gradient.Angle is null && mark is { Tool: EditTool.Arrow or EditTool.Line, Points.Length: >= 2 })
		{
			start = PhotoTools.Point(mark.Points[0]).F();
			end = PhotoTools.Point(mark.Points[^1]).F();
		}
		float dx = end.X - start.X, dy = end.Y - start.Y;
		var length = MathF.Sqrt(dx * dx + dy * dy);
		if (length < .01f) return new SolidBrush(gradient.Start.F());
		// GDI+ gradients repeat: a longer line, with one color before the start and one after the end, never does here.
		var reach = (width + height + length) / length;
		var total = 1 + 2 * reach;
		var from = gradient.Start.F();
		var to = gradient.End.F();
		return new LinearGradientBrush(new PointF(start.X - dx * reach, start.Y - dy * reach),
			new PointF(end.X + dx * reach, end.Y + dy * reach), from, to)
		{
			InterpolationColors = new ColorBlend
			{
				Colors = [from, from, to, to],
				Positions = [0, reach / total, (1 + reach) / total, 1],
			},
		};
	}

	static Brush StrokeBrush(AnnotationSnapshot m, RectangleF bounds) =>
		Gradient(m.StrokeGradient ?? (m.Gradient is { } preset ? AnnotationGradient.For(preset) : null), bounds, m)
			?? new SolidBrush(m.Color.F());

	static void DrawStroke(Graphics g, AnnotationSnapshot m)
	{
		var points = m.Points.Select(PhotoTools.Point).ToArray();
		var first = points[0];
		var last = points[^1];
		using var path = new GraphicsPath(FillMode.Winding);
		if (points.All(p => p == first)) path.AddEllipse(PhotoTools.Centered(first, m.Thickness, m.Thickness).F());
		else if (m.Tool == EditTool.Pen)
		{
			var outline = PenGeometry.Outline(points, m.Thickness);
			if (outline.Count < 3) return;
			var at = outline[0];
			for (var i = 0; i < outline.Count; i++)
			{
				var p = outline[i];
				var next = outline[(i + 1) % outline.Count];
				var middle = new PointD((p.X + next.X) / 2, (p.Y + next.Y) / 2);
				Quadratic(path, at, p, middle);
				at = middle;
			}
			path.CloseFigure();
		}
		else Poly(path, m.Tool == EditTool.Arrow
			? ArrowGeometry.Build(first, last, m.Thickness, m.Arrow, m.StartCap, m.LineJoin, sizeScale: m.SizeScale).Points
			: LineGeometry.Outline(first, last, m.Thickness, m.StartCap, m.EndCap));
		if (path.PointCount == 0) return;
		using (var brush = StrokeBrush(m, path.GetBounds())) g.FillPath(brush, path);
		if (!m.Tool.UsesOutline() || m.OutlineWidth <= 0) return;
		using var ink = new SolidBrush(m.OutlineColor.F());
		Outline(g, path, ink, m.OutlineWidth, m.StrokeAlignment, m.LineJoin);
	}

	static void Quadratic(GraphicsPath path, PointD from, PointD control, PointD to) => path.AddBezier(from.F(),
		new PointD(from.X + (control.X - from.X) * 2 / 3, from.Y + (control.Y - from.Y) * 2 / 3).F(),
		new PointD(to.X + (control.X - to.X) * 2 / 3, to.Y + (control.Y - to.Y) * 2 / 3).F(), to.F());

	static void DrawShape(Graphics g, AnnotationSnapshot m)
	{
		var shape = m.Tool switch { EditTool.Rectangle => ShapeKind.Rectangle, EditTool.Ellipse => ShapeKind.Ellipse, _ => m.Shape };
		var bounds = m.Bounds.F();
		using var path = new GraphicsPath(FillMode.Winding);
		if (shape == ShapeKind.Rectangle) path.AddRounded(bounds, (float)m.CornerRadius);
		else if (shape == ShapeKind.Ellipse) path.AddEllipse(bounds);
		else
		{
			var geometry = ShapeGeometry.Outline(shape, m.Bounds, m.ShapeOptions);
			foreach (var points in geometry.Subpaths) Poly(path, points, geometry.IsClosed);
			if (geometry.Curves.Count > 0)
			{
				path.StartFigure();
				var at = geometry.Start;
				foreach (var c in geometry.Curves)
				{
					path.AddBezier(at.F(), c.Control1.F(), c.Control2.F(), c.End.F());
					at = c.End;
				}
				path.CloseFigure();
			}
		}
		if (shape.IsFillable())
		{
			using var fill = Gradient(m.FillGradient, bounds) ?? new SolidBrush(m.FillColor.F());
			g.FillPath(fill, path);
		}
		using var stroke = StrokeBrush(m, bounds);
		Outline(g, path, stroke, m.Thickness, shape.IsClosed() ? m.StrokeAlignment : StrokeAlignment.Center, m.LineJoin, m.StartCap);
	}

	static void Outline(Graphics g, GraphicsPath path, Brush brush, double width, StrokeAlignment align = StrokeAlignment.Center,
		StrokeJoin join = StrokeJoin.Round, StrokeCap cap = StrokeCap.Round)
	{
		if (width <= 0) return;
		var saved = g.Save();
		if (align != StrokeAlignment.Center)
		{
			g.SetClip(path, align == StrokeAlignment.Inside ? CombineMode.Intersect : CombineMode.Exclude);
			width *= 2;
		}
		using var pen = new Pen(brush, (float)width)
		{
			MiterLimit = (float)ShapeGeometry.MiterLimit,
			LineJoin = join switch { StrokeJoin.Miter => LineJoin.Miter, StrokeJoin.Bevel => LineJoin.Bevel, _ => LineJoin.Round },
		};
		var end = cap switch { StrokeCap.Butt => LineCap.Flat, StrokeCap.Square => LineCap.Square, _ => LineCap.Round };
		pen.StartCap = end;
		pen.EndCap = end;
		g.DrawPath(pen, path);
		g.Restore(saved);
	}

	static void DrawPointer(Graphics g, AnnotationSnapshot m)
	{
		var pointer = m.Pointer ?? PointerAppearance.Default;
		var box = PointerGeometry.Fit(m.Bounds);
		using var path = new GraphicsPath(FillMode.Winding);
		Poly(path, [.. PointerGeometry.Outline(pointer.Style).Select(p => new PointD(box.X + p.X * box.Width, box.Y + p.Y * box.Height))]);
		if (pointer.Shadow is { Enabled: true } shadow)
			Shadow(g, path, shadow.OffsetX, shadow.OffsetY, shadow.Blur, shadow.Opacity * pointer.Opacity);
		System.Drawing.Color Faded(InkColor c) => System.Drawing.Color.FromArgb(Gdi.Alpha(c.A / 255.0 * pointer.Opacity), c.R, c.G, c.B);
		using var fill = new SolidBrush(Faded(pointer.Fill));
		using var stroke = new SolidBrush(Faded(pointer.Stroke));
		g.FillPath(fill, path);
		Outline(g, path, stroke, pointer.StrokeWidth);
	}

	static void DrawLabel(Graphics g, AnnotationSnapshot m)
	{
		var box = m.TextBoxStyle;
		var area = m.Bounds;
		using var path = new GraphicsPath(FillMode.Winding);
		if (m.Tool == EditTool.Text) path.AddRounded(box.DecoratedBounds(m.Bounds).F(), (float)box.CornerRadius);
		else
		{
			foreach (var contour in CalloutGeometry.Contours(m.Bounds, PhotoTools.Point(m.Points[0]), box.CornerRadius, m.PointerWidth, m.CalloutShape))
			{
				path.StartFigure();
				var at = contour.Start;
				foreach (var s in contour.Segments)
				{
					if (s.Arc is { } arc)
						path.AddArc(PhotoTools.Centered(arc.Center, arc.RadiusX * 2, arc.RadiusY * 2).F(),
							(float)(arc.Start * 180 / Math.PI), (float)(arc.Sweep * 180 / Math.PI));
					else if (s.Control is { } control) Quadratic(path, at, control, s.End);
					else path.AddLine(at.F(), s.End.F());
					at = s.End;
				}
				path.CloseFigure();
			}
			area = m.CalloutInk.Apply(CalloutGeometry.TextArea(m.Bounds, m.CalloutShape, box));
		}
		using (var fill = new SolidBrush(box.BackgroundColor.F())) g.FillPath(fill, path);
		using (var border = new SolidBrush(box.BorderColor.F())) Outline(g, path, border, box.BorderWidth);
		PhotoText.Draw(g, m, area);
	}
}
