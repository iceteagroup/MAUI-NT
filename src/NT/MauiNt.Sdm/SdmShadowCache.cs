using System.Drawing;
using System.Drawing.Drawing2D;
using GdiColor = System.Drawing.Color;
using PointF = System.Drawing.PointF;
using Rectangle = System.Drawing.Rectangle;

namespace Microsoft.Maui.Platform.MauiGraphics.Sdm;

/// <summary>
/// The shadows <see cref="SdmShadow.Create"/> made for filled shapes, kept between frames: a shape that only moved by
/// whole device pixels (a scroll, a card that did not change) casts the same shadow, and blurring it again is most of
/// the cost of a frame with shadows (WebAssembly in particular). Keyed by the shape's geometry relative to its pixel
/// box, the blur and the color; the least recently used shadows go past <see cref="MaxEntries"/> or
/// <see cref="MaxBytes"/>.
/// </summary>
sealed class SdmShadowCache
{
	/// <summary>The most shadows kept.</summary>
	public const int MaxEntries = 256;

	/// <summary>The most pixel bytes kept: 32 MB.</summary>
	public const long MaxBytes = 32L * 1024 * 1024;

	/// <summary>The largest caster cached (with its margins): 4M pixels; a larger one is blurred each time.</summary>
	public const long MaxPixels = 4L * 1024 * 1024;

	readonly object _lock = new();
	readonly Dictionary<Key, LinkedListNode<(Key Key, Bitmap Shadow)>> _entries = new();
	readonly LinkedList<(Key Key, Bitmap Shadow)> _order = new();
	long _bytes;

	public static SdmShadowCache Shared { get; } = new();

	/// <summary>
	/// The shadow of <paramref name="device"/> (a path in device pixels) inside <paramref name="bounds"/> (its pixel box),
	/// made with <paramref name="create"/> when it is not kept yet. The caller doesn't dispose it: the cache owns it.
	/// Null when <paramref name="create"/> returns null.
	/// </summary>
	public Bitmap? GetOrCreate(GraphicsPath device, Rectangle bounds, float sigma, GdiColor color, Func<Bitmap?> create)
	{
		var key = new Key(device, bounds, sigma, color.ToArgb());
		lock (_lock)
		{
			if (_entries.TryGetValue(key, out var node))
			{
				_order.Remove(node);
				_order.AddFirst(node);
				return node.Value.Shadow;
			}
		}
		var shadow = create();
		if (shadow is null)
			return null;
		lock (_lock)
		{
			if (_entries.TryGetValue(key, out var existing))
			{
				shadow.Dispose();
				return existing.Value.Shadow;
			}
			_entries[key] = _order.AddFirst((key, shadow));
			_bytes += Bytes(shadow);
			while (_order.Count > 1 && (_order.Count > MaxEntries || _bytes > MaxBytes))
			{
				var last = _order.Last!;
				_order.RemoveLast();
				_entries.Remove(last.Value.Key);
				_bytes -= Bytes(last.Value.Shadow);
				// Not disposed: a caller may be drawing it right now (another thread). The GC frees it.
			}
		}
		return shadow;
	}

	static long Bytes(Bitmap bitmap) => 4L * bitmap.Width * bitmap.Height;

	/// <summary>A shape's geometry relative to its pixel box, its blur and color.</summary>
	readonly struct Key : IEquatable<Key>
	{
		readonly PointF[] _points;
		readonly byte[] _types;
		readonly FillMode _fill;
		readonly int _width, _height, _color;
		readonly float _sigma;
		readonly int _hash;

		public Key(GraphicsPath device, Rectangle bounds, float sigma, int color)
		{
			_points = device.PathPoints;
			_types = device.PathTypes;
			_fill = device.FillMode;
			_width = bounds.Width;
			_height = bounds.Height;
			_sigma = sigma;
			_color = color;
			var hash = new HashCode();
			hash.Add(_fill);
			hash.Add(_width);
			hash.Add(_height);
			hash.Add(_sigma);
			hash.Add(_color);
			for (var i = 0; i < _points.Length; i++)
			{
				_points[i] = new PointF(_points[i].X - bounds.X, _points[i].Y - bounds.Y);
				hash.Add(_points[i].X);
				hash.Add(_points[i].Y);
				hash.Add(_types[i]);
			}
			_hash = hash.ToHashCode();
		}

		public bool Equals(Key other) =>
			_hash == other._hash && _fill == other._fill && _width == other._width && _height == other._height
			&& _sigma.Equals(other._sigma) && _color == other._color
			&& _points.AsSpan().SequenceEqual(other._points) && _types.AsSpan().SequenceEqual(other._types);

		public override bool Equals(object? obj) => obj is Key other && Equals(other);

		public override int GetHashCode() => _hash;
	}
}
