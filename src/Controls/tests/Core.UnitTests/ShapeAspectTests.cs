using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// https://github.com/dotnet/maui/issues/7118
	public class ShapeAspectTests : BaseTestFixture
	{
		// 20 x 10, not at the origin
		static Path CreatePath(Stretch aspect) => new()
		{
			Aspect = aspect,
			StrokeThickness = 0,
			Data = (Geometry)new PathGeometryConverter().ConvertFromInvariantString("M10 10 L30 10 30 20 10 20z"),
		};

		[Theory]
		[InlineData(Stretch.None, 10, 10, 20, 10)]
		[InlineData(Stretch.Fill, 0, 0, 100, 100)]
		[InlineData(Stretch.Uniform, 0, 25, 100, 50)]
		[InlineData(Stretch.UniformToFill, 0, 0, 200, 100)]
		public void PathIsDrawnWithItsAspect(Stretch aspect, float x, float y, float width, float height)
		{
			var bounds = ((IShape)CreatePath(aspect)).PathForBounds(new Rect(0, 0, 100, 100)).GetBoundsByFlattening(1);

			Assert.Equal(x, bounds.X, 3);
			Assert.Equal(y, bounds.Y, 3);
			Assert.Equal(width, bounds.Width, 3);
			Assert.Equal(height, bounds.Height, 3);
		}

		[Theory]
		[InlineData(-1, 40, 1000, double.PositiveInfinity, 80, 40)]
		[InlineData(-1, 40, 200, 200, 80, 40)]
		[InlineData(40, -1, 1000, double.PositiveInfinity, 40, 20)]
		[InlineData(100, 40, 1000, double.PositiveInfinity, 100, 40)]
		[InlineData(-1, 40, 30, double.PositiveInfinity, 30, 40)]
		[InlineData(-1, -1, 200, double.PositiveInfinity, 200, 100)]
		[InlineData(-1, -1, 200, 50, 100, 50)]
		[InlineData(-1, -1, double.PositiveInfinity, double.PositiveInfinity, 20, 10)]
		public void UniformPathIsMeasuredWithItsRequest(double widthRequest, double heightRequest, double widthConstraint, double heightConstraint, double width, double height)
		{
			var path = CreatePath(Stretch.Uniform);
			path.WidthRequest = widthRequest;
			path.HeightRequest = heightRequest;

			Assert.Equal(new Size(width, height), path.Measure(widthConstraint, heightConstraint));
		}

		[Fact]
		public void MarginAndStrokeAreAroundTheUniformPath()
		{
			var path = CreatePath(Stretch.Uniform);
			path.StrokeThickness = 2;
			path.Stroke = Brush.Black;
			path.Margin = 5;

			// 112 - 10 for the margin - 2 for the stroke = 100
			Assert.Equal(new Size(112, 62), path.Measure(112, double.PositiveInfinity));
		}
	}
}
