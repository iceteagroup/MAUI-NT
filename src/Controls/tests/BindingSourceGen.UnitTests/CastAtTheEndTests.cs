using Microsoft.Maui.Controls.BindingSourceGen;
using Xunit;

namespace BindingSourceGen.UnitTests;

// dotnet/maui#42315: the setter assigns to the member before the cast
public class CastAtTheEndTests
{
	[Theory]
	[InlineData("(string)vm.Any", "source.Any = (object)value;", null)]
	[InlineData("vm.Any as string", "source.Any = (object)value;", null)]
	[InlineData("(string?)vm.Maybe", "source.Maybe = (object?)value;", null)]
	[InlineData("(int)vm.Any", "source.Any = (object)value;", null)]
	[InlineData("(int)vm.Choice", "source.Choice = (global::MyNamespace.Choice)value;", null)]
	[InlineData("(double)vm.Number", "source.Number = (int)value;", null)]
	[InlineData("(int)(object)vm.Number", "source.Number = (int)value;", null)]
	[InlineData("(string)vm.Values[\"name\"]", "source.Values[\"name\"] = (object)value;", null)]
	[InlineData("(object)vm.Pet", "source.Pet = (global::MyNamespace.Pet)value!;", "(object?)value is null or global::MyNamespace.Pet")]
	[InlineData("(object)vm.Number", "source.Number = (int)value!;", "(object?)value is int")]
	[InlineData("vm.Child?.Any as string", "p0.Any = (object)value;", "source.Child is {} p0")]
	public void TheSetterConvertsTheValueToTheTypeOfTheMember(string getter, string assignment, string? condition)
	{
		var result = SourceGenHelpers.Run($$"""
            #nullable enable
            using Microsoft.Maui.Controls;
            using MyNamespace;
            var label = new Label();
            label.SetBinding(Label.TextProperty, static (ViewModel vm) => {{getter}});

            namespace MyNamespace
            {
                public enum Choice { A, B }

                public class Pet { }

                public class ViewModel
                {
                    public object Any { get; set; } = "";
                    public object? Maybe { get; set; }
                    public Choice Choice { get; set; }
                    public int Number { get; set; }
                    public Pet Pet { get; set; } = new();
                    public ViewModel? Child { get; set; }
                    public System.Collections.Generic.Dictionary<string, object> Values { get; } = new();
                }
            }
            """);

		AssertExtensions.AssertNoDiagnostics(result);
		var code = SourceGenHelpers.GetGeneratedBindingSource(result);
		Assert.Contains(assignment, code, StringComparison.Ordinal);
		if (condition is not null)
			Assert.Contains($"if ({condition})", code, StringComparison.Ordinal);
	}

	[Fact]
	public void ACastOfTheSourceItselfIsNotAnAssignmentToAMember()
	{
		var setter = Setter.From([new Cast(new TypeDescription("X"))]);

		Assert.Equal("source is X p0", Assert.Single(setter.PatternMatchingExpressions));
	}
}
