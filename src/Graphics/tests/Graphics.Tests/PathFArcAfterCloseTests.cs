using Xunit;

namespace Microsoft.Maui.Graphics.Tests;

// An arc after Close starts a new figure (dotnet/maui#42491)
public class PathFArcAfterCloseTests
{
	[Fact]
	public void AFlattenedArcAfterCloseStartsANewFigure()
	{
		var path = new PathF(0, 0).LineTo(1, 1);
		path.Close();
		path.AddArc(20, 20, 40, 40, 0, 90, false);

		var flat = path.GetFlattenedPath(0.1f, true);

		Assert.Equal(2, path.SubPathCount);
		Assert.Equal(2, flat.SubPathCount);
		Assert.Equal(PathOperation.Close, flat.GetSegmentType(2));
		Assert.Equal(PathOperation.Move, flat.GetSegmentType(3));
		Assert.Equal(40, flat[2].X, 3);
		Assert.Equal(30, flat[2].Y, 3);
		for (var i = 4; i < flat.OperationCount; i++)
			Assert.Equal(PathOperation.Line, flat.GetSegmentType(i));
	}

	[Fact]
	public void AFlattenedArcInAFigureStaysConnected()
	{
		var path = new PathF(0, 0).LineTo(1, 1).AddArc(20, 20, 40, 40, 0, 90, false);

		var flat = path.GetFlattenedPath(0.1f, true);

		Assert.Equal(1, flat.SubPathCount);
		Assert.Equal(PathOperation.Line, flat.GetSegmentType(2));
	}

	[Fact]
	public void APathThatIsOnlyAnArcIsOneFigure()
	{
		var flat = new PathF().AddArc(20, 20, 40, 40, 0, 90, false).GetFlattenedPath(0.1f, true);

		Assert.Equal(1, flat.SubPathCount);
		Assert.Equal(PathOperation.Move, flat.GetSegmentType(0));
	}
}
