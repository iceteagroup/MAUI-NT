using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42279
	public class GradientPaintTests
	{
		static LinearGradientPaint CreatePaint(params int[] order)
		{
			var stops = new[]
			{
				new PaintGradientStop(0f, Colors.Red),
				new PaintGradientStop(0.5f, Colors.Black),
				new PaintGradientStop(0.9f, Colors.Blue),
				new PaintGradientStop(1f, Colors.White),
			};

			var ordered = new PaintGradientStop[stops.Length];
			for (var i = 0; i < stops.Length; i++)
				ordered[i] = stops[order[i]];

			return new LinearGradientPaint(ordered);
		}

		static void AssertColor(Color expected, Color actual)
		{
			Assert.Equal(expected.Red, actual.Red, 3);
			Assert.Equal(expected.Green, actual.Green, 3);
			Assert.Equal(expected.Blue, actual.Blue, 3);
		}

		[Theory]
		[InlineData(0, 1, 2, 3)]
		[InlineData(3, 2, 1, 0)]
		[InlineData(2, 0, 3, 1)]
		public void GetColorAtBlendsTheNearestStops(params int[] order)
		{
			var paint = CreatePaint(order);

			AssertColor(new Color(0.5f, 0f, 0f), paint.GetColorAt(0.25f));
			AssertColor(new Color(0f, 0f, 0.5f), paint.GetColorAt(0.7f));
			AssertColor(new Color(0.5f, 0.5f, 1f), paint.GetColorAt(0.95f));
		}

		[Fact]
		public void GetColorAtAStopReturnsItsColor()
		{
			var paint = CreatePaint(0, 1, 2, 3);

			AssertColor(Colors.Red, paint.GetColorAt(0f));
			AssertColor(Colors.Black, paint.GetColorAt(0.5f));
			AssertColor(Colors.Blue, paint.GetColorAt(0.9f));
			AssertColor(Colors.White, paint.GetColorAt(1f));
		}

		[Fact]
		public void GetColorAtOutsideTheStopsReturnsTheOuterColor()
		{
			var paint = new LinearGradientPaint(new[]
			{
				new PaintGradientStop(0.2f, Colors.Red),
				new PaintGradientStop(0.8f, Colors.Blue),
			});

			AssertColor(Colors.Red, paint.GetColorAt(0.1f));
			AssertColor(Colors.Blue, paint.GetColorAt(0.9f));
		}
	}
}
