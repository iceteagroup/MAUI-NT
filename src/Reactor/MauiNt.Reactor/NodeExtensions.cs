// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui;
using Microsoft.Maui.Controls;
using NT.Reactor;

namespace MauiNt.Reactor;

/// <summary>Children and layout: the hand-written methods of <see cref="Node{T}"/>.</summary>
public static class NodeExtensions
{
    /// <summary>Adds children to the element's default slot: a layout's children, a page's or view's content, the items
    /// of a Shell, a tab bar or a tab. Null children are skipped.</summary>
    public static Node<T> Children<T>(this Node<T> node, params VisualNode?[] children) where T : BindableObject, new()
    {
        node.AddChildren(null, children);
        return node;
    }

    /// <summary>Adds children to the element's default slot.</summary>
    public static Node<T> Children<T>(this Node<T> node, IEnumerable<VisualNode?> children) where T : BindableObject, new()
    {
        node.AddChildren(null, children);
        return node;
    }

    /// <summary>Sets the content of a page, a content view, a scroll view, a border or a Shell content to a node.</summary>
    public static Node<T> Content<T>(this Node<T> node, VisualNode? content) where T : BindableObject, new()
    {
        node.AddChildren(MauiSlots.Content, [content]);
        return node;
    }

    /// <summary>The rows of a grid: <c>.Rows("Auto, *, 2*, 40")</c>.</summary>
    public static Node<T> Rows<T>(this Node<T> node, string rows) where T : Grid, new()
    {
        node.SetProperty(GridDefinitions.RowsKey, rows);
        return node;
    }

    /// <summary>The columns of a grid: <c>.Columns("Auto, *")</c>.</summary>
    public static Node<T> Columns<T>(this Node<T> node, string columns) where T : Grid, new()
    {
        node.SetProperty(GridDefinitions.ColumnsKey, columns);
        return node;
    }

    /// <summary>Puts the view in a cell of its grid.</summary>
    public static Node<T> Cell<T>(this Node<T> node, int row, int column, int rowSpan = 1, int columnSpan = 1) where T : BindableObject, new()
        => node.GridRow(row).GridColumn(column).GridRowSpan(rowSpan).GridColumnSpan(columnSpan);

    /// <summary>Sets a bindable property the generated methods do not cover.</summary>
    public static Node<T> Set<T>(this Node<T> node, BindableProperty property, object? value) where T : BindableObject, new()
    {
        node.SetProperty(GridDefinitions.KeyOf(property), value);
        return node;
    }
}

internal static class GridDefinitions
{
    public static readonly PropertyKey RowsKey = new PropertyKey<Grid, string?>("Rows", null,
        (g, v) => g.RowDefinitions = (RowDefinitionCollection)new RowDefinitionCollectionTypeConverter().ConvertFromInvariantString(v ?? "")!,
        g => g.RowDefinitions = []);

    public static readonly PropertyKey ColumnsKey = new PropertyKey<Grid, string?>("Columns", null,
        (g, v) => g.ColumnDefinitions = (ColumnDefinitionCollection)new ColumnDefinitionCollectionTypeConverter().ConvertFromInvariantString(v ?? "")!,
        g => g.ColumnDefinitions = []);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<BindableProperty, PropertyKey> s_keys = new();

    public static PropertyKey KeyOf(BindableProperty property) =>
        s_keys.GetOrAdd(property, p => MauiKeys.Attached<object>(p, p.DeclaringType.Name + "." + p.PropertyName));
}
