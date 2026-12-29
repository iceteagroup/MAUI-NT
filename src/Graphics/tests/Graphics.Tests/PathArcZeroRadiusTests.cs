using System.Linq;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42414
	public class PathArcZeroRadiusTests
	{
		[Theory]
		[InlineData("M1 2 A0 5 0 0 1 20 30")]
		[InlineData("M1 2 A5 0 0 0 1 20 30")]
		[InlineData("M1 2 A0 0 0 1 0 20 30")]
		[InlineData("M1 2 a0 5 0 0 1 19 28")]
		public void AnArcWithoutARadiusIsALine(string definition)
		{
			var path = PathBuilder.Build(definition);

			Assert.Equal(new[] { PathOperation.Move, PathOperation.Line }, path.SegmentTypes);
			Assert.Equal(new[] { new PointF(1, 2), new PointF(20, 30) }, path.Points);
		}

		[Fact]
		public void TheNextRelativeCommandStartsAtItsEnd()
		{
			var path = PathBuilder.Build("M1 2 A0 5 0 0 1 20 30 l5 5");

			Assert.Equal(new PointF(25, 35), path.LastPoint);
		}

		[Theory]
		[InlineData("M1 2 A0 5 0 0 1 1 2")]
		[InlineData("M1 2 A5 5 0 0 1 1 2")]
		public void AnArcToWhereItStartsIsNothing(string definition)
		{
			Assert.Equal(new[] { PathOperation.Move }, PathBuilder.Build(definition).SegmentTypes);
		}

		[Fact]
		public void OtherArcsStayCurves()
		{
			var path = PathBuilder.Build("M0 0 A10 10 0 0 1 20 0");

			Assert.Contains(PathOperation.Quad, path.SegmentTypes);
			Assert.Equal(20, path.LastPoint.X, 3);
			Assert.Equal(0, path.LastPoint.Y, 3);
		}
	}
}
