// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

// MAUI NT: visual inheritance (docs/VISUAL-INHERITANCE.md) in the source generator.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Maui.Controls.BindingSourceGen;
using Microsoft.Maui.Controls.Xaml;

namespace Microsoft.Maui.Controls.SourceGen;

/// <summary>An element of a XAML class that has a field.</summary>
readonly record struct XamlClassField(string Name, bool IsPrivate);

/// <summary>
/// A XAML class of the project. Its fields are generated in the same step as those of the classes that derive from it, so
/// no compilation has them yet.
/// </summary>
readonly record struct XamlBaseClass(string Name, EquatableArray<XamlClassField> Fields);

static class InheritedMarkup
{
	const string GeneratorName = "Microsoft.Maui.Controls.SourceGen";

	/// <summary>Gets the class that a XAML file defines, with its elements.</summary>
	public static XamlBaseClass GetClass(XamlProjectItemForCB? item)
	{
		if (item?.Root is not { } root
			|| (root.Attributes?["Class", XamlParser.X2006Uri] ?? root.Attributes?["Class", XamlParser.X2009Uri])?.Value is not { } name)
			return default;

		return new XamlBaseClass(name, new EquatableArray<XamlClassField>(CodeBehindCodeWriter.GetNamedNodes(root, item.Nsmgr!)
			.Select(static node => new XamlClassField(node.name.Trim(), node.accessModifier == "private"))
			.ToArray()));
	}

	/// <summary>
	/// Takes the elements of the base classes out of the named elements of a XAML file: they have a field already.
	/// </summary>
	public static List<(string name, string type, string accessModifier, XmlType xmlType, string xamlName)> RemoveInherited(
		IEnumerable<(string name, string type, string accessModifier, XmlType xmlType, string xamlName)> fields,
		INamedTypeSymbol? baseType,
		EquatableArray<XamlBaseClass> projectClasses,
		XamlProjectItemForCB item,
		Compilation compilation,
		Action<Diagnostic>? reportDiagnostic)
	{
		var result = new List<(string name, string type, string accessModifier, XmlType xmlType, string xamlName)>();
		foreach (var field in fields)
		{
			if (!IsInherited(field.name, out var declaringType, out var isAccessible))
				result.Add(field);
			else if (!isAccessible)
				reportDiagnostic?.Invoke(Diagnostic.Create(Descriptors.InheritedElementNotAccessible, FindName(item, field.xamlName), field.name, declaringType!.Name));
		}

		return result;

		// A class between that changes the element names it too: the highest class is the one that has the field.
		bool IsInherited(string name, out INamedTypeSymbol? declaringType, out bool isAccessible)
		{
			declaringType = null;
			isAccessible = true;
			for (var type = baseType; type is not null; type = type.BaseType)
			{
				var typeName = type.ToFQDisplayString().Replace("global::", "");
				foreach (var projectClass in projectClasses)
				{
					if (projectClass.Name != typeName)
						continue;
					foreach (var field in projectClass.Fields)
					{
						if (field.Name != name)
							continue;
						declaringType = type;
						isAccessible = !field.IsPrivate;
					}
				}

				if (GetGeneratedField(type, name) is { } symbol)
				{
					declaringType = type;
					isAccessible = compilation.IsSymbolAccessibleWithin(symbol, compilation.Assembly) || symbol.DeclaredAccessibility is Accessibility.Protected or Accessibility.ProtectedOrInternal;
				}
			}

			return declaringType is not null;
		}
	}

	static Location FindName(XamlProjectItemForCB item, string name)
	{
		var text = item.SourceText!;
		var start = Math.Max(0, text.ToString().IndexOf($":Name=\"{name}\"", StringComparison.Ordinal));
		var span = new TextSpan(start, Math.Min(name.Length + 8, text.Length - start));
		return Location.Create(item.ProjectItem!.RelativePath!, span, text.Lines.GetLinePositionSpan(span));
	}

	static IFieldSymbol? GetGeneratedField(INamedTypeSymbol type, string name)
		=> type.GetMembers(name).OfType<IFieldSymbol>().FirstOrDefault(static field => field.GetAttributes().Any(static attribute =>
			attribute.AttributeClass?.Name == "GeneratedCodeAttribute"
			&& attribute.ConstructorArguments.Length > 0
			&& attribute.ConstructorArguments[0].Value is GeneratorName));

	/// <summary>Gets the field of an element of a base class of <paramref name="type"/> that it can use.</summary>
	public static IFieldSymbol? GetInheritedField(ITypeSymbol type, string name, Compilation compilation)
	{
		for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
		{
			if (GetGeneratedField(baseType, name) is { } field)
				return compilation.IsSymbolAccessibleWithin(field, type) ? field : null;
		}

		return null;
	}

	/// <summary>Gets the fields of all elements of the base classes of <paramref name="type"/> that it can use.</summary>
	public static IEnumerable<IFieldSymbol> GetInheritedFields(ITypeSymbol type, Compilation compilation)
	{
		for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
		{
			foreach (var member in baseType.GetMembers())
			{
				if (member is IFieldSymbol && GetGeneratedField(baseType, member.Name) is { } field && compilation.IsSymbolAccessibleWithin(field, type))
					yield return field;
			}
		}
	}

	/// <summary>Whether a base class of <paramref name="type"/> is a XAML class.</summary>
	public static bool HasXamlBase(ITypeSymbol type)
	{
		for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
		{
			if (baseType.GetAttributes().Any(static attribute => attribute.AttributeClass?.Name == "XamlFilePathAttribute"))
				return true;
		}

		return false;
	}

	/// <summary>
	/// Whether the XAML of <paramref name="type"/> changes elements of a base class. Hot reload doesn't patch such a
	/// class: the inherited elements have the IDs and the state of the base class.
	/// </summary>
	public static bool ChangesInheritedElements(RootNode root, ITypeSymbol type, Compilation compilation)
	{
		if (!HasXamlBase(type))
			return false;

		var found = false;
		root.Accept(new XamlNodeVisitor((node, _) => found |= node is ElementNode element
			&& element.Properties.TryGetValue(XmlName.xName, out var nameNode)
			&& (nameNode as ValueNode)?.Value is string name
			&& GetInheritedField(type, name, compilation) is not null), null);
		return found;
	}

	/// <summary>Finds the inherited elements in the XAML, before the visitors create the values.</summary>
	public static void FindInheritedElements(RootNode root, SourceGenContext context)
	{
		var isDerived = HasXamlBase(context.RootType)
			&& context.RootType.InheritsFrom(context.Compilation.GetTypeByMetadataName("Microsoft.Maui.Controls.BindableObject")!, context);
		InheritedElementsPass.Run(
			root,
			isDerived ? (name, _) => GetInheritedField(context.RootType, name, context.Compilation) is not null : null,
			(element, value) => context.ReportDiagnostic(Diagnostic.Create(
				Descriptors.InvalidChildIndex,
				LocationHelpers.LocationCreate(context.ProjectItem.RelativePath!, element, "x:ChildIndex"),
				value)));
	}

	/// <summary>Uses the element that the base class created.</summary>
	public static void UseInheritedElement(ElementNode node, SourceGenContext context)
	{
		var field = GetInheritedField(context.RootType, node.InheritedName!, context.Compilation)!;
		if (node.XmlType.TryResolveTypeSymbol(context.ReportDiagnostic, context.Compilation, context.XmlnsCache, context.TypeCache, out var type)
			&& type is not null
			&& !field.Type.InheritsFrom(type, context))
			context.ReportDiagnostic(Diagnostic.Create(
				Descriptors.InheritedElementTypeChanged,
				LocationHelpers.LocationCreate(context.ProjectItem.RelativePath!, node, node.XmlType.Name),
				node.InheritedName,
				field.Type.Name,
				node.XmlType.Name));

		var variable = NamingHelpers.CreateUniqueVariableName(context, field.Type);
		context.Writer.WriteLine($"var {variable} = {GetAccessor(field)};");
		context.Variables[node] = new LocalVariable(field.Type, variable);
	}

	public static string GetAccessor(IFieldSymbol field) => $"this.{GeneratorHelpers.EscapeIdentifier(field.Name)}";

	/// <summary>Writes the moves of <c>x:ChildIndex</c>, when all elements have their parent.</summary>
	public static void SetChildIndexes(RootNode root, SourceGenContext context)
	{
		foreach (var (element, index) in root.ChildIndexes)
		{
			if (context.Variables.TryGetValue(element, out var variable))
				context.Writer.WriteLine($"global::Microsoft.Maui.Controls.Xaml.Internals.VisualInheritance.SetChildIndex({variable.ValueAccessor}, {index});");
		}
	}
}
