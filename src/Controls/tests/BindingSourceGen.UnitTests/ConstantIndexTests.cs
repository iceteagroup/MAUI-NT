using System.Globalization;
using Microsoft.Maui.Controls.BindingSourceGen;
using Xunit;

namespace BindingSourceGen.UnitTests;

// dotnet/maui#42378: the constant key of an indexer is written as C# of its own type
public class ConstantIndexTests
{
	[Theory]
	[InlineData("int", "5", "5")]
	[InlineData("string", "\"key\"", "\"key\"")]
	[InlineData("string", "\"a\\\"b\\\\c\"", "\"a\\\"b\\\\c\"")]
	[InlineData("char", "'a'", "'a'")]
	[InlineData("char", "'\\''", "'\\''")]
	[InlineData("bool", "true", "true")]
	[InlineData("long", "5L", "5L")]
	[InlineData("long", "5", "5")]
	[InlineData("long", "long.MinValue", "-9223372036854775808L")]
	[InlineData("uint", "5u", "5U")]
	[InlineData("ulong", "5ul", "5UL")]
	[InlineData("sbyte", "(sbyte)-5", "(sbyte)-5")]
	[InlineData("byte", "(byte)5", "(byte)5")]
	[InlineData("short", "(short)-5", "(short)-5")]
	[InlineData("ushort", "(ushort)5", "(ushort)5")]
	[InlineData("double", "1.5", "1.5D")]
	[InlineData("double", "2.0", "2D")]
	[InlineData("double", "double.NaN", "double.NaN")]
	[InlineData("double", "double.NegativeInfinity", "double.NegativeInfinity")]
	[InlineData("float", "1.5f", "1.5F")]
	[InlineData("float", "float.PositiveInfinity", "float.PositiveInfinity")]
	[InlineData("decimal", "1.5m", "1.5M")]
	[InlineData("Key", "Key.B", "(global::MyNamespace.Key)(1)")]
	[InlineData("Key", "Key.Negative", "(global::MyNamespace.Key)(-1)")]
	// The key decides which indexer is called
	[InlineData("object", "2.0", "2D")]
	public void TheKeyKeepsItsType(string type, string key, string literal)
	{
		var culture = CultureInfo.CurrentCulture;
		CodeGeneratorResult result;
		try
		{
			CultureInfo.CurrentCulture = new CultureInfo("de-DE");
			result = SourceGenHelpers.Run($$"""
                using Microsoft.Maui.Controls;
                using MyNamespace;
                var label = new Label();
                label.SetBinding(Label.TextProperty, static (Source source) => source[{{key}}].Child[{{key}}].Text, mode: BindingMode.TwoWay);

                namespace MyNamespace
                {
                    public enum Key { A, B, Negative = -1 }

                    public class Source
                    {
                        public Source this[{{type}} key] { get => this; set { } }
                        public Source Child => this;
                        public string Text { get; set; } = "";
                    }
                }
                """);
		}
		finally
		{
			CultureInfo.CurrentCulture = culture;
		}

		AssertExtensions.AssertNoDiagnostics(result);
		var code = SourceGenHelpers.GetGeneratedBindingSource(result);
		Assert.Contains($"[{literal}]", code, StringComparison.Ordinal);
	}

	// dotnet/maui#42780: a source raises PropertyChanged with the name of the enum member
	[Theory]
	[InlineData("Key.B", "Item[B]")]
	[InlineData("Key.Negative", "Item[Negative]")]
	[InlineData("Key.SameAsB", "Item[SameAsB]")]
	[InlineData("Constants.Key", "Item[B]")]
	[InlineData("(Key)1", "Item[B]")]
	[InlineData("(Key)7", "Item[7]")]
	public void TheWatchedPropertyHasTheNameOfTheEnumMember(string key, string propertyName)
	{
		var result = SourceGenHelpers.Run($$"""
            using Microsoft.Maui.Controls;
            using MyNamespace;
            var label = new Label();
            label.SetBinding(Label.TextProperty, static (Source source) => source[{{key}}]);

            namespace MyNamespace
            {
                public enum Key { A, B, Negative = -1, SameAsB = 1 }

                public static class Constants { public const Key Key = MyNamespace.Key.B; }

                public class Source
                {
                    public string this[Key key] => "";
                }
            }
            """);

		AssertExtensions.AssertNoDiagnostics(result);
		Assert.Contains($"\"{propertyName}\"", SourceGenHelpers.GetGeneratedBindingSource(result), StringComparison.Ordinal);
	}

	[Theory]
	[InlineData("char", "'a'", "source['a'] = value;")]
	[InlineData("Key", "Key.B", "source[(global::MyNamespace.Key)(1)] = value;")]
	public void TheSetterAssignsThroughTheIndexer(string type, string key, string assignment)
	{
		var result = SourceGenHelpers.Run($$"""
            using Microsoft.Maui.Controls;
            using MyNamespace;
            var label = new Label();
            label.SetBinding(Label.TextProperty, static (Source source) => source[{{key}}], mode: BindingMode.TwoWay);

            namespace MyNamespace
            {
                public enum Key { A, B }

                public class Source
                {
                    public string this[{{type}} key] { get => ""; set { } }
                }
            }
            """);

		AssertExtensions.AssertNoDiagnostics(result);
		Assert.Contains(assignment, SourceGenHelpers.GetGeneratedBindingSource(result), StringComparison.Ordinal);
	}
}
