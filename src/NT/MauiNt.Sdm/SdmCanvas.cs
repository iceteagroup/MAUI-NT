using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.CompilerServices;
using Microsoft.Maui.Graphics.Text;
using GdiColor = System.Drawing.Color;
using GdiLineCap = System.Drawing.Drawing2D.LineCap;
using GdiLineJoin = System.Drawing.Drawing2D.LineJoin;
using MauiColor = Microsoft.Maui.Graphics.Color;
using Brush = System.Drawing.Brush;
using GdiGraphics = System.Drawing.Graphics;
using ImageFormat = Microsoft.Maui.Graphics.ImageFormat;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using PointF = System.Drawing.PointF;
using SizeF = Microsoft.Maui.Graphics.SizeF;

namespace Microsoft.Maui.Platform.MauiGraphics.Sdm;

/// <summary>
/// A Microsoft.Maui.Graphics <see cref="ICanvas"/> over System.Drawing.Managed (SDM), the fully managed System.Drawing:
/// the same code as the backend's GDI+ canvas (<c>GdiCanvas</c> of Platform.Maui.Graphics.Windows), compiled against
/// SDM instead of System.Drawing.Common, so it draws identically on every OS with no native graphics library.
/// Antialiased paths, fills and strokes, linear and radial gradients, clips, transforms and alpha. Blend modes beyond
/// copy and source-over are not mapped; a fill's shadow is the shape's coverage, blurred and tinted, under it at its offset
/// in device pixels. Text goes through the backend's glyph runs (HarfBuzz outlines), not DrawString.
/// </summary>
public sealed class SdmCanvas : ICanvas
{
	struct State
	{
		public MauiColor Fill;
		public MauiColor Stroke;
		public float StrokeWidth;
		public float Alpha;
		public float[]? Dash;
		public float DashOffset;
		public GdiLineCap Cap;
		public GdiLineJoin Join;
		public float Miter;
		public SizeF ShadowOffset;
		public float ShadowBlur;
		public MauiColor? ShadowColor;
		public bool Copy;
	}

	static readonly ConditionalWeakTable<PathF, GraphicsPath> Paths = new();
	readonly List<(State State, GraphicsState Saved)> _states = new();
	State _state = Initial;
	Paint? _fillPaint;
	RectF _fillPaintRect;

	static readonly State Initial = new() { Fill = Colors.Black, Stroke = Colors.Black, StrokeWidth = 1, Alpha = 1, Miter = 10 };

	public SdmCanvas(GdiGraphics graphics) => Graphics = graphics;

	public GdiGraphics Graphics { get; set; }

	/// <summary>Gets or sets the size of the bitmap <see cref="Graphics"/> draws into, in pixels (for layers).</summary>
	public System.Drawing.Size TargetSize { get; set; }

	public float DisplayScale { get; set; } = 1;

	public float StrokeSize { set => _state.StrokeWidth = value; }

	public float MiterLimit { set => _state.Miter = value; }

	public MauiColor StrokeColor { set => _state.Stroke = value ?? Colors.Transparent; }

	public Microsoft.Maui.Graphics.LineCap StrokeLineCap
	{
		set => _state.Cap = value switch
		{
			Microsoft.Maui.Graphics.LineCap.Round => GdiLineCap.Round,
			Microsoft.Maui.Graphics.LineCap.Square => GdiLineCap.Square,
			_ => GdiLineCap.Flat,
		};
	}

	public Microsoft.Maui.Graphics.LineJoin StrokeLineJoin
	{
		set => _state.Join = value switch
		{
			Microsoft.Maui.Graphics.LineJoin.Round => GdiLineJoin.Round,
			Microsoft.Maui.Graphics.LineJoin.Bevel => GdiLineJoin.Bevel,
			_ => GdiLineJoin.Miter,
		};
	}

	public float[] StrokeDashPattern { set => _state.Dash = value; }

	public float StrokeDashOffset { set => _state.DashOffset = value; }

	public MauiColor FillColor
	{
		set
		{
			_state.Fill = value ?? Colors.Transparent;
			_fillPaint = null;
		}
	}

	public MauiColor FontColor { set { } }

	public IFont Font { set { } }

	public float FontSize { set { } }

	public float Alpha { set => _state.Alpha = value; }

	public bool Antialias { set => Graphics.SmoothingMode = value ? SmoothingMode.AntiAlias : SmoothingMode.None; }

	public BlendMode BlendMode { set => _state.Copy = value is BlendMode.Copy or BlendMode.Clear; }

	public void SaveState() => _states.Add((_state, Graphics.Save()));

	public bool RestoreState()
	{
		if (_states.Count == 0)
			return false;
		var (state, saved) = _states[^1];
		_states.RemoveAt(_states.Count - 1);
		_state = state;
		Graphics.Restore(saved);
		return true;
	}

	public void ResetState()
	{
		while (RestoreState())
		{
		}
	}

	public void SetShadow(SizeF offset, float blur, MauiColor color)
	{
		_state.ShadowOffset = offset;
		_state.ShadowBlur = Math.Max(0, blur);
		_state.ShadowColor = color is null || color.Alpha <= 0 ? null : color;
	}

	public void SetFillPaint(Paint paint, RectF rectangle)
	{
		if (paint is LinearGradientPaint or RadialGradientPaint)
		{
			_fillPaint = paint;
			_fillPaintRect = rectangle;
			return;
		}
		FillColor = paint?.ForegroundColor ?? Colors.Transparent;
	}

	// ── Transforms and clips ───────────────────────────────────────────────

	public void Rotate(float degrees, float x, float y)
	{
		Graphics.TranslateTransform(x, y);
		Graphics.RotateTransform(degrees);
		Graphics.TranslateTransform(-x, -y);
	}

	public void Rotate(float degrees) => Graphics.RotateTransform(degrees);

	public void Scale(float sx, float sy) => Graphics.ScaleTransform(sx, sy);

	public void Translate(float tx, float ty) => Graphics.TranslateTransform(tx, ty);

	public void ConcatenateTransform(Matrix3x2 m)
	{
		using var matrix = new System.Drawing.Drawing2D.Matrix(m.M11, m.M12, m.M21, m.M22, m.M31, m.M32);
		Graphics.MultiplyTransform(matrix, MatrixOrder.Prepend);
	}

	public void ClipPath(PathF path, WindingMode windingMode = WindingMode.NonZero)
	{
		using var clip = (GraphicsPath)PathOf(path).Clone();
		clip.FillMode = windingMode == WindingMode.EvenOdd ? FillMode.Alternate : FillMode.Winding;
		Graphics.SetClip(clip, CombineMode.Intersect);
	}

	public void ClipRectangle(float x, float y, float width, float height) => Graphics.SetClip(new RectangleF(x, y, width, height), CombineMode.Intersect);

	public void SubtractFromClip(float x, float y, float width, float height) => Graphics.SetClip(new RectangleF(x, y, width, height), CombineMode.Exclude);

	// ── Drawing ────────────────────────────────────────────────────────────

	public void FillPath(PathF path, WindingMode windingMode)
	{
		var shape = PathOf(path);
		shape.FillMode = windingMode == WindingMode.EvenOdd ? FillMode.Alternate : FillMode.Winding;
		Fill(shape);
	}

	public void DrawPath(PathF path) => Stroke(PathOf(path));

	public void DrawLine(float x1, float y1, float x2, float y2)
	{
		using var path = new GraphicsPath();
		path.AddLine(x1, y1, x2, y2);
		Stroke(path);
	}

	public void DrawArc(float x, float y, float width, float height, float startAngle, float endAngle, bool clockwise, bool closed)
	{
		var path = new PathF();
		path.AddArc(x, y, x + width, y + height, startAngle, endAngle, clockwise);
		if (closed)
			path.Close();
		using var shape = Convert(path);
		Stroke(shape);
	}

	public void FillArc(float x, float y, float width, float height, float startAngle, float endAngle, bool clockwise)
	{
		var path = new PathF();
		path.AddArc(x, y, x + width, y + height, startAngle, endAngle, clockwise);
		path.Close();
		using var shape = Convert(path);
		Fill(shape);
	}

	public void DrawRectangle(float x, float y, float width, float height)
	{
		using var path = new GraphicsPath();
		path.AddRectangle(new RectangleF(x, y, width, height));
		Stroke(path);
	}

	public void FillRectangle(float x, float y, float width, float height)
	{
		using var path = new GraphicsPath();
		path.AddRectangle(new RectangleF(x, y, width, height));
		Fill(path);
	}

	public void DrawRoundedRectangle(float x, float y, float width, float height, float cornerRadius)
	{
		using var path = RoundedRectangle(x, y, width, height, cornerRadius);
		Stroke(path);
	}

	public void FillRoundedRectangle(float x, float y, float width, float height, float cornerRadius)
	{
		using var path = RoundedRectangle(x, y, width, height, cornerRadius);
		Fill(path);
	}

	public void DrawEllipse(float x, float y, float width, float height)
	{
		using var path = new GraphicsPath();
		path.AddEllipse(x, y, width, height);
		Stroke(path);
	}

	public void FillEllipse(float x, float y, float width, float height)
	{
		using var path = new GraphicsPath();
		path.AddEllipse(x, y, width, height);
		Fill(path);
	}

	public void DrawString(string value, float x, float y, HorizontalAlignment horizontalAlignment)
	{
	}

	public void DrawString(string value, float x, float y, float width, float height, HorizontalAlignment horizontalAlignment, VerticalAlignment verticalAlignment, TextFlow textFlow = TextFlow.ClipBounds, float lineSpacingAdjustment = 0)
	{
	}

	public void DrawText(IAttributedText value, float x, float y, float width, float height)
	{
	}

	public void DrawImage(Microsoft.Maui.Graphics.IImage image, float x, float y, float width, float height)
	{
		if (image is not SdmImage { Bitmap: { } bitmap } || width <= 0 || height <= 0)
			return;
		Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
		Graphics.CompositingMode = _state.Copy ? CompositingMode.SourceCopy : CompositingMode.SourceOver;
		var destination = new RectangleF(x, y, width, height);
		if (_state.Alpha >= 1)
		{
			Graphics.DrawImage(bitmap, destination);
			return;
		}
		using var attributes = new ImageAttributes();
		attributes.SetColorMatrix(new ColorMatrix { Matrix33 = _state.Alpha });
		Graphics.DrawImage(bitmap, [destination.Location, new PointF(destination.Right, destination.Top), new PointF(destination.Left, destination.Bottom)],
			new RectangleF(0, 0, bitmap.Width, bitmap.Height), GraphicsUnit.Pixel, attributes);
	}

	public SizeF GetStringSize(string value, IFont font, float fontSize) => new(value.Length * fontSize * 0.55f, fontSize * 1.2f);

	public SizeF GetStringSize(string value, IFont font, float fontSize, HorizontalAlignment horizontalAlignment, VerticalAlignment verticalAlignment)
		=> GetStringSize(value, font, fontSize);

	// ── Helpers ────────────────────────────────────────────────────────────

	GdiColor ToGdi(MauiColor color, float alpha = 1)
		=> GdiColor.FromArgb(Clamp(color.Alpha * _state.Alpha * alpha), Clamp(color.Red), Clamp(color.Green), Clamp(color.Blue));

	static int Clamp(float v) => Math.Clamp((int)MathF.Round(v * 255), 0, 255);

	void Fill(GraphicsPath shape)
	{
		Graphics.CompositingMode = _state.Copy ? CompositingMode.SourceCopy : CompositingMode.SourceOver;
		if (_state.ShadowColor is { } shadow)
			FillShadow(shape, shadow);
		using var brush = CreateBrush(shape);
		Graphics.FillPath(brush, shape);
		_fillPaint = null;
	}

	/// <summary>
	/// The shadow of a fill: the shape's coverage in device pixels, blurred (the blur is twice the Gaussian sigma, as
	/// the player passes it), tinted and drawn at the shadow's offset, which is in device pixels too.
	/// </summary>
	void FillShadow(GraphicsPath shape, MauiColor shadow)
	{
		using var device = (GraphicsPath)shape.Clone();
		using (var toDevice = Graphics.Transform)
			device.Transform(toDevice);
		var sigma = SdmShadow.Sigma(_state.ShadowBlur / 2);
		var deviceBounds = device.GetBounds();
		var bounds = Rectangle.FromLTRB((int)Math.Floor(deviceBounds.Left) - 1, (int)Math.Floor(deviceBounds.Top) - 1,
			(int)Math.Ceiling(deviceBounds.Right) + 1, (int)Math.Ceiling(deviceBounds.Bottom) + 1);
		// A caster of modest size is blurred whole and kept (SdmShadowCache): the same shadow serves while it moves by
		// whole pixels, partly visible or not. A larger one is cut to what the target shows and blurred each time.
		var extent = SdmShadow.Extent(bounds.Width, bounds.Height, sigma);
		var cache = bounds.Width > 0 && bounds.Height > 0 && (long)extent.Width * extent.Height <= SdmShadowCache.MaxPixels;
		if (!TargetSize.IsEmpty)
		{
			var visible = new Rectangle(System.Drawing.Point.Empty, TargetSize);
			var pad = SdmShadow.Pad(sigma);
			visible.Inflate((int)Math.Ceiling(Math.Abs(_state.ShadowOffset.Width)) + pad, (int)Math.Ceiling(Math.Abs(_state.ShadowOffset.Height)) + pad);
			if (!visible.IntersectsWith(bounds))
				return;
			if (!cache)
				bounds.Intersect(visible);
		}
		if (!SdmShadow.Fits(bounds.Width, bounds.Height, sigma))
			return;
		var color = ToGdi(shadow);
		Bitmap? cast;
		Bitmap? owned = null;
		if (cache)
			cast = SdmShadowCache.Shared.GetOrCreate(device, bounds, sigma, color, () => Cast(device, bounds, sigma, color));
		else
			cast = owned = Cast(device, bounds, sigma, color);
		if (cast is null)
			return;
		try
		{
			var offset = SdmShadow.Pad(sigma);
			var location = new System.Drawing.Point(bounds.X - offset + (int)MathF.Round(_state.ShadowOffset.Width), bounds.Y - offset + (int)MathF.Round(_state.ShadowOffset.Height));
			using var clip = SdmShadow.DeviceClip(Graphics);
			SdmShadow.Draw(Graphics, cast, new Rectangle(location, SdmShadow.Extent(bounds.Width, bounds.Height, sigma)), clip);
		}
		finally
		{
			owned?.Dispose();
		}
	}

	// The blurred, tinted coverage of a device path inside its pixel box.
	static Bitmap? Cast(GraphicsPath device, Rectangle bounds, float sigma, GdiColor color)
	{
		using var coverage = new Bitmap(bounds.Width, bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
		using (var graphics = SdmGraphics.CreateGraphics(coverage))
		{
			graphics.TranslateTransform(-bounds.X, -bounds.Y);
			using var black = new SolidBrush(GdiColor.Black);
			graphics.FillPath(black, device);
		}
		return SdmShadow.Create(coverage, sigma, color);
	}

	Brush CreateBrush(GraphicsPath shape)
	{
		var r = _fillPaintRect;
		switch (_fillPaint)
		{
			case LinearGradientPaint linear when linear.GradientStops.Length > 0:
			{
				var start = new PointF(r.X + (float)linear.StartPoint.X * r.Width, r.Y + (float)linear.StartPoint.Y * r.Height);
				var end = new PointF(r.X + (float)linear.EndPoint.X * r.Width, r.Y + (float)linear.EndPoint.Y * r.Height);
				if (start == end)
					break;
				// GDI+ repeats a linear gradient past its ends: the line is stretched to cover the shape, the stops squeezed to match.
				var (from, to, stops) = Extend(start, end, shape.GetBounds(), linear.GradientStops);
				var brush = new System.Drawing.Drawing2D.LinearGradientBrush(from, to, GdiColor.Black, GdiColor.Black);
				brush.InterpolationColors = Blend(stops, reverse: false);
				return brush;
			}
			case RadialGradientPaint radial when radial.GradientStops.Length > 0:
			{
				var cx = r.X + (float)radial.Center.X * r.Width;
				var cy = r.Y + (float)radial.Center.Y * r.Height;
				var radius = (float)radial.Radius * Math.Max(r.Width, r.Height);
				if (radius <= 0)
					break;
				var ellipse = new GraphicsPath();
				ellipse.AddEllipse(cx - radius, cy - radius, radius * 2, radius * 2);
				var brush = new PathGradientBrush(ellipse) { CenterPoint = new PointF(cx, cy) };
				// A path gradient runs from its edge (0) to its center (1): the stops reversed.
				brush.InterpolationColors = Blend(radial.GradientStops.Select(s => (s.Offset, s.Color ?? Colors.Transparent)).ToArray(), reverse: true);
				return brush;
			}
		}
		return new SolidBrush(ToGdi(_state.Fill));
	}

	static (PointF From, PointF To, (float Offset, MauiColor Color)[] Stops) Extend(PointF start, PointF end, RectangleF bounds, PaintGradientStop[] stops)
	{
		var dx = end.X - start.X;
		var dy = end.Y - start.Y;
		var lengthSquared = dx * dx + dy * dy;
		float Project(float x, float y) => ((x - start.X) * dx + (y - start.Y) * dy) / lengthSquared;
		var corners = new[] { Project(bounds.Left, bounds.Top), Project(bounds.Right, bounds.Top), Project(bounds.Left, bounds.Bottom), Project(bounds.Right, bounds.Bottom) };
		var min = Math.Min(0, corners.Min()) - 0.01f;
		var max = Math.Max(1, corners.Max()) + 0.01f;
		var span = max - min;
		var ordered = stops.OrderBy(s => s.Offset).ToArray();
		var list = new List<(float, MauiColor)> { (0, ordered[0].Color ?? Colors.Transparent) };
		list.AddRange(ordered.Select(s => ((Math.Clamp(s.Offset, 0, 1) - min) / span, s.Color ?? Colors.Transparent)));
		list.Add((1, ordered[^1].Color ?? Colors.Transparent));
		return (new PointF(start.X + dx * min, start.Y + dy * min), new PointF(start.X + dx * max, start.Y + dy * max), list.ToArray());
	}

	ColorBlend Blend((float Offset, MauiColor Color)[] stops, bool reverse)
	{
		var ordered = stops.Select(s => (Offset: Math.Clamp(reverse ? 1 - s.Offset : s.Offset, 0, 1), s.Color)).OrderBy(s => s.Offset).ToList();
		// A blend starts at 0 and ends at 1.
		if (ordered[0].Offset > 0)
			ordered.Insert(0, (0, ordered[0].Color));
		if (ordered[^1].Offset < 1)
			ordered.Add((1, ordered[^1].Color));
		return new ColorBlend(ordered.Count)
		{
			Colors = ordered.Select(s => ToGdi(s.Color)).ToArray(),
			Positions = ordered.Select(s => s.Offset).ToArray(),
		};
	}

	void Stroke(GraphicsPath shape)
	{
		Graphics.CompositingMode = _state.Copy ? CompositingMode.SourceCopy : CompositingMode.SourceOver;
		using var pen = new Pen(ToGdi(_state.Stroke), _state.StrokeWidth)
		{
			StartCap = _state.Cap,
			EndCap = _state.Cap,
			LineJoin = _state.Join,
			MiterLimit = _state.Miter,
		};
		if (_state.Dash is { Length: > 0 } dash && dash.All(d => d > 0))
		{
			// GDI+ dash lengths are in stroke widths, as Maui.Graphics' are.
			pen.DashPattern = dash;
			pen.DashOffset = _state.DashOffset;
		}
		// Strokes on the pixel grid of the fills: SDM draws them half a pixel off by default, which blurs one-pixel outlines.
		var strict = Graphics.StrictPixelOffset;
		Graphics.StrictPixelOffset = true;
		Graphics.DrawPath(pen, shape);
		Graphics.StrictPixelOffset = strict;
	}

	static GraphicsPath PathOf(PathF path)
	{
		if (Paths.TryGetValue(path, out var cached))
			return cached;
		var converted = Convert(path);
		Paths.AddOrUpdate(path, converted);
		return converted;
	}

	static GraphicsPath Convert(PathF path)
	{
		var result = new GraphicsPath(FillMode.Winding);
		var source = path.SegmentTypes.Any(t => t == PathOperation.Arc) ? path.GetFlattenedPath() : path;
		var points = source.Points.ToArray();
		var p = 0;
		var last = PointF.Empty;
		foreach (var type in source.SegmentTypes)
		{
			switch (type)
			{
				case PathOperation.Move when p < points.Length:
					result.StartFigure();
					last = new PointF(points[p].X, points[p].Y);
					p++;
					break;
				case PathOperation.Line when p < points.Length:
				{
					var to = new PointF(points[p].X, points[p].Y);
					p++;
					result.AddLine(last, to);
					last = to;
					break;
				}
				case PathOperation.Quad when p + 1 < points.Length:
				{
					var c = new PointF(points[p].X, points[p].Y);
					var to = new PointF(points[p + 1].X, points[p + 1].Y);
					p += 2;
					// The quadratic's control points, elevated to a cubic.
					result.AddBezier(last,
						new PointF(last.X + 2f / 3 * (c.X - last.X), last.Y + 2f / 3 * (c.Y - last.Y)),
						new PointF(to.X + 2f / 3 * (c.X - to.X), to.Y + 2f / 3 * (c.Y - to.Y)), to);
					last = to;
					break;
				}
				case PathOperation.Cubic when p + 2 < points.Length:
				{
					var c1 = new PointF(points[p].X, points[p].Y);
					var c2 = new PointF(points[p + 1].X, points[p + 1].Y);
					var to = new PointF(points[p + 2].X, points[p + 2].Y);
					p += 3;
					result.AddBezier(last, c1, c2, to);
					last = to;
					break;
				}
				case PathOperation.Close:
					result.CloseFigure();
					break;
			}
		}
		return result;
	}

	static GraphicsPath RoundedRectangle(float x, float y, float width, float height, float radius)
	{
		var path = new GraphicsPath();
		var r = Math.Max(0, Math.Min(radius, Math.Min(width, height) / 2));
		if (r <= 0)
		{
			path.AddRectangle(new RectangleF(x, y, width, height));
			return path;
		}
		var d = r * 2;
		path.AddArc(x, y, d, d, 180, 90);
		path.AddArc(x + width - d, y, d, d, 270, 90);
		path.AddArc(x + width - d, y + height - d, d, d, 0, 90);
		path.AddArc(x, y + height - d, d, d, 90, 90);
		path.CloseFigure();
		return path;
	}
}

/// <summary>A bitmap as an SDM image (32bpp premultiplied ARGB: BGRA in memory).</summary>
public sealed class SdmImage : Microsoft.Maui.Graphics.IImage
{
	internal SdmImage(RenderBitmap bitmap)
	{
		Bitmap = new Bitmap(bitmap.Width, bitmap.Height, PixelFormat.Format32bppPArgb);
		var data = Bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
		try
		{
			// RGBA to the bitmap's BGRA: one swap of red and blue, row by row into the bitmap's stride.
			var rowBytes = bitmap.Width * 4;
			var row = new byte[rowBytes];
			for (var y = 0; y < bitmap.Height; y++)
			{
				Array.Copy(bitmap.Pixels, y * rowBytes, row, 0, rowBytes);
				SdmGraphics.SwapRedBlue(row);
				System.Runtime.InteropServices.Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, rowBytes);
			}
		}
		finally
		{
			Bitmap.UnlockBits(data);
		}
		Width = bitmap.Width;
		Height = bitmap.Height;
	}

	internal Bitmap? Bitmap { get; private set; }

	public float Width { get; }

	public float Height { get; }

	public Microsoft.Maui.Graphics.IImage Downsize(float maxWidthOrHeight, bool disposeOriginal = false) => this;

	public Microsoft.Maui.Graphics.IImage Downsize(float maxWidth, float maxHeight, bool disposeOriginal = false) => this;

	public Microsoft.Maui.Graphics.IImage Resize(float width, float height, ResizeMode resizeMode = ResizeMode.Fit, bool disposeOriginal = false) => this;

	public void Save(Stream stream, ImageFormat format = ImageFormat.Png, float quality = 1) => throw new NotSupportedException();

	public Task SaveAsync(Stream stream, ImageFormat format = ImageFormat.Png, float quality = 1) => throw new NotSupportedException();

	public Microsoft.Maui.Graphics.IImage ToPlatformImage() => this;

	public void Draw(ICanvas canvas, RectF dirtyRect) => canvas.DrawImage(this, dirtyRect.X, dirtyRect.Y, Width, Height);

	public void Dispose()
	{
		Bitmap?.Dispose();
		Bitmap = null;
	}
}

