using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using GdiGraphics = System.Drawing.Graphics;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using ImageFormat = System.Drawing.Imaging.ImageFormat;
using Point = System.Drawing.Point;
using Region = System.Drawing.Region;
using PointF = System.Drawing.PointF;

namespace Microsoft.Maui.Platform.MauiGraphics.Sdm;

/// <summary>
/// Wires System.Drawing.Managed into Platform.Maui.Graphics: the platform canvas (layers, images), the offscreen
/// rasterizer (snapshots) and the image codec. A host calls <see cref="Configure"/> before its own defaults, which are
/// only applied where nothing is set yet.
/// </summary>
public static class SdmGraphics
{
	/// <summary>Makes SDM the drawing, rasterizing and decoding engine of the Mg backend.</summary>
	public static void Configure()
	{
		MgGraphics.Platform = new SdmPlatformCanvas();
		MgGraphics.Rasterizer = SdmPlatformCanvas.Rasterize;
		MgImaging.Codec = new SdmImageCodec();
	}

	/// <summary>Gets a description of the SDM assembly in use, for logs.</summary>
	public static string Describe()
	{
		var asm = typeof(Bitmap).Assembly;
		var info = asm.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false);
		var version = info.Length > 0 ? ((System.Reflection.AssemblyInformationalVersionAttribute)info[0]).InformationalVersion : asm.GetName().Version?.ToString();
		return $"{asm.GetName().Name} {version}";
	}

	/// <summary>Creates the Graphics the backend draws with on an SDM bitmap: antialiased, half-pixel offset like GDI+'s host.</summary>
	internal static GdiGraphics CreateGraphics(Bitmap bitmap)
	{
		var graphics = GdiGraphics.FromImage(bitmap);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
		return graphics;
	}

	/// <summary>Copies a 32bpp premultiplied SDM bitmap into a <see cref="RenderBitmap"/> (premultiplied RGBA).</summary>
	internal static RenderBitmap ToRenderBitmap(Bitmap bitmap)
	{
		var result = new RenderBitmap(bitmap.Width, bitmap.Height);
		CopyPixels(bitmap, PixelFormat.Format32bppPArgb, result.Pixels);
		return result;
	}

	/// <summary>Copies a bitmap's pixels, read in a 32-bit <paramref name="format"/>, as packed RGBA rows.</summary>
	internal static void CopyPixels(Bitmap bitmap, PixelFormat format, byte[] pixels)
	{
		int width = bitmap.Width, height = bitmap.Height;
		var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, format);
		try
		{
			var rowBytes = width * 4;
			if (data.Stride == rowBytes)
			{
				Marshal.Copy(data.Scan0, pixels, 0, rowBytes * height);
			}
			else
			{
				for (var y = 0; y < height; y++)
					Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * rowBytes, rowBytes);
			}
		}
		finally
		{
			bitmap.UnlockBits(data);
		}
		SwapRedBlue(pixels.AsSpan(0, width * height * 4));
	}

	/// <summary>BGRA to RGBA (or back) in place: the red and blue bytes of each 32-bit pixel swapped, vectorized.</summary>
	internal static void SwapRedBlue(Span<byte> pixels)
	{
		if (!BitConverter.IsLittleEndian)
		{
			for (var b = 0; b + 3 < pixels.Length; b += 4)
				(pixels[b], pixels[b + 2]) = (pixels[b + 2], pixels[b]);
			return;
		}
		var words = MemoryMarshal.Cast<byte, uint>(pixels);
		var i = 0;
		if (System.Numerics.Vector.IsHardwareAccelerated && words.Length >= System.Numerics.Vector<uint>.Count)
		{
			var keep = new System.Numerics.Vector<uint>(0xFF00FF00u);
			var low = new System.Numerics.Vector<uint>(0x000000FFu);
			var vectors = MemoryMarshal.Cast<uint, System.Numerics.Vector<uint>>(words);
			for (var v = 0; v < vectors.Length; v++)
			{
				var p = vectors[v];
				vectors[v] = (p & keep) | ((p >> 16) & low) | ((p & low) << 16);
			}
			i = vectors.Length * System.Numerics.Vector<uint>.Count;
		}
		for (; i < words.Length; i++)
		{
			var p = words[i];
			words[i] = (p & 0xFF00FF00u) | ((p >> 16) & 0xFFu) | ((p & 0xFFu) << 16);
		}
	}
}

/// <summary>
/// What the SDM canvas does beyond <see cref="ICanvas"/>: transparency layers (unlike GDI+, through an offscreen SDM
/// bitmap the size of the layer's device bounds, composited with its opacity), and images. Glyphs fall back to the
/// player's outlines. A layer with a drop shadow casts it from its alpha: blurred, tinted and drawn under it at its device offset.
/// </summary>
public sealed class SdmPlatformCanvas : IMgPlatformCanvas
{
	sealed record Layer(GdiGraphics Outer, Bitmap Bitmap, GdiGraphics Inner, Rectangle Device, float Opacity, RenderDropShadowFilter? Shadow, Region? DeviceClip);

	readonly Stack<Layer> _layers = new();

	public bool DrawGlyphs(ICanvas canvas, in MgGlyphRunDraw run) => false;

	public bool BeginLayer(ICanvas canvas, RenderRect? bounds, float opacity, RenderBlendMode blendMode, RenderDropShadowFilter? shadow)
	{
		if (canvas is not SdmCanvas sdm || sdm.TargetSize.IsEmpty)
			return false;
		var outer = sdm.Graphics;
		var device = new Rectangle(Point.Empty, sdm.TargetSize);
		if (shadow is not null)
		{
			// What casts a shadow into view may itself be out of it.
			var pad = SdmShadow.Pad(Math.Max(shadow.SigmaX, shadow.SigmaY));
			device.Inflate((int)Math.Ceiling(Math.Abs(shadow.Dx)) + pad, (int)Math.Ceiling(Math.Abs(shadow.Dy)) + pad);
		}
		if (bounds is { } b)
		{
			// The layer's bounds in device pixels: its local rectangle through the current transform.
			var corners = new[] { new PointF(b.Left, b.Top), new PointF(b.Right, b.Top), new PointF(b.Left, b.Bottom), new PointF(b.Right, b.Bottom) };
			using var transform = outer.Transform;
			transform.TransformPoints(corners);
			var left = (int)Math.Floor(corners.Min(p => p.X)) - 1;
			var top = (int)Math.Floor(corners.Min(p => p.Y)) - 1;
			var right = (int)Math.Ceiling(corners.Max(p => p.X)) + 1;
			var bottom = (int)Math.Ceiling(corners.Max(p => p.Y)) + 1;
			device = Rectangle.Intersect(device, Rectangle.FromLTRB(left, top, right, bottom));
		}
		var deviceClip = SdmShadow.DeviceClip(outer);
		if (shadow is not null && deviceClip is not null)
		{
			// What is drawn again is only a part of the window (the clip of a partial repaint), but the shadow that falls into it is cast by what lies around it too. So
			// the clip does not cut the caster, which would cut its shadow off at the edge of the part: it cuts what EndLayer draws. Past the shadow's reach nothing
			// falls into the clip, and nothing is drawn there.
			var reach = Rectangle.Ceiling(deviceClip.GetBounds(outer));
			var pad = SdmShadow.Pad(Math.Max(shadow.SigmaX, shadow.SigmaY)) + 1;
			reach.Inflate((int)Math.Ceiling(Math.Abs(shadow.Dx)) + pad, (int)Math.Ceiling(Math.Abs(shadow.Dy)) + pad);
			device = Rectangle.Intersect(device, reach);
		}
		if (device.Width <= 0 || device.Height <= 0)
			device = new Rectangle(0, 0, 1, 1);
		var bitmap = new Bitmap(device.Width, device.Height, PixelFormat.Format32bppPArgb);
		var inner = SdmGraphics.CreateGraphics(bitmap);
		using (var transform = outer.Transform)
		{
			transform.Translate(-device.X, -device.Y, MatrixOrder.Append);
			inner.Transform = transform;
		}
		if (shadow is null && deviceClip is not null)
		{
			// The clip in device pixels, shifted into the layer.
			deviceClip.Translate(-device.X, -device.Y);
			var saved = inner.Transform;
			inner.ResetTransform();
			inner.SetClip(deviceClip, CombineMode.Replace);
			inner.Transform = saved;
			saved.Dispose();
			deviceClip.Dispose();
			deviceClip = null;
		}
		_layers.Push(new Layer(outer, bitmap, inner, device, opacity, shadow, deviceClip));
		sdm.Graphics = inner;
		return true;
	}

	public void EndLayer(ICanvas canvas)
	{
		if (canvas is not SdmCanvas sdm || _layers.Count == 0)
			return;
		var layer = _layers.Pop();
		layer.Inner.Dispose();
		sdm.Graphics = layer.Outer;
		var state = layer.Outer.Save();
		try
		{
			layer.Outer.ResetTransform();
			layer.Outer.ResetClip();
			layer.Outer.CompositingMode = CompositingMode.SourceOver;
			layer.Outer.InterpolationMode = InterpolationMode.NearestNeighbor;
			layer.Outer.PixelOffsetMode = PixelOffsetMode.Half;
			var destination = layer.Device;
			if (layer.Shadow is { } shadow)
			{
				var sigma = Math.Max(shadow.SigmaX, shadow.SigmaY);
				var color = System.Drawing.Color.FromArgb(shadow.Color.Alpha, shadow.Color.Red, shadow.Color.Green, shadow.Color.Blue);
				using var cast = SdmShadow.Create(layer.Bitmap, sigma, color);
				if (cast is not null)
				{
					var pad = SdmShadow.Pad(sigma);
					var location = new Point(destination.X - pad + (int)MathF.Round(shadow.Dx), destination.Y - pad + (int)MathF.Round(shadow.Dy));
					SdmShadow.Draw(layer.Outer, cast, new Rectangle(location, SdmShadow.Extent(layer.Bitmap.Width, layer.Bitmap.Height, sigma)), layer.DeviceClip, Math.Min(1, layer.Opacity));
				}
				layer.Outer.ResetTransform();
				layer.Outer.ResetClip();
				if (shadow.ShadowOnly)
					return;
				if (layer.DeviceClip is { } visible)
					layer.Outer.SetClip(visible, CombineMode.Replace);
			}
			if (layer.Opacity >= 1)
			{
				layer.Outer.DrawImage(layer.Bitmap, destination, 0, 0, destination.Width, destination.Height, GraphicsUnit.Pixel);
			}
			else
			{
				using var attributes = new ImageAttributes();
				attributes.SetColorMatrix(new ColorMatrix { Matrix33 = layer.Opacity });
				layer.Outer.DrawImage(layer.Bitmap, destination, 0, 0, destination.Width, destination.Height, GraphicsUnit.Pixel, attributes);
			}
		}
		finally
		{
			layer.Outer.Restore(state);
			layer.Bitmap.Dispose();
			layer.DeviceClip?.Dispose();
		}
	}

	static GlassStyle StyleOf(in MgMaterialLook look)
	{
		var (light, dark) = look.Kind switch
		{
			MgMaterialKind.FrostedGlass => (GlassStyle.FrostedLight, GlassStyle.FrostedDark),
			MgMaterialKind.Acrylic => (GlassStyle.AcrylicLight, GlassStyle.AcrylicDark),
			_ => (GlassStyle.Light, GlassStyle.Dark),
		};
		var tint = look.Color is { } own ? ColorOf(own) : GlassStyle.MixTint(light.Tint, dark.Tint, look.Darkness);
		return new()
		{
			BlurRadius = look.Blur,
			Refraction = look.Refraction,
			EdgeWidth = look.EdgeWidth,
			Highlight = look.Highlight,
			Saturation = look.Saturation,
			Tint = look.TintOpacity is { } opacity ? System.Drawing.Color.FromArgb((int)MathF.Round(opacity * 255), tint) : tint,
		};
	}

	static SurfaceStyle SurfaceOf(in MgMaterialLook look)
	{
		SurfaceStyle style = look.Kind switch
		{
			MgMaterialKind.Metal => new MetalStyle(),
			MgMaterialKind.PolishedMetal => new MetalStyle { Polished = true },
			MgMaterialKind.Wood => new WoodStyle(),
			MgMaterialKind.CarbonFiber => new CarbonFiberStyle(),
			MgMaterialKind.Leather => new LeatherStyle(),
			MgMaterialKind.StitchedLeather => new LeatherStyle { Stitched = true },
			MgMaterialKind.Paper => new PaperStyle(),
			MgMaterialKind.Marble => new StoneStyle(),
			MgMaterialKind.Slate => new StoneStyle { Pattern = StonePattern.Slate },
			MgMaterialKind.Concrete => new StoneStyle { Pattern = StonePattern.Concrete },
			MgMaterialKind.Plastic => new PlasticStyle(),
			MgMaterialKind.MattePlastic => new PlasticStyle { Matte = true },
			MgMaterialKind.Soft => new SoftStyle(),
			MgMaterialKind.PressedSoft => new SoftStyle { Pressed = true },
			_ => new HolographicStyle(),
		};
		style.Highlight = look.Highlight;
		if (look.Color is { } color)
			style.Color = ColorOf(color.WithAlpha(255));
		return style;
	}

	static System.Drawing.Color ColorOf(RenderColor color) => System.Drawing.Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue);

	public (RenderColor Color, bool IsDark) ResolveMaterial(in MgMaterialLook look)
	{
		var surface = look.IsBackdrop ? null : SurfaceOf(look);
		var color = surface?.Color ?? StyleOf(look).Tint;
		return (new RenderColor(color.R, color.G, color.B, color.A), surface?.IsDark ?? look.Darkness > 0.5f);
	}

	public bool IsDarkOver(float brightness, bool isDark, RenderColor? tint) => GlassStyle.IsDarkOver(brightness, isDark, tint is { } color ? ColorOf(color) : default);

	public bool DrawMaterial(ICanvas canvas, RenderRect bounds, float radius, in MgMaterialLook look, bool measure, out float? brightness)
	{
		brightness = null;
		if (canvas is not SdmCanvas sdm)
			return false;
		var pane = new RectangleF(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
		if (!look.IsBackdrop)
		{
			ImageEffects.DrawSurface(sdm.Graphics, pane, radius, SurfaceOf(look));
			return true;
		}
		var style = StyleOf(look);
		if (_layers.Count > 0 && sdm.Target is { } target)
		{
			DrawGlassInLayer(sdm.Graphics, target, pane, radius, style, measure, out brightness);
			return true;
		}
		if (measure)
			brightness = ImageEffects.MeasureBrightness(sdm.Graphics, pane);
		ImageEffects.DrawGlass(sdm.Graphics, pane, radius, style);
		return true;
	}

	/// <summary>
	/// Glass in a layer (a bar that fades in): the layer is empty, so the glass is made over a copy of what is under it, and
	/// its shape cut out of that.
	/// </summary>
	void DrawGlassInLayer(GdiGraphics graphics, Bitmap target, RectangleF pane, float radius, GlassStyle style, bool measure, out float? brightness)
	{
		brightness = null;
		var corners = new[] { pane.Location, new PointF(pane.Right, pane.Bottom) };
		using var transform = graphics.Transform;
		transform.TransformPoints(corners);
		var origin = _layers.Peek().Device.Location;
		var area = Rectangle.Ceiling(RectangleF.FromLTRB(Math.Min(corners[0].X, corners[1].X) + origin.X, Math.Min(corners[0].Y, corners[1].Y) + origin.Y,
			Math.Max(corners[0].X, corners[1].X) + origin.X, Math.Max(corners[0].Y, corners[1].Y) + origin.Y));
		var reach = (int)Math.Ceiling(style.Margin * Math.Max(1, Math.Abs(transform.Elements[0])));
		area.Inflate(reach, reach);
		area.Intersect(new Rectangle(Point.Empty, target.Size));
		if (area.Width <= 0 || area.Height <= 0)
			return;

		// The picture with the layers so far, and the glass on it.
		using var behind = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
		using var scene = SdmGraphics.CreateGraphics(behind);
		scene.InterpolationMode = InterpolationMode.NearestNeighbor;
		scene.DrawImageUnscaled(target, -area.X, -area.Y);
		foreach (var layer in _layers.Reverse())
			scene.DrawImageUnscaled(layer.Bitmap, layer.Device.X - area.X, layer.Device.Y - area.Y);
		using var local = transform.Clone();
		local.Translate(origin.X - area.X, origin.Y - area.Y, MatrixOrder.Append);
		scene.Transform = local;
		if (measure)
			brightness = ImageEffects.MeasureBrightness(scene, pane);
		ImageEffects.DrawGlass(scene, pane, radius, style);
		scene.Flush();

		using var shape = new GraphicsPath();
		if (radius > 0)
			shape.AddRoundedRectangle(pane, new System.Drawing.SizeF(2 * radius, 2 * radius));
		else
			shape.AddRectangle(pane);
		ImageEffects.DropShadow(graphics, shape, style.ShadowColor, style.ShadowRadius, style.ShadowOffset);
		using var cut = new TextureBrush(behind, WrapMode.Clamp);
		cut.TranslateTransform(area.X - origin.X, area.Y - origin.Y);
		shape.Transform(transform);
		var state = graphics.Save();
		graphics.ResetTransform();
		graphics.FillPath(cut, shape);
		graphics.Restore(state);
	}

	public Microsoft.Maui.Graphics.IImage? CreateImage(RenderBitmap bitmap) => new SdmImage(bitmap);

	/// <summary><see cref="MgGraphics.Rasterizer"/>: the same player into an SDM bitmap (snapshots, offscreen renders).</summary>
	public static RenderBitmap? Rasterize(RenderPicture picture, int width, int height)
	{
		using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
		using (var graphics = SdmGraphics.CreateGraphics(bitmap))
			new MgCanvasPlayer(new SdmCanvas(graphics) { Target = bitmap, TargetSize = new System.Drawing.Size(width, height) }, MgGraphics.Platform).Play(picture);
		return SdmGraphics.ToRenderBitmap(bitmap);
	}
}

/// <summary>
/// Image decoding and encoding with SDM's own codecs (PNG, JPEG, GIF, BMP, TIFF, ICO...): decoded to premultiplied
/// RGBA, the EXIF orientation applied.
/// </summary>
public sealed class SdmImageCodec : IMgImageCodec
{
	public RenderBitmap? Decode(ReadOnlySpan<byte> data, bool applyOrientation, out int orientation)
	{
		orientation = 1;
		try
		{
			using var stream = new MemoryStream(data.ToArray(), writable: false);
			using var image = new Bitmap(stream);
			const int OrientationTag = 0x0112;
			if (Array.IndexOf(image.PropertyIdList, OrientationTag) >= 0 && image.GetPropertyItem(OrientationTag)?.Value is { Length: >= 2 } value)
				orientation = value[0] | (value[1] << 8);
			if (applyOrientation && orientation is >= 2 and <= 8)
			{
				image.RotateFlip(orientation switch
				{
					2 => RotateFlipType.RotateNoneFlipX,
					3 => RotateFlipType.Rotate180FlipNone,
					4 => RotateFlipType.Rotate180FlipX,
					5 => RotateFlipType.Rotate90FlipX,
					6 => RotateFlipType.Rotate90FlipNone,
					7 => RotateFlipType.Rotate270FlipX,
					_ => RotateFlipType.Rotate270FlipNone,
				});
			}
			if (image.PixelFormat == PixelFormat.Format32bppPArgb)
				return SdmGraphics.ToRenderBitmap(image);
			using var premultiplied = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppPArgb);
			using (var graphics = GdiGraphics.FromImage(premultiplied))
			{
				graphics.CompositingMode = CompositingMode.SourceCopy;
				graphics.DrawImage(image, new Rectangle(0, 0, image.Width, image.Height));
			}
			return SdmGraphics.ToRenderBitmap(premultiplied);
		}
		catch (Exception)
		{
			return null;
		}
	}

	public IMgAnimatedImage? OpenAnimation(byte[] data) => SdmAnimatedImage.Open(data);

	public byte[]? Encode(RenderBitmap bitmap, RenderImageFormat format, int quality)
	{
		var codec = format.ToString().ToLowerInvariant() switch
		{
			"png" => ImageFormat.Png,
			"jpeg" or "jpg" => ImageFormat.Jpeg,
			"bmp" => ImageFormat.Bmp,
			"gif" => ImageFormat.Gif,
			"tiff" => ImageFormat.Tiff,
			_ => null,
		};
		if (codec is null)
			return null;
		using var image = new SdmImage(bitmap);
		using var stream = new MemoryStream();
		if (codec.Equals(ImageFormat.Jpeg))
		{
			var encoder = ImageCodecInfo.GetImageEncoders().First(e => e.FormatID == ImageFormat.Jpeg.Guid);
			using var parameters = new EncoderParameters(1);
			parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)Math.Clamp(quality, 1, 100));
			image.Bitmap!.Save(stream, encoder, parameters);
		}
		else
		{
			image.Bitmap!.Save(stream, codec);
		}
		return stream.ToArray();
	}
}

/// <summary>An animated GIF's frames, composed by SDM (<c>SelectActiveFrame</c>).</summary>
sealed class SdmAnimatedImage : IMgAnimatedImage
{
	// GDI+'s property tags of an animated GIF: the frames' delays (32-bit, in 1/100 s) and how often it plays (16-bit).
	const int FrameDelayTag = 0x5100;
	const int LoopCountTag = 0x5101;

	readonly Bitmap _image;
	readonly TimeSpan[] _delays;

	SdmAnimatedImage(Bitmap image, int frames)
	{
		_image = image;
		FrameCount = frames;
		_delays = new TimeSpan[frames];
		var delays = Property(FrameDelayTag);
		for (var i = 0; i < frames; i++)
		{
			var hundredths = delays.Length >= (i + 1) * 4 ? BitConverter.ToInt32(delays, i * 4) : 0;
			// As browsers do: a GIF that gives no delay, or 1/100 s, was never meant to play that fast.
			_delays[i] = TimeSpan.FromMilliseconds(hundredths > 1 ? hundredths * 10.0 : 100);
		}
		PlayCount = Property(LoopCountTag) is { Length: >= 2 } loops ? BitConverter.ToUInt16(loops) : 1;
	}

	/// <summary>Opens the GIF; null when it has one frame or can't be read.</summary>
	public static SdmAnimatedImage? Open(byte[] data)
	{
		Bitmap? image = null;
		try
		{
			// The bitmap reads its frames from the stream for as long as it lives.
			image = new Bitmap(new MemoryStream(data, writable: false));
			var frames = image.GetFrameCount(FrameDimension.Time);
			if (frames > 1)
				return new SdmAnimatedImage(image, frames);
		}
		catch (Exception)
		{
		}
		image?.Dispose();
		return null;
	}

	public int FrameCount { get; }

	public int PlayCount { get; }

	public TimeSpan GetDelay(int frame) => _delays[frame];

	public bool DecodeFrame(int frame, RenderBitmap target)
	{
		if (target.Width != _image.Width || target.Height != _image.Height)
			return false;
		try
		{
			_image.SelectActiveFrame(FrameDimension.Time, frame);
			SdmGraphics.CopyPixels(_image, PixelFormat.Format32bppArgb, target.Pixels);
			RenderBitmap.Premultiply(target.Pixels);
			return true;
		}
		catch (Exception)
		{
			return false;
		}
	}

	public void Dispose() => _image.Dispose();

	byte[] Property(int tag) => Array.IndexOf(_image.PropertyIdList, tag) >= 0 ? _image.GetPropertyItem(tag)?.Value ?? [] : [];
}

/// <summary>
/// One window's frames on SDM: the scene recorded and played through <see cref="SdmCanvas"/> into a 32-bit premultiplied
/// bitmap the window keeps (so frames repaint only their damage, as the GDI+ host does). The host shows
/// <see cref="Bitmap"/> however its toolkit blits pixels.
/// </summary>
public sealed class SdmRenderer : IDisposable
{
	bool _valid;
	FrameMemory? _memory;

	/// <summary>Gets the retained frame (BGRA premultiplied, top-down).</summary>
	public Bitmap? Bitmap { get; private set; }

	/// <summary>Gets what the last frame repainted, in device pixels: the host presents only that.</summary>
	public MgFrameDamage LastDamage { get; private set; }

	/// <summary>Gets the time the last frame took to record and play, in milliseconds.</summary>
	public double LastFrameMilliseconds { get; private set; }

	/// <summary>Draws a frame of <paramref name="root"/> at <paramref name="width"/> x <paramref name="height"/> pixels.</summary>
	public Bitmap Render(MgRoot root, int width, int height)
	{
		var started = System.Diagnostics.Stopwatch.GetTimestamp();
		if (Bitmap is null || Bitmap.Width != width || Bitmap.Height != height)
		{
			// The old frame's memory goes back before the new one's is taken.
			Dispose();
			_memory = new FrameMemory(width, height);
			Bitmap = _memory.CreateBitmap();
			// Tells SDM's GPU package that a window shows this bitmap: its pixels then stay on the GPU from the first frame, until
			// LockBits asks for them.
			WindowPresenter.CanPresent(Bitmap);
			_valid = false;
		}
		RenderPicture picture;
		using (var recorder = new MgCanvas(RenderRect.Create(width, height)))
		{
			LastDamage = root.RenderFrameRetained(recorder, _valid);
			picture = recorder.EndRecording();
		}
		using (var graphics = SdmGraphics.CreateGraphics(Bitmap))
			new MgCanvasPlayer(new SdmCanvas(graphics) { Target = Bitmap, TargetSize = new System.Drawing.Size(width, height) }, MgGraphics.Platform).Play(picture);
		_valid = true;
		LastFrameMilliseconds = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
		return Bitmap;
	}

	/// <summary>Forgets the retained frame: the next one is drawn whole.</summary>
	public void Invalidate() => _valid = false;

	public void Dispose()
	{
		Bitmap?.Dispose();
		Bitmap = null;
		_memory?.Dispose();
		_memory = null;
	}

	/// <summary>
	/// The pixels of a window's frame, exactly as large as the window. A bitmap that allocates its own takes them from the
	/// array pool, which rounds up to a power of two (16 MB for the 9 MB of a 1920 x 1200 window) and keeps the sizes a
	/// window had while it was resized.
	/// </summary>
	sealed unsafe class FrameMemory(int width, int height) : IDisposable
	{
		void* _pixels = NativeMemory.AllocZeroed((nuint)width * 4, (nuint)height);

		// The bitmap keeps this object, and with it the pixels, alive (Tag).
		public Bitmap CreateBitmap() => new(width, height, width * 4, PixelFormat.Format32bppPArgb, (nint)_pixels) { Tag = this };

		~FrameMemory() => Free();

		public void Dispose()
		{
			Free();
			GC.SuppressFinalize(this);
		}

		void Free()
		{
			NativeMemory.Free(_pixels);
			_pixels = null;
		}
	}
}
