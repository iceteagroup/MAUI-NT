// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui;
using Microsoft.Maui.Controls;
using NT.Reactor;

namespace MauiNt.Reactor;

/// <summary>Where MAUI NT elements hold their children.</summary>
public static class MauiSlots
{
    /// <summary><see cref="Layout.Children"/> (stack layouts, grids, flex and absolute layouts).</summary>
    public static readonly ChildSlot LayoutChildren = new GenericListSlot<Layout, IView>("Children", l => l.Children);

    /// <summary>The content of a page, a content view, a scroll view or a border.</summary>
    public static readonly ChildSlot Content = new ContentSlot();

    /// <summary><see cref="Shell.Items"/>: flyout items and tab bars.</summary>
    public static readonly ChildSlot ShellItems = new GenericListSlot<Shell, ShellItem>("Items", s => s.Items);

    /// <summary><see cref="ShellItem.Items"/>: the tabs of a tab bar or flyout item.</summary>
    public static readonly ChildSlot ShellSections = new GenericListSlot<ShellItem, ShellSection>("Items", s => s.Items);

    /// <summary><see cref="ShellSection.Items"/>: the contents of a tab.</summary>
    public static readonly ChildSlot ShellContents = new GenericListSlot<ShellSection, ShellContent>("Items", s => s.Items);

    /// <summary>The children of a tabbed or carousel page.</summary>
    public static readonly ChildSlot MultiPageChildren = new GenericListSlot<TabbedPage, Page>("Children", p => p.Children);

    /// <summary>The root page of a <see cref="NavigationPage"/>; pages above it are pushed with <see cref="Navigator"/>.</summary>
    public static readonly ChildSlot NavigationRoot = new NavigationRootSlot();

    /// <summary>The slot an element's children go to when none is named.</summary>
    public static ChildSlot? Default(object native) => native switch
    {
        Layout => LayoutChildren,
        ContentPage or ContentView or ScrollView or Border or ShellContent => Content,
        Shell => ShellItems,
        ShellItem => ShellSections,
        ShellSection => ShellContents,
        TabbedPage => MultiPageChildren,
        NavigationPage => NavigationRoot,
        _ => null,
    };

    private sealed class GenericListSlot<TParent, TChild>(string name, Func<TParent, IList<TChild>> list) : ChildSlot(name)
    {
        public override void Insert(object parent, int index, object child) => list((TParent)parent).Insert(index, (TChild)child);

        public override void Remove(object parent, int index, object child) => list((TParent)parent).RemoveAt(index);
    }

    private sealed class NavigationRootSlot() : ChildSlot("Root")
    {
        public override bool IsSingle => true;

        public override void Insert(object parent, int index, object child)
        {
            var navigation = (NavigationPage)parent;
            if (navigation.Navigation.NavigationStack.Count > 0)
            {
                // A new root page in place of the old one: under it, then the old one removed.
                navigation.Navigation.InsertPageBefore((Page)child, navigation.Navigation.NavigationStack[0]);
                navigation.Navigation.RemovePage(navigation.Navigation.NavigationStack[1]);
                return;
            }
            _ = navigation.PushAsync((Page)child, animated: false);
        }

        // The root stays until a new one replaces it (a navigation page cannot be empty).
        public override void Remove(object parent, int index, object child) { }
    }

    private sealed class ContentSlot() : ChildSlot("Content")
    {
        public override bool IsSingle => true;

        public override void Insert(object parent, int index, object child)
        {
            switch (parent)
            {
                case ContentPage page: page.Content = (View)child; break;
                case ContentView view: view.Content = (View)child; break;
                case ScrollView scroll: scroll.Content = (View)child; break;
                case Border border: border.Content = (View)child; break;
                case ShellContent shell: shell.Content = child; break;
                default: throw new InvalidOperationException($"{parent.GetType().Name} has no content.");
            }
        }

        // Clears the content only while it still holds this child (a render may have set another one already).
        public override void Remove(object parent, int index, object child)
        {
            switch (parent)
            {
                case ContentPage page when ReferenceEquals(page.Content, child): page.Content = null; break;
                case ContentView view when ReferenceEquals(view.Content, child): view.Content = null; break;
                case ScrollView scroll when ReferenceEquals(scroll.Content, child): scroll.Content = null; break;
                case Border border when ReferenceEquals(border.Content, child): border.Content = null; break;
                case ShellContent shell when ReferenceEquals(shell.Content, child): shell.Content = null; break;
            }
        }
    }
}
