using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42286
	public class GradientPaintCopyTests
	{
		[Fact]
		public void CopyOfALinearGradientKeepsItsPoints()
		{
			var source = new LinearGradientPaint(new Point(0.25, 0.75), new Point(1, 0.5)) { StartColor = Colors.Red };

			var copy = new LinearGradientPaint(source);

			Assert.Equal(new Point(0.25, 0.75), copy.StartPoint);
			Assert.Equal(new Point(1, 0.5), copy.EndPoint);
			Assert.Equal(Colors.Red, copy.StartColor);

			copy.StartColor = Colors.Blue;
			Assert.Equal(Colors.Red, source.StartColor);
		}

		[Fact]
		public void CopyOfARadialGradientKeepsItsCenterAndRadius()
		{
			var source = new RadialGradientPaint(new Point(0.25, 0.75), 0.8);

			var copy = new RadialGradientPaint(source);

			Assert.Equal(new Point(0.25, 0.75), copy.Center);
			Assert.Equal(0.8, copy.Radius);
		}

		[Fact]
		public void CopyOfAnotherKindOfGradientHasTheDefaultGeometry()
		{
			var linear = new LinearGradientPaint(new RadialGradientPaint(new Point(0.25, 0.75), 0.8));
			Assert.Equal(new Point(0, 0), linear.StartPoint);
			Assert.Equal(new Point(1, 1), linear.EndPoint);

			var radial = new RadialGradientPaint(new LinearGradientPaint(new Point(0.25, 0.75), new Point(1, 0.5)));
			Assert.Equal(new Point(0.5, 0.5), radial.Center);
			Assert.Equal(0.5, radial.Radius);
		}
	}
}
