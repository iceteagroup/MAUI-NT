using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Maui.Graphics.Text;

namespace Microsoft.Maui.Graphics.Text
{
	public static class AttributedTextExtensions
	{
		public static IAttributedText Optimize(this IAttributedText attributedText)
		{
			if (attributedText?.Text == null)
				return null;

			if (attributedText is AbstractAttributedText abstractAttributedText && abstractAttributedText.Optimal)
				return attributedText;

			var start = 0;
			var attributeIndex = 0;
			var text = attributedText.Text;
			var length = text.Length;
			var runs = new List<IAttributedTextRun>();
			attributedText.CreateParagraphRun(start, length, runs, attributeIndex);
			return new AttributedText(text, runs, true);
		}

		internal static List<IAttributedTextRun> OptimizeRuns(this IAttributedText attributedText)
		{
			if (attributedText?.Text == null)
				return null;

			if (attributedText is AbstractAttributedText abstractAttributedText && abstractAttributedText.Optimal)
			{
				if (attributedText.Runs == null)
					return null;

				if (attributedText.Runs is List<IAttributedTextRun> list)
					return list;

				return attributedText.Runs.ToList();
			}

			var start = 0;
			var attributeIndex = 0;
			var text = attributedText.Text;
			var length = text.Length;
			var runs = new List<IAttributedTextRun>();
			attributedText.CreateParagraphRun(start, length, runs, attributeIndex);
			return runs;
		}

		public static IReadOnlyList<IAttributedText> CreateParagraphs(this IAttributedText attributedText)
		{
			if (attributedText?.Text == null)
				return null;

			List<IAttributedText> paragraphs = new List<IAttributedText>();

			int start = 0;
			int attributeIndex = 0;

			var text = attributedText.Text;

			using (var sr = new StringReader(text))
			{
				string line;
				while ((line = sr.ReadLine()) != null)
				{
					var length = line.Length;

					var runs = new List<IAttributedTextRun>();
					attributeIndex = attributedText.CreateParagraphRun(start, length, runs, attributeIndex);

					var paragraph = new AttributedText(line, runs);
					paragraphs.Add(paragraph);

					// StringReader.ReadLine leaves out the line ending: \n, \r or \r\n
					start += length;
					start += start + 1 < text.Length && text[start] == '\r' && text[start + 1] == '\n' ? 2 : 1;
				}
			}

			return paragraphs;
		}

		public static int CreateParagraphRun(
			this IAttributedText text,
			int start,
			int length,
			IList<IAttributedTextRun> runs,
			int startIndexForSearch = 0)
		{
			// If the text doesn't have any runs, then we can simply return
			if (text.Runs == null || text.Runs.Count == 0)
				return 0;

			// If we've already reached the end of the runs, we can simply return
			if (!(startIndexForSearch < text.Runs.Count))
				return startIndexForSearch;

			var end = start + length;
			var index = startIndexForSearch;
			var nextIndex = -1;

			for (; index < text.Runs.Count; index++)
			{
				var run = text.Runs[index];

				// The runs are ordered by their start, so the others are after the range as well
				if (run.Start >= end)
					break;

				var runEnd = run.GetEnd();

				if (run.Intersects(start, length))
				{
					var runStart = Math.Max(run.Start, start);
					runs.Add(new AttributedTextRun(runStart - start, Math.Min(runEnd, end) - runStart, run.Attributes));
				}

				// The first run that goes on after the range also applies to the next one
				if (nextIndex < 0 && runEnd > end)
					nextIndex = index;
			}

			return nextIndex < 0 ? index : nextIndex;
		}

		public static IList<AttributedTextBlock> CreateBlocks(this IAttributedText text)
		{
			if (text?.Text == null)
				return null;

			var blocks = new List<AttributedTextBlock>();

			var start = 0;
			var end = text.Text.Length;

			if (text.Runs?.Count > 0)
			{
				foreach (var run in text.Runs)
				{
					if (start < run.Start)
					{
						var noAttrLength = run.Start - start;
						var noAttrValue = text.Text.Substring(start, noAttrLength);
						blocks.Add(new AttributedTextBlock(noAttrValue, null));
						start = run.Start;
					}

					var length = run.Length;
					if (length > 0)
					{
						var value = text.Text.Substring(start, length);
						blocks.Add(new AttributedTextBlock(value, run.Attributes));
						start = run.GetEnd();
					}
#if DEBUG
					else
						System.Diagnostics.Debug.WriteLine("Length should not be less then 0");
#endif
				}
			}

			if (start < end)
			{
				var value = text.Text.Substring(start);
				blocks.Add(new AttributedTextBlock(value, null));
			}

			return blocks;
		}
	}
}
