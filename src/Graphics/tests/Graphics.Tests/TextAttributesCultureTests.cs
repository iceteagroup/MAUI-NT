using System.Globalization;
using Microsoft.Maui.Graphics.Text;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42292
	public class TextAttributesCultureTests
	{
		[Theory]
		[InlineData("en-US")]
		[InlineData("de-DE")]
		[InlineData("fr-FR")]
		[InlineData("sv-SE")]
		public void NumbersAreReadAsTheyWereWritten(string culture)
		{
			var previous = CultureInfo.CurrentCulture;
			try
			{
				CultureInfo.CurrentCulture = new CultureInfo(culture);
				var attributes = new TextAttributes();

				attributes.SetFloatAttribute(TextAttribute.FontSize, 12.5f, 10f);
				Assert.Equal(12.5f, attributes.GetFloatAttribute(TextAttribute.FontSize, 10f));

				attributes.SetIntAttribute(TextAttribute.FontSize, -3, 0);
				Assert.Equal(-3, attributes.GetIntAttribute(TextAttribute.FontSize, 0));
			}
			finally
			{
				CultureInfo.CurrentCulture = previous;
			}
		}

		[Fact]
		public void AValueThatIsNotANumberGivesTheDefault()
		{
			var attributes = new TextAttributes { [TextAttribute.FontSize] = "large" };

			Assert.Equal(10f, attributes.GetFloatAttribute(TextAttribute.FontSize, 10f));
			Assert.Equal(10f, new TextAttributes().GetFloatAttribute(TextAttribute.FontSize, 10f));
		}
	}
}
