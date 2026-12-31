using System.Collections.Generic;
using System.Reflection;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests;

// The background of a pattern's paint is drawn behind the pattern (dotnet/maui#42399)
public class PaintPatternBackgroundTests
{
	/// <summary>Writes down the filled rectangles, each with the fill color that was set before it.</summary>
	public class RecordingCanvas : DispatchProxy
	{
		public List<(Color Color, float Width, float Height)> Filled { get; } = new();

		Color _fill;

		protected override object Invoke(MethodInfo method, object[] args)
		{
			if (method.Name == "set_" + nameof(ICanvas.FillColor))
				_fill = (Color)args[0];
			else if (method.Name == nameof(ICanvas.FillRectangle))
				Filled.Add((_fill, (float)args[2], (float)args[3]));
			return null;
		}
	}

	class Motif : IPattern
	{
		public float Width => 10;
		public float Height => 8;
		public float StepX => 10;
		public float StepY => 8;
		public void Draw(ICanvas canvas) => canvas.FillRectangle(0, 0, 4, 4);
	}

	static List<(Color Color, float Width, float Height)> Draw(Color background)
	{
		var canvas = DispatchProxy.Create<ICanvas, RecordingCanvas>();
		new PaintPattern(new Motif()) { Paint = new SolidPaint { ForegroundColor = Colors.Red, BackgroundColor = background } }.Draw(canvas);
		return ((RecordingCanvas)(object)canvas).Filled;
	}

	[Theory]
	[InlineData(1)]
	[InlineData(0.5)]
	public void AVisibleBackgroundIsDrawnBehindThePattern(float alpha)
	{
		var background = Colors.Blue.WithAlpha(alpha);

		Assert.Equal(new[] { (background, 10f, 8f), (Colors.Red, 4f, 4f) }, Draw(background));
	}

	[Fact]
	public void NothingIsDrawnForATransparentBackgroundOrNone()
	{
		Assert.Equal(new[] { (Colors.Red, 4f, 4f) }, Draw(Colors.Transparent));
		Assert.Equal(new[] { (Colors.Red, 4f, 4f) }, Draw(null));
	}
}
