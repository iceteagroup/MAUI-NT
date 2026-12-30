using System;
using System.Globalization;
using System.Linq;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// Content that is no view and no string, in a control template (dotnet/maui#42445)
	public class RadioButtonTemplateContentTests : BaseTestFixture
	{
		static Label TextOf(RadioButton button) => button.Descendants().OfType<Label>().SingleOrDefault();

		[Theory]
		[InlineData(5, "5")]
		[InlineData(2.5, "2.5")]
		[InlineData(DayOfWeek.Monday, "Monday")]
		[InlineData(true, "True")]
		[InlineData("text", "text")]
		public void ShowsTheTextOfTheContent(object content, string text)
		{
			var culture = CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
			try
			{
				var button = new RadioButton { ControlTemplate = RadioButton.DefaultTemplate, Content = content, FontSize = 31 };

				Assert.Equal(text, TextOf(button)?.Text);
				Assert.Equal(31, TextOf(button).FontSize);
			}
			finally
			{
				CultureInfo.CurrentCulture = culture;
			}
		}

		[Fact]
		public void ShowsNothingWithoutContent()
		{
			var button = new RadioButton { ControlTemplate = RadioButton.DefaultTemplate, Content = 5 };

			button.Content = null;

			Assert.Null(TextOf(button));
		}
	}
}
