// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Modern;
using MauiNt.Theming;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;

namespace MauiNt.Markup;

/// <summary>
/// A MAUI <see cref="Style"/> for elements of type <typeparamref name="T"/>, built in code:
/// <code>
/// static readonly Style&lt;Button&gt; Primary = new Style&lt;Button&gt;(
///         (Button.BackgroundColorProperty, Colors.RoyalBlue),
///         (Button.TextColorProperty, Colors.White))
///     .BasedOn(baseStyle);
/// new Button().Text("Save").Style(Primary);
/// </code>
/// It converts to <see cref="Style"/> (the generated <c>.Style(style)</c> takes it, and so do resources).
/// </summary>
public sealed class Style<T> where T : BindableObject
{
	/// <summary>A style with <paramref name="setters"/>.</summary>
	public Style(params (BindableProperty Property, object Value)[] setters)
	{
		Value = new Style(typeof(T));
		foreach ((BindableProperty property, object value) in setters)
			Set(property, value);
	}

	/// <summary>The MAUI style.</summary>
	public Style Value { get; }

	/// <summary>Adds a setter and returns the style.</summary>
	public Style<T> Set(BindableProperty property, object value)
	{
		Value.Setters.Add(new Setter { Property = property, Value = value });
		return this;
	}

	/// <summary>Adds a setter whose value is the resource <paramref name="key"/> (it follows the theme: <c>"Nt.Accent"</c>...) and returns the style.</summary>
	public Style<T> SetResource(BindableProperty property, string key)
	{
		Value.Setters.Add(new Setter { Property = property, Value = new Microsoft.Maui.Controls.Internals.DynamicResource(key) });
		return this;
	}

	/// <summary>Makes <paramref name="style"/> the base style (<see cref="Style.BasedOn"/>) and returns the style.</summary>
	public Style<T> BasedOn(Style style)
	{
		Value.BasedOn = style;
		return this;
	}

	/// <summary>Applies the style to the types derived from <typeparamref name="T"/> too, as an implicit style.</summary>
	public Style<T> ApplyToDerivedTypes(bool apply = true)
	{
		Value.ApplyToDerivedTypes = apply;
		return this;
	}

	/// <summary>The MAUI style.</summary>
	public static implicit operator Style(Style<T> style) => style.Value;
}

public static partial class MarkupExtensions
{
	/// <summary>
	/// Runs <paramref name="apply"/> now and again whenever the theme or its light or dark variant changes
	/// (<see cref="NtTheme.Changed"/>, the application's <see cref="Application.RequestedThemeChanged"/>), with whether
	/// it is dark: colors, images or texts that follow the theme. The element is held weakly: the handler goes when it does.
	/// </summary>
	public static T Themed<T>(this T element, Action<T, bool> apply) where T : BindableObject
	{
		ArgumentNullException.ThrowIfNull(apply);
		apply(element, IsDark);
		new ThemeWatch<T>(element, apply);
		return element;
	}

	sealed class ThemeWatch<T> where T : BindableObject
	{
		readonly WeakReference<T> _element;
		readonly Action<T, bool> _apply;
		readonly Application? _application = Application.Current;

		public ThemeWatch(T element, Action<T, bool> apply)
		{
			_element = new WeakReference<T>(element);
			_apply = apply;
			NtTheme.Changed += OnChanged;
			if (_application is not null)
				_application.RequestedThemeChanged += OnRequestedThemeChanged;
		}

		void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e) => OnChanged(sender, e);

		void OnChanged(object? sender, EventArgs e)
		{
			if (_element.TryGetTarget(out T? target))
			{
				IDispatcher? dispatcher = target.Dispatcher;
				if (dispatcher is null || !dispatcher.IsDispatchRequired)
					_apply(target, IsDark);
				else
					dispatcher.Dispatch(() => _apply(target, IsDark));
				return;
			}

			NtTheme.Changed -= OnChanged;
			if (_application is not null)
				_application.RequestedThemeChanged -= OnRequestedThemeChanged;
		}
	}

	/// <summary>
	/// Sets <paramref name="property"/> to <paramref name="light"/> or <paramref name="dark"/> following the
	/// application's light or dark theme (<see cref="BindableObject.SetAppTheme{T}"/>).
	/// </summary>
	public static T AppTheme<T, TValue>(this T element, BindableProperty property, TValue light, TValue dark) where T : BindableObject
	{
		element.SetAppTheme(property, light, dark);
		return element;
	}

	/// <summary>Sets <paramref name="property"/> to the resource <paramref name="key"/>, following its changes (a theme token: <c>"Nt.Accent"</c>).</summary>
	public static T DynamicResource<T>(this T element, BindableProperty property, string key) where T : Element
	{
		element.SetDynamicResource(property, key);
		return element;
	}

	static bool IsDark => NtTheme.Current is not null ? NtTheme.IsDark : ModernTheme.IsDark;
}
