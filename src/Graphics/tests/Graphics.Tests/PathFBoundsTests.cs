using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42482
	public class PathFBoundsTests
	{
		static PathF CreateCurve() => new PathF(0, 0).CurveTo(0, 100, 100, 100, 100, 0);

		[Fact]
		public void EveryFlatnessHasItsOwnBounds()
		{
			var fine = CreateCurve().GetBoundsByFlattening();
			var coarse = CreateCurve().GetBoundsByFlattening(1000);
			Assert.True(fine.Height > 70);
			Assert.NotEqual(fine, coarse);

			var path = CreateCurve();
			Assert.Equal(coarse, path.GetBoundsByFlattening(1000));
			Assert.Equal(fine, path.GetBoundsByFlattening());
			Assert.Equal(coarse, path.GetBoundsByFlattening(1000));
		}

		[Fact]
		public void CoarseBoundsDoNotReplaceBounds()
		{
			var path = CreateCurve();
			path.GetBoundsByFlattening(1000);

			Assert.Equal(CreateCurve().Bounds, path.Bounds);
		}

		[Fact]
		public void BoundsFollowAChange()
		{
			var path = CreateCurve();
			Assert.Equal(100, path.Bounds.Width, 1);

			path.LineTo(200, 0);

			Assert.Equal(200, path.Bounds.Width, 1);
			Assert.Equal(200, path.GetBoundsByFlattening().Width, 1);
		}
	}
}
