// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

// MAUI NT: visual inheritance (docs/VISUAL-INHERITANCE.md). Shared by the three inflators: runtime, XamlC, SourceGen.

#nullable disable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;

namespace Microsoft.Maui.Controls.Xaml;

/// <summary>
/// Prepares the nodes of a XAML class for visual inheritance, before an inflator creates the values. An element with the
/// name of an element of a base class is marked with <see cref="ElementNode.InheritedName"/>: the inflator uses the
/// existing object instead of creating one. An inherited element that stays where it is goes to the
/// <see cref="XmlName._InheritedElements"/> property of its parent, which the inflators visit but never set.
/// </summary>
sealed class InheritedElementsPass
{
	readonly Func<string, ElementNode, bool> _isInherited;
	readonly Action<ElementNode, string> _invalidChildIndex;
	readonly HashSet<string> _found = [];

	InheritedElementsPass(Func<string, ElementNode, bool> isInherited, Action<ElementNode, string> invalidChildIndex)
	{
		_isInherited = isInherited;
		_invalidChildIndex = invalidChildIndex;
	}

	/// <param name="root">The root, with the parents of all nodes set.</param>
	/// <param name="isInherited">
	/// Tells whether a name is that of an element of a base class; null when no base class has XAML.
	/// </param>
	/// <param name="invalidChildIndex">Reports an <c>x:ChildIndex</c> that isn't a number from 0.</param>
	public static void Run(RootNode root, Func<string, ElementNode, bool> isInherited, Action<ElementNode, string> invalidChildIndex)
	{
		root.IsDerived = isInherited != null;
		new InheritedElementsPass(isInherited, invalidChildIndex).VisitElement(root, root, exists: root.IsDerived);
	}

	void VisitElement(ElementNode element, RootNode root, bool exists)
	{
		if (element.Properties.TryGetValue(XmlName.xChildIndex, out var index))
		{
			var text = (index as ValueNode)?.Value as string;
			if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
				root.ChildIndexes.Add((element, value));
			else
				_invalidChildIndex(element, text);
		}

		if (exists)
			MakeResourcesExplicit(element);

		var inherited = new List<INode>();
		foreach (var property in element.Properties.ToList())
		{
			if (IsOtherNameScope(element, property.Key))
				continue;

			if (property.Value is ElementNode child)
			{
				if (VisitChild(child, root, exists))
				{
					element.Properties.Remove(property.Key);
					inherited.Add(child);
				}
			}
			else if (property.Value is ListNode list)
			{
				VisitItems(list.CollectionItems, root, exists, inherited);
				if (list.CollectionItems.Count == 0)
					element.Properties.Remove(property.Key);
			}
		}

		VisitItems(element.CollectionItems, root, exists, inherited);

		if (inherited.Count > 0)
		{
			var info = (IXmlLineInfo)element;
			var list = new ListNode(inherited, element.NamespaceResolver, info.LineNumber, info.LinePosition)
			{
				XmlName = XmlName._InheritedElements,
				Parent = element,
			};
			foreach (var node in inherited)
				node.Parent = list;
			element.Properties.Add(XmlName._InheritedElements, list);
		}
	}

	void VisitItems(List<INode> items, RootNode root, bool exists, List<INode> inherited)
	{
		foreach (var item in items.ToList())
		{
			if (item is ElementNode child && VisitChild(child, root, exists))
			{
				items.Remove(item);
				inherited.Add(item);
			}
		}
	}

	// True when the child is an inherited element that stays where it is.
	bool VisitChild(ElementNode child, RootNode root, bool parentExists)
	{
		if (child.XmlType.Name is "Style" or "VisualStateGroup" or "ResourceDictionary")
			return false;

		if (_isInherited != null
			&& child.Properties.TryGetValue(XmlName.xName, out var nameNode)
			&& (nameNode as ValueNode)?.Value is string name
			&& !_found.Contains(name)
			&& _isInherited(name, child))
		{
			_found.Add(name);
			child.InheritedName = name;
			child.IsMoved = !parentExists;
		}

		VisitElement(child, root, exists: child.InheritedName != null);
		return child.InheritedName != null && !child.IsMoved;
	}

	// Templates, styles and resources: their names aren't those of the class.
	static bool IsOtherNameScope(ElementNode element, XmlName property)
		=> property == XmlName._CreateContent
			|| property == XmlName.xArguments
			|| IsResources(property)
			|| property.LocalName == "Style"
			|| property.LocalName.EndsWith(".Style", StringComparison.Ordinal);

	static bool IsResources(XmlName property)
		=> property.LocalName == "Resources" || property.LocalName.EndsWith(".Resources", StringComparison.Ordinal);

	/// <summary>
	/// Whether the property holds the resources of an element that may have those of a base class already:
	/// an inflator adds these to the new dictionary before it sets it.
	/// </summary>
	public static bool AddsToInheritedResources(ElementNode parent, XmlName property)
		=> (parent.InheritedName != null || parent is RootNode { IsDerived: true }) && IsResources(property);

	// Resources without a <ResourceDictionary> are added to the dictionary of the element one by one, where a key of the
	// base class would be a duplicate. In a dictionary of their own they hide it.
	static void MakeResourcesExplicit(ElementNode element)
	{
		foreach (var property in element.Properties.ToList())
		{
			if (!IsResources(property.Key) || property.Value is not (ElementNode or ListNode))
				continue;

			if (property.Value is ElementNode single
				&& (single.XmlType.Name == "ResourceDictionary"
					|| !(single.Properties.ContainsKey(XmlName.xKey) || single.XmlType.Name is "Style" or "StyleSheet")))
				continue;

			var info = (IXmlLineInfo)property.Value;
			var dictionary = new ElementNode(new XmlType(XamlParser.MauiUri, "ResourceDictionary", null), XamlParser.MauiUri, element.NamespaceResolver, info.LineNumber, info.LinePosition)
			{
				Parent = element,
				IgnorablePrefixes = property.Value.IgnorablePrefixes,
			};
			dictionary.CollectionItems.AddRange(property.Value is ListNode list ? list.CollectionItems : [property.Value]);
			foreach (var item in dictionary.CollectionItems)
				item.Parent = dictionary;
			element.Properties[property.Key] = dictionary;
		}
	}
}
