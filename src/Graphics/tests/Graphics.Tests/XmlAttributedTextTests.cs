using System.Collections.Generic;
using Microsoft.Maui.Graphics.Text;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests
{
	// dotnet/maui#42284 and dotnet/maui#42294
	public class XmlAttributedTextTests
	{
		static string Write(string text, int start, int length, TextAttribute attribute)
		{
			var run = new AttributedTextRun(start, length, new TextAttributes { [attribute] = "True" });
			return new XmlAttributedTextWriter().Write(new AttributedText(text, new List<IAttributedTextRun> { run }));
		}

		[Fact]
		public void ReadingAnotherTextKeepsTheResultsBefore()
		{
			var reader = new XmlAttributedTextReader();

			var first = reader.Read(Write("First", 0, 5, TextAttribute.Italic));
			var second = reader.Read(Write("Second", 2, 3, TextAttribute.Bold));
			reader.Read("<AttributedText><Content>Third</Content></AttributedText>");

			var firstRun = Assert.Single(first.Runs);
			Assert.Equal((0, 5), (firstRun.Start, firstRun.Length));
			Assert.True(firstRun.Attributes.GetBoolAttribute(TextAttribute.Italic));
			var secondRun = Assert.Single(second.Runs);
			Assert.Equal((2, 3), (secondRun.Start, secondRun.Length));
			Assert.True(secondRun.Attributes.GetBoolAttribute(TextAttribute.Bold));
		}

		[Theory]
		[InlineData("One\r\nTwo", 5)]
		[InlineData("One\rTwo", 4)]
		[InlineData("One\nTwo", 4)]
		[InlineData("One]]>Two", 6)]
		public void ATextIsReadAsItWasWritten(string text, int start)
		{
			var read = new XmlAttributedTextReader().Read(Write(text, start, 3, TextAttribute.Bold));

			Assert.Equal(text, read.Text);
			var run = Assert.Single(read.Runs);
			Assert.Equal((start, 3), (run.Start, run.Length));
		}
	}
}
