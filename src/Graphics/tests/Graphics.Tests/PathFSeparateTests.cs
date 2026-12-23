using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42281
	public class PathFSeparateTests
	{
		static PathF CreateArc(bool closed)
		{
			var path = new PathF().AddArc(20, 30, 60, 70, 10, 120, true);
			if (closed)
				path.Close();
			return path;
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void APathThatStartsWithAnArcIsOneFigure(bool closed)
		{
			var arc = CreateArc(closed);

			var figure = Assert.Single(arc.Separate());

			Assert.Equal(arc, figure);
			Assert.Equal(closed, figure.Closed);
			Assert.Equal(1, figure.SubPathCount);
		}

		[Theory]
		[InlineData(false)]
		[InlineData(true)]
		public void AnArcAfterAClosedFigureIsItsOwnFigure(bool closed)
		{
			var path = new PathF(0, 0).LineTo(10, 0).LineTo(10, 10);
			path.Close();
			path.AddArc(20, 30, 60, 70, 10, 120, true);
			if (closed)
				path.Close();

			var figures = path.Separate();

			Assert.Equal(2, figures.Count);
			Assert.True(figures[0].Closed);
			Assert.Equal(CreateArc(closed), figures[1]);
			Assert.Equal(closed, figures[1].Closed);
		}

		[Fact]
		public void AnArcInsideAFigureStaysInIt()
		{
			var path = new PathF(0, 0).LineTo(10, 0).AddArc(20, 30, 60, 70, 10, 120, true);

			Assert.Equal(path, Assert.Single(path.Separate()));
		}
	}
}
