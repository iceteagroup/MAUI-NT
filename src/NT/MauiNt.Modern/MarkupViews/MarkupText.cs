// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Net;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using SD = System.Drawing;

namespace MauiNt.Modern;

/// <summary>What the source of a <see cref="MarkupText"/> is.</summary>
internal enum MarkupTextFormat
{
	Markdown,
	Html,
	PlainText,
}

/// <summary>
/// One formatted text a <see cref="MarkupControl"/> shows: an SDM document (System.Drawing.Markup) with the bitmaps it
/// is drawn into, its links, code blocks and the elements hosted in it. All coordinates are those of the text, in device
/// independent units; the control places it.
/// </summary>
internal sealed class MarkupText
{
	// The document is drawn in bands of this many device pixels, made when they are first visible.
	private const int BandHeight = 256;

	private readonly MarkupControl _owner;
	private readonly Dictionary<int, RenderImage> _bands = new();
	private readonly List<HostedBlock> _hosted = new();
	private SD.Markup.MarkupDocument? _document;
	private MarkupLook? _look;
	private string _source = string.Empty;
	private string? _loaded;
	private bool _growing;
	private double _layoutWidth = double.NaN;
	private bool _shrink;
	private bool _rightToLeft;
	private bool _dirty = true;
	private double _bandScale;
	private string? _text;
	private string? _caretText;
	private IReadOnlyList<LinkArea>? _links;
	private IReadOnlyList<CodeArea>? _code;

	internal MarkupText(MarkupControl owner, MarkupTextFormat format)
	{
		_owner = owner;
		Format = format;
	}

	/// <summary>A link and the rectangles of its text.</summary>
	internal sealed record LinkArea(string Url, string? Title, string Text, IReadOnlyList<Rect> Bounds);

	/// <summary>A code block: its text and the place of its copy button.</summary>
	internal sealed record CodeArea(string Code, Rect Button);

	private sealed class HostedBlock
	{
		internal required SD.Markup.MarkupObject Target { get; init; }

		internal required MarkupBlock Block { get; init; }

		internal View? Element { get; set; }

		internal double Width { get; set; }
	}

	internal MarkupTextFormat Format { get; }

	/// <summary>An object of the control this text belongs to (a message part).</summary>
	internal object? Tag { get; init; }

	internal Size Size { get; private set; }

	internal string Source => _source;

	/// <summary>Sets the source. A Markdown source that only got longer adds to the document instead of starting over.</summary>
	internal bool SetSource(string? source)
	{
		source ??= string.Empty;
		if (source == _source)
		{
			return false;
		}

		_growing = _source.Length > 0 && source.StartsWith(_source, StringComparison.Ordinal);
		_source = source;
		_dirty = true;
		return true;
	}

	// ---------------------------------------------------------------------------------------------------------
	// Layout
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>
	/// Lays the text out in a width; <paramref name="shrink"/> makes it as narrow as its lines when it is only
	/// paragraphs (a message bubble).
	/// </summary>
	internal Size Layout(double width, MarkupLook look, bool shrink = false)
	{
		width = Math.Max(1, width);
		bool changed = Update(look);
		SD.Markup.MarkupDocument document = _document!;
		changed |= MeasureHosted(width);
		if (!changed && !_dirty && width == _layoutWidth && shrink == _shrink)
		{
			return Size;
		}

		_dirty = false;
		_rightToLeft = look.RightToLeft;
		_layoutWidth = width;
		_shrink = shrink;
		SD.SizeF size = document.Layout((float)width);

		// An element inside a list or a quote has less room than the text.
		if (FitHosted())
		{
			size = document.Layout((float)width);
		}

		if (shrink && document.Objects.Count == 0 && IsParagraphs() && Extent() is double extent && extent < width - 1)
		{
			SD.SizeF narrow = document.Layout((float)extent);
			size = narrow.Height <= size.Height + 0.5F ? narrow : document.Layout((float)width);
		}

		Size = new Size(size.Width, Math.Ceiling(size.Height));
		ForgetDrawing();
		_links = null;
		_code = null;
		return Size;
	}

	// Makes, continues or restyles the document. Returns whether it has to be laid out again.
	private bool Update(MarkupLook look)
	{
		bool changed = false;
		if (_document is null || (_source != _loaded && !(_growing && Format == MarkupTextFormat.Markdown)))
		{
			SD.Markup.MarkupStyle style = look.ToStyle(_owner.ResolveImage);
			_document = Format switch
			{
				MarkupTextFormat.Markdown => SD.Markup.MarkupDocument.FromMarkdown(_source, look.Font, style),
				MarkupTextFormat.Html => SD.Markup.MarkupDocument.FromHtml(_source, look.Font, style),
				_ => SD.Markup.MarkupDocument.FromHtml(
					"<div style=\"white-space:pre-wrap;overflow-wrap:break-word;line-height:1.5\">" + WebUtility.HtmlEncode(_source) + "</div>", look.Font, style),
			};
			_owner.OnDocumentReplaced(this);
			changed = true;
		}
		else
		{
			if (_source != _loaded)
			{
				_document.Append(_source.Substring(_loaded!.Length));
				changed = true;
			}

			if (look != _look)
			{
				_document.Restyle(look.Font, look.ToStyle(_owner.ResolveImage));
				changed = true;
			}
		}

		_loaded = _source;
		_look = look;
		if (changed)
		{
			_text = _caretText = null;
			SyncHosted();
		}

		return changed;
	}

	/// <summary>The colors changed without a layout pass (a theme's resources): styles the document in its last width.</summary>
	internal void Restyle(MarkupLook look)
	{
		if (_document is not null && look != _look && !double.IsNaN(_layoutWidth))
		{
			Layout(_layoutWidth, look, _shrink);
		}
	}

	// Text made only of paragraphs can be drawn narrower; tables, code, quotes and rules take the width they are given.
	private bool IsParagraphs()
	{
		if (Format == MarkupTextFormat.PlainText)
		{
			return true;
		}

		if (Format == MarkupTextFormat.Html || _source.Contains('|') || _source.Contains("```") || _source.Contains("~~~"))
		{
			return false;
		}

		foreach (ReadOnlySpan<char> line in _source.AsSpan().EnumerateLines())
		{
			ReadOnlySpan<char> text = line.TrimStart();
			if (text.StartsWith(">") || text.StartsWith("---") || text.StartsWith("***") || text.StartsWith("___") || line.StartsWith("    ") || line.StartsWith("\t"))
			{
				return false;
			}
		}

		return true;
	}

	// How wide the lines are. A paragraph begins on the left or the right by its own direction, so each line counts for itself.
	private double? Extent()
	{
		double widest = 0;
		SD.RectangleF line = default;
		foreach (SD.RectangleF run in _document!.GetTextBounds(0, _document.TextLength))
		{
			float middle = run.Y + (run.Height / 2);
			line = line.Height > 0 && middle > line.Top && middle < line.Bottom ? SD.RectangleF.Union(line, run) : run;
			widest = Math.Max(widest, line.Width);
		}

		return widest > 0 ? Math.Ceiling(widest + 0.5) : null;
	}

	internal void SetImage(string source, SD.Image? image)
	{
		if (_document is not null)
		{
			_document.SetImage(source, image!);
			_dirty = true;
		}
	}

	// ---------------------------------------------------------------------------------------------------------
	// Hosted elements (BlockTemplates)
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>The templates changed: the elements are made again.</summary>
	internal void ResetHosted()
	{
		foreach (HostedBlock hosted in _hosted)
		{
			Remove(hosted);
		}

		_hosted.Clear();
		_loaded = null;
		_document = null;
		_dirty = true;
	}

	private void Remove(HostedBlock hosted)
	{
		if (hosted.Element is not null)
		{
			_owner.Unhost(hosted.Element);
			hosted.Element = null;
		}
	}

	private void SyncHosted()
	{
		if (_document!.Objects.Count == 0 && _hosted.Count == 0)
		{
			return;
		}

		var previous = new List<HostedBlock>(_hosted);
		_hosted.Clear();
		foreach (SD.Markup.MarkupObject target in _document.Objects)
		{
			// The element stays while its block does: the same object of a growing text, or the same block of a new one.
			HostedBlock? same = previous.Find(h => ReferenceEquals(h.Target, target))
				?? previous.Find(h => h.Block.Name == target.Name && h.Block.Info == target.Info && h.Block.Text == target.Text && Equals(h.Block.Data, target.Tag));
			if (same is not null)
			{
				previous.Remove(same);
			}

			HostedBlock hosted = same is not null && ReferenceEquals(same.Target, target) ? same : new HostedBlock
			{
				Target = target,
				Block = same?.Block ?? new MarkupBlock(target.Name) { Data = target.Tag },
				Element = same?.Element,
			};
			hosted.Block.Update(target.Info, target.Text);
			_hosted.Add(hosted);

			// While the block still arrives only its room is there: a template never sees half of its text.
			if (hosted.Element is null && (target.IsComplete || !_growing))
			{
				hosted.Element = _owner.BlockTemplates.Create(hosted.Block);
				if (hosted.Element is not null)
				{
					_owner.Host(hosted.Element);
				}
			}
		}

		foreach (HostedBlock hosted in previous)
		{
			Remove(hosted);
		}
	}

	private bool MeasureHosted(double width)
	{
		bool changed = false;
		foreach (HostedBlock hosted in _hosted)
		{
			if (hosted.Width <= 0 || width != _layoutWidth)
			{
				hosted.Width = width;
			}

			changed |= Measure(hosted);
		}

		return changed;
	}

	private bool FitHosted()
	{
		bool changed = false;
		foreach (HostedBlock hosted in _hosted)
		{
			double room = hosted.Target.Bounds.Width;
			if (hosted.Element is not null && IsStretched(hosted.Element) && room > 0 && Math.Abs(room - hosted.Width) > 0.5)
			{
				hosted.Width = room;
				changed |= Measure(hosted);
			}
		}

		return changed;
	}

	private static bool IsStretched(View element) => element.HorizontalOptions.Alignment == LayoutAlignment.Fill && element.WidthRequest < 0;

	private static bool Measure(HostedBlock hosted)
	{
		SD.SizeF before = hosted.Target.Size;
		if (hosted.Element is null)
		{
			hosted.Target.Size = new SD.SizeF(0, 40);
		}
		else
		{
			Size desired = ((IView)hosted.Element).Measure(hosted.Width, double.PositiveInfinity);
			hosted.Target.Size = new SD.SizeF(IsStretched(hosted.Element) ? 0 : (float)desired.Width, (float)desired.Height);
		}

		return hosted.Target.Size != before;
	}

	internal bool HasHosted => _hosted.Count > 0;

	internal void ArrangeHosted(Point origin)
	{
		foreach (HostedBlock hosted in _hosted)
		{
			if (hosted.Element is not null)
			{
				((IView)hosted.Element).Arrange(ToRect(hosted.Target.Bounds).Offset(origin.X, origin.Y));
			}
		}
	}

	/// <summary>Removes the elements of a text that is no longer shown.</summary>
	internal void Release()
	{
		foreach (HostedBlock hosted in _hosted)
		{
			Remove(hosted);
		}

		_hosted.Clear();
		_bands.Clear();
		_document = null;
		_loaded = null;
		_dirty = true;
	}

	// ---------------------------------------------------------------------------------------------------------
	// Drawing
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>
	/// Draws the part of the text in <paramref name="visible"/> (both in the coordinates of the canvas).
	/// <paramref name="snap"/> moves a point to a whole device pixel.
	/// </summary>
	internal void Render(ICanvas canvas, Point origin, Rect visible, double scale, Func<Point, Point> snap, Color placeholder)
	{
		if (_document is null || Size.Width <= 0 || Size.Height <= 0)
		{
			return;
		}

		if (scale != _bandScale)
		{
			_bands.Clear();
			_bandScale = scale;
		}

		int width = Math.Max(1, (int)Math.Ceiling(Size.Width * scale));
		int height = Math.Max(1, (int)Math.Ceiling(Size.Height * scale));
		int first = Math.Max(0, (int)Math.Floor((visible.Top - origin.Y) * scale / BandHeight));
		int last = Math.Min((height - 1) / BandHeight, (int)Math.Floor((visible.Bottom - origin.Y) * scale / BandHeight));

		// The bitmaps of what is far away are made again when it is back.
		if (_bands.Count > last - first + 5)
		{
			foreach (int band in _bands.Keys.Where(b => b < first - 2 || b > last + 2).ToArray())
			{
				_bands.Remove(band);
			}
		}

		Point at = snap(origin);
		for (int band = first; band <= last; band++)
		{
			int top = band * BandHeight;
			int rows = Math.Min(BandHeight, height - top);
			if (!_bands.TryGetValue(band, out RenderImage? bitmap))
			{
				_bands[band] = bitmap = Draw(width, top, rows, scale);
			}

			// On whole device pixels, so that the text stays sharp.
			canvas.DrawImage(new MgGraphicsImage(bitmap), (float)at.X, (float)(at.Y + (top / scale)), (float)(width / scale), (float)(rows / scale));
		}

		foreach (HostedBlock hosted in _hosted)
		{
			if (hosted.Element is null)
			{
				ModernPaint.Stroke(canvas, placeholder, ToRect(hosted.Target.Bounds).Offset(origin.X, origin.Y), 6);
			}
		}
	}

	private RenderImage Draw(int width, int top, int rows, double scale)
	{
		using var bitmap = new SD.Bitmap(width, rows, SD.Imaging.PixelFormat.Format32bppPArgb);
		using (SD.Graphics graphics = SD.Graphics.FromImage(bitmap))
		{
			graphics.TextRenderingHint = SD.Text.TextRenderingHint.AntiAlias;
			graphics.TranslateTransform(0, -top);
			graphics.ScaleTransform((float)scale, (float)scale);
			_document!.Draw(graphics, SD.PointF.Empty);
		}

		return MarkupImages.ToImage(bitmap);
	}

	private void ForgetDrawing() => _bands.Clear();

	// ---------------------------------------------------------------------------------------------------------
	// Text, selection, links and code
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>The shown text, without the markup.</summary>
	internal string Text => _document is null ? string.Empty : _text ??= _document.GetText();

	/// <summary>
	/// The text by position: <see cref="Text"/> leaves the controls out and has the whole text of an image, and here each
	/// is one character, as in the selection.
	/// </summary>
	internal string CaretText
	{
		get
		{
			if (_caretText is null)
			{
				_caretText = Text;
				if (_document is not null && (_document.Objects.Count > 0 || _caretText.Length != Length))
				{
					var text = new char[Length];
					for (int i = 0; i < text.Length; i++)
					{
						text[i] = _document.GetText(i, 1) is [char c] ? c : '\uFFFC';
					}

					_caretText = new string(text);
				}
			}

			return _caretText;
		}
	}

	internal int Length => _document?.TextLength ?? 0;

	internal int SelectionStart => _document?.SelectionStart ?? 0;

	internal int SelectionLength => _document?.SelectionLength ?? 0;

	internal string GetText(int start, int length) => _document is null ? string.Empty : _document.GetText(start, length);

	internal int PositionAt(Point point) => _document is null ? 0 : _document.GetPositionAt(new SD.PointF((float)point.X, (float)point.Y));

	internal (int Start, int Length) WordAt(int position)
	{
		if (_document is null)
		{
			return (0, 0);
		}

		_document.GetWordAt(Math.Clamp(position, 0, Length), out int start, out int length);
		return (start, length);
	}

	internal Rect[] BoundsOf(int start, int length) => _document is null ? Array.Empty<Rect>() : Array.ConvertAll(_document.GetTextBounds(start, length), ToRect);

	internal void Select(int start, int length)
	{
		if (_document is null)
		{
			return;
		}

		int oldStart = _document.SelectionStart, oldEnd = oldStart + _document.SelectionLength;
		start = Math.Clamp(start, 0, Length);
		length = Math.Clamp(length, 0, Length - start);
		if (start == oldStart && length == oldEnd - oldStart)
		{
			return;
		}

		_document.Select(start, length);
		int end = start + length;

		// Only the bands with a line whose selection changed are drawn again.
		if (oldStart == oldEnd)
		{
			Forget(start, end);
		}
		else if (length == 0)
		{
			Forget(oldStart, oldEnd);
		}
		else
		{
			Forget(Math.Min(start, oldStart), Math.Max(start, oldStart));
			Forget(Math.Min(end, oldEnd), Math.Max(end, oldEnd));
		}
	}

	private void Forget(int start, int end)
	{
		if (end <= start || _bands.Count == 0)
		{
			return;
		}

		Rect changed = default;
		foreach (Rect line in BoundsOf(start, end - start))
		{
			changed = Union(changed, line);
		}

		if (changed.IsEmpty)
		{
			return;
		}

		int first = (int)Math.Floor((changed.Top - 2) * _bandScale / BandHeight), last = (int)Math.Floor((changed.Bottom + 2) * _bandScale / BandHeight);
		for (int band = first; band <= last; band++)
		{
			_bands.Remove(band);
		}
	}

	internal IReadOnlyList<LinkArea> Links
	{
		get
		{
			if (_links is null)
			{
				var links = new List<LinkArea>();
				if (_document is not null)
				{
					foreach (SD.Markup.MarkupLink link in _document.Links)
					{
						links.Add(new LinkArea(link.Url, link.Title, _document.GetText(link.Start, link.Length), BoundsOf(link.Start, link.Length)));
					}
				}

				_links = links;
			}

			return _links;
		}
	}

	/// <summary>The code blocks of Markdown.</summary>
	internal IReadOnlyList<CodeArea> CodeBlocks
	{
		get
		{
			if (_code is null)
			{
				var areas = new List<CodeArea>();
				if (Format == MarkupTextFormat.Markdown && _document is not null)
				{
					string text = CaretText;
					int from = 0;
					foreach ((string name, string code) in MarkdownFences.Read(_source))
					{
						if (code.Length == 0 || (name.Length > 0 && _look!.ObjectNames.Split('\n').Contains(name, StringComparer.OrdinalIgnoreCase)))
						{
							continue;
						}

						int at = text.IndexOf(code, from, StringComparison.Ordinal);
						if (at < 0)
						{
							continue;
						}

						from = at + code.Length;
						Rect line = BoundsOf(at, Math.Max(1, code.AsSpan().IndexOf('\n') is int end and > 0 ? end : code.Length)).FirstOrDefault();
						if (!line.IsEmpty)
						{
							areas.Add(new CodeArea(code, new Rect(_rightToLeft ? 5 : Size.Width - MarkupControl.CopyButtonSize - 5, line.Top - 6, MarkupControl.CopyButtonSize, MarkupControl.CopyButtonSize)));
						}
					}
				}

				_code = areas;
			}

			return _code;
		}
	}

	private static Rect ToRect(SD.RectangleF r) => new(r.X, r.Y, Math.Max(0, r.Width), Math.Max(0, r.Height));

	/// <summary>The rectangle around two, of which one can be empty.</summary>
	internal static Rect Union(Rect a, Rect b) => a.IsEmpty ? b : b.IsEmpty ? a : a.Union(b);
}

/// <summary>Reads the fenced code blocks of a Markdown text, for their copy buttons.</summary>
internal static class MarkdownFences
{
	internal static IEnumerable<(string Name, string Code)> Read(string source)
	{
		if (!source.Contains("```", StringComparison.Ordinal) && !source.Contains("~~~", StringComparison.Ordinal))
		{
			yield break;
		}

		string[] lines = source.ReplaceLineEndings("\n").Split('\n');
		for (int i = 0; i < lines.Length; i++)
		{
			if (Opening(lines[i]) is not { } fence)
			{
				continue;
			}

			var code = new List<string>();
			for (i++; i < lines.Length && !IsClosing(lines[i], fence); i++)
			{
				// The fence's own indentation, and that of the list or quote around it, is not part of the code.
				string line = lines[i];
				int cut = 0;
				while (cut < fence.Indent && cut < line.Length && line[cut] is ' ' or '>')
				{
					cut++;
				}

				code.Add(line.Substring(cut));
			}

			yield return (fence.Name, string.Join('\n', code).TrimEnd('\n'));
		}
	}

	private readonly record struct Fence(char Mark, int Count, int Indent, string Name);

	private static Fence? Opening(string line)
	{
		int indent = 0;
		while (indent < line.Length && line[indent] is ' ' or '>')
		{
			indent++;
		}

		// A fence can start on the line of its list item.
		if (indent + 1 < line.Length && line[indent] is '-' or '*' or '+' && line[indent + 1] == ' ')
		{
			indent += 2;
			while (indent < line.Length && line[indent] == ' ')
			{
				indent++;
			}
		}

		if (indent >= line.Length || line[indent] is not ('`' or '~'))
		{
			return null;
		}

		char mark = line[indent];
		int count = 0;
		while (indent + count < line.Length && line[indent + count] == mark)
		{
			count++;
		}

		string info = line.Substring(indent + count).Trim();
		return count < 3 || (mark == '`' && info.Contains('`')) ? null : new Fence(mark, count, indent, info.Split(' ', 2)[0]);
	}

	private static bool IsClosing(string line, Fence fence)
	{
		string text = line.TrimStart(' ', '>').TrimEnd();
		return text.Length >= fence.Count && text.All(c => c == fence.Mark);
	}
}
