using System.Collections.Generic;
using Microsoft.Maui.Graphics.Text;
using Xunit;

namespace Microsoft.Maui.Graphics.Tests;

// The marker of a list doesn't take its text out of the list (dotnet/maui#42401)
public class ListMarkerTests
{
	static Microsoft.Maui.Graphics.Text.ITextAttributes Of(Dictionary<TextAttribute, string> values) => new TextAttributes(values);

	[Theory]
	[InlineData(MarkerType.ClosedCircle)]
	[InlineData(MarkerType.OpenCircle)]
	[InlineData(MarkerType.Hyphen)]
	public void MarkerKeepsTheList(MarkerType marker)
	{
		var values = new Dictionary<TextAttribute, string>();
		values.SetUnorderedList(true);

		values.SetMarker(marker);

		Assert.True(Of(values).GetUnorderedList());
		Assert.Equal(marker, Of(values).GetMarker());
	}

	[Theory]
	[InlineData(MarkerType.ClosedCircle)]
	[InlineData(MarkerType.OpenCircle)]
	[InlineData(MarkerType.Hyphen)]
	public void MarkerAndListSurviveXml(MarkerType marker)
	{
		var values = new TextAttributes();
		values.SetUnorderedList(true);
		values.SetMarker(marker);
		var text = new AttributedText("Item", new List<IAttributedTextRun> { new AttributedTextRun(0, 4, values) });

		var read = new XmlAttributedTextReader().Read(new XmlAttributedTextWriter().Write(text));

		var attributes = Assert.Single(read.Runs).Attributes;
		Assert.True(attributes.GetUnorderedList());
		Assert.Equal(marker, attributes.GetMarker());
	}

	// Written by versions that kept the marker's name in the list's own attribute
	[Fact]
	public void ReadsAMarkerInTheListAttribute()
	{
		var values = new Dictionary<TextAttribute, string> { [TextAttribute.UnorderedList] = "Hyphen" };
		Assert.True(Of(values).GetUnorderedList());
		Assert.Equal(MarkerType.Hyphen, Of(values).GetMarker());

		values.SetMarker(MarkerType.OpenCircle);
		Assert.True(Of(values).GetUnorderedList());
		Assert.Equal(MarkerType.OpenCircle, Of(values).GetMarker());
	}

	[Fact]
	public void MarkerAloneIsNoList()
	{
		var values = new Dictionary<TextAttribute, string>();

		values.SetMarker(MarkerType.Hyphen);

		Assert.False(Of(values).GetUnorderedList());
		Assert.Equal(MarkerType.Hyphen, Of(values).GetMarker());
	}
}
