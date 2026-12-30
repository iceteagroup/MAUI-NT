// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>
/// A translation of <see cref="Motion"/>: device-independent units, or a percentage of the element's own size
/// (CSS <c>translateX(-100%)</c>), as the size is while the animation plays.
/// Written <c>20</c>, <c>-100%</c> in XAML.
/// </summary>
[TypeConverter(typeof(MotionLengthConverter))]
public readonly struct MotionLength : IEquatable<MotionLength>
{
	/// <summary>Creates a length.</summary>
	public MotionLength(double value, bool isPercent = false)
	{
		Value = value;
		IsPercent = isPercent;
	}

	/// <summary>Gets the pixels or the percentage.</summary>
	public double Value { get; }

	/// <summary>Gets whether <see cref="Value"/> is a percentage of the element's size.</summary>
	public bool IsPercent { get; }

	/// <summary>A percentage of the element's size.</summary>
	public static MotionLength Percent(double percent) => new(percent, true);

	/// <summary>Pixels.</summary>
	public static implicit operator MotionLength(double pixels) => new(pixels);

	/// <summary>Resolves the length against a size (<see cref="IsPercent"/>).</summary>
	public double Resolve(double size) => IsPercent ? Value * size / 100 : Value;

	/// <inheritdoc/>
	public bool Equals(MotionLength other) => Value.Equals(other.Value) && IsPercent == other.IsPercent;

	/// <inheritdoc/>
	public override bool Equals(object? obj) => obj is MotionLength other && Equals(other);

	/// <inheritdoc/>
	public override int GetHashCode() => HashCode.Combine(Value, IsPercent);

	/// <summary>Equality.</summary>
	public static bool operator ==(MotionLength a, MotionLength b) => a.Equals(b);

	/// <summary>Inequality.</summary>
	public static bool operator !=(MotionLength a, MotionLength b) => !a.Equals(b);

	/// <inheritdoc/>
	public override string ToString() => Value.ToString(CultureInfo.InvariantCulture) + (IsPercent ? "%" : string.Empty);

	/// <summary>Parses <c>20</c>, <c>20px</c> or <c>-100%</c>.</summary>
	public static MotionLength Parse(string text)
	{
		string s = (text ?? string.Empty).Trim();
		bool percent = s.EndsWith('%');
		if (percent)
		{
			s = s[..^1];
		}
		else if (s.EndsWith("px", StringComparison.OrdinalIgnoreCase))
		{
			s = s[..^2];
		}

		if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || double.IsNaN(value) || double.IsInfinity(value))
		{
			throw new FormatException($"'{text}' is not a Motion length (20, 20px, -100%).");
		}

		return new MotionLength(value, percent);
	}
}

/// <summary>Converts <c>20</c>, <c>20px</c>, <c>-100%</c> to <see cref="MotionLength"/> (XAML).</summary>
public sealed class MotionLengthConverter : TypeConverter
{
	/// <inheritdoc/>
	public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) =>
		sourceType == typeof(string) || sourceType == typeof(double) || base.CanConvertFrom(context, sourceType);

	/// <inheritdoc/>
	public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) => value switch
	{
		string s => MotionLength.Parse(s),
		double d => new MotionLength(d),
		_ => base.ConvertFrom(context, culture, value),
	};

	/// <inheritdoc/>
	public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) => destinationType == typeof(string) || base.CanConvertTo(context, destinationType);

	/// <inheritdoc/>
	public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) =>
		destinationType == typeof(string) && value is MotionLength length ? length.ToString() : base.ConvertTo(context, culture, value, destinationType);
}

/// <summary>
/// A keyframe of a <see cref="MotionAnimation"/> (CSS <c>@keyframes</c> entry): its offset <see cref="At"/> (0 to 1)
/// and the channels it sets. Channels left null are not part of the keyframe: like CSS, a channel is interpolated
/// between the keyframes that set it, and where no keyframe at 0 or 1 sets it the element's own value is used.
/// <see cref="Easing"/> times the segment that starts at this keyframe (the animation's easing when null).
/// </summary>
public sealed class MotionKeyframe
{
	double _at;
	double? _opacity;
	MotionLength? _x;
	MotionLength? _y;
	double? _scale;
	double? _scaleX;
	double? _scaleY;
	double? _rotate;
	double? _skewX;
	double? _skewY;
	double? _rotateX;
	double? _rotateY;
	MotionEasing? _easing;

	/// <summary>Creates an empty keyframe.</summary>
	public MotionKeyframe()
	{
	}

	/// <summary>Creates a keyframe at an offset.</summary>
	public MotionKeyframe(double at) => At = at;

	/// <summary>Gets or sets the offset in the animation's duration, 0 to 1 (CSS 0% to 100%).</summary>
	public double At
	{
		get => _at;
		set
		{
			if (!(value >= 0 && value <= 1))
				throw new ArgumentOutOfRangeException(nameof(At), value, "A keyframe's offset is between 0 and 1.");
			Set(ref _at, value);
		}
	}

	/// <summary>Gets or sets the opacity (the element shows it instead of its own <c>Opacity</c> during the animation).</summary>
	public double? Opacity { get => _opacity; set => Set(ref _opacity, value); }

	/// <summary>Gets or sets the horizontal translation (device-independent units or a percentage of the width).</summary>
	[TypeConverter(typeof(MotionLengthConverter))]
	public MotionLength? X { get => _x; set => Set(ref _x, value); }

	/// <summary>Gets or sets the vertical translation (device-independent units or a percentage of the height).</summary>
	[TypeConverter(typeof(MotionLengthConverter))]
	public MotionLength? Y { get => _y; set => Set(ref _y, value); }

	/// <summary>Gets or sets the uniform scale (both axes, unless <see cref="ScaleX"/>/<see cref="ScaleY"/> override one).</summary>
	public double? Scale { get => _scale; set => Set(ref _scale, value); }

	/// <summary>Gets or sets the horizontal scale.</summary>
	public double? ScaleX { get => _scaleX; set => Set(ref _scaleX, value); }

	/// <summary>Gets or sets the vertical scale.</summary>
	public double? ScaleY { get => _scaleY; set => Set(ref _scaleY, value); }

	/// <summary>Gets or sets the rotation in degrees, clockwise.</summary>
	public double? Rotate { get => _rotate; set => Set(ref _rotate, value); }

	/// <summary>Gets or sets the horizontal skew in degrees.</summary>
	public double? SkewX { get => _skewX; set => Set(ref _skewX, value); }

	/// <summary>Gets or sets the vertical skew in degrees.</summary>
	public double? SkewY { get => _skewY; set => Set(ref _skewY, value); }

	/// <summary>Gets or sets the rotation around the horizontal axis in degrees (CSS <c>rotateX</c>), drawn without perspective: as the projected vertical scale.</summary>
	public double? RotateX { get => _rotateX; set => Set(ref _rotateX, value); }

	/// <summary>Gets or sets the rotation around the vertical axis in degrees (CSS <c>rotateY</c>), drawn as <see cref="RotateX"/>.</summary>
	public double? RotateY { get => _rotateY; set => Set(ref _rotateY, value); }

	/// <summary>Gets or sets the easing of the segment from this keyframe to the next (null: the animation's).</summary>
	public MotionEasing? Easing { get => _easing; set => Set(ref _easing, value); }

	internal bool IsFrozen { get; set; }

	/// <summary>A copy that can be changed.</summary>
	public MotionKeyframe Clone()
	{
		var copy = (MotionKeyframe)MemberwiseClone();
		copy.IsFrozen = false;
		return copy;
	}

	/// <summary>Gets a channel's value as a number (null: the keyframe does not set it).</summary>
	internal double? Get(MotionChannel channel) => channel switch
	{
		MotionChannel.Opacity => Opacity,
		MotionChannel.X => X is { } x ? x.IsPercent ? 0 : x.Value : null,
		MotionChannel.Y => Y is { } y ? y.IsPercent ? 0 : y.Value : null,
		MotionChannel.RelativeX => X is { } x ? x.IsPercent ? x.Value / 100 : 0 : null,
		MotionChannel.RelativeY => Y is { } y ? y.IsPercent ? y.Value / 100 : 0 : null,
		MotionChannel.ScaleX => ScaleX ?? Scale,
		MotionChannel.ScaleY => ScaleY ?? Scale,
		MotionChannel.Rotate => Rotate,
		MotionChannel.SkewX => SkewX,
		MotionChannel.SkewY => SkewY,
		MotionChannel.RotateX => RotateX,
		MotionChannel.RotateY => RotateY,
		_ => null,
	};

	void Set<T>(ref T field, T value)
	{
		if (IsFrozen)
			throw new InvalidOperationException("The keyframe belongs to a frozen animation: change a Clone() of that.");
		field = value;
	}
}

/// <summary>The keyframes of a <see cref="MotionAnimation"/>.</summary>
public sealed class MotionKeyframeCollection : Collection<MotionKeyframe>
{
	bool _frozen;

	internal void Freeze()
	{
		_frozen = true;
		foreach (MotionKeyframe k in this)
			k.IsFrozen = true;
	}

	/// <inheritdoc/>
	protected override void InsertItem(int index, MotionKeyframe item)
	{
		ArgumentNullException.ThrowIfNull(item);
		Check();
		base.InsertItem(index, item);
	}

	/// <inheritdoc/>
	protected override void SetItem(int index, MotionKeyframe item)
	{
		ArgumentNullException.ThrowIfNull(item);
		Check();
		base.SetItem(index, item);
	}

	/// <inheritdoc/>
	protected override void RemoveItem(int index)
	{
		Check();
		base.RemoveItem(index);
	}

	/// <inheritdoc/>
	protected override void ClearItems()
	{
		Check();
		base.ClearItems();
	}

	void Check()
	{
		if (_frozen)
			throw new InvalidOperationException("The keyframes belong to a frozen animation: change a Clone() of that.");
	}
}

/// <summary>The animated channels. A translation is two: device-independent units, and parts of the element's size.</summary>
internal enum MotionChannel
{
	Opacity,
	X,
	Y,
	RelativeX,
	RelativeY,
	ScaleX,
	ScaleY,
	Rotate,
	SkewX,
	SkewY,
	RotateX,
	RotateY,
}
