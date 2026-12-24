// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

// MAUI NT: visual inheritance (docs/VISUAL-INHERITANCE.md). What InitializeComponent of a derived XAML class calls.

#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace Microsoft.Maui.Controls.Xaml.Internals
{
	/// <summary>For the code that the XAML compilers generate. Not for use in an application.</summary>
	[EditorBrowsable(EditorBrowsableState.Never)]
	public static class VisualInheritance
	{
		/// <summary>Takes an inherited element out of its parent, before the derived class puts it in another one.</summary>
		public static void Detach(object element)
		{
			if (element is not Element { Parent: { } parent } child)
				return;

			if (!TryDetach(parent, child))
				throw new XamlParseException($"The inherited element {Describe(child)} can't be moved out of {parent.GetType().Name}.");
		}

		/// <summary>Moves an element to a position among its siblings (<c>x:ChildIndex</c>); past the end means last.</summary>
		public static void SetChildIndex(object element, int index)
		{
			if (element is not Element { Parent: { } parent } child || !TryMove(parent, child, index))
				throw new XamlParseException($"x:ChildIndex can't be used on {Describe(element)}: its parent has no list of children that can be sorted.");
		}

		/// <summary>
		/// Keeps the resources of the base class available in the dictionary that the derived class sets on the same
		/// element. A key of the derived class hides the same key of the base class.
		/// </summary>
		public static void InheritResources(ResourceDictionary resources, object element)
		{
			if (resources is null || element is not IResourcesProvider { IsResourcesCreated: true } provider || ReferenceEquals(provider.Resources, resources))
				return;

			((IList<ResourceDictionary>)resources.MergedDictionaries).Insert(0, provider.Resources);
		}

		static string Describe(object? element)
			=> element is Element { StyleId: { Length: > 0 } name } ? $"'{name}'" : element?.GetType().Name ?? "null";

		static bool TryDetach(Element parent, Element child)
		{
			switch (parent)
			{
				case ContentPage page when page.Content == child:
					page.Content = null;
					return true;
				case ContentView view when view.Content == child:
					view.Content = null;
					return true;
				case ScrollView scroll when scroll.Content == child:
					scroll.Content = null;
					return true;
				case Border border when border.Content == child:
					border.Content = null;
					return true;
			}

			return TryMove(parent, child, index: null);
		}

		// Moves the child in the list of its parent, or takes it out of the list when there is no index.
		static bool TryMove(Element parent, Element child, int? index)
			=> parent switch
			{
				Layout layout when child is IView view => TryMove(layout.Children, view, index),
				FormattedString text when child is Span span => TryMove(text.Spans, span, index),
				MultiPage<Page> pages when child is Page page => TryMove(pages.Children, page, index),
				Shell shell when child is ShellItem item => TryMove(shell.Items, item, index),
				ShellItem item when child is ShellSection section => TryMove(item.Items, section, index),
				ShellSection section when child is ShellContent content => TryMove(section.Items, content, index),
				Page page when child is ToolbarItem item => TryMove(page.ToolbarItems, item, index),
				Page page when child is MenuBarItem item => TryMove(page.MenuBarItems, item, index),
				MenuBarItem menu when child is IMenuElement item => TryMove(menu, item, index),
				MenuFlyoutSubItem menu when child is IMenuElement item => TryMove(menu, item, index),
				_ => false,
			};

		static bool TryMove<T>(IList<T> siblings, T child, int? index)
		{
			var current = siblings.IndexOf(child);
			if (current < 0)
				return false;

			var target = index is int position ? Math.Min(position, siblings.Count - 1) : -1;
			if (target != current)
			{
				siblings.RemoveAt(current);
				if (target >= 0)
					siblings.Insert(target, child);
			}

			return true;
		}
	}
}
