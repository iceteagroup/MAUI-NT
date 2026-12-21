// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using Microsoft.Maui.Controls;
using NT.Reactor;

namespace MauiNt.Reactor;

/// <summary>Property keys on MAUI's bindable property system, used by the generated code.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class MauiKeys
{
    /// <summary>A bindable property: set with <see cref="BindableObject.SetValue(BindableProperty, object)"/> (skipped when
    /// the element already has the value), reset with <see cref="BindableObject.ClearValue(BindableProperty)"/>, which gives
    /// the element back what its style or parent gives it.</summary>
    public static PropertyKey Property<TNative, TValue>(BindableProperty property, string name) where TNative : BindableObject
        => new BindablePropertyKey(property, name);

    /// <summary>An attached property (<c>Grid.Row</c>): as <see cref="Property"/>.</summary>
    public static PropertyKey Attached<TValue>(BindableProperty property, string name) => new BindablePropertyKey(property, name);

    /// <summary>A CLR property with no bindable property behind it.</summary>
    public static PropertyKey Clr<TNative, TValue>(string name, Func<TNative, TValue>? get, Action<TNative, TValue> set, Action<TNative>? reset)
        where TNative : class
        => PropertyKeys.Clr(name, get, set, reset);

    private sealed class BindablePropertyKey(BindableProperty property, string name) : PropertyKey(name)
    {
        public override void Apply(object native, object? value)
        {
            var element = (BindableObject)native;
            if (Equals(element.GetValue(property), value))
                return;
            element.SetValue(property, value);
        }

        public override void Reset(object native) => ((BindableObject)native).ClearValue(property);
    }
}
