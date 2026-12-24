// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.AtSpi;

/// <summary>
/// AT-SPI2 counts text in Unicode characters (code points), .NET in UTF-16 units: an emoji is one there and two here.
/// These convert offsets where a call comes in and where an answer or event goes out.
/// </summary>
internal static class AtSpiText
{
	/// <summary>How many characters <paramref name="text"/> has before the UTF-16 index <paramref name="index"/>.</summary>
	public static int ToOffset(string text, int index)
	{
		index = Math.Clamp(index, 0, text.Length);
		var offset = 0;
		for (var i = 0; i < index; i++)
		{
			if (i == 0 || !char.IsSurrogatePair(text[i - 1], text[i]))
				offset++;
		}
		return offset;
	}

	/// <summary>The UTF-16 index of character <paramref name="offset"/>, clamped to the text.</summary>
	public static int ToIndex(string text, int offset)
	{
		var index = 0;
		for (; offset > 0 && index < text.Length; offset--)
			index += index + 1 < text.Length && char.IsSurrogatePair(text[index], text[index + 1]) ? 2 : 1;
		return index;
	}

	/// <summary>An end offset: -1 is the end of the text.</summary>
	public static int ToEndIndex(string text, int offset) => offset < 0 ? text.Length : ToIndex(text, offset);

	/// <summary><c>AtspiTextBoundaryType</c> (<c>GetTextAtOffset</c> and friends).</summary>
	public static MgTextGranularity FromBoundary(uint boundary) => boundary switch
	{
		0 => MgTextGranularity.Character,
		1 or 2 => MgTextGranularity.Word,
		3 or 4 => MgTextGranularity.Sentence,
		_ => MgTextGranularity.Line,
	};

	/// <summary><c>AtspiTextGranularity</c> (<c>GetStringAtOffset</c>).</summary>
	public static MgTextGranularity FromGranularity(uint granularity) => granularity switch
	{
		0 => MgTextGranularity.Character,
		1 => MgTextGranularity.Word,
		2 => MgTextGranularity.Sentence,
		3 => MgTextGranularity.Line,
		_ => MgTextGranularity.Paragraph,
	};
}
