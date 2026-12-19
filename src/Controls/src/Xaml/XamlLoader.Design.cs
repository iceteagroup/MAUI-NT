// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

// MAUI NT: the designer's entry point into the runtime XAML loader (docs/PATCHES.md). A visual designer loads the
// XAML a user is editing into an instance of the page's base type, and needs to know which object each XAML element
// became (to select, measure and edit it) and every problem, without the load stopping at the first one.

#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Xml;
using Microsoft.Maui.Controls.Internals;

namespace Microsoft.Maui.Controls.Xaml.Design
{
	/// <summary>An object the XAML created, with the position of its element in the XAML text.</summary>
	public sealed class DesignXamlNode
	{
		internal DesignXamlNode(object value, string elementName, string namespaceUri, int lineNumber, int linePosition)
		{
			Value = value;
			ElementName = elementName;
			NamespaceUri = namespaceUri;
			LineNumber = lineNumber;
			LinePosition = linePosition;
		}

		/// <summary>Gets the object (for a markup extension, the value it provided).</summary>
		public object Value { get; }

		/// <summary>Gets the element's local name, as written (<c>Button</c>, <c>ContentPage</c>).</summary>
		public string ElementName { get; }

		/// <summary>Gets the element's XML namespace.</summary>
		public string NamespaceUri { get; }

		/// <summary>Gets the 1-based line of the element's start tag.</summary>
		public int LineNumber { get; }

		/// <summary>Gets the 1-based position of the element's name in its line.</summary>
		public int LinePosition { get; }
	}

	/// <summary>The result of <see cref="DesignXamlLoader.Load"/>.</summary>
	public sealed class DesignXamlLoadResult
	{
		internal DesignXamlLoadResult(object root, IReadOnlyList<DesignXamlNode> nodes, IReadOnlyList<Exception> errors)
		{
			Root = root;
			Nodes = nodes;
			Errors = errors;
		}

		/// <summary>Gets the root object the XAML was loaded into.</summary>
		public object Root { get; }

		/// <summary>Gets the objects created for the XAML's elements, in document order (the root first).</summary>
		public IReadOnlyList<DesignXamlNode> Nodes { get; }

		/// <summary>Gets the problems the load met; a <see cref="XamlParseException"/> carries the line.</summary>
		public IReadOnlyList<Exception> Errors { get; }
	}

	/// <summary>Loads XAML for a visual designer (MAUI NT).</summary>
	public static class DesignXamlLoader
	{
		/// <summary>Gets or sets whether the process is a designer (<see cref="DesignMode.IsDesignModeEnabled"/>).</summary>
		public static bool IsDesignModeEnabled
		{
			get => DesignMode.IsDesignModeEnabled;
			set => DesignMode.IsDesignModeEnabled = value;
		}

		/// <summary>
		/// Sets the designer's source of XAML resources: given the resource path MAUI resolved (a merged
		/// <see cref="ResourceDictionary.Source"/>, a style sheet, a type's XAML), it returns the XAML text the designer
		/// has for it (the file on disk, as edited), or null to load the resource from its assembly as usual.
		/// Null removes the provider.
		/// </summary>
		public static Func<string, string?>? ResourceProvider
		{
			set => ResourceLoader.ResourceProvider2 = value is null
				? null
				: query => value(query.ResourcePath) is { } text
					? new ResourceLoader.ResourceLoadingResponse { ResourceContent = text, UseDesignProperties = true }
					: null!;
		}

		/// <summary>
		/// Gets where the last arrange of <paramref name="grid"/> put its columns and rows: the left edge of each column
		/// followed by the right edge of the last, and the top edge of each row followed by the bottom edge of the last,
		/// in the coordinates of the grid's children. False when the grid has not been arranged, or when a custom layout
		/// manager places its children.
		/// </summary>
		public static bool TryGetGridEdges(Grid grid, [NotNullWhen(true)] out double[]? columns, [NotNullWhen(true)] out double[]? rows)
		{
			columns = null;
			rows = null;
			if (grid?.LayoutManager is not Microsoft.Maui.Layouts.GridLayoutManager manager)
			{
				return false;
			}

			columns = manager.ArrangedColumnEdges;
			rows = manager.ArrangedRowEdges;
			return columns is not null && rows is not null;
		}

		/// <summary>
		/// Loads <paramref name="xaml"/> into <paramref name="root"/> with the design-time (<c>d:</c>) properties
		/// applied. Problems do not stop the load: they are collected in <see cref="DesignXamlLoadResult.Errors"/>
		/// and the elements that failed have no node.
		/// </summary>
		/// <param name="root">The object the root element describes, usually an instance of the page's base type.</param>
		/// <param name="xaml">The XAML text.</param>
		/// <param name="rootAssembly">The assembly whose types unqualified <c>clr-namespace:</c> names refer to.</param>
		[RequiresUnreferencedCode(TrimmerConstants.XamlRuntimeParsingNotSupportedWarning)]
#if !NETSTANDARD
		[RequiresDynamicCode(TrimmerConstants.XamlRuntimeParsingNotSupportedWarning)]
#endif
		public static DesignXamlLoadResult Load(object root, string xaml, Assembly? rootAssembly)
		{
			if (root is null)
				throw new ArgumentNullException(nameof(root));
			if (xaml is null)
				throw new ArgumentNullException(nameof(xaml));
			return XamlLoader.LoadForDesign(root, xaml, rootAssembly ?? root.GetType().Assembly);
		}
	}
}

namespace Microsoft.Maui.Controls.Xaml
{
	static partial class XamlLoader
	{
		// The roots the designer loaded, with the assembly their unqualified clr-namespace names refer to. Kept with the
		// root, not only while it loads: a DataTemplate or ControlTemplate is inflated later (an item realized at layout)
		// with the same root element. Applications never load for design: they pay one volatile read.
		static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, Assembly> s_designAssemblies = new();
		static volatile bool s_anyDesignRoot;

		/// <summary>
		/// The assembly whose types the unqualified <c>clr-namespace:</c> names of a XAML refer to: the designer's
		/// root assembly for a root it loaded (the page's base type is a MAUI type, its x:Class is in the project),
		/// otherwise the root element's own assembly, as at run time.
		/// </summary>
		internal static Assembly? AssemblyFor(object? rootElement)
			=> s_anyDesignRoot && rootElement is not null && s_designAssemblies.TryGetValue(rootElement, out var assembly)
				? assembly
				: rootElement?.GetType().Assembly;

		internal static Design.DesignXamlLoadResult LoadForDesign(object view, string xaml, Assembly rootAssembly)
		{
			lock (s_designAssemblies)
			{
				s_designAssemblies.Remove(view);
				s_designAssemblies.Add(view, rootAssembly);
				s_anyDesignRoot = true;
			}

			return LoadForDesignCore(view, xaml, rootAssembly);
		}

		static Design.DesignXamlLoadResult LoadForDesignCore(object view, string xaml, Assembly rootAssembly)
		{
			if (XamlParser.s_xmlnsPrefixes == null)
				XamlParser.GatherXmlnsDefinitionAndXmlnsPrefixAttributes();

			var errors = new List<Exception>();
			var nodes = new List<Design.DesignXamlNode>();
			var nsmgr = new XmlNamespaceManager(new NameTable());
			nsmgr.AddNamespace("", XamlParser.DefaultImplicitUri);
			foreach (var xmlnsPrefix in XamlParser.s_xmlnsPrefixes!)
				nsmgr.AddNamespace(xmlnsPrefix.Prefix, xmlnsPrefix.XmlNamespace);
			try
			{
				using var textReader = new StringReader(xaml);
				using var reader = XmlReader.Create(textReader,
					new XmlReaderSettings { ConformanceLevel = ConformanceLevel.Fragment },
					new XmlParserContext(nsmgr.NameTable, nsmgr, null, XmlSpace.None));
				while (reader.Read())
				{
					if (reader.NodeType != XmlNodeType.Element)
						continue;

					var rootnode = new RuntimeRootNode(new XmlType(reader.NamespaceURI, reader.Name, null), view, (IXmlNamespaceResolver)reader) { LineNumber = ((IXmlLineInfo)reader).LineNumber, LinePosition = ((IXmlLineInfo)reader).LinePosition };
					XamlParser.ParseXaml(rootnode, reader);
					var context = new HydrationContext
					{
						RootElement = view,
						RootAssembly = rootAssembly,
						ExceptionHandler = errors.Add,
					};
					try
					{
						Visit(rootnode, context, useDesignProperties: true);
					}
					catch (Exception e)
					{
						// Some failures are thrown even with a handler (a type that cannot be created at the root).
						errors.Add(e);
					}

					rootnode.Accept(new XamlNodeVisitor((node, parent) =>
					{
						if (node is ElementNode element && context.Values.TryGetValue(element, out var value) && value is not null)
						{
							var info = (IXmlLineInfo)element;
							nodes.Add(new Design.DesignXamlNode(value, element.XmlType.Name, element.NamespaceURI, info.LineNumber, info.LinePosition));
						}
					}), null);
					break;
				}
			}
			catch (Exception e) when (e is XmlException or XamlParseException)
			{
				// Malformed XML, or a structure the parser rejects (a duplicate property element, several children
				// for a single content property): nothing was created.
				errors.Add(e);
			}

			return new Design.DesignXamlLoadResult(view, nodes, errors);
		}
	}
}
