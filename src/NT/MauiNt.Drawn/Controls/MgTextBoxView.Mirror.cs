// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

/// <summary>
/// The state of a text field as a page's invisible text field mirrors it (MAUI NT's page backends on a phone or tablet,
/// NativeUI.TextSelection): the text area in root coordinates (where the unscrolled text starts, to the content's right
/// and bottom edges), the text, the selection, the font, the line height and the scroll offsets.
/// </summary>
public readonly record struct MgTextMirrorState(
	Rect Area,
	string Text,
	int SelectionStart,
	int SelectionEnd,
	bool Backward,
	bool Multiline,
	bool ReadOnly,
	bool RightToLeft,
	string FontFamily,
	double FontSize,
	double LineHeight,
	double ScrollX,
	double ScrollY);

public partial class MgTextBoxView
{
	/// <summary>The field as a page's text field mirrors it; null for a password field or one not in a root.</summary>
	public MgTextMirrorState? TextMirrorState
	{
		get
		{
			if (_isPassword || Root is null || Width <= 0 || Height <= 0)
				return null;
			var content = ContentRect;
			var layout = CurrentLayout;
			var first = layout.CaretBounds(0, (float)content.Width);
			var left = Math.Min(content.Left + first.X, content.Right);
			var top = Math.Min(TextTop(layout) + (_isMultiline ? _scrollY : 0) + first.Y, content.Bottom);
			var topLeft = ToRoot(new Point(left, top));
			var bottomRight = ToRoot(new Point(content.Right, content.Bottom));
			var style = Style.ForAccessibility();
			return new MgTextMirrorState(
				new Rect(topLeft.X, topLeft.Y, Math.Max(0, bottomRight.X - topLeft.X), Math.Max(0, bottomRight.Y - topLeft.Y)),
				_text,
				SelectionStart,
				SelectionEnd,
				_caret < _anchor,
				_isMultiline,
				_isReadOnly,
				IsRightToLeft,
				string.IsNullOrEmpty(style.FontFamily) ? MgTheme.Current.FontFamily : style.FontFamily,
				style.FontSize,
				first.Height,
				_scrollX,
				_isMultiline ? _scrollY : 0);
		}
	}

	/// <summary>
	/// An edit of the page's text field, as the user's: the text from <paramref name="start"/> to
	/// <paramref name="end"/> becomes <paramref name="text"/> (a new line is the Enter key: Completed in a single-line field).
	/// </summary>
	public void ApplyMirrorEdit(int start, int end, string text)
	{
		if (_isReadOnly)
			return;
		_composition = "";
		start = Math.Clamp(start, 0, _text.Length);
		end = Math.Clamp(end, start, _text.Length);
		Select(start, end);
		if (text is "\n" or "\r\n")
		{
			if (_isMultiline)
				InsertText("\n");
			else
			{
				if (end > start)
					Replace(start, end, "", coalesce: false);
				Completed?.Invoke(this, EventArgs.Empty);
			}
			return;
		}
		if (text.Length == 0)
		{
			if (end > start)
				Replace(start, end, "", coalesce: false);
			return;
		}
		if (!_isMultiline)
			text = text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
		InsertText(text);
	}

	/// <summary>A selection made in the page's text field (a tap, a long press, the handles).</summary>
	public void ApplyMirrorSelection(int anchor, int caret) => Select(anchor, caret);

	/// <summary>The page's text field was scrolled (logical units): the field scrolls with it.</summary>
	public void ApplyMirrorScroll(double x, double y)
	{
		var content = ContentRect;
		var layout = CurrentLayout;
		if (_isMultiline)
		{
			var scroll = Math.Clamp(y, 0, Math.Max(0, layout.Size.Height - content.Height));
			if (scroll == _scrollY)
				return;
			_scrollY = scroll;
		}
		else
		{
			var scroll = Math.Clamp(x, 0, Math.Max(0, layout.Size.Width - content.Width + 1));
			if (scroll == _scrollX)
				return;
			_scrollX = scroll;
		}
		Invalidate();
	}
}
