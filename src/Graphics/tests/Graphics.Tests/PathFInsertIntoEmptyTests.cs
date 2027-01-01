using Xunit;

namespace Microsoft.Maui.Graphics.Tests;

// dotnet/maui#42752
public class PathFInsertIntoEmptyTests
{
	[Fact]
	public void ALineInsertedIntoAnEmptyPathStartsIt()
	{
		var path = new PathF();

		path.InsertLineTo(new PointF(4, 5), 0);

		Assert.Equal(1, path.OperationCount);
		Assert.Equal(PathOperation.Move, path.GetSegmentType(0));
		Assert.Equal(new PointF(4, 5), path[0]);
		Assert.Equal(1, path.SubPathCount);
	}

	[Fact]
	public void ALineInsertedAtTheStartFollowsTheMove()
	{
		var path = new PathF(1, 1).LineTo(9, 9);

		path.InsertLineTo(new PointF(4, 5), 0);

		Assert.Equal(3, path.OperationCount);
		Assert.Equal(new PointF(1, 1), path[0]);
		Assert.Equal(new PointF(4, 5), path[1]);
	}
}
