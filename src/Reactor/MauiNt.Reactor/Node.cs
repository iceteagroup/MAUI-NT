// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Controls;
using NT.Reactor;

namespace MauiNt.Reactor;

/// <summary>
/// A node that stands for a MAUI NT element (a view, a layout, a page, a Shell item) of type <typeparamref name="T"/>.
/// The generated fluent methods set its bindable properties (<c>.Text("OK")</c>, <c>.Padding(new Thickness(8))</c>) and
/// handle its events (<c>.OnClicked(b => ...)</c>); <see cref="NodeExtensions"/> adds its children. Made by the factory
/// methods of <see cref="ReactorComponent"/>: <c>Button()</c>, <c>VerticalStackLayout()</c>, <c>ContentPage()</c>.
/// </summary>
public class Node<T> : ElementNode where T : BindableObject, new()
{
    protected override object CreateNative() => new T();

    protected override ChildSlot? GetDefaultSlot(object native) => MauiSlots.Default(native);
}
