// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using Microsoft.Maui.Controls;
using NT.Reactor;

// The NT Reactor source generator writes Badge(), .Count(), .Caption() and .OnCountChanged() for this view.
[assembly: ReactorWrapper(typeof(ReactorSample.Badge))]

namespace ReactorSample;

/// <summary>An application's own view: a label that shows a caption and a count.</summary>
public class Badge : Label
{
    public static readonly BindableProperty CountProperty = BindableProperty.Create(
        nameof(Count), typeof(int), typeof(Badge), 0, propertyChanged: (b, _, _) => ((Badge)b).OnCountChanged());

    public Badge() => Update();

    /// <summary>The count (a bindable property).</summary>
    public int Count
    {
        get => (int)GetValue(CountProperty);
        set => SetValue(CountProperty, value);
    }

    /// <summary>The caption before the count (a CLR property, reset to its [DefaultValue]).</summary>
    [DefaultValue("Badge")]
    public string Caption
    {
        get;
        set { field = value; Update(); }
    } = "Badge";

    /// <summary>Raised when <see cref="Count"/> changes.</summary>
    public event EventHandler? CountChanged;

    private void OnCountChanged()
    {
        Update();
        CountChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Update() => Text = $"{Caption}: {Count}";
}
