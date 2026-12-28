using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42416
	public class PathFReverseTests
	{
		static PathF Path(System.Action<PathF> build)
		{
			var path = new PathF();
			build(path);
			return path;
		}

		public static IEnumerable<object[]> Paths()
		{
			yield return new object[] { "lines", Path(p => p.MoveTo(0, 0).LineTo(10, 0).LineTo(10, 20)) };
			yield return new object[] { "closed lines", Path(p => p.MoveTo(0, 0).LineTo(10, 0).LineTo(10, 20).Close()) };
			yield return new object[] { "curves", Path(p => p.MoveTo(0, 0).QuadTo(5, 9, 10, 0).CurveTo(12, 3, 14, 7, 20, 1)) };
			yield return new object[] { "arc", Path(p => p.AddArc(2, 4, 12, 24, 10, 120, false)) };
			yield return new object[] { "clockwise arc", Path(p => p.AddArc(2, 4, 12, 24, 120, 10, true)) };
			yield return new object[] { "closed arc", Path(p => p.AddArc(2, 4, 12, 24, 10, 120, false).Close()) };
			yield return new object[] { "arc between lines", Path(p => p.MoveTo(0, 0).LineTo(3, 3).AddArc(2, 4, 12, 24, 10, 120, false).LineTo(30, 40)) };
			yield return new object[] { "two arcs", Path(p => p.AddArc(0, 0, 10, 10, 0, 90, false).AddArc(20, 0, 30, 30, 200, 45, true)) };
			yield return new object[] { "two open figures", Path(p => p.MoveTo(0, 0).LineTo(1, 5).MoveTo(20, 20).LineTo(25, 21).LineTo(30, 9)) };
			yield return new object[] { "closed, then open", Path(p => { p.MoveTo(0, 0).LineTo(1, 5).LineTo(7, 5).Close(); p.MoveTo(20, 20).LineTo(25, 21); }) };
			yield return new object[] { "open, then closed", Path(p => p.MoveTo(20, 20).LineTo(25, 21).MoveTo(0, 0).LineTo(1, 5).LineTo(7, 5).Close()) };
			yield return new object[] { "arc after an open figure", Path(p => p.MoveTo(0, 0).LineTo(1, 5).MoveTo(12, 14).AddArc(2, 4, 12, 24, 0, 120, false)) };
			yield return new object[] { "closed arcs", Path(p => { p.AddArc(0, 0, 10, 10, 0, 90, false).Close(); p.AddArc(20, 0, 30, 30, 200, 45, true).Close(); }) };
		}

		// The points of each figure, in the order in which they are drawn. A figure's points are only the same up to
		// rounding, and where one stops on the point that the next segment starts from, it counts once.
		static List<(bool Closed, List<PointF> Points)> Figures(PathF path)
		{
			var figures = new List<(bool, List<PointF>)>();
			foreach (var figure in path.Separate())
			{
				var points = new List<PointF>();
				foreach (var point in figure.GetFlattenedPath(0.01f, true).Points)
				{
					if (points.Count == 0 || points[points.Count - 1].Distance(point) > 0.01f)
						points.Add(point);
				}
				figures.Add((figure.Closed, points));
			}
			return figures;
		}

		[Theory]
		[MemberData(nameof(Paths))]
		public void TheSameFiguresAreDrawnBackwards(string name, PathF path)
		{
			_ = name;
			var expected = Figures(path);
			expected.Reverse();
			foreach (var (_, points) in expected)
				points.Reverse();

			var reversed = path.Reverse();
			var actual = Figures(reversed);

			Assert.Equal(expected.Count, actual.Count);
			Assert.Equal(path.SubPathCount, reversed.SubPathCount);
			for (var i = 0; i < expected.Count; i++)
			{
				Assert.Equal(expected[i].Closed, actual[i].Closed);
				// Flattening a curve from its other end can choose other points on it: compare the shapes.
				Assert.True(expected[i].Points[0].Distance(actual[i].Points[0]) < 0.05f);
				Assert.True(expected[i].Points.Last().Distance(actual[i].Points.Last()) < 0.05f);
				Assert.All(expected[i].Points, p => Assert.True(DistanceTo(actual[i].Points, p) < 0.1f));
				Assert.All(actual[i].Points, p => Assert.True(DistanceTo(expected[i].Points, p) < 0.1f));
			}
		}

		[Theory]
		[MemberData(nameof(Paths))]
		public void ReversingTwiceGivesTheSameShape(string name, PathF path)
		{
			_ = name;
			var twice = path.Reverse().Reverse();

			Assert.Equal(path.Bounds.X, twice.Bounds.X, 2);
			Assert.Equal(path.Bounds.Y, twice.Bounds.Y, 2);
			Assert.Equal(path.Bounds.Width, twice.Bounds.Width, 2);
			Assert.Equal(path.Bounds.Height, twice.Bounds.Height, 2);
			Assert.Equal(path.SubPathCount, twice.SubPathCount);
		}

		[Fact]
		public void AnArcKeepsItsRectangle()
		{
			var reversed = Path(p => p.AddArc(2, 4, 12, 24, 10, 120, false)).Reverse();

			Assert.Equal(new[] { PathOperation.Arc }, reversed.SegmentTypes);
			Assert.Equal(new[] { new PointF(2, 4), new PointF(12, 24) }, reversed.Points);
			Assert.Equal(120, reversed.GetArcAngle(0));
			Assert.Equal(10, reversed.GetArcAngle(1));
			Assert.True(reversed.GetArcClockwise(0));
			reversed.Close();
			Assert.True(reversed.Closed);
		}

		[Fact]
		public void ACurveAfterAnArcEndsWhereTheArcEnds()
		{
			var reversed = Path(p => p.AddArc(0, 0, 10, 20, 0, 90, false).CurveTo(1, 2, 3, 4, 50, 60)).Reverse();

			Assert.Equal(new[] { PathOperation.Move, PathOperation.Cubic, PathOperation.Arc }, reversed.SegmentTypes);
			var points = reversed.Points.ToArray();
			Assert.Equal(new[] { new PointF(50, 60), new PointF(3, 4), new PointF(1, 2) }, points.Take(3));
			Assert.True(points[3].Distance(new PointF(5, 0)) < 0.001f);
			Assert.Equal(new[] { new PointF(0, 0), new PointF(10, 20) }, points.Skip(4));
		}

		[Fact]
		public void LinesAreReversedPointByPoint()
		{
			var path = Path(p => p.MoveTo(0, 0).LineTo(10, 0).LineTo(10, 20).Close());

			var reversed = path.Reverse();

			Assert.Equal(new[] { PathOperation.Move, PathOperation.Line, PathOperation.Line, PathOperation.Close }, reversed.SegmentTypes);
			Assert.Equal(new[] { new PointF(10, 20), new PointF(10, 0), new PointF(0, 0) }, reversed.Points);
			Assert.Empty(new PathF().Reverse().SegmentTypes);
		}

		static float DistanceTo(List<PointF> line, PointF point)
		{
			var nearest = line[0].Distance(point);
			for (var i = 1; i < line.Count; i++)
			{
				float x = line[i - 1].X, y = line[i - 1].Y, dx = line[i].X - x, dy = line[i].Y - y;
				var t = System.Math.Clamp(((point.X - x) * dx + (point.Y - y) * dy) / (dx * dx + dy * dy), 0, 1);
				nearest = System.Math.Min(nearest, point.Distance(new PointF(x + t * dx, y + t * dy)));
			}
			return nearest;
		}
	}
}
