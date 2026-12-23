using System.Globalization;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// dotnet/maui#41246
	public class StringFormatCultureTests : BaseTestFixture
	{
		static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

		readonly CultureInfo _culture = CultureInfo.CurrentCulture;

		public StringFormatCultureTests() => CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

		protected override void Dispose(bool disposing)
		{
			CultureInfo.CurrentCulture = _culture;
			base.Dispose(disposing);
		}

		internal class ViewModel
		{
			public double Value { get; set; } = 1234.5;
		}

		static string TextOf(BindingBase binding)
		{
			var label = new Label { BindingContext = new ViewModel() };
			label.SetBinding(Label.TextProperty, binding);
			return label.Text;
		}

		[Fact]
		public void BindingFormatsWithConverterCulture() =>
			Assert.Equal("1.234,50", TextOf(new Binding("Value") { StringFormat = "{0:N2}", ConverterCulture = German }));

		[Fact]
		public void CompiledBindingFormatsWithConverterCulture()
		{
			var binding = BindingBase.Create(static (ViewModel vm) => vm.Value, stringFormat: "{0:N2}");
			((Internals.TypedBindingBase)binding).ConverterCulture = German;
			Assert.Equal("1.234,50", TextOf(binding));
		}

		[Fact]
		public void MultiBindingFormatsWithConverterCulture() =>
			Assert.Equal("1.234,50", TextOf(new MultiBinding { Bindings = { new Binding("Value") }, StringFormat = "{0:N2}", ConverterCulture = German }));

		[Fact]
		public void WithoutConverterCultureTheCurrentCultureFormats()
		{
			Assert.Equal("1,234.50", TextOf(new Binding("Value") { StringFormat = "{0:N2}" }));
			Assert.Equal("1,234.50", TextOf(new MultiBinding { Bindings = { new Binding("Value") }, StringFormat = "{0:N2}" }));
		}
	}
}
