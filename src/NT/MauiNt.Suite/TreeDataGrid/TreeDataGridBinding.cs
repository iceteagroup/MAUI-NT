// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using System.Reflection;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Internals;

namespace MauiNt.Suite;

/// <summary>Reads bindings without a view for each cell: a path is read directly, only what is more than that needs an object.</summary>
static class TreeDataGridBinding
{
	sealed class Probe : BindableObject
	{
		internal static readonly BindableProperty ValueProperty = BindableProperty.Create("Value", typeof(object), typeof(Probe), null, BindingMode.TwoWay);
	}

	internal static TreeDataGridAccessor? Read(BindingBase? binding)
	{
		if (binding is null)
			return null;
		var plain = binding.FallbackValue is null && binding.TargetNullValue is null;
		if (plain && binding is Binding { Source: null } simple)
			return Direct(simple.Path is null or "." ? "" : simple.Path, simple.Mode, simple.Converter, simple.ConverterParameter, simple.ConverterCulture);
		// What XAML with x:DataType makes of a path.
		if (plain && binding is TypedBindingBase { Source: null } typed && PathOf(typed, out var writes) is { } path)
			return Direct(path, writes ? typed.Mode : BindingMode.OneWay, typed.Converter, typed.ConverterParameter, typed.ConverterCulture);
		return Probed(binding);
	}

	static TreeDataGridAccessor Direct(string path, BindingMode mode, IValueConverter? converter, object? parameter, CultureInfo? given)
	{
		var raw = path.Length == 0 ? null : TreeDataGridAccessor.FromPath(path);
		var writes = raw is not null && mode is not (BindingMode.OneWay or BindingMode.OneTime);
		if (converter is null)
			return raw is not null && writes ? raw : TreeDataGridAccessor.FromDelegate<object, object?>(i => raw is null ? i : raw.GetValue(i), null, raw?.Path);
		CultureInfo Culture() => given ?? CultureInfo.CurrentCulture;
		return TreeDataGridAccessor.FromDelegate<object, object?>(
			i => converter.Convert(raw is null ? i : raw.GetValue(i), typeof(object), parameter, Culture()) is { } value && value != BindableProperty.UnsetValue && value != Binding.DoNothing ? value : null,
			!writes ? null : (i, v) =>
			{
				var back = converter.ConvertBack(v, raw!.GetValueType(i) ?? typeof(object), parameter, Culture());
				if (back == BindableProperty.UnsetValue)
					throw new FormatException();
				if (back != Binding.DoNothing)
					raw.SetValue(i, back, Culture());
			}, raw?.Path);
	}

	/// <summary>
	/// The path of a compiled binding: it knows the names of the properties on the way, whose changes it follows. Null when that
	/// doesn't lead to its value, or can't be seen.
	/// </summary>
	static string? PathOf(TypedBindingBase binding, out bool writes)
	{
		writes = false;
		var type = binding.GetType();
		const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
		if (type is not { IsGenericType: true, GenericTypeArguments: [var item, var value] } || type.GetField("_handlers", Hidden)?.GetValue(binding) is not Array { Length: > 0 } handlers)
			return null;
		var names = new List<string>();
		foreach (var handler in handlers)
		{
			if (handler?.GetType().GetProperty("PropertyName")?.GetValue(handler) is not string name)
				return null;
			names.Add(name);
		}
		var at = item;
		foreach (var name in names)
		{
			if (at.GetProperty(name, BindingFlags.Instance | BindingFlags.Public) is not { } property || property.GetIndexParameters().Length > 0)
				return null;
			at = property.PropertyType;
		}
		if (at != value && Nullable.GetUnderlyingType(value) != at)
			return null;
		writes = type.GetField("_setter", Hidden)?.GetValue(binding) is not null;
		return string.Join('.', names);
	}

	/// <summary>Lets a binding do its work on an object that has each item in turn.</summary>
	static TreeDataGridAccessor Probed(BindingBase binding)
	{
		// (made when it is first read, on the thread of the grid)
		Probe? probe = null;
		return TreeDataGridAccessor.FromDelegate<object, object?>(i =>
		{
			if (probe is null)
			{
				probe = new Probe();
				probe.SetBinding(Probe.ValueProperty, binding);
			}
			probe.BindingContext = i;
			var value = probe.GetValue(Probe.ValueProperty);
			probe.BindingContext = null;
			return value;
		});
	}
}
