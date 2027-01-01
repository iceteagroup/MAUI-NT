using System.Threading.Tasks;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// A colon in a default value isn't a constraint (dotnet/maui#42803)
	public class ShellRouteDefaultColonTests : ShellTestBase
	{
		[QueryProperty(nameof(Sku), "sku")]
		public class ProductPage : ContentPage
		{
			public string Sku { get; set; }
		}

		[Theory]
		[InlineData("product/{sku=urn:part}", null, "urn:part")]
		[InlineData("product/{sku=a:b:c}", null, "a:b:c")]
		[InlineData("product/{sku=x:int}", null, "x:int")]
		[InlineData("product/{sku=x:alpha}", null, "x:alpha")]
		[InlineData("product/{sku:alpha=abc}", "alpha", "abc")]
		[InlineData("product/{sku:int?=5}", "int", "5")]
		[InlineData("product/{sku=plain}", null, "plain")]
		public void TheDefaultValueIsWhole(string route, string constraint, string defaultValue)
		{
			var template = RouteTemplate.Parse(route, out var error);

			Assert.Null(error);
			Assert.Equal("sku", template.Segments[1].Value);
			Assert.Equal(constraint, template.Segments[1].Constraint);
			Assert.Equal(defaultValue, template.Segments[1].DefaultValue);
			Assert.Equal("sku", RouteTemplate.GetSegmentParameterName("{" + route.Split('{')[1]));
		}

		[Fact]
		public void AnUnknownConstraintIsStillRejected()
		{
			Assert.Null(RouteTemplate.Parse("product/{sku:part=5}", out var error));
			Assert.Contains(":part", error, System.StringComparison.Ordinal);
		}

		[Fact]
		public async Task ThePageGetsTheDefaultValue()
		{
			Routing.RegisterRoute("product/{sku=urn:part}", typeof(ProductPage));
			var shell = new Shell();
			shell.Items.Add(CreateShellItem(shellSectionRoute: "main", shellContentRoute: "products"));

			await shell.GoToAsync("//main/products/product");

			var stack = shell.Navigation.NavigationStack;
			Assert.Equal("urn:part", Assert.IsType<ProductPage>(stack[stack.Count - 1]).Sku);
		}
	}
}
