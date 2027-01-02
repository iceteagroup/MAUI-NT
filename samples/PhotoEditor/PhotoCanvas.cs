// Copyright (c) 2026 James Montemagno. Ported to MAUI NT and System.Drawing.Managed by Ice Tea Group LLC.
// Licensed under the MIT license (samples/PhotoEditor.Engine/TinyClips/LICENSE).

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using TinyClips.Core.Capture;
using TinyClips.Core.Editing;
using TinyClips.Photo;
using static TinyClips.Core.Editing.RotatableAnnotationGeometry;
using Bitmap = System.Drawing.Bitmap;
using LineCap = System.Drawing.Drawing2D.LineCap;
using LineJoin = System.Drawing.Drawing2D.LineJoin;
using Pen = System.Drawing.Pen;
using SDColor = System.Drawing.Color;
using SDGraphics = System.Drawing.Graphics;
using SDPoint = System.Drawing.PointF;
using SDRect = System.Drawing.RectangleF;
using SolidBrush = System.Drawing.SolidBrush;
using Vector2 = System.Numerics.Vector2;

namespace PhotoEditor;

/// <summary>A floating panel over the canvas, in its coordinates: the canvas draws it as frosted glass.</summary>
readonly record struct GlassPane(Rect Bounds, double Radius);

/// <summary>
/// The picture being edited, with the selection's handles, the crop frame, and the gestures: one finger or the mouse draws, moves and
/// resizes; two fingers or the wheel zoom and pan. It draws the scene with System.Drawing.Managed into a bitmap of the view's own pixels.
/// </summary>
sealed class PhotoCanvas : GraphicsView, IDrawable
{
	enum Grip { None, Draw, Move, TopLeft, TopRight, BottomLeft, BottomRight, Rotate, Start, End, Bend, Tip }

	sealed record Drag(PointD Start, Grip Grip, Layer Layer)
	{
		public List<Vector2> Trail { get; } = [PhotoTools.Vector(Start)];
		public PointD End { get; set; } = Start;
		public int Dx => (int)Math.Round(End.X - Start.X);
		public int Dy => (int)Math.Round(End.Y - Start.Y);
	}

	/// <summary>What the cached base (the background, the photo and the spotlight) was drawn from.</summary>
	sealed record BaseKey(PhotoAsset Source, PhotoAsset? Backdrop, PixelRect Visible, ScreenshotLookCanvas Style, AnnotationSnapshot? Light,
		SDRect Frame, double Scale, int Width, int Height);

	static readonly SDColor Accent = SDColor.FromArgb(7, 92, 199);
	static readonly SDColor Surround = SDColor.FromArgb(232, 235, 242);

	readonly PhotoRenderer _renderer = new();
	readonly Dictionary<long, SDPoint> _pointers = [];
	PhotoScene _scene;
	ExportFrameLayout _layout;
	MgView? _node;
	double _zoom = 1, _density = 1;
	SDPoint _pan, _center, _origin;
	bool _panning;
	Drag? _drag;
	(CropDragMode Mode, PointD Start, PixelRect? Before)? _cropDrag;

	Bitmap? _frame, _base;
	BaseKey? _baseKey;
	AnnotationSnapshot[] _baseMasks = [];
	byte[] _pixels = [];
	MgGraphicsImage? _image, _previous;
	bool _stale = true;

	double AvailableWidth => Math.Max(48, Width - Insets.HorizontalThickness);
	double AvailableHeight => Math.Max(48, Height - Insets.VerticalThickness);
	double FitScale => Math.Min(AvailableWidth / _layout.FrameSize.Width, AvailableHeight / _layout.FrameSize.Height);
	double ViewScale => FitScale * _zoom;

	/// <summary>The part of the view the toolbars cover: a picture that fits stays clear of it.</summary>
	public Thickness Insets { get; set { if (field == value) return; field = value; Refresh(); Zoomed?.Invoke(); } }
	public IReadOnlyList<GlassPane> Glass { get; set { field = value; Refresh(); } } = [];
	public PixelRect? ProposedCrop { get; set { field = value; Refresh(); } }
	public bool LockShape { get; set; } = true;
	public EditTool Tool { get; private set; }
	public bool Cropping => Tool == EditTool.Crop;
	public AnnotationSnapshot? Template { get; set; }
	public Layer? Selected { get; private set; }
	public bool IsFit => Math.Abs(_zoom - 1) < .001 && Math.Abs(_pan.X) + Math.Abs(_pan.Y) < 1;
	public double PixelScale => ViewScale * _density;

	/// <summary>The time the last frame took, in milliseconds.</summary>
	public double LastFrame { get; private set; }

	public event Action<Layer>? Edited;
	public event Action<Layer?>? Picked;
	public event Action<Layer>? Opened;
	public event Action? Zoomed;
	public event Action? CropChanged;
	public event Action<string>? KeyPressed;

	public PhotoCanvas(PhotoScene scene)
	{
		_scene = scene;
		_layout = scene.Layout();
		Drawable = this;
		BackgroundColor = Colors.Transparent;
		AutomationId = "Canvas";
		SemanticProperties.SetDescription(this, "Picture");
		SizeChanged += (_, _) => { Refresh(); Zoomed?.Invoke(); };
	}

	// A GraphicsView's own events have one finger and no wheel; its drawn node has them all.
	protected override void OnHandlerChanged()
	{
		base.OnHandlerChanged();
		if (_node is { } old)
		{
			old.PointerPressed -= OnPressed;
			old.PointerMoved -= OnMoved;
			old.PointerReleased -= OnReleased;
			old.PointerCanceled -= OnCanceled;
			old.PointerWheel -= OnWheel;
			old.KeyDown -= OnKey;
		}
		_node = Handler?.PlatformView as MgView;
		if (_node is not { } node) return;
		node.IsFocusable = true;
		node.PointerPressed += OnPressed;
		node.PointerMoved += OnMoved;
		node.PointerReleased += OnReleased;
		node.PointerCanceled += OnCanceled;
		node.PointerWheel += OnWheel;
		node.KeyDown += OnKey;
	}

	public void Show(PhotoScene next, EditTool tool, Guid? selected = null)
	{
		var reset = next.Crop != _scene.Crop || next.Source != _scene.Source || Cropping != (tool == EditTool.Crop);
		CancelGesture();
		if (tool == EditTool.Crop && !Cropping) ProposedCrop = next.Crop;
		Tool = tool;
		// The whole photo while it is cropped, with its masks: what they hide stays hidden.
		_scene = Cropping ? PhotoScene.Open(next.Source) with { Layers = [.. next.Layers.Where(l => l.Mark.Tool == EditTool.Redact)] } : next;
		Selected = Cropping ? null : next.Layers.FirstOrDefault(l => l.Id == selected);
		_layout = _scene.Layout();
		if (reset) Fit();
		Refresh();
	}

	public void Refresh()
	{
		_stale = true;
		Invalidate();
	}

	public void Fit() { _zoom = 1; _pan = default; Refresh(); Zoomed?.Invoke(); }

	public void ActualSize() { _zoom = 1 / (FitScale * _density); _pan = default; Refresh(); Zoomed?.Invoke(); }

	PointD ToImage(SDPoint p) => new((p.X - _origin.X) / ViewScale, (p.Y - _origin.Y) / ViewScale);

	SDPoint ToView(PointD p) => new(_origin.X + (float)(p.X * ViewScale), _origin.Y + (float)(p.Y * ViewScale));

	SDRect ToView(RectD b) => new(ToView(new PointD(b.Left, b.Top)), new((float)(b.Width * ViewScale), (float)(b.Height * ViewScale)));

	/// <summary>Where a point of the photo is in the view (for the checks).</summary>
	internal Point Locate(double x, double y)
	{
		Arrange();
		var p = ToView(new PointD(x, y));
		return new(p.X, p.Y);
	}

	ScreenshotCropLayout CropLayout => new(_scene.Image, _scene.Source.Width, _scene.Source.Height, ViewScale * .4);

	// ── Drawing ───────────────────────────────────────────────────────────

	SDRect Arrange()
	{
		_center = new((float)(Insets.Left + AvailableWidth / 2), (float)(Insets.Top + AvailableHeight / 2));
		var hw = (float)(_layout.FrameSize.Width * ViewScale / 2);
		var hh = (float)(_layout.FrameSize.Height * ViewScale / 2);
		_pan = new(Math.Clamp(_pan.X, -hw, hw), Math.Clamp(_pan.Y, -hh, hh));
		var frame = new SDRect(_center.X + _pan.X - hw, _center.Y + _pan.Y - hh, 2 * hw, 2 * hh);
		_origin = new(frame.X + (float)((_layout.ImageBounds.X - _scene.Visible.X) * ViewScale), frame.Y + (float)((_layout.ImageBounds.Y - _scene.Visible.Y) * ViewScale));
		return frame;
	}

	void IDrawable.Draw(ICanvas canvas, RectF bounds)
	{
		if (Width <= 0 || Height <= 0) return;
		var density = _node?.Root?.Host.Scale ?? 1;
		int width = Math.Max(1, (int)Math.Round(Width * density)), height = Math.Max(1, (int)Math.Round(Height * density));
		if (_stale || _image is null || density != _density || _image.Width != width || _image.Height != height)
		{
			var started = System.Diagnostics.Stopwatch.GetTimestamp();
			_density = density;
			Render(width, height);
			_stale = false;
			LastFrame = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
		}
		canvas.DrawImage(_image, 0, 0, (float)(width / density), (float)(height / density));
	}

	void Render(int width, int height)
	{
		if (_frame is null || _frame.Width != width || _frame.Height != height)
		{
			_frame?.Dispose();
			_frame = Gdi.Canvas(width, height);
		}
		var frame = Arrange();
		var active = _drag is null ? Selected : Preview(_drag);
		var showing = _drag is null || active is null ? _scene : _scene.Put(active);
		DrawBase(showing, frame, width, height);
		using (var g = Gdi.Open(_frame))
		{
			g.CompositingMode = CompositingMode.SourceCopy;
			g.DrawImageUnscaled(_base!, 0, 0);
			g.CompositingMode = CompositingMode.SourceOver;
			g.ScaleTransform((float)_density, (float)_density);
			var saved = g.Save();
			g.TranslateTransform(frame.X, frame.Y);
			g.ScaleTransform((float)ViewScale, (float)ViewScale);
			_renderer.DrawMarks(g, showing, _layout, PixelScale, interactive: _drag is not null || _panning);
			g.Restore(saved);
			if (Cropping) DrawCrop(g);
			else if (active is not null && !(active.Mark.Tool == EditTool.Pen && _drag?.Grip == Grip.Draw)) DrawSelection(g, active.Mark);
			foreach (var pane in Glass) DrawGlass(g, pane);
		}
		Hand(width, height);
	}

	void DrawBase(PhotoScene scene, SDRect frame, int width, int height)
	{
		var light = scene.Layers.FirstOrDefault(l => l.Mark.Tool == EditTool.Spotlight)?.Mark;
		var key = new BaseKey(scene.Source, scene.Backdrop, scene.Visible, scene.Style.Canvas, light, frame, PixelScale, width, height);
		var masks = scene.Layers.Where(l => l.Mark.Tool == EditTool.Redact).Select(l => l.Mark);
		if (_base is not null && key == _baseKey && masks.SequenceEqual(_baseMasks)) return;
		if (_base is null || _base.Width != width || _base.Height != height)
		{
			_base?.Dispose();
			_base = Gdi.Canvas(width, height);
		}
		using var g = Gdi.Open(_base);
		g.Clear(Surround);
		g.ScaleTransform((float)_density, (float)_density);
		g.TranslateTransform(frame.X, frame.Y);
		g.ScaleTransform((float)ViewScale, (float)ViewScale);
		if (scene.Style.Canvas.Backdrop == LookBackdrop.None)
			DrawCheckers(g, frame);
		_renderer.DrawBase(g, scene, _layout, PixelScale);
		_baseKey = key;
		_baseMasks = [.. masks];
	}

	// A transparent frame.
	void DrawCheckers(SDGraphics g, SDRect frame)
	{
		var saved = g.Save();
		g.ResetTransform();
		g.SmoothingMode = SmoothingMode.None;
		g.ScaleTransform((float)_density, (float)_density);
		using var light = new SolidBrush(SDColor.White);
		using var dark = new HatchBrush(HatchStyle.LargeCheckerBoard, SDColor.FromArgb(222, 226, 234), SDColor.White);
		g.FillRectangle(light, frame);
		g.FillRectangle(dark, frame);
		g.Restore(saved);
	}

	/// <summary>Hands the frame to MAUI's canvas, which takes RGBA pixels, not a System.Drawing bitmap.</summary>
	void Hand(int width, int height)
	{
		if (_pixels.Length != width * height * 4) _pixels = new byte[width * height * 4];
		var data = _frame!.LockBits(new(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
		try
		{
			for (var y = 0; y < height; y++)
				Marshal.Copy(data.Scan0 + y * data.Stride, _pixels, y * width * 4, width * 4);
		}
		finally
		{
			_frame.UnlockBits(data);
		}
		var pixels = MemoryMarshal.Cast<byte, uint>(_pixels.AsSpan());
		var vectors = MemoryMarshal.Cast<uint, Vector<uint>>(pixels);
		Vector<uint> keep = new(0xFF00FF00), low = new(0xFF);
		for (var i = 0; i < vectors.Length; i++)
		{
			var v = vectors[i];
			vectors[i] = (v & keep) | ((v & low) << 16) | ((v >> 16) & low);
		}
		for (var i = vectors.Length * Vector<uint>.Count; i < pixels.Length; i++)
		{
			var v = pixels[i];
			pixels[i] = (v & 0xFF00FF00) | ((v & 0xFF) << 16) | ((v >> 16) & 0xFF);
		}
		// The frame on the screen may still be drawn from the last one.
		_previous?.Dispose();
		_previous = _image;
		_image = new MgGraphicsImage(RenderImage.FromPixels(width, height, _pixels));
	}

	/// <summary>Frosted glass: what is under the panel blurred, a light tint, a shadow and a bright edge.</summary>
	void DrawGlass(SDGraphics g, GlassPane pane)
	{
		var b = pane.Bounds;
		var bounds = new SDRect((float)b.X, (float)b.Y, (float)b.Width, (float)b.Height);
		var area = System.Drawing.Rectangle.Ceiling(new SDRect((float)(b.X * _density) - 1, (float)(b.Y * _density) - 1, (float)(b.Width * _density) + 2, (float)(b.Height * _density) + 2));
		area.Intersect(new(0, 0, _frame!.Width, _frame.Height));
		if (area.Width <= 0 || area.Height <= 0) return;
		using var behind = _frame.Clone(area, PixelFormat.Format32bppPArgb);
		ImageEffects.GaussianBlur(behind, new(0, 0, area.Width, area.Height), (float)(14 * _density), BlurEdgeMode.Duplicate);
		using var path = Gdi.Rounded(bounds, pane.Radius);
		ImageEffects.DropShadow(g, path, SDColor.FromArgb(46, 10, 20, 50), 9, new(0, 3));
		using (var brush = new System.Drawing.TextureBrush(behind, WrapMode.Clamp))
		{
			brush.ScaleTransform((float)(1 / _density), (float)(1 / _density));
			brush.TranslateTransform(area.X, area.Y);
			g.FillPath(brush, path);
		}
		using (var tint = new SolidBrush(SDColor.FromArgb(140, 246, 248, 255))) g.FillPath(tint, path);
		bounds.Inflate(-.5f, -.5f);
		using var edge = Gdi.Rounded(bounds, pane.Radius - .5);
		using var pen = new Pen(SDColor.FromArgb(150, 255, 255, 255), 1);
		g.DrawPath(pen, edge);
	}

	static void Circle(SDGraphics g, SDColor color, SDPoint p, float radius)
	{
		using var brush = new SolidBrush(color);
		g.FillEllipse(brush, p.X - radius, p.Y - radius, 2 * radius, 2 * radius);
	}

	void Outline(SDGraphics g, IReadOnlyList<PointD> corners)
	{
		SDPoint[] points = [ToView(corners[0]), ToView(corners[1]), ToView(corners[3]), ToView(corners[2])];
		using var halo = new Pen(SDColor.White, 3);
		using var line = new Pen(Accent, 1.2f);
		g.DrawPolygon(halo, points);
		g.DrawPolygon(line, points);
	}

	void DrawSelection(SDGraphics g, AnnotationSnapshot mark)
	{
		if (mark.Tool is not (EditTool.Arrow or EditTool.Line)) Outline(g, Corners(mark.Bounds, mark.Rotation));
		foreach (var (grip, point) in Handles(mark))
		{
			var p = ToView(point);
			if (grip == Grip.Rotate)
			{
				using var stem = new Pen(Accent, 2);
				g.DrawLine(stem, ToView(RotationHandle(mark.Bounds, mark.Rotation, 0)), p);
			}
			var special = grip is Grip.Rotate or Grip.Bend or Grip.Tip;
			Circle(g, special ? SDColor.White : Accent, p, 7);
			Circle(g, special ? Accent : SDColor.White, p, 5);
		}
	}

	void DrawCrop(SDGraphics g)
	{
		var b = CropLayout.Bounds(ProposedCrop);
		var rect = ToView(b);
		using (var shade = new SolidBrush(SDColor.FromArgb(150, 0, 0, 0)))
		using (var around = new GraphicsPath(FillMode.Alternate))
		{
			around.AddRectangle(ToView(_scene.Image));
			around.AddRectangle(rect);
			g.FillPath(shade, around);
		}
		using (var thirds = new Pen(SDColor.FromArgb(165, 255, 255, 255), 1))
			for (var i = 1; i < 3; i++)
			{
				float x = rect.Left + i * rect.Width / 3, y = rect.Top + i * rect.Height / 3;
				g.DrawLine(thirds, x, rect.Top, x, rect.Bottom);
				g.DrawLine(thirds, rect.Left, y, rect.Right, y);
			}
		Outline(g, Corners(b, 0));
		var center = ToView(b.Center);
		foreach (var corner in Corners(b, 0))
		{
			var p = ToView(corner);
			var x = (center.X > p.X ? 1 : -1) * Math.Min(22, rect.Width / 3);
			var y = (center.Y > p.Y ? 1 : -1) * Math.Min(22, rect.Height / 3);
			foreach (var (color, width) in new[] { (Accent, 6f), (SDColor.White, 3f) })
			{
				using var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
				g.DrawLines(pen, [new SDPoint(p.X + x, p.Y), p, new SDPoint(p.X, p.Y + y)]);
			}
		}
	}

	IEnumerable<(Grip Grip, PointD Point)> Handles(AnnotationSnapshot mark)
	{
		if (mark.Tool is EditTool.Arrow or EditTool.Line)
		{
			PointD start = PhotoTools.Point(mark.Points[0]), end = PhotoTools.Point(mark.Points[^1]);
			yield return (Grip.Start, start);
			yield return (Grip.End, end);
			if (mark.Tool == EditTool.Arrow) yield return (Grip.Bend, ArrowGeometry.Handle(start, end, mark.Arrow.Bend));
			yield break;
		}
		var corners = Corners(mark.Bounds, mark.Rotation);
		for (var i = 0; i < 4; i++) yield return (Grip.TopLeft + i, corners[i]);
		if (mark.Tool is not (EditTool.Redact or EditTool.Spotlight or EditTool.Magnify or EditTool.Counter))
			yield return (Grip.Rotate, RotationHandle(mark.Bounds, mark.Rotation, 26 / ViewScale));
		if (mark.Tool == EditTool.Callout) yield return (Grip.Tip, Rotate(PhotoTools.Point(mark.Points[0]), mark.Bounds.Center, mark.Rotation));
	}

	// ── Input ─────────────────────────────────────────────────────────────

	static SDPoint At(MgPointerEventArgs e) => new((float)e.Position.X, (float)e.Position.Y);

	static float Length(SDPoint a, SDPoint b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

	void OnPressed(object? sender, MgPointerEventArgs e)
	{
		e.Handled = true;
		var p = At(e);
		_pointers[e.PointerId] = p;
		if (_pointers.Count > 1)
		{
			// The second finger: whatever the first one began was the start of a pinch.
			_drag = null;
			if (_cropDrag is { } c) ProposedCrop = c.Before;
			_cropDrag = null;
			_panning = true;
		}
		else if (e.Buttons.HasFlag(MgPointerButtons.Middle)) _panning = true;
		else
		{
			Begin(p);
			if (e.ClickCount == 2 && _drag is { Grip: Grip.Move, Layer: var layer })
			{
				CancelGesture();
				Opened?.Invoke(layer);
			}
		}
		Refresh();
	}

	void OnMoved(object? sender, MgPointerEventArgs e)
	{
		if (!_pointers.TryGetValue(e.PointerId, out var last)) return;
		var p = At(e);
		_pointers[e.PointerId] = p;
		if (_panning && _pointers.Count >= 2)
		{
			var other = _pointers.First(x => x.Key != e.PointerId).Value;
			var ratio = Math.Max(16, Length(p, other)) / Math.Max(16, Length(last, other));
			Zoom(new((last.X + other.X) / 2, (last.Y + other.Y) / 2), new((p.X + other.X) / 2, (p.Y + other.Y) / 2), ratio);
		}
		else if (_panning) _pan = new(_pan.X + p.X - last.X, _pan.Y + p.Y - last.Y);
		else Update(p);
		Refresh();
	}

	void OnReleased(object? sender, MgPointerEventArgs e)
	{
		if (!_pointers.Remove(e.PointerId)) return;
		if (!_panning) Finish(At(e));
		else if (_pointers.Count == 0) { _panning = false; Zoomed?.Invoke(); }
		Refresh();
	}

	void OnCanceled(object? sender, MgPointerEventArgs e) => CancelGesture();

	void OnWheel(object? sender, MgPointerEventArgs e)
	{
		e.Handled = true;
		// A notch of a wheel is 48 units.
		var p = At(e);
		Zoom(p, p, Math.Exp(-e.WheelDelta.Y / 48 * .2));
		Zoomed?.Invoke();
		Refresh();
	}

	void OnKey(object? sender, MgKeyEventArgs e)
	{
		var command = e.Modifiers.HasFlag(MgKeyModifiers.Control) || e.Modifiers.HasFlag(MgKeyModifiers.Meta);
		var key = command ? "Ctrl+" + e.Key.ToLowerInvariant() : e.Key;
		if (command && e.Modifiers.HasFlag(MgKeyModifiers.Shift) && key == "Ctrl+z") key = "Ctrl+y";
		if (key is not ("Delete" or "Backspace" or "Escape" or "Enter" or "Ctrl+z" or "Ctrl+y" or "Ctrl+d" or "Ctrl+c" or "Ctrl+v")) return;
		e.Handled = true;
		KeyPressed?.Invoke(key);
	}

	public void CancelGesture()
	{
		if (_cropDrag is { } crop) ProposedCrop = crop.Before;
		_cropDrag = null;
		_drag = null;
		_pointers.Clear();
		_panning = false;
		Refresh();
	}

	void Zoom(SDPoint from, SDPoint to, double ratio)
	{
		var next = Math.Clamp(_zoom * ratio, .45, Math.Max(16, 8 / (FitScale * _density)));
		var factor = (float)(next / _zoom);
		_pan = new(to.X - _center.X - (from.X - _center.X - _pan.X) * factor, to.Y - _center.Y - (from.Y - _center.Y - _pan.Y) * factor);
		_zoom = next;
	}

	void Begin(SDPoint p)
	{
		var point = ToImage(p);
		if (Cropping)
		{
			_cropDrag = (CropLayout.HitTest(point, ProposedCrop), point, ProposedCrop);
			return;
		}
		if (Selected is { } selected)
		{
			var handle = Handles(selected.Mark).MinBy(h => Distance(h.Point, point));
			var distance = Distance(handle.Point, point);
			if (distance * ViewScale < 21 && (distance < Distance(point, selected.Mark.Bounds.Center)
				|| distance * ViewScale < 8 && selected.Mark.Tool != EditTool.Shape))
			{
				_drag = new(point, handle.Grip, selected);
				return;
			}
		}
		var candidates = _scene.Layers.Where(l => _scene.Expands || ScreenshotCropFrame.IsVisible(
			ScreenshotCropFrame.Translate(l.Mark, -_scene.Visible.X, -_scene.Visible.Y), _scene.Visible.Width, _scene.Visible.Height)).ToArray();
		var mutable = candidates.Select(l => PhotoTools.Mutable(l.Mark)).ToArray();
		var index = Array.IndexOf(candidates, Selected);
		var hit = ScreenshotAnnotationHitTest.FindBody(Tool, mutable, index < 0 ? null : mutable[index], point);
		if (hit is not null)
		{
			_drag = new(point, Grip.Move, candidates[Array.IndexOf(mutable, hit)]);
			return;
		}
		if (Template is not null && _scene.Image.Contains(point)) _drag = new(point, Grip.Draw, Layer.Create(Template));
		else if (!IsFit && Selected is null) _panning = true;
	}

	void Update(SDPoint p)
	{
		var point = ToImage(p);
		if (_cropDrag is { } crop && Distance(point, crop.Start) * ViewScale >= 1)
		{
			ProposedCrop = CropLayout.Drag(crop.Mode, crop.Before, crop.Start, point);
			CropChanged?.Invoke();
		}
		if (_drag is not { } d) return;
		d.End = point;
		if (d.Grip == Grip.Draw && Tool == EditTool.Pen && Distance(point, PhotoTools.Point(d.Trail[^1])) * ViewScale >= .75)
			d.Trail.Add(PhotoTools.Vector(point));
	}

	/// <summary>Whether the mark gets larger and smaller as it is, without a change of its proportions.</summary>
	public bool KeepsRatio(AnnotationSnapshot mark) => mark.Tool switch
	{
		EditTool.Shape => LockShape,
		EditTool.Image or EditTool.Emoji or EditTool.Magnify or EditTool.Pointer or EditTool.Counter or EditTool.Text => true,
		_ => false,
	};

	Layer Preview(Drag d)
	{
		var layer = d.Layer;
		var mark = layer.Mark;
		var b = mark.Bounds;
		var end = d.End;
		if (d.Grip == Grip.Draw)
		{
			if (Distance(d.Start, end) * ViewScale < 3) end = d.Start;
			return layer with { Mark = PhotoTools.Place(_scene, mark, d.Start, end, d.Trail, snap: false, LockShape) };
		}
		if (d.Start == end) return layer;
		var dx = d.Dx;
		var dy = d.Dy;
		PointD First() => PhotoTools.Point(mark.Points[0]);
		PointD Last() => PhotoTools.Point(mark.Points[^1]);
		switch (d.Grip)
		{
			case Grip.Move: mark = ScreenshotCropFrame.Translate(mark, dx, dy); break;
			case Grip.Rotate:
				mark = PhotoTools.Rotate(mark, mark.Rotation + AngleDegrees(b.Center, end) - AngleDegrees(b.Center, d.Start)); break;
			case Grip.Start:
				var reverse = PhotoTools.Segment(mark, Last(), end, false);
				mark = reverse with { Points = [reverse.Points[^1], reverse.Points[0]] }; break;
			case Grip.End: mark = PhotoTools.Segment(mark, First(), end, false); break;
			case Grip.Bend: mark = mark with { Arrow = mark.Arrow with { Bend = ArrowGeometry.Bend(First(), Last(), end) } }; break;
			case Grip.Tip: mark = mark with { Points = [PhotoTools.Vector(Rotate(end, b.Center, -mark.Rotation))] }; break;
			default:
				var anchor = Corners(b, mark.Rotation)[d.Grip - Grip.TopLeft];
				var rect = ScreenshotImageGeometry.Resize(b, mark.Rotation, d.Grip is Grip.TopLeft or Grip.BottomLeft,
					d.Grip is Grip.TopLeft or Grip.TopRight, new(anchor.X + dx, anchor.Y + dy),
					layer.Image?.Width ?? Math.Max(1, b.Width), layer.Image?.Height ?? Math.Max(1, b.Height), KeepsRatio(mark));
				if (mark.Tool == EditTool.Redact) rect = PhotoTools.Clip(rect, _scene.Image);
				try { mark = PhotoTools.Resize(mark, rect); }
				catch (TextFitException) { return layer; } // Stop the grip at the minimum text width.
				break;
		}
		return layer with { Mark = mark };
	}

	void Finish(SDPoint p)
	{
		Update(p);
		if (_cropDrag is not null) { _cropDrag = null; CropChanged?.Invoke(); return; }
		if (_drag is not { } d) { Picked?.Invoke(null); return; }
		_drag = null;
		var layer = Preview(d);
		if (layer == d.Layer && d.Grip != Grip.Draw) Picked?.Invoke(layer);
		else Edited?.Invoke(layer);
	}
}
