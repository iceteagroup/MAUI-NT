using System.Collections.Generic;
using System.Linq;
using Microsoft.Maui.Graphics.Text;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42406
	public class AttributedTextRunOverlapTests
	{
		static AttributedTextRun Run(int start, int length, TextAttribute attribute) =>
			new AttributedTextRun(start, length, new TextAttributes { [attribute] = "True" });

		static string Describe(IEnumerable<IAttributedTextRun> runs) =>
			string.Join(" ", runs.Select(r => $"{r.Start}+{r.Length}:{(r.Attributes.GetBold() ? "b" : "")}{(r.Attributes.GetItalic() ? "i" : "")}"));

		[Theory]
		[InlineData(0, 5, 3, 6, "0+3:b 3+2:bi 5+4:i")] // the second one starts inside the first
		[InlineData(3, 6, 0, 5, "0+3:i 3+2:bi 5+4:b")]
		[InlineData(0, 3, 1, 8, "0+1:b 1+2:bi 3+6:i")]
		[InlineData(0, 9, 3, 2, "0+3:b 3+2:bi 5+4:b")] // one is inside the other
		[InlineData(3, 2, 0, 9, "0+3:i 3+2:bi 5+4:i")]
		[InlineData(0, 5, 0, 9, "0+5:bi 5+4:i")] // the same start
		[InlineData(0, 9, 4, 5, "0+4:b 4+5:bi")] // the same end
		public void EachPartKeepsItsStyles(int boldStart, int boldLength, int italicStart, int italicLength, string expected)
		{
			var bold = Run(boldStart, boldLength, TextAttribute.Bold);
			var italic = Run(italicStart, italicLength, TextAttribute.Italic);

			Assert.Equal(expected, Describe(bold.CalculatedIntersections(italic)));

			var runs = new List<IAttributedTextRun> { bold, italic };
			runs.Optimize(9);
			Assert.Equal(expected, Describe(runs));
		}
	}
}
