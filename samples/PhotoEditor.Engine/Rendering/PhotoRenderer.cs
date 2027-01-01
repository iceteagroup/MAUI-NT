// Copyright (c) 2026 James Montemagno. Ported to System.Drawing.Managed by Ice Tea Group LLC.
// Licensed under the MIT license (TinyClips/LICENSE).

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TinyClips.Photo;

public enum PhotoFormat { Png, Jpeg, Webp }

/// <param name="Matte">What is under the picture; JPEG, which has no transparency, needs one.</param>
public sealed record PhotoOutput(PhotoFormat Format = PhotoFormat.Png, int Percent = 100, int Quality = 95, InkColor? Matte = null)
{
	public string Extension => Format switch { PhotoFormat.Jpeg => "jpg", PhotoFormat.Webp => "webp", _ => "png" };
	public string MimeType => Format switch { PhotoFormat.Jpeg => "image/jpeg", PhotoFormat.Webp => "image/webp", _ => "image/png" };
}

/// <summary>One renderer per canvas or output job. Cached pixels belong to exactly one protected source.</summary>
public sealed class PhotoRenderer : IDisposable
{
	PhotoAsset? _source;
	PixelRect _visible;
	AnnotationSnapshot[] _masks = [];
	Bitmap? _protectedPixels;
	PhotoAsset? _backdropSource;
	Bitmap? _backdrop;
	readonly Dictionary<Guid, (AnnotationSnapshot Mark, Bitmap Pixels)> _lenses = [];

	public static byte[] Encode(PhotoScene scene, PhotoOutput options, CancellationToken token = default)
	{
		if (options.Format == PhotoFormat.Jpeg && options.Matte is not { A: 255 })
			throw new ArgumentException("JPEG needs an opaque matte.", nameof(options));
		var layout = scene.Layout();
		var size = ScreenshotExportSize.Create(layout.FrameSize, options.Percent);
		using var bitmap = Render(scene, layout, size.Width, size.Height, options.Matte, token);
		return Save(bitmap, options.Format, options.Quality);
	}

	/// <summary>The finished picture in a bitmap of this size.</summary>
	public static Bitmap Render(PhotoScene scene, ExportFrameLayout layout, int width, int height, InkColor? matte = null, CancellationToken token = default)
	{
		PhotoAsset.CheckSize(width, height);
		token.ThrowIfCancellationRequested();
		var bitmap = Gdi.Canvas(width, height);
		using var g = Gdi.Open(bitmap);
		using var renderer = new PhotoRenderer();
		if (matte is { } color) g.Clear(color.F());
		var scale = (float)(width / layout.FrameSize.Width);
		g.ScaleTransform(scale, (float)(height / layout.FrameSize.Height));
		renderer.Draw(g, scene, layout, scale, token: token);
		return bitmap;
	}

	internal static byte[] Save(Bitmap bitmap, PhotoFormat format, int quality)
	{
		using var stream = new MemoryStream();
		if (format == PhotoFormat.Png)
			bitmap.Save(stream, ImageFormat.Png);
		else
		{
			using var parameters = new EncoderParameters(1);
			parameters.Param[0] = new EncoderParameter(Encoder.Quality, (long)Math.Clamp(quality, 1, 100));
			// SDM's own GetEncoder knows WebP; GetImageEncoders lists GDI+'s encoders, which has none.
			bitmap.Save(stream, ImageCodecInfo.GetEncoder(format == PhotoFormat.Jpeg ? ImageFormat.Jpeg : ImageFormat.Webp)!, parameters);
		}
		return stream.ToArray();
	}

	public void Draw(Graphics g, PhotoScene scene, ExportFrameLayout layout, double scale, bool interactive = false, CancellationToken token = default)
	{
		DrawBase(g, scene, layout, scale, token);
		DrawMarks(g, scene, layout, scale, interactive, token);
	}

	/// <summary>What is under the marks: the background, the photo with its shadow, and the spotlight.</summary>
	public void DrawBase(Graphics g, PhotoScene scene, ExportFrameLayout layout, double scale, CancellationToken token = default)
	{
		var pixels = PrepareSource(scene, token);
		var style = scene.Style.Canvas;
		var frame = new RectangleF(0, 0, (float)layout.FrameSize.Width, (float)layout.FrameSize.Height);
		var image = layout.ImageBounds.F();
		var saved = g.Save();
		if (scale < 1) g.InterpolationMode = InterpolationMode.HighQualityBilinear;
		g.SetClip(frame, CombineMode.Intersect);
		DrawBackdrop(g, scene, layout.FrameSize, frame);
		if (style.Shadow > 0)
		{
			using var shape = Gdi.Rounded(image, style.Corners);
			ImageEffects.DropShadow(g, shape, System.Drawing.Color.FromArgb(105, 0, 0, 0), (float)style.Shadow, PointF.Empty);
		}
		if (scene.Layers.FirstOrDefault(l => l.Mark.Tool == EditTool.Spotlight)?.Mark is not { } light
			|| !SpotlightGeometry.IsVisible(ScreenshotCropFrame.Translate(light.Bounds, -_visible.X, -_visible.Y), _visible.Width, _visible.Height))
		{
			g.BlitRounded(pixels, image, style.Corners);
		}
		else if (light.Spotlight.IncludeBackground)
		{
			g.BlitRounded(pixels, image, style.Corners);
			var opening = light.Bounds.F();
			opening.Offset(image.Left - _visible.X, image.Top - _visible.Y);
			DrawTint(g, light, frame, opening);
		}
		else
		{
			// The tint only reaches the opaque parts of the photo, not the background behind it.
			using var dimmed = Dim(pixels, light);
			g.BlitRounded(dimmed, image, style.Corners);
		}
		g.Restore(saved);
	}

	/// <summary>The marks over the base. Solid masks win over everything, whatever the order of the layers.</summary>
	public void DrawMarks(Graphics g, PhotoScene scene, ExportFrameLayout layout, double scale, bool interactive = false, CancellationToken token = default)
	{
		var pixels = PrepareSource(scene, token);
		var image = layout.ImageBounds.F();
		var saved = g.Save();
		g.SetClip(new RectangleF(0, 0, (float)layout.FrameSize.Width, (float)layout.FrameSize.Height), CombineMode.Intersect);
		if (!scene.Expands)
		{
			if (scene.Style.Canvas.Corners > 0)
			{
				using var clip = Gdi.Rounded(image, scene.Style.Canvas.Corners);
				g.SetClip(clip, CombineMode.Intersect);
			}
			else g.SetClip(image, CombineMode.Intersect);
		}
		g.TranslateTransform(image.Left - _visible.X, image.Top - _visible.Y);
		foreach (var layer in scene.Layers.Where(l => l.Mark.Tool == EditTool.Magnify))
		{
			token.ThrowIfCancellationRequested();
			if (g.IsVisible(MagnifyLens.VisualBounds(layer.Mark.Bounds).F()))
				DrawLens(g, pixels, layer, scale, interactive, token);
		}
		foreach (var layer in scene.Layers)
		{
			token.ThrowIfCancellationRequested();
			if (layer.Mark.Tool is not (EditTool.Spotlight or EditTool.Magnify or EditTool.Redact))
				MarkRenderer.Draw(g, layer);
		}
		g.SetClip(scene.Image.F(), CombineMode.Intersect);
		DrawSolids(g, _masks);
		g.Restore(saved);
	}

	void DrawBackdrop(Graphics g, PhotoScene scene, SizeD size, RectangleF frame)
	{
		var style = scene.Style.Canvas;
		if (scene.Backdrop is { } backdrop)
		{
			if (_backdropSource != backdrop)
			{
				_backdrop?.Dispose();
				_backdrop = backdrop.Bitmap();
				_backdropSource = backdrop;
			}
			g.Blit(_backdrop!, ScreenshotBackgroundLayout.Create(backdrop.Width, backdrop.Height, size, style.Frame.Placement).F());
		}
		else if (style.Primary is { } primary)
		{
			using var brush = (style.Secondary is { } end ? MarkRenderer.Gradient(new(primary, end, style.Direction), frame) : null)
				?? new SolidBrush(primary.F());
			g.FillRectangle(brush, frame);
		}
	}

	static void DrawTint(Graphics g, AnnotationSnapshot light, RectangleF area, RectangleF opening)
	{
		var style = light.Spotlight.Sanitized();
		using var path = Around(area, opening, style.Shape);
		using var brush = new SolidBrush(System.Drawing.Color.FromArgb(Gdi.Alpha(style.Opacity), style.Color.R, style.Color.G, style.Color.B));
		var saved = g.Save();
		g.SetClip(area, CombineMode.Intersect);
		g.FillPath(brush, path);
		g.Restore(saved);
	}

	/// <summary>Everything in the area but the opening, which may reach past it.</summary>
	static GraphicsPath Around(RectangleF area, RectangleF opening, SpotlightShape shape)
	{
		var path = new GraphicsPath(FillMode.Alternate);
		var all = RectangleF.Union(area, opening);
		all.Inflate(1, 1);
		path.AddRectangle(all);
		if (shape == SpotlightShape.Ellipse) path.AddEllipse(opening);
		else path.AddRectangle(opening);
		return path;
	}

	Bitmap Dim(Bitmap pixels, AnnotationSnapshot light)
	{
		var area = new Rectangle(0, 0, pixels.Width, pixels.Height);
		var opening = light.Bounds.F();
		opening.Offset(-_visible.X, -_visible.Y);
		using var tint = Gdi.Canvas(pixels.Width, pixels.Height);
		using (var g = Gdi.Open(tint)) DrawTint(g, light, area, opening);
		// Over a photo without transparency this is a plain blend; else the tint first takes the photo's alpha.
		if (!_source!.IsOpaque)
		{
			using var alpha = new TextureBrush(pixels);
			ImageEffects.ApplyOpacityMask(tint, area, alpha);
		}
		var result = (Bitmap)pixels.Clone();
		using (var g = Gdi.Open(result)) g.DrawImage(tint, area);
		return result;
	}

	Bitmap PrepareSource(PhotoScene scene, CancellationToken token)
	{
		var current = scene.Layers.Where(l => l.Mark.Tool == EditTool.Redact).Select(l => l.Mark);
		if (_protectedPixels is not null && _source == scene.Source && _visible == scene.Visible && _masks.SequenceEqual(current))
			return _protectedPixels;
		ClearLenses();
		_protectedPixels?.Dispose();
		_protectedPixels = null;
		_visible = scene.Visible;
		_source = scene.Source;
		_masks = [.. current];
		var result = scene.Source.Bitmap(_visible);
		try
		{
			if (_masks.Length > 0)
			{
				using var g = Gdi.Open(result);
				g.TranslateTransform(-_visible.X, -_visible.Y);
				// The solid masks first, so that a blur next to one has nothing to spread; and again over the blur.
				DrawSolids(g, _masks);
				foreach (var soft in _masks.Where(m => m.RedactStyle != RedactionStyle.Solid))
				{
					token.ThrowIfCancellationRequested();
					Filter(result, soft, _visible);
				}
				DrawSolids(g, _masks);
			}
			return _protectedPixels = result;
		}
		catch
		{
			result.Dispose();
			throw;
		}
	}

	static Rectangle Cover(RectD b) => Rectangle.FromLTRB((int)Math.Floor(b.Left), (int)Math.Floor(b.Top),
		(int)Math.Ceiling(b.Right), (int)Math.Ceiling(b.Bottom));

	static void DrawSolids(Graphics g, AnnotationSnapshot[] masks)
	{
		var smoothing = g.SmoothingMode;
		g.SmoothingMode = SmoothingMode.None;
		foreach (var mask in masks)
			if (mask.RedactStyle == RedactionStyle.Solid) g.FillRectangle(Brushes.Black, Cover(mask.Bounds));
		g.SmoothingMode = smoothing;
	}

	static void Filter(Bitmap pixels, AnnotationSnapshot mask, PixelRect crop)
	{
		var box = Cover(mask.Bounds);
		box.Offset(-crop.X, -crop.Y);
		box.Intersect(new(0, 0, crop.Width, crop.Height));
		if (box.Width <= 0 || box.Height <= 0) return;
		var strength = mask.Redaction switch { RedactionLevel.Light => 8, RedactionLevel.Medium => 16, _ => 32 };
		if (mask.RedactStyle == RedactionStyle.Blur)
		{
			ImageEffects.GaussianBlur(pixels, box, strength, BlurEdgeMode.Duplicate);
			return;
		}
		var data = pixels.LockBits(box, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
		try
		{
			for (var y = 0; y < box.Height; y += strength)
				for (var x = 0; x < box.Width; x += strength)
					Average(data, x, y, Math.Min(strength, box.Width - x), Math.Min(strength, box.Height - y));
		}
		finally
		{
			pixels.UnlockBits(data);
		}
	}

	/// <summary>One square of the pixelation: all its pixels take their mean color.</summary>
	static unsafe void Average(BitmapData data, int left, int top, int width, int height)
	{
		Span<long> sum = stackalloc long[4];
		sum.Clear();
		for (var y = 0; y < height; y++)
		{
			var row = (byte*)data.Scan0 + (top + y) * data.Stride + left * 4;
			for (var i = 0; i < width * 4; i++) sum[i & 3] += row[i];
		}
		var count = width * height;
		for (var y = 0; y < height; y++)
		{
			var row = (byte*)data.Scan0 + (top + y) * data.Stride + left * 4;
			for (var i = 0; i < width * 4; i++) row[i] = (byte)((sum[i & 3] + count / 2) / count);
		}
	}

	void DrawLens(Graphics g, Bitmap sourcePixels, Layer layer, double scale, bool interactive, CancellationToken token)
	{
		var mark = layer.Mark;
		var target = MagnifyLens.VisualBounds(mark.Bounds);
		var side = Math.Max(1, (int)Math.Ceiling(target.Width * Math.Min(1, scale)));
		if (interactive) side = Math.Min(side, OperatingSystem.IsBrowser() ? 128 : 256);
		PhotoAsset.CheckSize(side, side);
		if (!_lenses.TryGetValue(layer.Id, out var cached) || cached.Mark != mark || cached.Pixels.Width != side)
		{
			if (_lenses.Remove(layer.Id, out var old)) old.Pixels.Dispose();
			if (_lenses.Values.Sum(x => (long)x.Pixels.Width * x.Pixels.Height) + (long)side * side > 4_000_000)
				ClearLenses();
			var bounds = ScreenshotCropFrame.Translate(mark.Bounds, -_visible.X, -_visible.Y);
			var region = mark.Lens.SampleRegion(bounds, _visible.Width, _visible.Height);
			var bytes = region.Width > 0 && region.Height > 0
				? PhotoAsset.Copy(sourcePixels, new((int)region.Left, (int)region.Top, (int)region.Width, (int)region.Height)) : [];
			var result = mark.Lens.Render(bytes, region, bounds, side, token);
			_lenses[layer.Id] = cached = (mark, PhotoAsset.Bitmap(result, side, new(0, 0, side, side)));
		}
		g.DrawImage(cached.Pixels, target.F());
	}

	void ClearLenses()
	{
		foreach (var lens in _lenses.Values) lens.Pixels.Dispose();
		_lenses.Clear();
	}

	public void Dispose()
	{
		ClearLenses();
		_protectedPixels?.Dispose();
		_protectedPixels = null;
		_backdrop?.Dispose();
		_backdrop = null;
		_backdropSource = null;
		_source = null;
	}
}
