using System.Linq;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// FontAutoScalingEnabled of a RadioButton with a control template (dotnet/maui#42446)
	public class RadioButtonFontScalingTests : BaseTestFixture
	{
		static Label TextOf(RadioButton button) => button.Descendants().OfType<Label>().Single();

		[Fact]
		public void TheTextFollowsTheButton()
		{
			var button = new RadioButton { ControlTemplate = RadioButton.DefaultTemplate, Content = "text", FontAutoScalingEnabled = false };

			Assert.False(TextOf(button).FontAutoScalingEnabled);

			button.FontAutoScalingEnabled = true;

			Assert.True(TextOf(button).FontAutoScalingEnabled);
		}

		[Fact]
		public void ALabelAsContentKeepsItsOwnValue()
		{
			var label = new Label { Text = "text", FontAutoScalingEnabled = false };
			var button = new RadioButton { ControlTemplate = RadioButton.DefaultTemplate, Content = label };

			Assert.True(button.FontAutoScalingEnabled);
			Assert.False(label.FontAutoScalingEnabled);
		}
	}
}
