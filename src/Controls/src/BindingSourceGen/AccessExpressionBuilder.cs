namespace Microsoft.Maui.Controls.BindingSourceGen;

using Microsoft.CodeAnalysis.CSharp;
using static Microsoft.Maui.Controls.BindingSourceGen.UnsafeAccessorsMethodName;


public static class AccessExpressionBuilder
{
	/// <summary>
	/// Extends an expression by accessing the next part of a binding path.
	/// This is used for getter paths (reading values), not for setter assignments.
	/// </summary>
	public static string ExtendExpression(string previousExpression, IPathPart nextPart)
		=> nextPart switch
		{
			Cast { TargetType: var targetType } => $"({previousExpression} as {CastTargetName(targetType)})",
			ConditionalAccess conditionalAccess => ExtendExpression(previousExpression: $"{previousExpression}?", conditionalAccess.Part),
			IndexAccess indexAccess => $"{previousExpression}[{IndexLiteral(indexAccess.Index)}]",
			MemberAccess { Kind: AccessorKind.Field, IsGetterAccessible: false } memberAccess => $"{CreateUnsafeFieldAccessorMethodName(memberAccess.MemberName)}({previousExpression})",
			MemberAccess { Kind: AccessorKind.Property, IsGetterAccessible: false } memberAccess => $"{CreateUnsafePropertyAccessorGetMethodName(memberAccess.MemberName)}({previousExpression})",
			MemberAccess memberAccess => $"{previousExpression}.{memberAccess.MemberName}",
			_ => throw new NotSupportedException($"Unsupported path part type: {nextPart.GetType()}"),
		};

	/// <summary>
	/// Writes the constant key of an indexer as C# of the key's own type, so that the generated code calls the same indexer.
	/// </summary>
	public static string IndexLiteral(object index)
		=> index switch
		{
			EnumIndex enumIndex => enumIndex.FullyQualifiedEnumValue,
			string text => SymbolDisplay.FormatLiteral(text, quote: true),
			char character => SymbolDisplay.FormatLiteral(character, quote: true),
			bool or int => Number(index),
			uint => $"{Number(index)}U",
			long => $"{Number(index)}L",
			ulong => $"{Number(index)}UL",
			sbyte => $"(sbyte){Number(index)}",
			byte => $"(byte){Number(index)}",
			short => $"(short){Number(index)}",
			ushort => $"(ushort){Number(index)}",
			float.NaN => "float.NaN",
			float.PositiveInfinity => "float.PositiveInfinity",
			float.NegativeInfinity => "float.NegativeInfinity",
			float => $"{Number(index)}F",
			double.NaN => "double.NaN",
			double.PositiveInfinity => "double.PositiveInfinity",
			double.NegativeInfinity => "double.NegativeInfinity",
			double => $"{Number(index)}D",
			decimal => $"{Number(index)}M",
			_ => throw new NotSupportedException($"Unsupported index type: {index.GetType()}"),
		};

	private static string Number(object value) => SymbolDisplay.FormatPrimitive(value, quoteStrings: false, useHexadecimalNumbers: false);

	private static string CastTargetName(TypeDescription targetType)
		=> targetType.IsValueType ? $"{targetType.GlobalName}?" : targetType.GlobalName;
}
