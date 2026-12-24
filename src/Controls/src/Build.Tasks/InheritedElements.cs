// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

// MAUI NT: visual inheritance (docs/VISUAL-INHERITANCE.md) in XamlC.

using System.Linq;
using Microsoft.Maui.Controls.Xaml;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Microsoft.Maui.Controls.Build.Tasks
{
	static class InheritedElements
	{
		static readonly (string, string, string) HelperType = ("Microsoft.Maui.Controls.Xaml", "Microsoft.Maui.Controls.Xaml.Internals", "VisualInheritance");
		static readonly (string, string, string) ObjectType = ("mscorlib", "System", "Object");
		static readonly (string, string, string) Int32Type = ("mscorlib", "System", "Int32");
		static readonly (string, string, string) ResourceDictionaryType = ("Microsoft.Maui.Controls", "Microsoft.Maui.Controls", "ResourceDictionary");
		static readonly (string, string, string) BindableObjectType = ("Microsoft.Maui.Controls", "Microsoft.Maui.Controls", "BindableObject");

		/// <summary>Finds the inherited elements in the XAML, before the visitors create the values.</summary>
		public static void Find(RootNode root, ILContext context)
		{
			var type = context.Body.Method.DeclaringType;
			var isDerived = HasXamlBase(type, context) && type.InheritsFromOrImplements(context.Cache, context.Module.ImportReference(context.Cache, BindableObjectType));
			InheritedElementsPass.Run(
				root,
				isDerived ? (name, element) => GetField(type, name, element, context) != null : null,
				static (element, value) => throw new BuildException(BuildExceptionCode.InvalidChildIndex, element, null, value));
		}

		static bool HasXamlBase(TypeDefinition type, ILContext context)
		{
			for (var baseType = type.BaseType?.ResolveCached(context.Cache); baseType != null; baseType = baseType.BaseType?.ResolveCached(context.Cache))
			{
				if (baseType.CustomAttributes.Any(static attribute => attribute.AttributeType.Name == nameof(XamlFilePathAttribute)))
					return true;
			}

			return false;
		}

		static FieldReference GetField(TypeDefinition type, string name, ElementNode element, ILContext context)
		{
			for (var baseType = type.BaseType; baseType != null; baseType = baseType.ResolveCached(context.Cache)?.BaseType)
			{
				var field = baseType.ResolveCached(context.Cache)?.Fields.FirstOrDefault(field => field.Name == name && IsGenerated(field));
				if (field == null)
					continue;

				if (!IsAccessible(field, context.Module))
					throw new BuildException(BuildExceptionCode.InheritedElementNotAccessible, element, null, name, baseType.Name);

				return new FieldReference(field.Name, context.Module.ImportReference(field.FieldType), context.Module.ImportReference(baseType));
			}

			return null;
		}

		static bool IsGenerated(FieldDefinition field)
			=> field.CustomAttributes.Any(static attribute => attribute.AttributeType.Name == "GeneratedCodeAttribute"
				&& attribute.ConstructorArguments.Count > 0
				&& attribute.ConstructorArguments[0].Value as string == "Microsoft.Maui.Controls.SourceGen");

		static bool IsAccessible(FieldDefinition field, ModuleDefinition module)
			=> !field.IsPrivate
				&& (!(field.IsAssembly || field.IsFamilyAndAssembly)
					|| field.Module == module
					|| field.Module.Assembly.CustomAttributes.Any(attribute => attribute.AttributeType.Name == "InternalsVisibleToAttribute"
						&& attribute.ConstructorArguments.Count > 0
						&& (attribute.ConstructorArguments[0].Value as string)?.Split(',')[0].Trim() == module.Assembly.Name.Name));

		/// <summary>Uses the element that the base class created.</summary>
		public static void Use(ElementNode node, TypeReference typeRef, ILContext context)
		{
			var field = GetField(context.Body.Method.DeclaringType, node.InheritedName, node, context);
			if (!field.FieldType.InheritsFromOrImplements(context.Cache, typeRef))
				throw new BuildException(BuildExceptionCode.InheritedElementTypeChanged, node, null, node.InheritedName, field.FieldType.Name, node.XmlType.Name);

			var variable = new VariableDefinition(field.FieldType);
			context.Variables[node] = variable;
			context.Body.Variables.Add(variable);
			context.IL.Emit(OpCodes.Ldarg_0);
			context.IL.Emit(OpCodes.Ldfld, field);
			context.IL.Emit(OpCodes.Stloc, variable);
		}

		/// <summary>Takes an element out of its parent, before it moves to a new one.</summary>
		public static void Detach(ElementNode node, ILContext context)
		{
			context.IL.Append(context.Variables[node].LoadAs(context.Cache, context.Module.TypeSystem.Object, context.Module));
			context.IL.Emit(OpCodes.Call, context.Module.ImportMethodReference(context.Cache, HelperType, "Detach", [ObjectType], isStatic: true));
		}

		/// <summary>Keeps the resources of the base class in the dictionary of the derived class.</summary>
		public static void InheritResources(ElementNode resources, ElementNode element, ILContext context)
		{
			context.IL.Append(context.Variables[resources].LoadAs(context.Cache, context.Module.GetTypeDefinition(context.Cache, ResourceDictionaryType), context.Module));
			context.IL.Append(context.Variables[element].LoadAs(context.Cache, context.Module.TypeSystem.Object, context.Module));
			context.IL.Emit(OpCodes.Call, context.Module.ImportMethodReference(context.Cache, HelperType, "InheritResources", [ResourceDictionaryType, ObjectType], isStatic: true));
		}

		/// <summary>Writes the moves of <c>x:ChildIndex</c>, when all elements have their parent.</summary>
		public static void SetChildIndexes(RootNode root, ILContext context)
		{
			foreach (var (element, index) in root.ChildIndexes)
			{
				context.IL.Append(context.Variables[element].LoadAs(context.Cache, context.Module.TypeSystem.Object, context.Module));
				context.IL.Emit(OpCodes.Ldc_I4, index);
				context.IL.Emit(OpCodes.Call, context.Module.ImportMethodReference(context.Cache, HelperType, "SetChildIndex", [ObjectType, Int32Type], isStatic: true));
			}
		}
	}
}
