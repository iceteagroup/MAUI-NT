using Microsoft.Maui.Graphics;
using Microsoft.Maui.Layouts;
using NSubstitute;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests.Layouts
{
	// A FlexLayout measures the FlexLayouts in it, so they have a DesiredSize to be arranged with (dotnet/maui#42320)
	[Category("Layout")]
	public class FlexLayoutNestedMeasureTests : BaseTestFixture
	{
		static FlexLayout CreateNested(LayoutOptions options, params IView[] children)
		{
			var nested = new FlexLayout { HorizontalOptions = options, VerticalOptions = options };
			foreach (var child in children)
				nested.Add(child);

			var handler = Substitute.For<IViewHandler>();
			handler.GetDesiredSize(Arg.Any<double>(), Arg.Any<double>())
				.Returns(args => nested.CrossPlatformMeasure(args.ArgAt<double>(0), args.ArgAt<double>(1)));
			nested.Handler = handler;
			return nested;
		}

		static FlexLayout Layout(params IView[] children)
		{
			var outer = new FlexLayout { new BoxView { WidthRequest = 60, HeightRequest = 40 } };
			foreach (var child in children)
				outer.Add(child);
			_ = new Grid { outer };

			_ = outer.CrossPlatformMeasure(400, 100);
			((IFlexLayout)outer).CrossPlatformArrange(new Rect(0, 0, 400, 100));
			return outer;
		}

		public static TheoryData<LayoutOptions> Options => new() { LayoutOptions.Fill, LayoutOptions.Start, LayoutOptions.Center, LayoutOptions.End };

		[Theory]
		[MemberData(nameof(Options))]
		public void ASizeIsKept(LayoutOptions options)
		{
			var nested = CreateNested(options);
			nested.WidthRequest = 120;
			nested.HeightRequest = 40;

			Layout(nested);

			Assert.Equal(new Rect(60, 0, 120, 40), nested.Frame);
		}

		[Fact]
		public void TheMarginStaysAroundTheSize()
		{
			var nested = CreateNested(LayoutOptions.Fill);
			nested.WidthRequest = 120;
			nested.HeightRequest = 40;
			nested.Margin = new Thickness(10, 5, 20, 15);

			Layout(nested);

			Assert.Equal(new Rect(70, 5, 120, 40), nested.Frame);
		}

		[Fact]
		public void EveryLevelIsMeasured()
		{
			var inner = CreateNested(LayoutOptions.Fill);
			inner.WidthRequest = 80;
			inner.HeightRequest = 30;
			var nested = CreateNested(LayoutOptions.Fill, inner);
			nested.WidthRequest = 120;
			nested.HeightRequest = 40;

			Layout(nested);

			Assert.Equal(new Size(120, 40), nested.DesiredSize);
			Assert.Equal(new Size(80, 30), inner.DesiredSize);
		}

		[Fact]
		public void AHiddenLayoutIsNotMeasured()
		{
			var nested = CreateNested(LayoutOptions.Fill);
			nested.WidthRequest = 120;
			nested.IsVisible = false;

			Layout(nested);

			nested.Handler.DidNotReceive().GetDesiredSize(Arg.Any<double>(), Arg.Any<double>());
		}
	}
}
