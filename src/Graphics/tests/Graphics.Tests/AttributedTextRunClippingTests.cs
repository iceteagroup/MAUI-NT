using System.Collections.Generic;
using Microsoft.Maui.Graphics.Text;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests;

// A run that goes over the ends of the text keeps only its part inside (dotnet/maui#42728)
public class AttributedTextRunClippingTests
{
	[Theory]
	[InlineData(-2, 5, 0, 3)]
	[InlineData(-2, 50, 0, 10)]
	[InlineData(2, int.MaxValue, 2, 8)]
	[InlineData(8, 5, 8, 2)]
	[InlineData(2, 3, 2, 3)]
	public void KeepsThePartInside(int start, int length, int expectedStart, int expectedLength)
	{
		var run = Assert.Single(Optimize(start, length));

		Assert.Equal(expectedStart, run.Start);
		Assert.Equal(expectedLength, run.Length);
	}

	[Theory]
	[InlineData(-5, 3)]
	[InlineData(-5, 5)]
	[InlineData(1, -1)]
	[InlineData(1, 0)]
	[InlineData(10, 2)]
	[InlineData(int.MaxValue, int.MaxValue)]
	public void RemovesARunOutside(int start, int length) => Assert.Empty(Optimize(start, length));

	static List<IAttributedTextRun> Optimize(int start, int length)
	{
		var runs = new List<IAttributedTextRun> { new AttributedTextRun(start, length, new TextAttributes { [TextAttribute.Bold] = "True" }) };
		runs.Optimize(10);
		return runs;
	}
}
