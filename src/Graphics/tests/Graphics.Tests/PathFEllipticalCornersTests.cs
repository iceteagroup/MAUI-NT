using Xunit;

namespace Microsoft.Maui.Graphics.Tests;

// A rounded rectangle with a horizontal and a vertical radius (dotnet/maui#42488)
public class PathFEllipticalCornersTests
{
	static PathF Rounded(RectF rect, float x, float y)
	{
		var path = new PathF();
		path.AppendRoundedRectangle(rect, x, y);
		return path;
	}

	[Theory]
	[InlineData(8, 5)]
	[InlineData(100, 100)]
	public void TheSameAreaGivesTheSameClosedPath(float x, float y)
	{
		var expected = Rounded(new RectF(10, 20, 40, 30), x, y);

		Assert.True(expected.Closed);
		Assert.Equal(expected, Rounded(new RectF(50, 50, -40, -30), x, y));
		Assert.Equal(expected, Rounded(new RectF(50, 20, -40, 30), x, y));
		Assert.Equal(expected, Rounded(new RectF(10, 50, 40, -30), x, y));
	}

	[Fact]
	public void EqualRadiiGiveTheOutlineOfTheOneRadiusOverload()
	{
		var one = new PathF();
		one.AppendRoundedRectangle(new RectF(10, 20, 40, 30), 6);

		var two = Rounded(new RectF(10, 20, 40, 30), 6, 6);

		Assert.Equal(one.Bounds, two.Bounds);
		Assert.Equal(one.Closed, two.Closed);
		Assert.Equal(one.SubPathCount, two.SubPathCount);
	}

	[Fact]
	public void AFigureAfterItStartsOnItsOwn()
	{
		var path = Rounded(new RectF(0, 0, 40, 30), 8, 5);
		path.AppendRoundedRectangle(new RectF(60, 0, 40, 30), 8, 5);

		Assert.Equal(2, path.Separate().Count);
		Assert.All(path.Separate(), figure => Assert.True(figure.Closed));
	}
}
