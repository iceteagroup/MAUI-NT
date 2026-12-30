using System.Collections.Generic;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests;

// Equal paths have equal hash codes (dotnet/maui#42486)
public class PathFHashCodeTests
{
	static PathF CreatePath(float x = 10, bool clockwise = true)
		=> new PathF(0, 0).LineTo(x, 20).AddArc(20, 20, 40, 40, 0, 90, clockwise);

	[Fact]
	public void EqualPathsHaveTheSameHashCode()
	{
		var path = CreatePath();

		Assert.Equal(path.GetHashCode(), new PathF(path).GetHashCode());
		Assert.Equal(path.GetHashCode(), CreatePath().GetHashCode());
	}

	[Fact]
	public void PathsThatAreEqualWithinTheToleranceHaveTheSameHashCode()
	{
		var path = CreatePath();
		var close = CreatePath(10.00001f);

		Assert.True(path.Equals(close));
		Assert.Equal(path.GetHashCode(), close.GetHashCode());
	}

	[Fact]
	public void ASetFindsACopy()
	{
		var path = CreatePath();
		var set = new HashSet<PathF> { path };

		Assert.Contains(new PathF(path), set);
		Assert.False(set.Add(CreatePath()));
		Assert.True(set.Add(CreatePath(11)));
		Assert.True(set.Add(CreatePath(clockwise: false)));
	}
}
