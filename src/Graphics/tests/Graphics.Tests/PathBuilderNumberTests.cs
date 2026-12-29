using System.Linq;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42412
	public class PathBuilderNumberTests
	{
		[Theory]
		[InlineData("M1e2 2E1 L3e+1 4e-1", "100,20 30,0.4")]
		[InlineData("M1e2,2e1L.5e1,5.e1", "100,20 5,50")]
		[InlineData("M1 2 L3 4 +5 +6", "1,2 3,4 5,6")]
		[InlineData("M+1+2L+3+4", "1,2 3,4")]
		[InlineData("M1-2L-3e1-4e1-5-6", "1,-2 -30,-40 -5,-6")]
		[InlineData("M1 2 L.5 .6 .7 .8", "1,2 0.5,0.6 0.7,0.8")]
		[InlineData("M1 2 3 4z", "1,2 3,4")]
		[InlineData("m1 2l3 4h1e1v+2", "1,2 4,6 14,6 14,8")]
		public void NumbersAreReadAsInSvg(string definition, string expected)
		{
			var path = PathBuilder.Build(definition);

			Assert.Equal(expected, string.Join(" ", path.Points.Select(p => System.FormattableString.Invariant($"{p.X},{p.Y}"))));
		}
	}
}
