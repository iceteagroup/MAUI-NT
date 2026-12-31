// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Diagnostics;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

/// <summary>
/// CSS-style animations for any <see cref="VisualElement"/>, pages included: attached properties that take a
/// <see cref="MotionAnimation"/> or the CSS-like shorthand (<c>"fade-in-up 400ms ease-out"</c>):
/// <list type="bullet">
/// <item><see cref="EnterProperty"/>: when the element comes into a window, or becomes visible after being hidden.</item>
/// <item><see cref="ExitProperty"/>: before the element is hidden (it stays visible meanwhile), or on a picture in its
/// place when it is removed from its parent (<see cref="ExitOnRemoveProperty"/>).</item>
/// <item><see cref="HoverProperty"/>, <see cref="PressProperty"/>, <see cref="FocusProperty"/>: while hovered, pressed,
/// or focused (the element settles back when it ends).</item>
/// <item><see cref="AnimationProperty"/> with <see cref="TriggerProperty"/>: one animation on any trigger, or
/// <see cref="MotionTrigger.Manual"/> for code.</item>
/// <item><see cref="TransitionProperty"/>: CSS transitions of ordinary properties (<c>"Opacity 200ms ease-out,
/// BackgroundColor 150ms"</c>).</item>
/// </list>
/// Motion moves, scales, turns, skews and fades what the element draws, over the element's own <c>TranslationX</c>, <c>Scale</c>,
/// <c>Opacity</c>, ..., which keep their values; it never lays anything out. Animations follow the user's reduced-motion
/// setting unless <see cref="RespectReducedMotionProperty"/> is false.
/// From code: <c>await element.AnimateAsync("shake")</c>, <c>element.Motion().Stop()</c>.
/// </summary>
public static class Motion
{
	/// <summary>Identifies the Enter attached property.</summary>
	public static readonly BindableProperty EnterProperty = Animation("Enter");

	/// <summary>Identifies the Exit attached property.</summary>
	public static readonly BindableProperty ExitProperty = Animation("Exit");

	/// <summary>Identifies the Hover attached property.</summary>
	public static readonly BindableProperty HoverProperty = Animation("Hover");

	/// <summary>Identifies the Press attached property.</summary>
	public static readonly BindableProperty PressProperty = Animation("Press");

	/// <summary>Identifies the Focus attached property.</summary>
	public static readonly BindableProperty FocusProperty = Animation("Focus");

	/// <summary>Identifies the Animation attached property (run on <see cref="TriggerProperty"/>).</summary>
	public static readonly BindableProperty AnimationProperty = Animation("Animation");

	/// <summary>Identifies the Trigger attached property (<see cref="MotionTrigger.Loaded"/>).</summary>
	public static readonly BindableProperty TriggerProperty = BindableProperty.CreateAttached("Trigger", typeof(MotionTrigger), typeof(Motion),
		MotionTrigger.Loaded, propertyChanged: OnChanged);

	/// <summary>Identifies the Transition attached property.</summary>
	public static readonly BindableProperty TransitionProperty = BindableProperty.CreateAttached("Transition", typeof(MotionTransitionCollection), typeof(Motion),
		null, propertyChanged: (d, _, value) => For(d)?.SetTransitions((MotionTransitionCollection?)value));

	/// <summary>Identifies the TransformOrigin attached property (0.5,0.5: the center, as CSS).</summary>
	public static readonly BindableProperty TransformOriginProperty = BindableProperty.CreateAttached("TransformOrigin", typeof(Point), typeof(Motion),
		new Point(0.5, 0.5));

	/// <summary>Identifies the RespectReducedMotion attached property (true; applies to the elements inside too).</summary>
	public static readonly BindableProperty RespectReducedMotionProperty = BindableProperty.CreateAttached("RespectReducedMotion", typeof(bool), typeof(Motion), true);

	/// <summary>
	/// Identifies the ExitOnRemove attached property (true): an element with an exit animation that is removed from its
	/// parent (a layout's children, a list's items, a content) plays its exit on a picture in its place while the layout
	/// moves on at once.
	/// </summary>
	public static readonly BindableProperty ExitOnRemoveProperty = BindableProperty.CreateAttached("ExitOnRemove", typeof(bool), typeof(Motion), true);

	internal static readonly BindableProperty ControllerProperty = BindableProperty.CreateAttached("Controller", typeof(MotionController), typeof(Motion), null);

	static BindableProperty Animation(string name) =>
		BindableProperty.CreateAttached(name, typeof(MotionAnimation), typeof(Motion), null, propertyChanged: OnChanged);

	static void OnChanged(BindableObject d, object? oldValue, object? newValue) => For(d)?.OnAnimationsChanged();

	static MotionController? For(BindableObject d)
	{
		if (d is VisualElement element)
			return MotionController.For(element);
		Trace.WriteLine($"Motion: a {d.GetType().Name} is not a VisualElement and is not animated.");
		return null;
	}

	/// <summary>
	/// Gets whether the user asked for reduced motion (the platform's setting: Windows' animation effects off, macOS and iOS
	/// "Reduce motion", ...).
	/// </summary>
	public static bool IsReducedMotion => ReducedMotionOverride ?? MgAccessibilitySettings.ReduceMotion;

	/// <summary>Overrides the platform's reduced-motion setting for Motion (null: the platform's).</summary>
	public static bool? ReducedMotionOverride { get; set; }

	internal static bool IsReducedFor(Element element)
	{
		if (!IsReducedMotion)
			return false;
		for (Element? e = element; e is not null; e = e.Parent)
		{
			if (e.IsSet(RespectReducedMotionProperty))
				return GetRespectReducedMotion(e);
		}
		return true;
	}

	/// <summary>Gets the enter animation.</summary>
	public static MotionAnimation? GetEnter(BindableObject element) => (MotionAnimation?)element.GetValue(EnterProperty);

	/// <summary>Sets the enter animation (when the element comes into a window, or is shown again).</summary>
	public static void SetEnter(BindableObject element, MotionAnimation? value) => element.SetValue(EnterProperty, value);

	/// <summary>Gets the exit animation.</summary>
	public static MotionAnimation? GetExit(BindableObject element) => (MotionAnimation?)element.GetValue(ExitProperty);

	/// <summary>Sets the exit animation (before the element is hidden, or when it is removed).</summary>
	public static void SetExit(BindableObject element, MotionAnimation? value) => element.SetValue(ExitProperty, value);

	/// <summary>Gets the hover animation.</summary>
	public static MotionAnimation? GetHover(BindableObject element) => (MotionAnimation?)element.GetValue(HoverProperty);

	/// <summary>Sets the animation played while the pointer is over the element.</summary>
	public static void SetHover(BindableObject element, MotionAnimation? value) => element.SetValue(HoverProperty, value);

	/// <summary>Gets the press animation.</summary>
	public static MotionAnimation? GetPress(BindableObject element) => (MotionAnimation?)element.GetValue(PressProperty);

	/// <summary>Sets the animation played while the element is pressed.</summary>
	public static void SetPress(BindableObject element, MotionAnimation? value) => element.SetValue(PressProperty, value);

	/// <summary>Gets the focus animation.</summary>
	public static MotionAnimation? GetFocus(BindableObject element) => (MotionAnimation?)element.GetValue(FocusProperty);

	/// <summary>Sets the animation played while the keyboard focus is within the element.</summary>
	public static void SetFocus(BindableObject element, MotionAnimation? value) => element.SetValue(FocusProperty, value);

	/// <summary>Gets the animation run on <see cref="TriggerProperty"/>.</summary>
	public static MotionAnimation? GetAnimation(BindableObject element) => (MotionAnimation?)element.GetValue(AnimationProperty);

	/// <summary>Sets the animation run on <see cref="TriggerProperty"/>.</summary>
	public static void SetAnimation(BindableObject element, MotionAnimation? value) => element.SetValue(AnimationProperty, value);

	/// <summary>Gets when <see cref="AnimationProperty"/> runs.</summary>
	public static MotionTrigger GetTrigger(BindableObject element) => (MotionTrigger)element.GetValue(TriggerProperty);

	/// <summary>Sets when <see cref="AnimationProperty"/> runs.</summary>
	public static void SetTrigger(BindableObject element, MotionTrigger value) => element.SetValue(TriggerProperty, value);

	/// <summary>Gets the transitions.</summary>
	public static MotionTransitionCollection? GetTransition(BindableObject element) => (MotionTransitionCollection?)element.GetValue(TransitionProperty);

	/// <summary>Sets the transitions (<c>"Opacity 200ms ease-out, BackgroundColor 150ms"</c>).</summary>
	public static void SetTransition(BindableObject element, MotionTransitionCollection? value) => element.SetValue(TransitionProperty, value);

	/// <summary>Gets the origin of scales, rotations and skews, relative to the element's size.</summary>
	public static Point GetTransformOrigin(BindableObject element) => (Point)element.GetValue(TransformOriginProperty);

	/// <summary>Sets the origin of scales, rotations and skews (0.5,0.5: the center).</summary>
	public static void SetTransformOrigin(BindableObject element, Point value) => element.SetValue(TransformOriginProperty, value);

	/// <summary>Gets whether the element's animations follow the reduced-motion setting.</summary>
	public static bool GetRespectReducedMotion(BindableObject element) => (bool)element.GetValue(RespectReducedMotionProperty);

	/// <summary>Sets whether the animations of the element and the elements in it follow the reduced-motion setting (true).</summary>
	public static void SetRespectReducedMotion(BindableObject element, bool value) => element.SetValue(RespectReducedMotionProperty, value);

	/// <summary>Gets whether the element's exit plays on a picture in its place when it is removed from its parent.</summary>
	public static bool GetExitOnRemove(BindableObject element) => (bool)element.GetValue(ExitOnRemoveProperty);

	/// <summary>Sets whether the element's exit plays on a picture in its place when it is removed from its parent (true).</summary>
	public static void SetExitOnRemove(BindableObject element, bool value) => element.SetValue(ExitOnRemoveProperty, value);
}

/// <summary>Code access to <see cref="MauiNt.Modern.Motion"/>.</summary>
public static class MotionExtensions
{
	/// <summary>Gets the element's Motion controller (play, stop, pause, resume, seek).</summary>
	public static MotionController Motion(this VisualElement element)
	{
		ArgumentNullException.ThrowIfNull(element);
		return MotionController.For(element);
	}

	/// <summary>
	/// Plays an animation on the element and completes when it ends: <see cref="MotionResult.Completed"/>, or
	/// <see cref="MotionResult.Stopped"/> when it is stopped or replaced, or <see cref="MotionResult.Skipped"/> under
	/// reduced motion. An animation that repeats forever completes only when stopped.
	/// </summary>
	public static Task<MotionResult> AnimateAsync(this VisualElement element, MotionAnimation animation)
	{
		ArgumentNullException.ThrowIfNull(element);
		ArgumentNullException.ThrowIfNull(animation);
		return MotionController.For(element).Play(animation);
	}

	/// <summary>Plays an animation given as the shorthand (<c>"shake"</c>, <c>"fade-out 200ms"</c>); see the other overload.</summary>
	public static Task<MotionResult> AnimateAsync(this VisualElement element, string animation) => element.AnimateAsync(MotionAnimation.Parse(animation));
}
