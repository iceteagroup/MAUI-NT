using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42290
	public class PathFEqualsTests
	{
		static PathF CreatePath() => new PathF(0, 0).LineTo(10, 20);

		[Fact]
		public void APathDoesNotEqualNullOrAnotherKindOfObject()
		{
			var path = CreatePath();

			foreach (var other in new object[] { null, "path", 42 })
			{
				Assert.False(path.Equals(other));
				Assert.False(path.Equals(other, 0.1f));
			}
		}

		[Fact]
		public void PathsAreComparedByTheirGeometry()
		{
			var path = CreatePath();

			Assert.True(path.Equals(CreatePath()));
			Assert.True(path.Equals(new PathF(path)));
			Assert.False(path.Equals(new PathF(0, 0).LineTo(10, 21)));
			Assert.True(path.Equals(new PathF(0, 0).LineTo(10, 20.05f), 0.1f));
			Assert.False(path.Equals(new PathF(0, 0).LineTo(10, 21), 0.1f));
		}
	}
}
