// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Runtime.CompilerServices;
using Microsoft.Maui.Controls;
using NT.Reactor;

namespace MauiNt.Reactor;

/// <summary>Items views whose items are rendered by a function: <c>CollectionView().ItemsSource(customers, c => Label().Text(c.Name))</c>.</summary>
public static class ItemsTemplateExtensions
{
    /// <summary>
    /// Shows <paramref name="items"/>, each rendered by <paramref name="render"/>. The items view keeps its containers;
    /// each container renders its item in a root of its own.
    /// </summary>
    public static Node<T> ItemsSource<T, TItem>(this Node<T> node, IEnumerable<TItem> items, Func<TItem, VisualNode?> render)
        where T : ItemsView, new()
    {
        node.SetProperty(ItemsTemplate.SourceKey, items);
        node.SetProperty(ItemsTemplate.RenderKey, (Func<object?, VisualNode?>)(item => item is TItem typed ? render(typed) : null));
        return node;
    }
}

internal static class ItemsTemplate
{
    private static readonly ConditionalWeakTable<ItemsView, Holder> s_holders = new();

    public static readonly PropertyKey SourceKey = new PropertyKey<ItemsView, IEnumerable?>("ItemsSource",
        v => v.ItemsSource, (v, items) => { EnsureTemplate(v); v.ItemsSource = items; }, v => v.ClearValue(ItemsView.ItemsSourceProperty));

    // Compared by reference, so each render's function is applied: the realized containers render again with it.
    public static readonly PropertyKey RenderKey = new PropertyKey<ItemsView, Func<object?, VisualNode?>?>("ItemTemplate",
        null, (v, render) => SetRender(v, render), v => SetRender(v, null));

    private static void EnsureTemplate(ItemsView view)
    {
        if (view.ItemTemplate is not null && s_holders.TryGetValue(view, out _))
            return;
        var holder = s_holders.GetValue(view, _ => new Holder());
        view.ItemTemplate = new DataTemplate(() => new ItemHost(holder));
    }

    private static void SetRender(ItemsView view, Func<object?, VisualNode?>? render)
    {
        EnsureTemplate(view);
        var holder = s_holders.GetValue(view, _ => new Holder());
        holder.Render = render;
        foreach (var host in holder.Hosts)
            host.RenderItem();
    }

    internal sealed class Holder
    {
        private readonly List<WeakReference<ItemHost>> _hosts = [];

        public Func<object?, VisualNode?>? Render { get; set; }

        public IEnumerable<ItemHost> Hosts
        {
            get
            {
                _hosts.RemoveAll(w => !w.TryGetTarget(out _));
                foreach (var weak in _hosts.ToArray())
                {
                    if (weak.TryGetTarget(out var host))
                        yield return host;
                }
            }
        }

        public void Add(ItemHost host) => _hosts.Add(new WeakReference<ItemHost>(host));
    }
}

/// <summary>The view an item template creates: renders its item (its binding context) with its items view's function.</summary>
internal sealed class ItemHost : ContentView
{
    private readonly ItemsTemplate.Holder _holder;
    private ReactorRoot? _root;

    public ItemHost(ItemsTemplate.Holder holder)
    {
        _holder = holder;
        holder.Add(this);
    }

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        RenderItem();
    }

    internal void RenderItem()
    {
        _root ??= ReactorHosting.CreateRoot(Dispatcher, native => Content = native as View);
        _root.Render(BindingContext is null ? null : _holder.Render?.Invoke(BindingContext));
    }
}
