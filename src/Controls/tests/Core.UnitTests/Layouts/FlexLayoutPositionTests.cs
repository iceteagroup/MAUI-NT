using Microsoft.Maui.Graphics;
using Microsoft.Maui.Layouts;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests.Layouts
{
	// The Position of a nested FlexLayout counts whenever it is set (dotnet/maui#42256)
	[Category("Layout")]
	public class FlexLayoutPositionTests : BaseTestFixture
	{
		static FlexLayout CreateOuter(out BoxView last)
		{
			last = new BoxView { WidthRequest = 50, HeightRequest = 40 };
			var outer = new FlexLayout { new BoxView { WidthRequest = 50, HeightRequest = 40 }, last };
			_ = new Grid { outer };
			return outer;
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void AbsoluteLeavesTheRow(bool setBeforeParent)
		{
			var outer = CreateOuter(out var last);
			var nested = new FlexLayout { WidthRequest = 100, HeightRequest = 60 };

			if (setBeforeParent)
				nested.Position = FlexPosition.Absolute;
			outer.Insert(1, nested);
			if (!setBeforeParent)
				nested.Position = FlexPosition.Absolute;
			_ = outer.CrossPlatformMeasure(300, 200);

			Assert.Equal(new Rect(0, 0, 100, 60), outer.GetFlexFrame(nested));
			Assert.Equal(50, outer.GetFlexFrame(last).X);
		}

		[Fact]
		public void AbsoluteIsKeptWhenTheLayoutIsAddedAgain()
		{
			var outer = CreateOuter(out var last);
			var nested = new FlexLayout { WidthRequest = 100, HeightRequest = 60 };
			outer.Insert(1, nested);
			nested.Position = FlexPosition.Absolute;

			outer.Remove(nested);
			outer.Insert(1, nested);
			_ = outer.CrossPlatformMeasure(300, 200);

			Assert.Equal(new Rect(0, 0, 100, 60), outer.GetFlexFrame(nested));
			Assert.Equal(50, outer.GetFlexFrame(last).X);
		}

		[Fact]
		public void RelativeIsTheDefault()
		{
			var outer = CreateOuter(out var last);
			var nested = new FlexLayout { WidthRequest = 100, HeightRequest = 60 };

			outer.Insert(1, nested);
			_ = outer.CrossPlatformMeasure(300, 200);

			Assert.Equal(new Rect(50, 0, 100, 60), outer.GetFlexFrame(nested));
			Assert.Equal(150, outer.GetFlexFrame(last).X);
		}
	}
}
