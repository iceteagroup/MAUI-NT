using Microsoft.Maui.Graphics;
using Xunit;

namespace Microsoft.Maui.Controls.Xaml.UnitTests;

public partial class Maui15774 : ContentPage
{
	public Maui15774() => InitializeComponent();

	[Collection("Issue")]
	public class Tests
	{
		[Theory]
		[XamlInflatorData]
		internal void StringResourceIsConverted(XamlInflator inflator)
		{
			var page = new Maui15774(inflator);
			Assert.Equal(new Thickness(0, 50, 0, 0), page.direct.Margin);
			Assert.Equal(new Thickness(0, 60, 0, 0), page.nested.Margin);
			Assert.Equal(Colors.Red, page.nested.BackgroundColor);
		}
	}
}
