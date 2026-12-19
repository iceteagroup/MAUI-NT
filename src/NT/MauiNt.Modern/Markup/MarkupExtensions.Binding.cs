// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using System.Windows.Input;
using Microsoft.Maui.Controls;

namespace MauiNt.Markup;

// Bindings: MAUI bindings (BindableObject.SetBinding) to the binding context (BindableObject.BindingContext, inherited;
// .BindingContext(x) is generated, .DataContext(x) is the same with the name WinForms-NT and WPF NT use) or to a source.
// The parameters are those of the WinForms-NT and WPF NT methods: property, path, source, convert, convertBack,
// format, mode; plus MAUI's converter.

public static partial class MarkupExtensions
{
	/// <summary>Sets <see cref="BindableObject.BindingContext"/>: what the bindings of the element and of the elements inside bind to.</summary>
	public static T DataContext<T>(this T element, object? context) where T : BindableObject
	{
		element.BindingContext = context;
		return element;
	}

	/// <summary>
	/// Binds <paramref name="property"/> of the element to <paramref name="path"/> (a property path in the binding
	/// context, or in <paramref name="source"/>). <paramref name="convert"/> converts the source value for the element and
	/// <paramref name="convertBack"/> the element's value for the source (or <paramref name="converter"/>, a MAUI
	/// converter); <paramref name="format"/> is a format string (<see cref="BindingBase.StringFormat"/>: <c>"{0:N0} €"</c>).
	/// </summary>
	public static T Bind<T>(this T element, BindableProperty property, string path = ".", object? source = null,
		Func<object?, object?>? convert = null, Func<object?, object?>? convertBack = null, string? format = null,
		BindingMode mode = BindingMode.Default, IValueConverter? converter = null, object? converterParameter = null,
		object? fallbackValue = null) where T : BindableObject
	{
		ArgumentNullException.ThrowIfNull(property);
		var binding = new Binding(path, mode, converter ?? (convert is null && convertBack is null ? null : new FuncConverter(convert, convertBack)),
			converterParameter, format, source);
		if (fallbackValue is not null)
			binding.FallbackValue = fallbackValue;
		element.SetBinding(property, binding);
		return element;
	}

	/// <summary>
	/// Binds the default property of the element (<see cref="DefaultBindingProperty(Type)"/>: Text, IsChecked,
	/// IsToggled, Value, SelectedItem, Date, ItemsSource...) to <paramref name="path"/>.
	/// </summary>
	public static T Bind<T>(this T element, string path, Func<object?, object?>? convert = null,
		Func<object?, object?>? convertBack = null, object? source = null, string? format = null,
		BindingMode mode = BindingMode.Default, IValueConverter? converter = null, object? converterParameter = null) where T : BindableObject
		=> element.Bind(DefaultBindingProperty(element.GetType()), path, source, convert, convertBack, format, mode, converter, converterParameter);

	/// <summary>
	/// Binds the command of a button, an image button, a menu item, a tap gesture... (its <c>CommandProperty</c>) to
	/// <paramref name="path"/> (an <see cref="ICommand"/>), and its parameter.
	/// </summary>
	public static T BindCommand<T>(this T element, string path, object? parameter = null, object? source = null) where T : BindableObject
	{
		BindableProperty command = FindProperty(element.GetType(), "CommandProperty")
			?? throw new ArgumentException($"{element.GetType().Name} has no CommandProperty.", nameof(element));
		if (parameter is not null && FindProperty(element.GetType(), "CommandParameterProperty") is { } parameterProperty)
			element.SetValue(parameterProperty, parameter);
		return element.Bind(command, path, source, mode: BindingMode.OneWay);
	}

	/// <summary>
	/// The property <see cref="Bind{T}(T, string, Func{object?, object?}?, Func{object?, object?}?, object?, string?, BindingMode, IValueConverter?, object?)"/>
	/// binds on <paramref name="type"/>: Text (labels, entries, editors, search bars, spans), IsChecked (check boxes,
	/// radio buttons), IsToggled (switches), Value (sliders, steppers, the modern gauges and inputs), SelectedItem
	/// (pickers), Date and Time (date and time pickers), Progress (progress bars), Source (images), IsRunning (activity
	/// indicators), ItemsSource (collection views); else the first of Value, Text, IsChecked, SelectedItem, ItemsSource,
	/// Content the type has.
	/// </summary>
	public static BindableProperty DefaultBindingProperty(Type type)
	{
		BindableProperty? known = type switch
		{
			_ when typeof(Label).IsAssignableFrom(type) => Label.TextProperty,
			_ when typeof(InputView).IsAssignableFrom(type) => InputView.TextProperty,
			_ when typeof(Span).IsAssignableFrom(type) => Span.TextProperty,
			_ when typeof(CheckBox).IsAssignableFrom(type) => CheckBox.IsCheckedProperty,
			_ when typeof(RadioButton).IsAssignableFrom(type) => RadioButton.IsCheckedProperty,
			_ when typeof(Switch).IsAssignableFrom(type) => Switch.IsToggledProperty,
			_ when typeof(Slider).IsAssignableFrom(type) => Slider.ValueProperty,
			_ when typeof(Stepper).IsAssignableFrom(type) => Stepper.ValueProperty,
			_ when typeof(Picker).IsAssignableFrom(type) => Picker.SelectedItemProperty,
			_ when typeof(DatePicker).IsAssignableFrom(type) => DatePicker.DateProperty,
			_ when typeof(TimePicker).IsAssignableFrom(type) => TimePicker.TimeProperty,
			_ when typeof(ProgressBar).IsAssignableFrom(type) => ProgressBar.ProgressProperty,
			_ when typeof(Image).IsAssignableFrom(type) => Image.SourceProperty,
			_ when typeof(ActivityIndicator).IsAssignableFrom(type) => ActivityIndicator.IsRunningProperty,
			_ when typeof(ItemsView).IsAssignableFrom(type) => ItemsView.ItemsSourceProperty,
			_ => null,
		};
		if (known is not null)
			return known;
		foreach (string name in (ReadOnlySpan<string>)["Value", "Text", "IsChecked", "SelectedItem", "ItemsSource", "Content"])
		{
			if (FindProperty(type, name + "Property") is { } property)
				return property;
		}

		throw new ArgumentException($"{type.Name} has no default property to bind: use Bind(property, path).", nameof(type));
	}

	sealed class FuncConverter(Func<object?, object?>? convert, Func<object?, object?>? convertBack) : IValueConverter
	{
		public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> convert is null ? value : convert(value);

		public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
			=> convertBack is null ? Binding.DoNothing : convertBack(value);
	}
}
