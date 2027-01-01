using Xunit;

namespace Microsoft.Maui.Graphics.Tests;

// The text that a geometry type writes for small and large numbers can be read again (dotnet/maui#42734)
public class GeometryExponentTests
{
	[Theory]
	[InlineData("1E-05, -2E+05", 0.00001, -200000)]
	[InlineData("1e3,2.5e-2", 1000, 0.025)]
	[InlineData("1,-2.5", 1, -2.5)]
	public void PointsAndSizes(string text, double first, double second)
	{
		Assert.True(Point.TryParse(text, out var point));
		Assert.Equal(new Point(first, second), point);
		Assert.True(PointF.TryParse(text, out var pointF));
		Assert.Equal(new PointF((float)first, (float)second), pointF);
		Assert.True(Size.TryParse(text, out var size));
		Assert.Equal(new Size(first, second), size);
		Assert.True(SizeF.TryParse(text, out var sizeF));
		Assert.Equal(new SizeF((float)first, (float)second), sizeF);
	}

	[Fact]
	public void Rectangles()
	{
		Assert.True(Rect.TryParse("1E-05,-2E+05,3e2,4E1", out var rect));
		Assert.Equal(new Rect(0.00001, -200000, 300, 40), rect);
		Assert.True(RectF.TryParse("1E-05,-2E+05,3e2,4E1", out var rectF));
		Assert.Equal(new RectF(0.00001f, -200000, 300, 40), rectF);
	}

	[Theory]
	[InlineData("1E,2")]
	[InlineData("E5,2")]
	public void AnUnfinishedExponentIsRejected(string text) => Assert.False(Point.TryParse(text, out _));
}
