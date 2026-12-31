// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

/// <summary>
/// The transitions of one element (<see cref="Motion.TransitionProperty"/>): while the element is in a window, a listed property
/// whose value changes shows the way from the value it showed to the new one. The property has its new value at once, below
/// the values shown (a binding, style or visual state that set it stays); an interrupted transition starts from where it is.
/// </summary>
internal sealed class MotionTransitions
{
	readonly VisualElement _element;
	readonly List<Watch> _watches = new();
	bool _attached;
	object? _frame;
	bool _showing;

	public MotionTransitions(VisualElement element) => _element = element;

	public void Set(MotionTransitionCollection? transitions, bool attached)
	{
		Detach();
		_watches.Clear();
		foreach (var transition in transitions ?? [])
		{
			if ((transition.BindableProperty ?? Find(_element.GetType(), transition.Property)) is { } property)
				_watches.Add(new Watch(property, transition));
			else
				Trace.WriteLine($"Motion: {_element.GetType().Name} has no property '{transition.Property}' to transition.");
		}
		if (attached)
			Attach();
	}

	public void Attach()
	{
		if (_attached || _watches.Count == 0)
			return;
		_attached = true;
		_frame = null;
		foreach (var watch in _watches)
			watch.Shown = _element.GetValue(watch.Property);
		_element.PropertyChanged += OnPropertyChanged;
	}

	public void Detach()
	{
		if (!_attached)
			return;
		_attached = false;
		_element.PropertyChanged -= OnPropertyChanged;
		foreach (var watch in _watches)
			End(watch);
	}

	void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (_showing)
			return;
		foreach (var watch in _watches)
		{
			if (watch.Property.PropertyName == e.PropertyName)
				OnChanged(watch);
		}
	}

	void OnChanged(Watch watch)
	{
		var (from, to) = (watch.Shown, _element.GetValue(watch.Property));
		watch.Start = null;
		watch.Mix = null;
		watch.Shown = to;
		var transition = watch.Transition;
		if (Equals(from, to) || transition.Duration <= TimeSpan.Zero || _element.Handler?.PlatformView is not MgView { Root: not null, IsVisible: true }
			|| Motion.IsReducedFor(_element) || !MgMotionInterop.CanShow(_element, watch.Property) || Mixer(from, to) is not { } mix)
			return;
		watch.Mix = mix;
		watch.Shown = from;
		RequestFrame();
	}

	void RequestFrame()
	{
		if (_frame is not null || !_watches.Any(w => w.Mix is not null) || _element.Handler?.PlatformView is not MgView node)
			return;
		// (before the next frame is drawn: the new value is not seen before the old one)
		var frame = _frame = new object();
		node.RequestAnimationFrame(now =>
		{
			if (_frame != frame)
				return;
			_frame = null;
			foreach (var watch in _watches)
				Step(watch, now);
			RequestFrame();
		});
	}

	void Step(Watch watch, TimeSpan now)
	{
		if (watch.Mix is not { } mix)
			return;
		watch.Start ??= now;
		var elapsed = now - watch.Start.Value - watch.Transition.Delay;
		if (elapsed >= watch.Transition.Duration)
		{
			End(watch);
			return;
		}
		watch.Shown = mix(elapsed <= TimeSpan.Zero ? 0 : watch.Transition.Easing.Evaluate(elapsed / watch.Transition.Duration));
		_showing = true;
		try
		{
			MgMotionInterop.Show(_element, watch.Property, watch.Shown);
		}
		finally
		{
			_showing = false;
		}
	}

	void End(Watch watch)
	{
		if (watch.Mix is null)
			return;
		watch.Mix = null;
		_showing = true;
		try
		{
			if (watch.Start is not null)
				MgMotionInterop.ShowOwn(_element, watch.Property);
		}
		finally
		{
			_showing = false;
		}
		watch.Shown = _element.GetValue(watch.Property);
	}

	/// <summary>The values between two of a property, 0 to 1 and beyond (an easing may overshoot); null: they change at once.</summary>
	static Func<double, object>? Mixer(object? from, object? to)
	{
		static double Mix(double a, double b, double t) => a + (b - a) * t;
		static Color MixColor(Color a, Color b, double t) => new((float)Math.Clamp(Mix(a.Red, b.Red, t), 0, 1), (float)Math.Clamp(Mix(a.Green, b.Green, t), 0, 1),
			(float)Math.Clamp(Mix(a.Blue, b.Blue, t), 0, 1), (float)Math.Clamp(Mix(a.Alpha, b.Alpha, t), 0, 1));
		// No color is transparent, as in CSS: the other color fades
		static (Color, Color)? Colors(Color? a, Color? b) => (a, b) switch
		{
			(null, null) => null,
			(null, _) => (b.WithAlpha(0), b),
			(_, null) => (a, a.WithAlpha(0)),
			_ => (a, b),
		};
		static bool IsPlain(object? value) => value is null || value is SolidColorBrush || value is Brush { IsEmpty: true };

		switch (from, to)
		{
			case (double a, double b) when double.IsFinite(a) && double.IsFinite(b):
				return t => Mix(a, b, t);
			case (float a, float b) when float.IsFinite(a) && float.IsFinite(b):
				return t => (float)Mix(a, b, t);
			case (Thickness a, Thickness b):
				return t => new Thickness(Mix(a.Left, b.Left, t), Mix(a.Top, b.Top, t), Mix(a.Right, b.Right, t), Mix(a.Bottom, b.Bottom, t));
			case (CornerRadius a, CornerRadius b):
				return t => new CornerRadius(Mix(a.TopLeft, b.TopLeft, t), Mix(a.TopRight, b.TopRight, t), Mix(a.BottomLeft, b.BottomLeft, t), Mix(a.BottomRight, b.BottomRight, t));
			case (Point a, Point b):
				return t => new Point(Mix(a.X, b.X, t), Mix(a.Y, b.Y, t));
			case (Color or null, Color or null) when Colors(from as Color, to as Color) is var (a, b):
				return t => MixColor(a, b, t);
			case (Brush or null, Brush or null) when IsPlain(from) && IsPlain(to) && Colors((from as SolidColorBrush)?.Color, (to as SolidColorBrush)?.Color) is var (a, b):
				return t => new SolidColorBrush(MixColor(a, b, t));
			default:
				return null;
		}
	}

	/// <summary>
	/// The property of a type by its name. The usual ones are named here, so that a trimmed or native application has them;
	/// for another one that it may lose, <see cref="MotionTransition(BindableProperty, TimeSpan, MotionEasing, TimeSpan)"/> names it in code.
	/// </summary>
	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "What was trimmed is reported as missing; the constructor that takes the property is the way around.")]
	static BindableProperty? Find(Type type, string name)
	{
		var known = name switch
		{
			nameof(VisualElement.Opacity) => VisualElement.OpacityProperty,
			nameof(VisualElement.Background) => VisualElement.BackgroundProperty,
			nameof(VisualElement.BackgroundColor) => VisualElement.BackgroundColorProperty,
			nameof(VisualElement.TranslationX) => VisualElement.TranslationXProperty,
			nameof(VisualElement.TranslationY) => VisualElement.TranslationYProperty,
			nameof(VisualElement.Scale) => VisualElement.ScaleProperty,
			nameof(VisualElement.ScaleX) => VisualElement.ScaleXProperty,
			nameof(VisualElement.ScaleY) => VisualElement.ScaleYProperty,
			nameof(VisualElement.Rotation) => VisualElement.RotationProperty,
			nameof(VisualElement.RotationX) => VisualElement.RotationXProperty,
			nameof(VisualElement.RotationY) => VisualElement.RotationYProperty,
			nameof(VisualElement.WidthRequest) => VisualElement.WidthRequestProperty,
			nameof(VisualElement.HeightRequest) => VisualElement.HeightRequestProperty,
			nameof(View.Margin) when typeof(View).IsAssignableFrom(type) => View.MarginProperty,
			_ => null,
		};
		if (known is not null)
			return known;
		for (var t = type; t is not null; t = t.BaseType)
		{
			if (t.GetField(name + "Property", BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)?.GetValue(null) is BindableProperty property)
				return property;
		}
		return null;
	}

	sealed class Watch(BindableProperty property, MotionTransition transition)
	{
		public readonly BindableProperty Property = property;
		public readonly MotionTransition Transition = transition;

		/// <summary>The value the element shows.</summary>
		public object? Shown;

		/// <summary>The values of the transition that runs.</summary>
		public Func<double, object>? Mix;
		public TimeSpan? Start;
	}
}
