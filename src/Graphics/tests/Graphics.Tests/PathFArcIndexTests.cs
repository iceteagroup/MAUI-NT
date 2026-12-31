using Xunit;

namespace Microsoft.Maui.Graphics.Tests;

// An index before the first arc is out of range, like one after the last (dotnet/maui#42493)
public class PathFArcIndexTests
{
	[Theory]
	[InlineData(int.MinValue)]
	[InlineData(-1)]
	[InlineData(2)]
	[InlineData(int.MaxValue)]
	public void AnIndexOutOfRangeReadsTheDefaultAndWritesNothing(int index)
	{
		var path = new PathF(0, 0).AddArc(20, 20, 40, 40, 30, 90, true);

		Assert.Equal(0, path.GetArcAngle(index));
		Assert.False(path.GetArcClockwise(index));

		path.SetArcAngle(index, 45);
		path.SetArcClockwise(index, false);

		Assert.Equal(30, path.GetArcAngle(0));
		Assert.Equal(90, path.GetArcAngle(1));
		Assert.True(path.GetArcClockwise(0));
	}
}
