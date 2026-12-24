using System;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Layouts;
using NSubstitute;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests.Layouts
{
	// dotnet/maui#41968: the margins of an item with an explicit size count once
	public class FlexLayoutItemMarginTests : BaseTestFixture
	{
		// Measured as with a platform view that has no size of its own
		static View CreateItem(double width, double height, Thickness margin)
		{
			var handler = Substitute.For<IViewHandler>();
			var view = new BoxView { WidthRequest = width, HeightRequest = height, Margin = margin, Handler = handler };
			handler.GetDesiredSize(Arg.Any<double>(), Arg.Any<double>())
				.Returns(_ => new Size(Math.Min(view.WidthRequest, view.MaximumWidthRequest), view.HeightRequest));
			return view;
		}

		static Size Layout(FlexLayout layout, double width, double height)
		{
			_ = new Grid { layout };
			var size = ((IFlexLayout)layout).CrossPlatformMeasure(width, height);
			((IFlexLayout)layout).CrossPlatformArrange(new Rect(Point.Zero, size));
			return size;
		}

		[Fact]
		public void WrappedItemsFillTheirLines()
		{
			var layout = new FlexLayout { Wrap = FlexWrap.Wrap, AlignItems = FlexAlignItems.Start, AlignContent = FlexAlignContent.Start };
			for (var i = 0; i < 100; i++)
				layout.Add(CreateItem(60, 60, 2));

			var size = Layout(layout, 640, double.PositiveInfinity);

			Assert.Equal(new Size(640, 640), size);
			Assert.Equal(new Rect(2, 2, 60, 60), layout.Children[0].Frame);
			Assert.Equal(new Rect(578, 2, 60, 60), layout.Children[9].Frame);
			Assert.Equal(new Rect(2, 66, 60, 60), layout.Children[10].Frame);
		}

		[Theory]
		[InlineData(FlexDirection.Row)]
		[InlineData(FlexDirection.Column)]
		public void ItemKeepsItsSizeAndMargin(FlexDirection direction)
		{
			var layout = new FlexLayout { Direction = direction, AlignItems = FlexAlignItems.Start };
			layout.Add(CreateItem(40, 20, new Thickness(20, 10, 0, 0)));

			var size = Layout(layout, double.PositiveInfinity, double.PositiveInfinity);

			Assert.Equal(new Size(60, 30), size);
			Assert.Equal(new Rect(20, 10, 40, 20), layout.Children[0].Frame);
		}

		[Fact]
		public void TheMaximumLimitsAnExplicitSize()
		{
			var layout = new FlexLayout { AlignItems = FlexAlignItems.Start };
			var limited = CreateItem(80, 20, 5);
			limited.MaximumWidthRequest = 50;
			layout.Add(limited);
			layout.Add(CreateItem(30, 20, 0));

			Layout(layout, 400, 100);

			Assert.Equal(new Rect(5, 5, 50, 20), layout.Children[0].Frame);
			Assert.Equal(60, layout.Children[1].Frame.X);
		}
	}
}
