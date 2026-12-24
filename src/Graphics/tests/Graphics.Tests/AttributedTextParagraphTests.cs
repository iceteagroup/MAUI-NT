using System.Collections.Generic;
using System.Linq;
using Microsoft.Maui.Graphics.Text;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42288 and dotnet/maui#42296
	public class AttributedTextParagraphTests
	{
		static IAttributedTextRun Run(int start, int length, TextAttribute attribute = TextAttribute.Bold) =>
			new AttributedTextRun(start, length, new TextAttributes { [attribute] = "True" });

		static (int Start, int Length)[] Ranges(IEnumerable<IAttributedTextRun> runs) =>
			runs.Select(r => (r.Start, r.Length)).ToArray();

		[Theory]
		[InlineData("One\r\nTwo", 5)]
		[InlineData("One\nTwo", 4)]
		[InlineData("One\rTwo", 4)]
		[InlineData("One\r\n\r\nTwo", 7)]
		[InlineData("One\r\n\n\rTwo", 7)]
		public void AStyleStaysOnItsParagraph(string text, int start)
		{
			var paragraphs = new AttributedText(text, new List<IAttributedTextRun> { Run(start, 3) }).CreateParagraphs();

			Assert.Equal("Two", paragraphs[paragraphs.Count - 1].Text);
			Assert.Equal(new[] { (0, 3) }, Ranges(paragraphs[paragraphs.Count - 1].Runs));
			Assert.All(paragraphs.Take(paragraphs.Count - 1), p => Assert.Empty(p.Runs));
		}

		[Theory]
		[InlineData(5, 10, 10, 5, 0, 5)]	// ends with the range
		[InlineData(5, 5, 7, 5, 0, 3)]		// begins before the range
		[InlineData(5, 5, 5, 5, 0, 5)]		// is the range
		[InlineData(5, 5, 5, 3, 0, 3)]		// begins with the range, ends after it
		[InlineData(5, 5, 0, 20, 5, 5)]		// inside the range
		[InlineData(5, 5, 2, 5, 3, 2)]		// ends after the range
		[InlineData(0, 20, 5, 5, 0, 5)]		// around the range
		public void ARunIsCutToTheRange(int runStart, int runLength, int start, int length, int expectedStart, int expectedLength)
		{
			var runs = new List<IAttributedTextRun>();
			new AttributedText(new string('a', 20), new List<IAttributedTextRun> { Run(runStart, runLength) })
				.CreateParagraphRun(start, length, runs);

			Assert.Equal(new[] { (expectedStart, expectedLength) }, Ranges(runs));
		}

		[Fact]
		public void ARunAcrossParagraphsStylesEachOfThem()
		{
			var paragraphs = new AttributedText("One\nTwo\nSix", new List<IAttributedTextRun> { Run(1, 9) }).CreateParagraphs();

			Assert.Equal(new[] { (1, 2) }, Ranges(paragraphs[0].Runs));
			Assert.Equal(new[] { (0, 3) }, Ranges(paragraphs[1].Runs));
			Assert.Equal(new[] { (0, 2) }, Ranges(paragraphs[2].Runs));
		}

		[Fact]
		public void OverlappingRunsAcrossParagraphsStyleEachOfThem()
		{
			var runs = new List<IAttributedTextRun> { Run(0, 11), Run(1, 1, TextAttribute.Italic), Run(4, 3, TextAttribute.Italic) };

			var paragraphs = new AttributedText("One\nTwo\nSix", runs).CreateParagraphs();

			Assert.Equal(new[] { (0, 3), (1, 1) }, Ranges(paragraphs[0].Runs));
			Assert.Equal(new[] { (0, 3), (0, 3) }, Ranges(paragraphs[1].Runs));
			Assert.Equal(new[] { (0, 3) }, Ranges(paragraphs[2].Runs));
		}
	}
}
