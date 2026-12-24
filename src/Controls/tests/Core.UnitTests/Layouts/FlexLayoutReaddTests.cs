using Microsoft.Maui.Graphics;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests.Layouts
{
	// A FlexLayout with a nested FlexLayout can be removed and added again (dotnet/maui#42318)
	[Category("Layout")]
	public class FlexLayoutReaddTests : BaseTestFixture
	{
		static FlexLayout CreateNested(out FlexLayout nested)
		{
			nested = new FlexLayout { new BoxView { WidthRequest = 20, HeightRequest = 10 }, new BoxView { WidthRequest = 30, HeightRequest = 10 } };
			return new FlexLayout { new BoxView { WidthRequest = 50, HeightRequest = 40 }, nested };
		}

		static (Rect Nested, Rect NestedChild) Measure(FlexLayout outer, FlexLayout nested)
		{
			_ = outer.CrossPlatformMeasure(300, 200);
			return (outer.GetFlexFrame(nested), nested.GetFlexFrame(nested[1]));
		}

		[Fact]
		public void CanBeRemovedAndAddedAgain()
		{
			var outer = CreateNested(out var nested);
			var grid = new Grid { outer };
			var frames = Measure(outer, nested);

			for (var n = 0; n < 2; n++)
			{
				grid.Remove(outer);
				grid.Add(outer);

				Assert.Equal(frames, Measure(outer, nested));
			}
		}

		[Fact]
		public void CanBeSetAsContentAgain()
		{
			var outer = CreateNested(out var nested);
			var page = new ContentPage { Content = outer };
			var frames = Measure(outer, nested);

			page.Content = new Label();
			page.Content = outer;

			Assert.Equal(frames, Measure(outer, nested));
		}

		[Fact]
		public void NestedLayoutCanMoveToAnotherLayout()
		{
			var outer = CreateNested(out var nested);
			var other = new FlexLayout();
			_ = new Grid { outer, other };

			outer.Remove(nested);
			other.Add(nested);
			_ = other.CrossPlatformMeasure(300, 200);

			Assert.Equal(new Rect(20, 0, 30, 10), nested.GetFlexFrame(nested[1]));
		}
	}
}
