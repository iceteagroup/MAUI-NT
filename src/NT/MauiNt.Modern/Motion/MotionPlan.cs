// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.CompilerServices;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

/// <summary>
/// What a frozen <see cref="MotionAnimation"/> shows at any time, with CSS's rules: the keyframes of each channel, sorted, with
/// the element's own value at 0 and 1 where no keyframe sets it there. Made once per animation; it depends neither on the
/// element's size nor on its opacity.
/// </summary>
internal sealed class MotionPlan
{
	static readonly MotionChannel[] s_channels = Enum.GetValues<MotionChannel>();
	static readonly ConditionalWeakTable<MotionAnimation, MotionPlan> s_plans = new();

	readonly MotionAnimation _animation;
	readonly List<Segment>?[] _segments = new List<Segment>?[s_channels.Length];

	/// <summary>A keyframe segment of one channel; a value of null is the element's own.</summary>
	readonly record struct Segment(double Start, double End, double? From, double? To, MotionEasing Easing);

	MotionPlan(MotionAnimation animation)
	{
		_animation = animation;
		foreach (MotionChannel channel in s_channels)
			_segments[(int)channel] = Segments(animation, channel);
	}

	public static MotionPlan For(MotionAnimation animation) => animation.IsFrozen
		? s_plans.GetValue(animation, static a => new MotionPlan(a))
		: throw new InvalidOperationException("Only a frozen animation plays.");

	public bool Animates(MotionChannel channel) => _segments[(int)channel] is not null;

	/// <summary>What an element shows without Motion.</summary>
	static double BaseValue(MotionChannel channel, double opacity) => channel switch
	{
		MotionChannel.Opacity => opacity,
		MotionChannel.ScaleX or MotionChannel.ScaleY => 1,
		_ => 0,
	};

	static List<Segment>? Segments(MotionAnimation animation, MotionChannel channel)
	{
		// (OrderBy keeps the order of keyframes at the same offset)
		var points = animation.Keyframes.Where(k => k.Get(channel) is not null).OrderBy(k => k.At)
			.Select(k => (k.At, Value: k.Get(channel), Easing: k.Easing ?? animation.Easing)).ToList();
		if (points.Count == 0)
			return null;
		if (points[0].At > 0)
			points.Insert(0, (0, null, animation.Easing));
		if (points[^1].At < 1)
			points.Add((1, null, animation.Easing));

		var segments = new List<Segment>();
		for (var i = 0; i + 1 < points.Count; i++)
			segments.Add(new Segment(points[i].At, points[i + 1].At, points[i].Value, points[i + 1].Value, points[i].Easing));
		return segments;
	}

	/// <summary>
	/// The part of an iteration (0..1, direction applied) shown at <paramref name="time"/> after the start, delay included; null
	/// where the animation does not apply: before the delay without fill backwards, after the end without fill forwards.
	/// </summary>
	double? ProgressAt(TimeSpan time)
	{
		var duration = Math.Max(_animation.Duration.TotalMilliseconds, 1e-3);
		var iterations = _animation.Iterations;
		var active = (time - _animation.Delay).TotalMilliseconds;
		double iteration, fraction;
		if (active < 0)
		{
			if (_animation.Fill is not (MotionFill.Backwards or MotionFill.Both))
				return null;
			iteration = fraction = 0;
		}
		else if (active >= duration * iterations)
		{
			if (_animation.Fill is not (MotionFill.Forwards or MotionFill.Both))
				return null;
			iteration = Math.Floor(iterations);
			fraction = iterations - iteration;
			if (fraction == 0)
			{
				iteration--;
				fraction = 1;
			}
		}
		else
		{
			iteration = Math.Floor(active / duration);
			fraction = active / duration - iteration;
		}

		var odd = ((long)iteration & 1) == 1;
		var reversed = _animation.Direction switch
		{
			MotionDirection.Reverse => true,
			MotionDirection.Alternate => odd,
			MotionDirection.AlternateReverse => !odd,
			_ => false,
		};
		return reversed ? 1 - fraction : fraction;
	}

	double ValueAt(MotionChannel channel, double progress, double opacity)
	{
		var own = BaseValue(channel, opacity);
		if (_segments[(int)channel] is not { } segments)
			return own;
		var segment = segments[^1];
		foreach (var s in segments)
		{
			if (progress <= s.End)
			{
				segment = s;
				break;
			}
		}
		var span = segment.End - segment.Start;
		var part = span <= 0 ? 1 : Math.Clamp((progress - segment.Start) / span, 0, 1);
		var from = segment.From ?? own;
		return from + ((segment.To ?? own) - from) * segment.Easing.Evaluate(part);
	}

	/// <summary>A channel's value at a time, for an element of the opacity <paramref name="opacity"/>; null where the animation does not apply.</summary>
	public double? Evaluate(MotionChannel channel, TimeSpan time, double opacity = 1)
		=> Animates(channel) && ProgressAt(time) is { } progress ? ValueAt(channel, progress, opacity) : null;

	/// <summary>What the element shows at a time; null: itself.</summary>
	public MgMotionFrame? FrameAt(TimeSpan time, double opacity, Point origin)
	{
		if (ProgressAt(time) is not { } progress)
			return null;
		double At(MotionChannel channel) => ValueAt(channel, progress, opacity);
		return new MgMotionFrame
		{
			Opacity = Animates(MotionChannel.Opacity) ? Math.Clamp(At(MotionChannel.Opacity), 0, 1) : null,
			X = At(MotionChannel.X),
			Y = At(MotionChannel.Y),
			RelativeX = At(MotionChannel.RelativeX),
			RelativeY = At(MotionChannel.RelativeY),
			ScaleX = At(MotionChannel.ScaleX),
			ScaleY = At(MotionChannel.ScaleY),
			Rotate = At(MotionChannel.Rotate),
			SkewX = At(MotionChannel.SkewX),
			SkewY = At(MotionChannel.SkewY),
			RotateX = At(MotionChannel.RotateX),
			RotateY = At(MotionChannel.RotateY),
			Origin = _animation.TransformOrigin ?? origin,
			BackfaceVisible = _animation.BackfaceVisible,
		};
	}
}
