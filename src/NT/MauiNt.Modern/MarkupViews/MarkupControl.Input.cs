// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Modern;

// The parts of the content that can be clicked (links, copy buttons, tools), the keyboard focus on them, and the
// selection of text with the mouse, the keyboard and a long press.
public abstract partial class MarkupControl
{
	internal sealed class Part
	{
		public required object Key { get; init; }

		/// <summary>The bounds in the content.</summary>
		public Rect Bounds { get; init; }

		public required Action Activate { get; init; }

		public bool Enabled { get; init; } = true;

		public bool Focusable { get; init; } = true;

		public string? ToolTip { get; init; }
	}

	private protected readonly record struct TextPart(MarkupText Text, string Kind, int Index, int Line);

	readonly List<Part> _parts = [];
	object? _hotKey;
	object? _pressedKey;
	bool _focusCue;
	bool _pointerPress;
	Point? _pointer;
	(MarkupText Text, int Index)? _copied;
	IDispatcherTimer? _copiedTimer;
	IDispatcherTimer? _tipTimer;
	IDispatcherTimer? _longPress;
	MgToolTip? _tip;

	internal IReadOnlyList<Part> Parts => _parts;

	private protected object? FocusKey { get; private set; }

	private protected void AddPart(object key, Rect bounds, Action activate, bool enabled = true, bool focusable = true, string? toolTip = null) =>
		_parts.Add(new Part { Key = key, Bounds = bounds, Activate = activate, Enabled = enabled, Focusable = focusable && enabled, ToolTip = toolTip });

	internal Part? FindPart(object? key) => key is null ? null : _parts.Find(p => p.Key.Equals(key));

	Part? PartAt(Point point)
	{
		EnsureLayout();
		return _parts.FindLast(p => p.Bounds.Contains(point));
	}

	private protected bool IsHot(object key) => key.Equals(_hotKey) && IsEnabled && FindPart(key) is { Enabled: true };

	private protected bool IsPressedPart(object key) => key.Equals(_pressedKey) && key.Equals(_hotKey);

	/// <summary>Whether the part shows that it has the keyboard.</summary>
	private protected bool IsFocusedPart(object key) => key.Equals(FocusKey) && HasKeyboard && IsEnabled && _focusCue;

	private protected bool HasKeyboard => Node?.IsFocused == true;

	void ForgetLostParts()
	{
		if (FindPart(_hotKey) is null)
			_hotKey = null;
		if (FindPart(_pressedKey) is null)
			_pressedKey = null;
		if (FindPart(FocusKey) is not { Focusable: true })
			FocusKey = null;
	}

	/// <summary>Adds the links and copy buttons of a text to the parts of the control.</summary>
	private protected void AddTextParts(MarkupText text, Point origin)
	{
		for (var i = 0; i < text.Links.Count; i++)
		{
			var link = text.Links[i];
			for (var line = 0; line < link.Bounds.Count; line++)
			{
				AddPart(new TextPart(text, "link", i, line), link.Bounds[line].Offset(origin.X, origin.Y), () => OnLinkClick(new MarkupLinkEventArgs(link.Url, link.Title, link.Text)),
					focusable: line == 0, toolTip: string.IsNullOrEmpty(link.Title) ? null : link.Title);
			}
		}
		if (!HasCopyButtons)
			return;
		for (var i = 0; i < text.CodeBlocks.Count; i++)
		{
			var index = i;
			var code = text.CodeBlocks[i];
			AddPart(new TextPart(text, "copy", i, 0), code.Button.Offset(origin.X, origin.Y), () =>
			{
				CopyText(code.Code);
				ShowCopied(text, index);
			}, toolTip: ModernText.CopyCode);
		}
	}

	// The button shows a check mark for a moment.
	void ShowCopied(MarkupText text, int index)
	{
		_copied = (text, index);
		Restart(ref _copiedTimer, 1500, () =>
		{
			_copied = null;
			Repaint();
		});
		Repaint();
	}

	void Restart(ref IDispatcherTimer? timer, int milliseconds, Action action, bool repeats = false)
	{
		if (timer is null)
		{
			timer = Dispatcher.CreateTimer();
			timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
			timer.IsRepeating = repeats;
			timer.Tick += (_, _) => action();
		}
		timer.Stop();
		timer.Start();
	}

	// Pointer. The canvas is as large as the content: its coordinates are those of the content.

	internal void OnPointerPressed(MgPointerEventArgs e)
	{
		HideTip();
		_pointerPress = true;
		_focusCue = false;
		_pointer = e.Device == MgPointerDevice.Mouse ? e.Position : null;
		if (!IsEnabled)
			return;
		if (e.Buttons == MgPointerButtons.Secondary)
			return;
		var touch = e.Device != MgPointerDevice.Mouse;
		if (PartAt(e.Position) is { Enabled: true } part)
		{
			_pressedKey = part.Key;
			_hotKey = part.Key;
			if (part.Focusable)
				FocusKey = part.Key;
			Repaint();
		}
		else if (!touch)
			StartSelection(e);
		if (touch)
		{
			_pressPoint = e.Position;
			Restart(ref _longPress, (int)MgContextFlyouts.LongPressDelay.TotalMilliseconds, OnLongPress);
		}
	}

	Point _pressPoint;
	bool _longPressed;

	void OnLongPress()
	{
		_longPressed = true;
		_pressedKey = null;
		Repaint();
		ShowMenu(_pressPoint);
	}

	internal void OnPointerMoved(MgPointerEventArgs e)
	{
		if (e.Device == MgPointerDevice.Mouse)
			_pointer = e.Position;
		else if (Math.Abs(e.Position.X - _pressPoint.X) + Math.Abs(e.Position.Y - _pressPoint.Y) > 10)
			_longPress?.Stop();
		if (_dragging)
		{
			DragTo(e.Position);
			return;
		}
		var part = e.Device == MgPointerDevice.Mouse || _pressedKey is not null ? PartAt(e.Position) : null;
		SetHot(part is { Enabled: true } ? part : null);
		if (_pressedKey is null && Node is { } node)
		{
			node.Cursor = _hotKey is not null && IsEnabled ? MgCursor.Hand
				: IsTextSelectionEnabled && IsEnabled && TextAt(e.Position, false) is not null ? MgCursor.IBeam : MgCursor.Default;
		}
		if (e.Device == MgPointerDevice.Mouse)
			OnPointerOver(e.Position);
	}

	void SetHot(Part? part)
	{
		if (Equals(part?.Key, _hotKey))
			return;
		_hotKey = part?.Key;
		HideTip();
		if (part?.ToolTip is not null && _pressedKey is null)
			Restart(ref _tipTimer, 600, ShowTip);
		Repaint();
	}

	void ShowTip()
	{
		if (FindPart(_hotKey)?.ToolTip is not { } text || _pointer is not { } point || Node is not { Root: { } root } node)
			return;
		HideTip();
		_tip = new MgToolTip(text, node.ToRoot(point));
		root.ShowOverlay(_tip);
	}

	void HideTip()
	{
		_tipTimer?.Stop();
		if (_tip is not null)
			_tip.Root?.HideOverlay(_tip);
		_tip = null;
	}

	/// <summary>The mouse is at a point of the content, a finger tapped there, or the mouse left.</summary>
	private protected virtual void OnPointerOver(Point? point)
	{
	}

	internal void OnPointerReleased(MgPointerEventArgs e)
	{
		_pointerPress = false;
		_longPress?.Stop();
		if (_longPressed)
		{
			_longPressed = false;
			return;
		}
		if (e.Buttons == MgPointerButtons.Secondary)
		{
			if (IsEnabled)
				ShowMenu(e.Position);
			return;
		}
		if (_dragging)
		{
			EndDrag();
			return;
		}
		if (e.Device != MgPointerDevice.Mouse)
			OnPointerOver(e.Position);
		var pressed = _pressedKey;
		_pressedKey = null;
		if (pressed is null)
		{
			// A tap beside the parts takes the selection of a long press away.
			if (e.Device != MgPointerDevice.Mouse)
				ClearSelection();
			return;
		}
		if (e.Device != MgPointerDevice.Mouse)
			_hotKey = null;
		Repaint();
		if (PartAt(e.Position) is { Enabled: true } part && part.Key.Equals(pressed) && IsEnabled)
			part.Activate();
	}

	internal void OnPointerCanceled()
	{
		_pointerPress = false;
		_longPressed = false;
		_longPress?.Stop();
		EndDrag();
		if (_pressedKey is null)
			return;
		_pressedKey = null;
		_hotKey = null;
		Repaint();
	}

	internal void OnPointerExited()
	{
		// A finger that is lifted leaves too: what its tap shows stays.
		var mouse = _pointer is not null;
		_pointer = null;
		SetHot(null);
		HideTip();
		if (mouse)
			OnPointerOver(null);
	}

	// Keyboard.

	internal void OnCanvasFocusChanged(bool focused)
	{
		if (focused)
		{
			EnsureLayout();
			if (!_pointerPress)
				_focusCue = true;
			if (FindPart(FocusKey) is not { Focusable: true } && _parts.Find(p => p.Focusable) is { } first && _focusCue)
				SetFocusPart(first);
		}
		Repaint();
	}

	void SetFocusPart(Part part)
	{
		FocusKey = part.Key;
		_focusCue = true;
		Repaint();
		EnsureVisible(part.Bounds);
	}

	internal void OnCanvasKeyDown(MgKeyEventArgs e)
	{
		if (e.Handled || !IsEnabled)
			return;
		EnsureLayout();
		e.Handled = OnPartsKeyDown(e);
	}

	bool OnPartsKeyDown(MgKeyEventArgs e)
	{
		if (e.Command && !e.Modifiers.HasFlag(MgKeyModifiers.Alt))
		{
			switch (e.Key.ToLowerInvariant())
			{
				case "c" or "insert" when SelectedText.Length > 0:
					Copy();
					return true;
				case "a" when IsTextSelectionEnabled:
					SelectAll();
					return true;
			}
		}
		if (e.Shift && _anchorText is not null && e.Key is "ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown" or "Home" or "End" && _anchorText is not null)
		{
			MoveCaret(e.Key, e.WordModifier, e.Command);
			return true;
		}
		if (e.Key == "ContextMenu" || (e.Key == "F10" && e.Shift))
			return ShowMenu(null);
		if (e.Key == "Escape" && SelectedText.Length > 0)
		{
			ClearSelection();
			return true;
		}
		if ((e.Modifiers & ~MgKeyModifiers.Shift) != 0)
			return false;
		switch (e.Key)
		{
			case "Tab":
				return MoveFocus(e.Shift ? -1 : 1);
			case "Enter" or " " when FindPart(FocusKey) is { Enabled: true } part:
				_focusCue = true;
				part.Activate();
				return true;
		}
		if (e.Shift || MaxScroll <= 0)
			return false;
		var to = e.Key switch
		{
			"ArrowUp" => ScrollValue - 40,
			"ArrowDown" => ScrollValue + 40,
			"PageUp" => ScrollValue - (Viewport * 0.9),
			"PageDown" => ScrollValue + (Viewport * 0.9),
			"Home" => 0,
			"End" => MaxScroll,
			_ => double.NaN,
		};
		if (double.IsNaN(to))
			return false;
		var before = ScrollValue;
		SetScroll(to);
		return ScrollValue != before;
	}

	// Tab goes through the parts before it leaves the control.
	bool MoveFocus(int direction)
	{
		var parts = _parts.FindAll(p => p.Focusable);
		var index = parts.FindIndex(p => p.Key.Equals(FocusKey));
		if (index >= 0 && !_focusCue)
		{
			// The first Tab after a click shows where the keyboard is.
			SetFocusPart(parts[index]);
			return true;
		}
		var next = index < 0 ? (direction > 0 ? 0 : -1) : index + direction;
		if (next < 0 || next >= parts.Count)
			return false;
		SetFocusPart(parts[next]);
		return true;
	}

	// Selection. It goes from a position in one text (the anchor) to one in the same or another (the caret), over all
	// the texts between them.

	readonly List<MarkupText> _selection = [];
	MarkupText? _anchorText;
	MarkupText? _caretText;
	bool _dragging;
	(int Start, int End) _dragWord;
	double _dragX;
	double _dragViewY;
	bool _dragByWord;
	int _anchor;
	int _caret;
	IDispatcherTimer? _dragTimer;

	/// <summary>Whether a press beside the texts selects in the nearest one.</summary>
	internal virtual bool SelectsNearestText => true;

	/// <summary>The text at a point of the content (<paramref name="nearest"/>: or the nearest one above or below).</summary>
	(MarkupText Text, Point Origin)? TextAt(Point point, bool nearest)
	{
		(MarkupText, Point)? best = null;
		var distance = double.PositiveInfinity;
		foreach (var (text, origin) in Texts)
		{
			var bounds = new Rect(origin, text.Size);
			if (bounds.Contains(point))
				return (text, origin);
			var away = Math.Max(0, Math.Max(bounds.Top - point.Y, point.Y - bounds.Bottom));
			if (nearest && away < distance)
			{
				distance = away;
				best = (text, origin);
			}
		}
		return best;
	}

	internal void SelectIn(MarkupText text, int start, int length) => SelectBetween(text, start, text, start + length);

	void SelectBetween(MarkupText anchorText, int anchor, MarkupText caretText, int caret)
	{
		// The text the selection began in can have been removed since.
		if (!ReferenceEquals(anchorText, caretText) && !Texts.Any(t => ReferenceEquals(t.Text, anchorText)))
			(anchorText, anchor) = (caretText, caret);
		var texts = new List<MarkupText>();
		int from = anchor, to = caret;
		if (ReferenceEquals(anchorText, caretText))
		{
			texts.Add(anchorText);
			(from, to) = (Math.Min(anchor, caret), Math.Max(anchor, caret));
		}
		else
		{
			foreach (var (text, _) in Texts)
			{
				var edge = ReferenceEquals(text, anchorText) || ReferenceEquals(text, caretText);
				if (texts.Count == 0 && !edge)
					continue;
				if (texts.Count == 0 && ReferenceEquals(text, caretText))
					(from, to) = (caret, anchor);
				texts.Add(text);
				if (edge && texts.Count > 1)
					break;
			}
		}

		var changed = !ReferenceEquals(anchorText, _anchorText);
		foreach (var text in _selection)
		{
			if (texts.Contains(text))
				continue;
			changed |= text.SelectionLength > 0;
			text.Select(0, 0);
		}
		for (var i = 0; i < texts.Count; i++)
		{
			var text = texts[i];
			int oldStart = text.SelectionStart, oldLength = text.SelectionLength;
			var start = i == 0 ? from : 0;
			text.Select(start, (i == texts.Count - 1 ? to : text.Length) - start);
			changed |= oldStart != text.SelectionStart || oldLength != text.SelectionLength;
		}
		_selection.Clear();
		_selection.AddRange(texts);
		(_anchorText, _anchor, _caretText, _caret) = (anchorText, anchor, caretText, caret);
		if (!changed)
			return;
		Repaint();
		OnSelectionChanged(EventArgs.Empty);
	}

	/// <summary>Whether a position is before the anchor of the selection.</summary>
	bool IsBefore(MarkupText text, int position, int anchor)
	{
		if (ReferenceEquals(text, _anchorText))
			return position < anchor;
		foreach (var (other, _) in Texts)
		{
			if (ReferenceEquals(other, text))
				return true;
			if (ReferenceEquals(other, _anchorText))
				return false;
		}
		return false;
	}

	void StartSelection(MgPointerEventArgs e)
	{
		if (!IsTextSelectionEnabled || TextAt(e.Position, SelectsNearestText) is not { } hit)
		{
			ClearSelection();
			return;
		}
		var position = hit.Text.PositionAt(Within(e.Position, hit.Origin));
		var anchorText = hit.Text;
		if (e.ClickCount == 1 && e.Modifiers.HasFlag(MgKeyModifiers.Shift) && _anchorText is not null)
		{
			// Shift and a click: from where the selection began.
			_dragWord = (_anchor, _anchor);
			anchorText = _anchorText;
		}
		else if (e.ClickCount == 2)
		{
			var (start, length) = hit.Text.WordAt(position);
			_dragWord = (start, start + length);
		}
		else
			_dragWord = e.ClickCount >= 3 ? ParagraphAt(hit.Text.CaretText, position) : (position, position);
		if (!ReferenceEquals(anchorText, _anchorText))
			SelectIn(anchorText, _dragWord.Start, 0);
		_dragging = true;
		_dragByWord = e.ClickCount == 2;
		ExtendDrag(e.Position);
	}

	static Point Within(Point point, Point origin) => new(point.X - origin.X, point.Y - origin.Y);

	static (int Start, int End) ParagraphAt(string text, int position)
	{
		position = Math.Min(position, text.Length);
		var start = position == 0 ? 0 : text.LastIndexOf('\n', position - 1) + 1;
		var end = text.IndexOf('\n', position);
		return (start, end < 0 ? text.Length : end);
	}

	void ExtendDrag(Point point)
	{
		if (!_dragging || _anchorText is not { } anchorText || TextAt(point, true) is not { } place)
		{
			EndDrag();
			return;
		}
		var text = place.Text;
		var at = Within(point, place.Origin);

		// Between two texts, the nearer one is selected to its edge.
		var position = ReferenceEquals(text, anchorText) || (at.Y >= 0 && at.Y <= text.Size.Height) ? text.PositionAt(at) : at.Y < 0 ? 0 : text.Length;
		int start = position, end = position;
		if (_dragByWord)
		{
			var (word, length) = text.WordAt(position);
			(start, end) = (word, word + length);
		}
		if (IsBefore(text, position, _dragWord.Start))
			SelectBetween(anchorText, _dragWord.End, text, Math.Min(start, position));
		else
			SelectBetween(anchorText, _dragWord.Start, text, ReferenceEquals(text, anchorText) ? Math.Max(_dragWord.End, end) : end);
	}

	void DragTo(Point point)
	{
		(_dragX, _dragViewY) = (point.X, point.Y - ScrollValue);
		ExtendDrag(point);

		// Beyond the edge the content scrolls until the pointer is back.
		if (_dragging && MaxScroll > 0 && (_dragViewY < 0 || _dragViewY > Viewport))
		{
			if (_dragTimer is not { IsRunning: true })
				Restart(ref _dragTimer, 40, ScrollDrag, repeats: true);
		}
		else
			_dragTimer?.Stop();
	}

	void ScrollDrag()
	{
		var beyond = _dragViewY < 0 ? _dragViewY : Math.Max(0, _dragViewY - Viewport);
		if (!_dragging || beyond == 0)
		{
			_dragTimer?.Stop();
			return;
		}
		SetScroll(ScrollValue + Math.Clamp(beyond, -60, 60));
		ExtendDrag(new Point(_dragX, _dragViewY + ScrollValue));
	}

	void EndDrag()
	{
		_dragging = false;
		_dragTimer?.Stop();
	}

	void MoveCaret(string key, bool word, bool command)
	{
		if (_anchorText is not { } anchorText || _caretText is not { } text)
			return;
		var content = text.CaretText;
		var before = _caret;
		var x = CaretBounds(text).X;
		switch (key)
		{
			case "ArrowLeft" or "ArrowRight":
				var forward = (key == "ArrowRight") != IsRightToLeft;
				_caret = word ? (forward ? NextWord(content, _caret) : PreviousWord(content, _caret)) : forward ? Next(content, _caret) : Previous(content, _caret);
				break;
			case "Home":
				if (command)
					(text, _caret) = (Texts.First().Text, 0);
				else
					_caret = LineEdge(text, false);
				break;
			case "End":
				if (command)
				{
					text = Texts.Last().Text;
					_caret = text.Length;
				}
				else
					_caret = LineEdge(text, true);
				break;
			default:
				if (CaretBounds(text) is { IsEmpty: false } line)
				{
					var up = key == "ArrowUp";
					var moved = text.PositionAt(new Point(line.X, up ? line.Top - (line.Height / 2) : line.Bottom + (line.Height / 2)));
					_caret = moved == _caret ? (up ? 0 : content.Length) : moved;
				}
				break;
		}

		// At the edge of a text the caret goes on in the next one.
		if (_caret == before && !command && key is not ("Home" or "End"))
		{
			var forward = key == "ArrowDown" || (key is "ArrowLeft" or "ArrowRight" && (key == "ArrowRight") != IsRightToLeft);
			if (Neighbor(text, forward) is { } next)
			{
				text = next;
				_caret = key is "ArrowUp" or "ArrowDown" ? next.PositionAt(new Point(x, forward ? 1 : next.Size.Height - 1)) : forward ? 0 : next.Length;
			}
		}
		SelectBetween(anchorText, _anchor, text, _caret);
		if (Texts.FirstOrDefault(t => ReferenceEquals(t.Text, text)) is { Text: not null } place && CaretBounds(text) is { IsEmpty: false } caret)
			EnsureVisible(caret.Offset(place.Origin.X, place.Origin.Y));
	}

	MarkupText? Neighbor(MarkupText text, bool after)
	{
		MarkupText? previous = null;
		foreach (var (other, _) in Texts)
		{
			if (after && ReferenceEquals(previous, text))
				return other;
			if (!after && ReferenceEquals(other, text))
				return previous;
			previous = other;
		}
		return null;
	}

	Rect CaretBounds(MarkupText text)
	{
		if (text.Length == 0)
			return default;
		var last = _caret >= text.Length || text.CaretText[_caret] == '\n';
		var bounds = text.BoundsOf(last ? Math.Max(0, _caret - 1) : _caret, 1).FirstOrDefault();
		return bounds.IsEmpty ? default : new Rect(last != IsRightToLeft ? bounds.Right : bounds.X, bounds.Y, 1, bounds.Height);
	}

	int LineEdge(MarkupText text, bool end) => CaretBounds(text) is { IsEmpty: false } line
		? text.PositionAt(new Point(end != IsRightToLeft ? text.Size.Width + 1 : -1, line.Top + (line.Height / 2)))
		: _caret;

	static int Next(string text, int position) => position >= text.Length ? text.Length : position + StringInfo.GetNextTextElementLength(text, position);

	static int Previous(string text, int position)
	{
		// From a little before: a text element is rarely longer than this.
		int from = Math.Max(0, position - 32), at = from;
		while (at < position)
		{
			from = at;
			at += Math.Max(1, StringInfo.GetNextTextElementLength(text, at));
		}
		return position <= 0 ? 0 : from;
	}

	static int NextWord(string text, int position)
	{
		while (position < text.Length && !char.IsWhiteSpace(text[position]))
			position++;
		while (position < text.Length && char.IsWhiteSpace(text[position]))
			position++;
		return position;
	}

	static int PreviousWord(string text, int position)
	{
		while (position > 0 && char.IsWhiteSpace(text[position - 1]))
			position--;
		while (position > 0 && !char.IsWhiteSpace(text[position - 1]))
			position--;
		return position;
	}

	/// <summary>Copy and Select all, when the application has no menu of its own. A press on a word selects it first.</summary>
	bool ShowMenu(Point? point)
	{
		if (!IsTextSelectionEnabled || FlyoutBase.GetContextFlyout(this) is not null || Node is not { Root: { } root } node)
			return false;
		if (point is { } at)
		{
			if (TextAt(at, false) is not { } hit)
				return false;
			var position = hit.Text.PositionAt(Within(at, hit.Origin));
			var inside = hit.Text.SelectionLength > 0 && position >= hit.Text.SelectionStart && position <= hit.Text.SelectionStart + hit.Text.SelectionLength;
			if (!inside)
			{
				var (start, length) = hit.Text.WordAt(position);
				SelectIn(hit.Text, start, length);
			}
		}
		MgContextFlyouts.Show(root,
		[
			new MgMenuEntry { Text = ModernText.Copy, IsEnabled = SelectedText.Length > 0, Invoked = Copy },
			new MgMenuEntry { Text = ModernText.SelectAll, Invoked = SelectAll },
		], node.ToRoot(point ?? new Point(_layoutWidth / 2, ScrollValue + (Viewport / 2))));
		return true;
	}
}
