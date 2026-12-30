// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>The direction an animation plays its iterations in (CSS <c>animation-direction</c>).</summary>
public enum MotionDirection
{
	/// <summary>Every iteration from the first keyframe to the last.</summary>
	Normal,

	/// <summary>Every iteration from the last keyframe to the first (easings reversed too).</summary>
	Reverse,

	/// <summary>Forwards, then backwards, and so on.</summary>
	Alternate,

	/// <summary>Backwards, then forwards, and so on.</summary>
	AlternateReverse,
}

/// <summary>Whether an animation's values apply before it starts and after it ends (CSS <c>animation-fill-mode</c>).</summary>
public enum MotionFill
{
	/// <summary>Only while it plays.</summary>
	None,

	/// <summary>The last value played stays after the end.</summary>
	Forwards,

	/// <summary>The first value applies during the delay.</summary>
	Backwards,

	/// <summary>Both.</summary>
	Both,
}

/// <summary>When <see cref="Motion.AnimationProperty"/> runs.</summary>
public enum MotionTrigger
{
	/// <summary>When the element comes into a window (and each time it does again).</summary>
	Loaded,

	/// <summary>Before the element leaves: as an exit (<see cref="Motion.ExitProperty"/>).</summary>
	Unloaded,

	/// <summary>When the element becomes visible after being hidden.</summary>
	Visible,

	/// <summary>Before the element is hidden (it stays visible while the animation runs).</summary>
	Hidden,

	/// <summary>While the pointer is over the element.</summary>
	Hover,

	/// <summary>While the element is pressed (left button, touch or pen).</summary>
	Press,

	/// <summary>While the element or one of its descendants has the keyboard focus.</summary>
	Focus,

	/// <summary>Only from code: <c>element.Motion().Play()</c>.</summary>
	Manual,
}

/// <summary>How a run of an animation ended (the result of <see cref="MotionExtensions.AnimateAsync(VisualElement, MotionAnimation)"/>).</summary>
public enum MotionResult
{
	/// <summary>It played to its end.</summary>
	Completed,

	/// <summary>It was stopped, or replaced by another animation of the element, before its end.</summary>
	Stopped,

	/// <summary>It did not play: the user asked for reduced motion (the end state was applied at once, if it has one).</summary>
	Skipped,
}

/// <summary>
/// A keyframe animation of <see cref="Motion"/> (CSS <c>@keyframes</c> plus the <c>animation-*</c> timing): keyframes
/// over the transform and opacity of an element, a <see cref="Duration"/>, <see cref="Delay"/>,
/// <see cref="Easing"/> (per keyframe segment, as CSS), <see cref="Iterations"/>, <see cref="Direction"/> and
/// <see cref="Fill"/>. Frozen animations (the presets, animations parsed from the shorthand) can't be changed and are
/// shared between elements. The keyframes are the XAML content. Written as the CSS shorthand in XAML attributes:
/// <c>"fade-in-up 400ms ease-out"</c> (see <see cref="Parse"/>).
/// </summary>
[ContentProperty(nameof(Keyframes))]
[TypeConverter(typeof(MotionAnimationConverter))]
public sealed class MotionAnimation
{
	string? _name;
	TimeSpan _duration = TimeSpan.FromMilliseconds(300);
	TimeSpan _delay;
	MotionEasing _easing = MotionEasing.Ease;
	double _iterations = 1;
	MotionDirection _direction;
	MotionFill _fill;
	bool _isAttention;
	Point? _transformOrigin;
	bool _backfaceVisible;

	/// <summary>Gets the keyframes.</summary>
	public MotionKeyframeCollection Keyframes { get; } = new();

	/// <summary>Gets or sets the name (the preset's name, for diagnostics).</summary>
	public string? Name { get => _name; set => Set(ref _name, value); }

	/// <summary>Gets or sets the duration of one iteration (300 ms; <c>400ms</c>, <c>1s</c> or a TimeSpan in XAML).</summary>
	[TypeConverter(typeof(MotionTimeConverter))]
	public TimeSpan Duration { get => _duration; set => Set(ref _duration, value, value >= TimeSpan.Zero); }

	/// <summary>Gets or sets the time before the first iteration.</summary>
	[TypeConverter(typeof(MotionTimeConverter))]
	public TimeSpan Delay { get => _delay; set => Set(ref _delay, value, value >= TimeSpan.Zero); }

	/// <summary>Gets or sets the easing of every keyframe segment that has none of its own (CSS <c>ease</c>).</summary>
	public MotionEasing Easing { get => _easing; set => Set(ref _easing, value ?? MotionEasing.Ease); }

	/// <summary>
	/// Gets or sets the number of iterations (1; may be fractional; <see cref="double.PositiveInfinity"/> repeats
	/// forever, <c>infinite</c> in the shorthand).
	/// </summary>
	[TypeConverter(typeof(MotionIterationsConverter))]
	public double Iterations { get => _iterations; set => Set(ref _iterations, value, value > 0); }

	/// <summary>Gets or sets the direction.</summary>
	public MotionDirection Direction { get => _direction; set => Set(ref _direction, value, Enum.IsDefined(value)); }

	/// <summary>Gets or sets the fill mode (CSS default: none).</summary>
	public MotionFill Fill { get => _fill; set => Set(ref _fill, value, Enum.IsDefined(value)); }

	/// <summary>
	/// Gets or sets whether the animation is an attention seeker (pulse, shake, ...): with reduced motion it does not
	/// run at all. Other animations are reduced to a short fade, or to their end state.
	/// </summary>
	public bool IsAttention { get => _isAttention; set => Set(ref _isAttention, value); }

	/// <summary>
	/// Gets or sets the origin of the scale, rotation and skew, relative to the element's size (null: the element's
	/// <see cref="Motion.TransformOriginProperty"/>; <c>bounce</c> uses 0.5,1, the bottom center).
	/// </summary>
	[TypeConverter(typeof(Microsoft.Maui.Graphics.Converters.PointTypeConverter))]
	public Point? TransformOrigin { get => _transformOrigin; set => Set(ref _transformOrigin, value); }

	/// <summary>
	/// Gets or sets whether the element shows (mirrored) while a 3D rotation turns its back to the viewer (CSS
	/// <c>backface-visibility</c>; false: hidden; <c>flip-x</c> and <c>flip-y</c> show it, as animate.css).
	/// </summary>
	public bool BackfaceVisible { get => _backfaceVisible; set => Set(ref _backfaceVisible, value); }

	/// <summary>Gets whether the animation repeats forever.</summary>
	public bool IsInfinite => double.IsPositiveInfinity(Iterations);

	/// <summary>Gets the whole length: delay plus every iteration (<see cref="TimeSpan.MaxValue"/> when infinite).</summary>
	public TimeSpan TotalDuration => IsInfinite ? TimeSpan.MaxValue : Delay + TimeSpan.FromTicks((long)(Duration.Ticks * Iterations));

	/// <summary>Gets whether the animation can no longer be changed (<see cref="Freeze"/>).</summary>
	public bool IsFrozen { get; private set; }

	/// <summary>Makes the animation and its keyframes read-only, to share it between elements.</summary>
	public void Freeze()
	{
		IsFrozen = true;
		Keyframes.Freeze();
	}

	/// <summary>Adds a keyframe (fluent, for code).</summary>
	public MotionAnimation Add(MotionKeyframe keyframe)
	{
		Keyframes.Add(keyframe);
		return this;
	}

	/// <summary>A copy that can be changed.</summary>
	public MotionAnimation Clone()
	{
		var copy = new MotionAnimation
		{
			Name = Name,
			Duration = Duration,
			Delay = Delay,
			Easing = Easing,
			Iterations = Iterations,
			Direction = Direction,
			Fill = Fill,
			IsAttention = IsAttention,
			TransformOrigin = TransformOrigin,
			BackfaceVisible = BackfaceVisible,
		};
		foreach (MotionKeyframe k in Keyframes)
			copy.Keyframes.Add(k.Clone());
		return copy;
	}

	/// <summary>A frozen copy with other timing.</summary>
	public MotionAnimation With(TimeSpan? duration = null, MotionEasing? easing = null, TimeSpan? delay = null, double? iterations = null,
		MotionDirection? direction = null, MotionFill? fill = null)
	{
		MotionAnimation copy = Clone();
		copy.Duration = duration ?? Duration;
		copy.Easing = easing ?? Easing;
		copy.Delay = delay ?? Delay;
		copy.Iterations = iterations ?? Iterations;
		copy.Direction = direction ?? Direction;
		copy.Fill = fill ?? Fill;
		copy.Freeze();
		return copy;
	}

	/// <summary>
	/// Parses the Motion shorthand (CSS <c>animation</c>): <c>name duration easing delay iterations direction fill</c>
	/// in any order, as CSS: the first time is the duration, the second the delay. The name is a preset
	/// (<see cref="MotionPresets"/>). Examples: <c>fade-in-up 400ms ease-out</c>, <c>pulse 600ms infinite</c>,
	/// <c>spin 1s linear infinite</c>, <c>pop 300ms cubic-bezier(.2,.9,.3,1.4) 100ms both</c>, <c>shake 2</c>.
	/// The result is frozen.
	/// </summary>
	public static MotionAnimation Parse(string text) => MotionShorthand.Parse(text);

	/// <inheritdoc/>
	public override string ToString() => MotionShorthand.Format(this);

	void Set<T>(ref T field, T value, bool valid = true, [CallerMemberName] string? property = null)
	{
		if (IsFrozen)
			throw new InvalidOperationException("The animation is frozen: change a Clone(), or use With(...).");
		if (!valid)
			throw new ArgumentException($"'{value}' is not a valid value for {property}.", property);
		field = value;
	}
}

/// <summary>Converts a CSS time (<c>400ms</c>, <c>1.5s</c>) or a TimeSpan (<c>0:0:0.4</c>) to a <see cref="TimeSpan"/>.</summary>
public sealed class MotionTimeConverter : TypeConverter
{
	/// <inheritdoc/>
	public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

	/// <inheritdoc/>
	public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) => value is string s
		? MotionShorthand.TryParseTime(s.Trim(), out TimeSpan time) ? time : TimeSpan.Parse(s, CultureInfo.InvariantCulture)
		: base.ConvertFrom(context, culture, value);
}

/// <summary>Converts <c>3</c>, <c>2.5</c> or <c>infinite</c> to an iteration count.</summary>
public sealed class MotionIterationsConverter : TypeConverter
{
	/// <inheritdoc/>
	public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

	/// <inheritdoc/>
	public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) => value is string s
		? s.Trim().ToLowerInvariant() is "infinite" or "forever" ? double.PositiveInfinity : double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture)
		: base.ConvertFrom(context, culture, value);
}

/// <summary>Converts the Motion shorthand (<see cref="MotionAnimation.Parse"/>) to a <see cref="MotionAnimation"/> (XAML).</summary>
public sealed class MotionAnimationConverter : TypeConverter
{
	/// <inheritdoc/>
	public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

	/// <inheritdoc/>
	public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) => destinationType == typeof(string) || base.CanConvertTo(context, destinationType);

	/// <inheritdoc/>
	public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) =>
		value is string s ? MotionAnimation.Parse(s) : base.ConvertFrom(context, culture, value);

	/// <inheritdoc/>
	public override object? ConvertTo(ITypeDescriptorContext? context, CultureInfo? culture, object? value, Type destinationType) =>
		destinationType == typeof(string) && value is MotionAnimation animation ? animation.ToString() : base.ConvertTo(context, culture, value, destinationType);
}
