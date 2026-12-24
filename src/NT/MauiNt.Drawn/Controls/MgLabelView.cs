using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

/// <summary>Draws styled, wrapped text (Label).</summary>
public class MgLabelView : MgView, IMgSemanticText, IMgTextBaseline
{
	IReadOnlyList<TextSpan> _spans = [];
	TextStyle _style = new();
	TextLayoutOptions _options = new();
	Thickness _padding;
	TextAlignment _verticalAlignment = TextAlignment.Start;
	readonly TextLayoutCache _cache = new();

	public MgLabelView()
	{
		Semantics.Role = MgSemanticRole.Text;
		// (before the gestures of the view, which take the press of a label that is tapped: a click taps it still, a drag selects)
		PointerPressed += OnPartPressed;
		PointerMoved += OnPartMoved;
		PointerReleased += OnPartReleased;
		PointerExited += (_, _) => LeaveParts();
		PointerPressed += OnSelectionPressed;
		PointerMoved += OnSelectionMoved;
		PointerReleased += OnSelectionReleased;
	}

	/// <summary>Sets plain text in one style.</summary>
	public void SetText(string? text, TextStyle style)
	{
		var before = Text;
		_style = style;
		_spans = [new TextSpan(text ?? "", style)];
		Changed();
		Root?.LabelSelection.TextChanged(this, before);
	}

	/// <summary>Sets formatted text: spans each with their own style.</summary>
	public void SetSpans(IReadOnlyList<TextSpan> spans, TextStyle defaultStyle)
	{
		var before = Text;
		_style = defaultStyle;
		_spans = spans;
		Changed();
		Root?.LabelSelection.TextChanged(this, before);
	}

	public TextLayoutOptions Options
	{
		get => _options;
		set
		{
			if (_options == value)
				return;
			_options = value;
			Changed();
		}
	}

	public Thickness Padding
	{
		get => _padding;
		set
		{
			if (_padding == value)
				return;
			_padding = value;
			Changed();
		}
	}

	public TextAlignment VerticalTextAlignment
	{
		get => _verticalAlignment;
		set => Set(ref _verticalAlignment, value);
	}

	public string Text => string.Concat(_spans.Select(s => s.Text));

	protected internal override string? SemanticText => Text;

	void Changed()
	{
		_cache.Clear();
		Semantics.Description ??= null;
		Invalidate();
	}

	TextLayout Layout(double width) => _cache.Get(_spans, _style, _options, (float)width);

	public override Size Measure(double widthConstraint, double heightConstraint)
	{
		var layout = Layout(widthConstraint - _padding.HorizontalThickness);
		return new Size(layout.Size.Width + _padding.HorizontalThickness, layout.Size.Height + _padding.VerticalThickness);
	}

	/// <summary>Where the laid-out text starts inside the view (padding and vertical alignment).</summary>
	Point TextOrigin(TextLayout layout)
	{
		var height = Height - _padding.VerticalThickness;
		var y = _verticalAlignment switch
		{
			TextAlignment.Center => (height - layout.Size.Height) / 2,
			TextAlignment.End => height - layout.Size.Height,
			_ => 0,
		};
		return new Point(_padding.Left, _padding.Top + y);
	}

	double? IMgTextBaseline.FirstBaseline
	{
		get
		{
			if (TextWidth <= 0)
				return null;
			var layout = Layout(TextWidth);
			return MgTextBaselines.Of(layout, TextOrigin(layout).Y);
		}
	}

	// ── Assistive technology: reading the label by character, word, line ──

	double TextWidth => Math.Max(0, Width - _padding.HorizontalThickness);

	string IMgSemanticText.SemanticTextValue => Text;

	int IMgSemanticText.SemanticLineCount => Width <= 0 ? 1 : Math.Max(1, Layout(TextWidth).Lines.Count);

	Rect? IMgSemanticText.GetSemanticRangeBounds(int start, int length)
	{
		var rects = ((IMgSemanticText)this).GetRangeRects(start, length);
		if (rects.Length == 0)
			return null;
		var left = rects.Min(r => r.Left);
		var top = rects.Min(r => r.Top);
		return new Rect(left, top, rects.Max(r => r.Right) - left, rects.Max(r => r.Bottom) - top);
	}

	Rect[] IMgSemanticText.GetRangeRects(int start, int length)
	{
		if (Width <= 0)
			return [];
		var layout = Layout(TextWidth);
		var text = layout.Text;
		start = Math.Clamp(start, 0, text.Length);
		var end = Math.Clamp(start + Math.Max(0, length), start, text.Length);
		var origin = TextOrigin(layout);
		var width = (float)TextWidth;
		var rects = end > start ? layout.SelectionRects(start, end, width).ToList() : [layout.CaretBounds(start, width)];
		return rects.Select(r =>
		{
			var p = ToRoot(new Point(origin.X + r.Left, origin.Y + r.Top));
			return new Rect(p.X, p.Y, Math.Max(1, r.Width), r.Height);
		}).ToArray();
	}

	int IMgSemanticText.GetSemanticLine(int index) => Width <= 0 ? 0 : Layout(TextWidth).LineIndexOf(Math.Max(0, index));

	(int Start, int Length) IMgSemanticText.GetSemanticLineRange(int line)
	{
		var text = Text;
		if (Width <= 0)
			return (0, text.Length);
		var lines = Layout(TextWidth).Lines;
		if (lines.Count == 0)
			return (0, text.Length);
		var l = lines[Math.Clamp(line, 0, lines.Count - 1)];
		var start = Math.Clamp(l.Start, 0, text.Length);
		return (start, Math.Clamp(l.End, start, text.Length) - start);
	}

	int IMgSemanticText.GetOffsetAtPoint(Point windowPoint)
	{
		if (Width <= 0)
			return -1;
		var layout = Layout(TextWidth);
		var origin = TextOrigin(layout);
		var local = FromRoot(windowPoint);
		return layout.IndexAt(new Point(local.X - origin.X, local.Y - origin.Y), (float)TextWidth);
	}

	// ── Selection (MgText.IsSelectable) ─────────────────────────────────────

	bool _selectable;
	bool _selecting;
	bool _dragged;
	Point _pressed;

	/// <summary>Whether the pointer selects this text (<see cref="MgText.IsSelectableProperty"/>).</summary>
	public bool IsSelectable
	{
		get => _selectable;
		set
		{
			if (_selectable == value)
				return;
			_selectable = value;
			if (!value)
				Root?.LabelSelection.Forget(this);
			if (value && Cursor == MgCursor.Default)
				Cursor = MgCursor.IBeam;
			else if (!value && Cursor == MgCursor.IBeam)
				Cursor = MgCursor.Default;
		}
	}

	protected override bool HitTestSelf(Point point) => _selectable || base.HitTestSelf(point) || PartAt(point) is not null;

	// ── Parts of the text that can be tapped (a link) ───────────────────────

	/// <summary>The parts of the text that may take taps, in order.</summary>
	internal IReadOnlyList<MgLabelPart> Parts { get; set; } = [];

	MgLabelPart? _pressedPart;
	Point _partPress;
	MgCursor? _cursorOutsideParts;

	MgLabelPart? PartAt(Point point)
	{
		if (Parts.Count == 0 || Width <= 0 || !Parts.Any(p => p.CanTap))
			return null;
		var layout = Layout(TextWidth);
		var origin = TextOrigin(layout);
		var at = new Point(point.X - origin.X, point.Y - origin.Y);
		return Parts.FirstOrDefault(p => p.CanTap && p.End > p.Start && layout.SelectionRects(p.Start, p.End, (float)TextWidth).Any(r => r.Contains(at)));
	}

	void OnPartPressed(object? sender, MgPointerEventArgs e)
	{
		_pressedPart = PartAt(e.Position);
		_partPress = e.WindowPosition;
		e.Handled |= _pressedPart is not null;
	}

	void OnPartMoved(object? sender, MgPointerEventArgs e)
	{
		if (Parts.Count == 0 && _cursorOutsideParts is null)
			return;
		if (PartAt(e.Position) is null)
		{
			LeaveParts();
			return;
		}
		_cursorOutsideParts ??= Cursor;
		Cursor = MgCursor.Hand;
	}

	void LeaveParts()
	{
		if (_cursorOutsideParts is { } cursor)
			Cursor = cursor;
		_cursorOutsideParts = null;
	}

	void OnPartReleased(object? sender, MgPointerEventArgs e)
	{
		var part = _pressedPart;
		_pressedPart = null;
		var (dx, dy) = (e.WindowPosition.X - _partPress.X, e.WindowPosition.Y - _partPress.Y);
		if (part is null || e.WasLongPress || dx * dx + dy * dy >= 36 || !IsEffectivelyEnabled || PartAt(e.Position) != part)
			return;
		// The label's own taps don't run as well.
		e.TapTaken = part.Tap(e.WindowPosition, e.ClickCount, e.Buttons.HasFlag(MgPointerButtons.Secondary));
	}

	List<MgLabelPart> Links => Parts.Where(p => p.CanTap).ToList();

	protected internal override void AddSemanticCustomActions(List<MgSemanticCustomAction> actions)
		=> actions.AddRange(Links.Select((link, i) => new MgSemanticCustomAction(i, Text[link.Start..link.End])));

	protected internal override bool OnSemanticCustomAction(int id)
		=> Links.ElementAtOrDefault(id)?.Tap(ToRoot(new Point(Width / 2, Height / 2)), 1, false) == true;

	// (a label that was clicked has the keyboard for Ctrl+C: it is no field, so it has no ring)
	protected internal override bool DrawsDefaultFocusRing => !_selectable || Semantics.Tap is not null;

	protected internal override MgTextSelection? SemanticTextSelection
		=> _selectable && Root?.LabelSelection.RangeOf(this) is { } range && range.End > range.Start ? new MgTextSelection(range.Start, range.End - range.Start) : null;

	int IndexAt(MgPointerEventArgs e) => Math.Max(0, ((IMgSemanticText)this).GetOffsetAtPoint(e.WindowPosition));

	void OnSelectionPressed(object? sender, MgPointerEventArgs e)
	{
		// A finger scrolls what the text stands in, and its long press is the context menu's.
		if (!_selectable || e.Device == MgPointerDevice.Touch || Root is not { } root)
			return;
		if (e.Buttons.HasFlag(MgPointerButtons.Secondary))
		{
			var (start, end) = root.LabelSelection.RangeOf(this);
			// what is not selected leaves the press to the menu of the view, or of one around it
			e.Handled |= end > start;
			return;
		}
		if (!e.Buttons.HasFlag(MgPointerButtons.Primary))
			return;
		_selecting = true;
		_dragged = false;
		_pressed = e.WindowPosition;
		root.LabelSelection.Begin(this, IndexAt(e), e.ClickCount, e.Modifiers.HasFlag(MgKeyModifiers.Shift));
		e.Handled = true;
	}

	void OnSelectionMoved(object? sender, MgPointerEventArgs e)
	{
		if (!_selecting || Root is not { } root)
			return;
		var (dx, dy) = (e.WindowPosition.X - _pressed.X, e.WindowPosition.Y - _pressed.Y);
		// (a click's own jitter is no drag)
		_dragged |= dx * dx + dy * dy >= 9;
		if (_dragged)
			root.LabelSelection.DragTo(e.WindowPosition);
	}

	void OnSelectionReleased(object? sender, MgPointerEventArgs e)
	{
		_selecting = false;
		if (!_selectable || !e.Buttons.HasFlag(MgPointerButtons.Secondary) || Root is not { } root)
			return;
		var (start, end) = root.LabelSelection.RangeOf(this);
		if (end <= start)
			return;
		var apple = OperatingSystem.IsMacOS() || OperatingSystem.IsIOS() || MgPlatform.IsApple;
		e.Handled = MgContextFlyouts.Show(root,
		[
			new MgMenuEntry { Text = "Copy", Shortcut = apple ? "\u2318C" : "Ctrl+C", Invoked = () => CopySelection(root) },
			new MgMenuEntry { Text = "Select All", Shortcut = apple ? "\u2318A" : "Ctrl+A", Invoked = () => root.LabelSelection.SelectAll(this) },
		], e.WindowPosition);
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e)
	{
		_pressedPart = null;
		_selecting = false;
		base.OnPointerCanceled(e);
	}

	protected override void OnKeyDown(MgKeyEventArgs e)
	{
		if (!_selectable || Root is not { } root)
			return;
		var selection = root.LabelSelection;
		if (e.Command && e.Key is "c" or "C" && !selection.IsEmpty)
			CopySelection(root);
		else if (e.Command && e.Key is "a" or "A")
			selection.SelectAll(this);
		else if (e.Key == "Escape" && !selection.IsEmpty)
			selection.Clear();
		else
			return;
		e.Handled = true;
	}

	static void CopySelection(MgRoot root) => _ = root.Host.Clipboard.SetTextAsync(root.LabelSelection.Text);

	protected override void OnFocusChanged(bool focused)
	{
		base.OnFocusChanged(focused);
		if (!focused && _selectable)
			Root?.LabelSelection.Clear();
	}

	protected override void OnDraw(MgCanvas canvas)
	{
		var width = Width - _padding.HorizontalThickness;
		if (width <= 0)
			return;
		var layout = Layout(width);
		var y = TextOrigin(layout).Y - _padding.Top;
		var save = canvas.Save();
		canvas.ClipRect(Bounds.ToRenderRect());
		var (left, top) = ((float)_padding.Left, (float)(_padding.Top + y));
		Action? selection = null;
		if (_selectable && Root?.LabelSelection.RangeOf(this) is { } selected && selected.End > selected.Start)
		{
			selection = () =>
			{
				var fill = new RenderPaint { Color = MgTheme.Current.Primary.WithOpacity(0.3) };
				foreach (var rect in layout.SelectionRects(selected.Start, selected.End, (float)width))
					canvas.DrawRect(new RenderRect(left + (float)rect.Left, top + (float)rect.Top, left + (float)rect.Right, top + (float)rect.Bottom), fill);
			};
		}
		layout.Draw(canvas, left, top, (float)width, null, IsEffectivelyEnabled ? 1 : MgTheme.Current.DisabledOpacity, selection);
		canvas.RestoreToCount(save);
	}
}

/// <summary>A part of a label's text, from one index to another.</summary>
internal abstract class MgLabelPart(int start, int end)
{
	public int Start => start;
	public int End => end;

	/// <summary>Whether it takes taps now.</summary>
	public abstract bool CanTap { get; }

	/// <summary>It was tapped, at a point of the window: whether that did something.</summary>
	public abstract bool Tap(Point window, int clicks, bool secondary);
}

/// <summary>Keeps the last few layouts of a text by width: measure and draw usually ask for the same ones.</summary>
public sealed class TextLayoutCache
{
	readonly List<(float Width, TextLayout Layout)> _entries = new();
	int _generation = -1;

	public void Clear() => _entries.Clear();

	public TextLayout Get(IReadOnlyList<TextSpan> spans, TextStyle style, TextLayoutOptions options, float width)
	{
		if (_generation != MgFonts.Generation)
		{
			_generation = MgFonts.Generation;
			_entries.Clear();
		}

		width = float.IsFinite(width) ? Math.Max(0, width) : float.PositiveInfinity;
		// A layout made for a wider box whose lines all fit this one breaks the same way here (greedy breaking).
		var hit = _entries.FindIndex(e => e.Width.Equals(width) || (e.Width >= width && e.Layout.Size.Width <= width && !e.Layout.IsTruncated));
		if (hit >= 0)
			return _entries[hit].Layout;

		var layout = new TextLayout(spans, options with { MaxWidth = width }, style);
		_entries.Insert(0, (width, layout));
		if (_entries.Count > 4)
			_entries.RemoveAt(_entries.Count - 1);
		return layout;
	}
}
