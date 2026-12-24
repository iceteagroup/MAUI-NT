// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

// MAUI NT: visual inheritance (docs/VISUAL-INHERITANCE.md) in the runtime inflator.

#nullable enable

using System;
using System.CodeDom.Compiler;
using System.Reflection;
using System.Xml;
using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Controls.Xaml.Internals;

namespace Microsoft.Maui.Controls.Xaml
{
	static partial class XamlLoader
	{
		const BindingFlags DeclaredMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

		static void FindInheritedElements(RootNode rootnode, HydrationContext context)
		{
			// The class of the XAML can be a base class of the root's type. In a designer it is neither: the root is an
			// instance of the base type.
			var root = context.RootElement;
			var className = (rootnode.Properties.TryGetValue(XmlName.xClass, out var node) ? (node as ValueNode)?.Value : null) as string;
			var rootClass = root?.GetType();
			while (rootClass is not null && rootClass.FullName != className)
				rootClass = rootClass.BaseType;
			context.RootClass = rootClass;

			var baseClass = rootClass is null ? root?.GetType() : rootClass.BaseType;
			var isDerived = root is BindableObject && HasXaml(baseClass);
			InheritedElementsPass.Run(rootnode, isDerived ? IsInherited : null, ReportInvalidChildIndex);

			bool IsInherited(string name, ElementNode element)
			{
				for (var type = baseClass; type is not null; type = type.BaseType)
				{
					if (type.GetField(name, DeclaredMembers) is not { } field)
						continue;

					if (field.GetValue(root) is not { } value
						|| !(field.IsDefined(typeof(GeneratedCodeAttribute), false) || ReferenceEquals(NameScope.GetNameScope((BindableObject)root!)?.FindByName(name), value)))
						return false;

					if (field.IsPrivate)
					{
						var error = new XamlParseException($"'{name}' is a private element of the base class {type.Name}. Give it x:FieldModifier=\"protected\" there to change it in a derived class.", element);
						if (context.ExceptionHandler is null)
							throw error;
						context.ExceptionHandler(error);
					}

					context.InheritedElements[name] = value;
					return true;
				}

				return false;
			}

			void ReportInvalidChildIndex(ElementNode element, string value)
			{
				var error = new XamlParseException($"x:ChildIndex=\"{value}\" isn't a number from 0.", element);
				if (context.ExceptionHandler is null)
					throw error;
				context.ExceptionHandler(error);
			}
		}

		static bool HasXaml(Type? type)
		{
			for (; type is not null && type != typeof(BindableObject); type = type.BaseType)
			{
				if (type.IsDefined(typeof(XamlFilePathAttribute), false) || type.GetMethod("InitializeComponent", DeclaredMembers, null, Type.EmptyTypes, null) is not null)
					return true;
			}

			return false;
		}

		static void SetChildIndexes(RootNode rootnode, HydrationContext context)
		{
			foreach (var (element, index) in rootnode.ChildIndexes)
			{
				if (!context.Values.TryGetValue(element, out var value))
					continue;

				try
				{
					VisualInheritance.SetChildIndex(value, index);
				}
				catch (XamlParseException e)
				{
					var error = new XamlParseException(e.Message, element);
					if (context.ExceptionHandler is null)
						throw error;
					context.ExceptionHandler(error);
				}
			}
		}
	}
}
