using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

/// <summary>
/// An editable text field (Entry, Editor, SearchBar, the prompt dialog): caret and selection, mouse and keyboard
/// editing, word and line navigation, clipboard, undo, input method composition, password masking, and scrolling
/// to keep the caret in view. Typed characters arrive from the host as text input; this class handles the keys.
/// </summary>
public partial class MgTextBoxView : MgView, IMgTextInputClient, IMgSemanticText, IMgTextBaseline, IMgPageScroll
{
	// It draws its own focus indicator.
	protected internal override bool DrawsDefaultFocusRing => false;

	string _text = "";
	string _placeholder = "";
	Color? _textColor;
	Color? _placeholderColor;
	Font _font = Font.Default;
	double _characterSpacing;
	bool _isPassword;
	bool _isMultiline;
	bool _isReadOnly;
	int _maxLength = int.MaxValue;
	TextAlignment _horizontalAlignment = TextAlignment.Start;
	TextAlignment _verticalAlignment = TextAlignment.Center;
	Thickness _padding = new(12, 8);
	bool _showFrame = true;
	int _caret;
	int _anchor;
	string _composition = "";
	int _compositionCursor;
	double _scrollX;
	double _scrollY;
	bool _caretVisible = true;
	IDispatcherTimer? _blink;
	TextLayout? _layout;
	double _layoutWidth = double.NaN;
	readonly List<(string Text, int Caret)> _undo = new();
	readonly List<(string Text, int Caret)> _redo = new();
	bool _coalesceTyping;
	bool _selectingWords;

	public MgTextBoxView()
	{
		HandlesInput = true;
		IsFocusable = true;
		Cursor = MgCursor.IBeam;
		Semantics.Role = MgSemanticRole.TextField;
	}

	/// <summary>The user changed the text (not raised when <see cref="Text"/> is set).</summary>
	public event EventHandler<string>? TextEdited;

	/// <summary>Return was pressed in a single-line field.</summary>
	public event EventHandler? Completed;

	public event EventHandler? SelectionChanged;

	// ── Properties ──────────────────────────────────────────────────────────

	public string Text
	{
		get => _text;
		set
		{
			value ??= "";
			if (_text == value)
				return;
			_text = value;
			_caret = Math.Min(_caret, _text.Length);
			_anchor = Math.Min(_anchor, _text.Length);
			TextChanged();
		}
	}

	public string Placeholder { get => _placeholder; set { _placeholder = value ?? ""; Invalidate(); } }
	public Color? TextColor { get => _textColor; set { _textColor = value; TextChanged(); } }
	public Color? PlaceholderColor { get => _placeholderColor; set { _placeholderColor = value; Invalidate(); } }
	public Font Font { get => _font; set { _font = value; TextChanged(); InvalidateLayout(); } }
	public double CharacterSpacing { get => _characterSpacing; set { _characterSpacing = value; TextChanged(); } }
	public bool IsPassword { get => _isPassword; set { _isPassword = value; TextChanged(); } }

	protected internal override string? SemanticValue => _isPassword ? null : Text;

	protected internal override string? SemanticPlaceholder => Placeholder.Length > 0 ? Placeholder : null;

	protected internal override bool SemanticIsPassword => _isPassword;

	protected internal override MgTextSelection? SemanticTextSelection => new(SelectionStart, SelectionLength);

	protected internal override bool SemanticSetText(string text)
	{
		if (_isReadOnly)
			return false;
		text ??= "";
		if (!_isMultiline)
			text = text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
		if (text.Length > _maxLength)
			text = text[.._maxLength];
		if (text == _text)
			return true;
		_composition = "";
		Replace(0, _text.Length, text, coalesce: false);
		return true;
	}

	protected internal override bool SemanticSetTextSelection(int start, int length)
	{
		start = Math.Clamp(start, 0, _text.Length);
		Select(start, Math.Clamp(start + Math.Max(0, length), 0, _text.Length));
		return true;
	}
	public bool IsMultiline { get => _isMultiline; set { _isMultiline = value; TextChanged(); InvalidateLayout(); } }
	public bool IsReadOnly { get => _isReadOnly; set { _isReadOnly = value; Root?.UpdateTextInputState(); } }
	public int MaxLength { get => _maxLength; set => _maxLength = value < 0 ? int.MaxValue : value; }
	public TextAlignment HorizontalTextAlignment { get => _horizontalAlignment; set { _horizontalAlignment = value; TextChanged(); } }
	public TextAlignment VerticalTextAlignment { get => _verticalAlignment; set => Set(ref _verticalAlignment, value); }
	public Thickness Padding { get => _padding; set { _padding = value; TextChanged(); InvalidateLayout(); } }
	public Keyboard? Keyboard { get; set; }

	/// <summary>Draws the field's own background and outline. Off for a bare text area inside another control.</summary>
	public bool ShowFrame { get => _showFrame; set => Set(ref _showFrame, value); }

	/// <summary>
	/// MAUI's CursorPosition: where the selection starts (the caret when nothing is selected), so it round-trips with
	/// the setter. Returning the moving end made a forward selection collapse once the handler wrote it back.
	/// </summary>
	public int CursorPosition
	{
		get => SelectionStart;
		set
		{
			// Writing back the current value (the handler echoing a change) keeps the selection's direction.
			var start = Math.Clamp(value, 0, _text.Length);
			if (start != SelectionStart)
				Select(start, start + SelectionLength);
		}
	}

	public int SelectionLength
	{
		get => Math.Abs(_caret - _anchor);
		set
		{
			var start = SelectionStart;
			if (Math.Max(0, value) != SelectionLength)
				Select(start, Math.Clamp(start + Math.Max(0, value), 0, _text.Length));
		}
	}

	public int SelectionStart => Math.Min(_caret, _anchor);

	int SelectionEnd => Math.Max(_caret, _anchor);

	bool HasSelection => _caret != _anchor;

	public override bool AcceptsTextInput => true;

	// ── Layout ──────────────────────────────────────────────────────────────

	protected override void OnThemeChanged()
	{
		base.OnThemeChanged();
		TextChanged();
	}

	void TextChanged()
	{
		_layout = null;
		Invalidate();
	}

	RenderColor ForegroundColor => _textColor?.ToRender() ?? MgTheme.Current.OnSurface;

	TextStyle Style => TextStyle.From(_font, ForegroundColor, _characterSpacing);

	/// <summary>The text as drawn: masked for passwords, with the input method's composition at the caret.</summary>
	string DisplayText
	{
		get
		{
			var text = _composition.Length > 0 ? _text[..SelectionStart] + _composition + _text[SelectionEnd..] : _text;
			return _isPassword ? new string('•', text.Length) : text;
		}
	}

	Rect ContentRect
	{
		get
		{
			var clear = ClearButtonShows ? ClearButtonWidth : 0;
			return new(_padding.Left + (IsRightToLeft ? clear : 0), _padding.Top, Math.Max(0, Width - _padding.HorizontalThickness - clear), Math.Max(0, Height - _padding.VerticalThickness));
		}
	}

	// ── Clear button ────────────────────────────────────────────────────────

	const double ClearButtonWidth = 24;

	bool _showsClearButton;
	bool _pressesClear;

	/// <summary>A button that clears the text shows in a single-line field while the user edits it.</summary>
	public bool ShowsClearButton { get => _showsClearButton; set => Set(ref _showsClearButton, value); }

	bool ClearButtonShows => _showsClearButton && !_isMultiline && !_isReadOnly && _text.Length > 0 && IsFocused && IsEffectivelyEnabled;

	Rect ClearButtonBounds => new(IsRightToLeft ? 0 : Width - _padding.Right - ClearButtonWidth, 0, ClearButtonWidth + (IsRightToLeft ? _padding.Left : _padding.Right), Height);

	void DrawClearButton(MgCanvas canvas)
	{
		var x = (float)(IsRightToLeft ? _padding.Left + ClearButtonWidth / 2 : Width - _padding.Right - ClearButtonWidth / 2);
		var y = (float)Height / 2;
		var paint = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = 1.5f, StrokeCap = RenderStrokeCap.Round, Color = MgTheme.Current.OnSurfaceMuted };
		canvas.DrawLine(x - 4.5f, y - 4.5f, x + 4.5f, y + 4.5f, paint);
		canvas.DrawLine(x + 4.5f, y - 4.5f, x - 4.5f, y + 4.5f, paint);
	}

	TextLayout LayoutFor(double width)
	{
		if (_layout is not null && _layoutWidth.Equals(width))
			return _layout;
		_layoutWidth = width;
		return _layout = new TextLayout(DisplayText, Style, new TextLayoutOptions
		{
			MaxWidth = _isMultiline ? (float)width : float.PositiveInfinity,
			LineBreakMode = _isMultiline ? LineBreakMode.WordWrap : LineBreakMode.NoWrap,
			Alignment = _horizontalAlignment,
			IsRightToLeft = IsRightToLeft,
			// Text being typed never reflows earlier lines (Android's EditText breaks simply too).
			BreakStrategy = TextBreakStrategy.Simple,
		});
	}

	TextLayout CurrentLayout => LayoutFor(ContentRect.Width);

	public override Size Measure(double widthConstraint, double heightConstraint)
	{
		var contentWidth = widthConstraint - _padding.HorizontalThickness;
		var text = new TextLayout(DisplayText, Style, new TextLayoutOptions
		{
			MaxWidth = _isMultiline ? (float)contentWidth : float.PositiveInfinity,
			LineBreakMode = _isMultiline ? LineBreakMode.WordWrap : LineBreakMode.NoWrap,
			BreakStrategy = TextBreakStrategy.Simple,
		});
		var placeholder = new TextLayout(_placeholder, Style, new TextLayoutOptions { MaxWidth = _isMultiline ? (float)contentWidth : float.PositiveInfinity, BreakStrategy = TextBreakStrategy.Simple });
		var oneLine = new TextLayout("Xg", Style, new TextLayoutOptions()).Size.Height;
		var width = Math.Max(Math.Max(text.Size.Width, placeholder.Size.Width), 100) + _padding.HorizontalThickness + 2;
		var height = Math.Max(_isMultiline ? Math.Max(text.Size.Height, placeholder.Size.Height) : oneLine, oneLine) + _padding.VerticalThickness;
		// Without a frame the text is part of another control, which decides the height.
		return new Size(width, _showFrame ? Math.Max(height, MgTheme.Current.ControlHeight) : height);
	}

	protected override void OnSizeChanged()
	{
		base.OnSizeChanged();
		_layout = null;
		EnsureCaretVisible();
	}

	// ── Drawing ─────────────────────────────────────────────────────────────

	double TextTop(TextLayout layout)
	{
		var content = ContentRect;
		if (_isMultiline)
			return content.Top - _scrollY;
		return _verticalAlignment switch
		{
			TextAlignment.Start => content.Top,
			TextAlignment.End => content.Bottom - layout.Size.Height,
			_ => content.Top + (content.Height - layout.Size.Height) / 2,
		};
	}

	double? IMgTextBaseline.FirstBaseline
	{
		get
		{
			var layout = CurrentLayout;
			return MgTextBaselines.Of(layout, TextTop(layout));
		}
	}

	protected override void DrawBackground(MgCanvas canvas)
	{
		if (!_showFrame)
		{
			base.DrawBackground(canvas);
			return;
		}

		var theme = MgTheme.Current;
		var bounds = Bounds;
		var shape = MgPaints.RoundRect(bounds.Inflate(-0.5, -0.5), theme.CornerRadius);
		var fill = new RenderPaint { IsAntialias = true, Color = theme.Surface };
		if (Background is not null && !Background.IsNullOrEmpty())
			MgPaints.Apply(fill, Background, bounds);
		canvas.DrawRoundRect(shape, fill);

		var focused = IsFocused;
		var outline = new RenderPaint
		{
			IsAntialias = true,
			Style = RenderPaintStyle.Stroke,
			StrokeWidth = focused ? 2 : 1,
			Color = focused ? theme.Primary : IsPointerOver ? theme.OnSurfaceMuted : theme.Outline,
		};
		var ring = MgPaints.RoundRect(bounds.Inflate(focused ? -1 : -0.5, focused ? -1 : -0.5), theme.CornerRadius);
		canvas.DrawRoundRect(ring, outline);
	}

	protected override void OnDraw(MgCanvas canvas)
	{
		var theme = MgTheme.Current;
		var content = ContentRect;
		var layout = CurrentLayout;
		var opacity = IsEffectivelyEnabled ? 1f : theme.DisabledOpacity;
		var top = (float)TextTop(layout);
		var left = (float)(content.Left - _scrollX);
		var boxWidth = (float)content.Width;

		var save = canvas.Save();
		canvas.ClipRect(new RenderRect((float)content.Left - 1, (float)_padding.Top / 2, (float)content.Right + 1, (float)(Height - _padding.Bottom / 2)));

		if (_text.Length == 0 && _composition.Length == 0 && _placeholder.Length > 0)
		{
			var color = _placeholderColor?.ToRender() ?? theme.OnSurfaceMuted;
			var placeholder = new TextLayout(_placeholder, Style with { Color = color }, new TextLayoutOptions
			{
				MaxWidth = _isMultiline ? boxWidth : float.PositiveInfinity,
				LineBreakMode = _isMultiline ? LineBreakMode.WordWrap : LineBreakMode.TailTruncation,
				Alignment = _horizontalAlignment,
				IsRightToLeft = IsRightToLeft,
				BreakStrategy = TextBreakStrategy.Simple,
			});
			placeholder.Draw(canvas, (float)content.Left, (float)TextTop(placeholder), boxWidth, opacity);
		}

		if ((IsFocused || IsTouchSelectionShown) && HasSelection && _composition.Length == 0)
		{
			var selection = new RenderPaint { Color = theme.Primary.WithOpacity(0.3) };
			foreach (var rect in layout.SelectionRects(SelectionStart, SelectionEnd, boxWidth))
				canvas.DrawRect(new RenderRect(left + (float)rect.Left, top + (float)rect.Top, left + (float)rect.Right, top + (float)rect.Bottom), selection);
		}

		layout.Draw(canvas, left, top, boxWidth, opacity);

		if (_composition.Length > 0)
		{
			var underline = new RenderPaint { IsAntialias = true, Color = ForegroundColor, StrokeWidth = 1 };
			foreach (var rect in layout.SelectionRects(SelectionStart, SelectionStart + _composition.Length, boxWidth))
			{
				var y = top + (float)rect.Bottom - 2;
				canvas.DrawLine(left + (float)rect.Left, y, left + (float)rect.Right, y, underline);
			}
		}

		if (IsFocused && _caretVisible && !_isReadOnly)
		{
			var caretIndex = _composition.Length > 0 ? SelectionStart + _compositionCursor : _caret;
			var caret = layout.CaretBounds(caretIndex, boxWidth);
			var paint = new RenderPaint { IsAntialias = true, Color = theme.Primary };
			canvas.DrawRect(new RenderRect(left + (float)caret.X - 0.75f, top + (float)caret.Y + 1, left + (float)caret.X + 0.75f, top + (float)caret.Bottom - 1), paint);
		}

		canvas.RestoreToCount(save);
		if (ClearButtonShows)
			DrawClearButton(canvas);
	}

	// ── Caret, selection and scrolling ──────────────────────────────────────

	void Select(int anchor, int caret)
	{
		anchor = Math.Clamp(anchor, 0, _text.Length);
		caret = Math.Clamp(caret, 0, _text.Length);
		if (_anchor == anchor && _caret == caret)
			return;
		_anchor = anchor;
		_caret = caret;
		ResetBlink();
		EnsureCaretVisible();
		SelectionChanged?.Invoke(this, EventArgs.Empty);
		Root?.UpdateTextInputState();
		TouchSelectionChanged();
		Invalidate();
	}

	void MoveCaret(int index, bool extend) => Select(extend ? _anchor : index, index);

	void EnsureCaretVisible()
	{
		if (Width <= 0)
			return;
		var content = ContentRect;
		var layout = CurrentLayout;
		var caret = layout.CaretBounds(_caret, (float)content.Width);
		if (_isMultiline)
		{
			_scrollX = 0;
			var maxScroll = Math.Max(0, layout.Size.Height - content.Height);
			if (caret.Top < _scrollY)
				_scrollY = caret.Top;
			else if (caret.Bottom > _scrollY + content.Height)
				_scrollY = caret.Bottom - content.Height;
			_scrollY = Math.Clamp(_scrollY, 0, maxScroll);
		}
		else
		{
			var overflow = layout.Size.Width - content.Width;
			if (overflow <= 0)
			{
				_scrollX = 0;
				return;
			}
			if (caret.X < _scrollX)
				_scrollX = caret.X;
			else if (caret.X > _scrollX + content.Width - 1)
				_scrollX = caret.X - content.Width + 1;
			_scrollX = Math.Clamp(_scrollX, 0, overflow + 1);
		}
		Invalidate();
	}

	public override Rect? TextInputCaretBounds
	{
		get
		{
			var content = ContentRect;
			var layout = CurrentLayout;
			var caret = layout.CaretBounds(_caret, (float)content.Width);
			return new Rect(content.Left - _scrollX + caret.X, TextTop(layout) + caret.Y, 1, caret.Height);
		}
	}

	public MgTextInputState GetTextInputState(Rect caretInWindow)
		=> new(caretInWindow, Keyboard, _isMultiline, _isPassword, _isPassword ? "" : _text, SelectionStart, SelectionLength);

	// ── Assistive technology (IMgSemanticText) ───────────────────────────

	/// <summary>A screen reader's activation (double tap, VO-Space): focus the field with the caret at the end, as native fields do.</summary>
	protected internal override bool OnSemanticAction(MgSemanticAction action)
	{
		if (action != MgSemanticAction.Activate || Root is not { } root || !IsFocusable)
			return false;
		root.Focus(this);
		if (!IsFocused)
			return false;
		Select(_text.Length, _text.Length);
		return true;
	}

	Rect? IMgSemanticText.GetSemanticRangeBounds(int start, int length)
	{
		if (Width <= 0 || _composition.Length > 0)
			return null;
		var content = ContentRect;
		var layout = CurrentLayout;
		var boxWidth = (float)content.Width;
		start = Math.Clamp(start, 0, _text.Length);
		var end = Math.Clamp(start + Math.Max(0, length), start, _text.Length);
		var rects = end > start
			? layout.SelectionRects(start, end, boxWidth).ToList()
			: [layout.CaretBounds(start, boxWidth)];
		if (rects.Count == 0)
			return null;
		var left = rects.Min(r => r.Left);
		var top = rects.Min(r => r.Top);
		var right = rects.Max(r => r.Right);
		var bottom = rects.Max(r => r.Bottom);
		var origin = ToRoot(new Point(content.Left - _scrollX + left, TextTop(layout) + top));
		return new Rect(origin.X, origin.Y, Math.Max(1, right - left), bottom - top);
	}

	int IMgSemanticText.GetSemanticLine(int index)
		=> _isMultiline ? CurrentLayout.LineIndexOf(Math.Clamp(index, 0, _text.Length)) : 0;

	(int Start, int Length) IMgSemanticText.GetSemanticLineRange(int line)
	{
		var lines = CurrentLayout.Lines;
		if (!_isMultiline || lines.Count == 0)
			return (0, _text.Length);
		var l = lines[Math.Clamp(line, 0, lines.Count - 1)];
		var start = Math.Clamp(l.Start, 0, _text.Length);
		return (start, Math.Clamp(l.End, start, _text.Length) - start);
	}

	string IMgSemanticText.SemanticTextValue => _isPassword ? new string('•', _text.Length) : _text;

	int IMgSemanticText.SemanticLineCount => _isMultiline ? Math.Max(1, CurrentLayout.Lines.Count) : 1;

	Rect[] IMgSemanticText.GetRangeRects(int start, int length)
	{
		if (Width <= 0 || _composition.Length > 0)
			return [];
		var content = ContentRect;
		var layout = CurrentLayout;
		start = Math.Clamp(start, 0, _text.Length);
		var end = Math.Clamp(start + Math.Max(0, length), start, _text.Length);
		var top = TextTop(layout);
		var rects = end > start ? layout.SelectionRects(start, end, (float)content.Width).ToList() : [layout.CaretBounds(start, (float)content.Width)];
		return rects.Select(r =>
		{
			var origin = ToRoot(new Point(content.Left - _scrollX + r.Left, top + r.Top));
			return new Rect(origin.X, origin.Y, Math.Max(1, r.Width), r.Height);
		}).ToArray();
	}

	int IMgSemanticText.GetOffsetAtPoint(Point windowPoint) => Width <= 0 ? -1 : IndexAt(FromRoot(windowPoint));

	(int Start, int Length) IMgSemanticText.VisibleRange
	{
		get
		{
			if (Width <= 0 || _text.Length == 0)
				return (0, _text.Length);
			var content = ContentRect;
			var first = IndexAt(new Point(content.Left + 1, content.Top + 1));
			var last = IndexAt(new Point(content.Right - 1, content.Bottom - 1));
			return (Math.Min(first, last), Math.Abs(last - first) + (last >= _text.Length ? 0 : 1));
		}
	}

	int IndexAt(Point point)
	{
		var content = ContentRect;
		var layout = CurrentLayout;
		var local = new Point(point.X - content.Left + _scrollX, point.Y - TextTop(layout));
		return Math.Clamp(layout.IndexAt(local, (float)content.Width), 0, _text.Length);
	}

	// ── Focus and caret blink ───────────────────────────────────────────────

	protected override void OnFocusChanged(bool focused)
	{
		if (!focused)
			TouchFocusLost();
		if (focused)
		{
			_selectionAtFocus = (_caret, _anchor);
			_caretVisible = true;
			StartBlink();
		}
		else
		{
			StopBlink();
			if (_composition.Length > 0)
			{
				_composition = "";
				TextChanged();
			}
			_selectingWords = false;
		}
		_coalesceTyping = false;
		Invalidate();
	}

	void StartBlink()
	{
		StopBlink();
		var dispatcher = Dispatcher.GetForCurrentThread();
		if (dispatcher is null)
			return;
		_blink = dispatcher.CreateTimer();
		_blink.Interval = TimeSpan.FromMilliseconds(530);
		_blink.Tick += (_, _) =>
		{
			_caretVisible = !_caretVisible;
			Invalidate();
		};
		_blink.Start();
	}

	void StopBlink()
	{
		_blink?.Stop();
		_blink = null;
	}

	void ResetBlink()
	{
		_caretVisible = true;
		if (_blink is not null)
		{
			_blink.Stop();
			_blink.Start();
		}
	}

	protected override void OnDetached()
	{
		HideTouchSelection();
		StopBlink();
		base.OnDetached();
	}

	// ── Pointer ─────────────────────────────────────────────────────────────

	public override bool HandlesPointerNatively => true;

	bool _selectingLines;
	bool _dragged;
	bool _keepsSelection;
	Point _pressPosition;
	(int Caret, int Anchor) _selectionAtFocus;

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		e.Handled = true;
		// (not for the press that brings the button up)
		_pressesClear = e.Buttons != MgPointerButtons.Secondary && !e.GaveFocus && ClearButtonShows && ClearButtonBounds.Contains(e.Position);
		if (_pressesClear)
			return;
		if (e.Buttons == MgPointerButtons.Secondary)
		{
			// A right click outside the selection moves the caret there first (as WPF's and browsers' text boxes do).
			var at = IndexAt(e.Position);
			if (!HasSelection || at < SelectionStart || at > SelectionEnd)
				MoveCaret(at, extend: false);
			return;
		}
		var index = IndexAt(e.Position);
		_selectingWords = false;
		_selectingLines = false;
		_pressPosition = e.Position;
		_dragged = false;
		_keepsSelection = false;
		TouchPressed(e);
		switch (e.ClickCount)
		{
			case 2:
				var (start, end) = WordAt(index);
				Select(start, end);
				_selectingWords = true;
				break;
			case >= 3:
				var (lineStart, lineEnd) = _isMultiline ? LineAt(index) : (0, _text.Length);
				Select(lineStart, lineEnd);
				_selectingLines = true;
				break;
			// The application selected text in its Focused handler, which this press ran
			case 1 when e.GaveFocus && HasSelection && _selectionAtFocus != (_caret, _anchor):
				_keepsSelection = true;
				break;
			default:
				MoveCaret(index, e.Modifiers.HasFlag(MgKeyModifiers.Shift));
				break;
		}
		_coalesceTyping = false;
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		if (_pressesClear)
		{
			_pressesClear = false;
			if (ClearButtonShows && ClearButtonBounds.Contains(e.Position))
				Replace(0, _text.Length, "", coalesce: false);
			return;
		}
		if (e.Buttons.HasFlag(MgPointerButtons.Secondary) && Root is not null)
		{
			e.Handled = true;
			ShowContextMenu(e.WindowPosition);
		}
	}

	/// <summary>
	/// The menu of a secondary click (or Shift+F10): the text's actions with the items of the context flyouts that apply
	/// (Apple: after them, Android: before them), or the text box's own flyout instead (Windows), as .NET MAUI's text
	/// inputs show them (<see cref="MgContextFlyouts.ForText"/>).
	/// </summary>
	void ShowContextMenu(Point position)
	{
		if (Root is not { } root)
			return;
		var (mode, flyouts) = MgContextFlyouts.ForText(this);
		switch (mode)
		{
			case MgTextMenuFlyouts.Replace:
				MgContextFlyouts.Show(root, MgContextFlyouts.Entries(flyouts), position);
				break;
			case MgTextMenuFlyouts.Merge:
				var items = MgContextFlyouts.Entries(flyouts);
				var entries = FlyoutItemsFirst
					? items.Append(MgMenuEntry.Separator).Concat(ContextMenuEntries()).ToList()
					: ContextMenuEntries().Append(MgMenuEntry.Separator).Concat(items).ToList();
				MgContextFlyouts.Show(root, MgContextFlyouts.Tidy(entries), position);
				break;
			default:
				MgContextFlyouts.Show(root, ContextMenuEntries(), position);
				break;
		}
	}

	static bool FlyoutItemsFirst => MgContextFlyouts.Style == MgContextFlyoutStyle.Android;

	/// <summary>Shift+F10 or the menu key: the menu opens under the caret.</summary>
	internal bool ShowContextMenuFromKeyboard()
	{
		if (Root is null)
			return false;
		var caret = ((IMgSemanticText)this).GetSemanticRangeBounds(SelectionEnd, 0);
		ShowContextMenu(caret is { } c ? new Point(c.X, c.Bottom) : ToRoot(new Point(Width / 2, Height / 2)));
		return true;
	}

	/// <summary>
	/// Undo, Cut, Copy, Paste, Delete and Select All (the same menu as WinForms NT's and WPF NT's text boxes), enabled
	/// as the undo history, the selection and the box allow.
	/// </summary>
	IReadOnlyList<MgMenuEntry> ContextMenuEntries()
	{
		var apple = OperatingSystem.IsMacOS() || OperatingSystem.IsIOS() || MgPlatform.IsApple;
		string Shortcut(string key) => apple ? "\u2318" + key : "Ctrl+" + key;
		var canCopy = HasSelection && !_isPassword;
		return
		[
			new MgMenuEntry { Text = "Undo", Shortcut = Shortcut("Z"), IsEnabled = _undo.Count > 0 && !_isReadOnly, Invoked = Undo },
			MgMenuEntry.Separator,
			new MgMenuEntry { Text = "Cut", Shortcut = Shortcut("X"), IsEnabled = canCopy && !_isReadOnly, Invoked = Cut },
			new MgMenuEntry { Text = "Copy", Shortcut = Shortcut("C"), IsEnabled = canCopy, Invoked = Copy },
			new MgMenuEntry { Text = "Paste", Shortcut = Shortcut("V"), IsEnabled = !_isReadOnly, Invoked = () => _ = PasteAsync(fromMenu: true) },
			new MgMenuEntry { Text = "Delete", Shortcut = apple ? "\u232b" : "Del", IsEnabled = HasSelection && !_isReadOnly, Invoked = DeleteSelection },
			MgMenuEntry.Separator,
			new MgMenuEntry { Text = "Select All", Shortcut = Shortcut("A"), IsEnabled = _text.Length > 0 && (SelectionStart > 0 || SelectionEnd < _text.Length), Invoked = () => Select(0, _text.Length) },
		];
	}

	protected override void OnPointerMoved(MgPointerEventArgs e)
	{
		if (_pressesClear || (!IsPressed && e.Buttons == MgPointerButtons.None))
			return;
		// A click's own jitter (and the move a click sends) isn't a drag: it would collapse a word or line selection.
		var dx = e.Position.X - _pressPosition.X;
		var dy = e.Position.Y - _pressPosition.Y;
		_dragged |= dx * dx + dy * dy >= 9;
		TouchMoved();
		if (!_dragged)
			return;
		var index = IndexAt(e.Position);
		if (_selectingLines)
		{
			var (lineStart, lineEnd) = _isMultiline ? LineAt(index) : (0, _text.Length);
			var (anchorStart, anchorEnd) = _isMultiline ? LineAt(_anchor) : (0, _text.Length);
			Select(index < _anchor ? anchorEnd : anchorStart, index < _anchor ? lineStart : lineEnd);
		}
		else if (_selectingWords)
		{
			var (start, end) = WordAt(index);
			var (anchorStart, anchorEnd) = WordAt(_anchor);
			Select(index < _anchor ? anchorEnd : anchorStart, index < _anchor ? start : end);
		}
		else
		{
			// A drag selects from where it began, not from the selection that the press kept
			if (_keepsSelection)
				MoveCaret(IndexAt(_pressPosition), extend: false);
			_keepsSelection = false;
			MoveCaret(index, extend: true);
		}
	}

	protected override void OnPointerWheel(MgPointerEventArgs e)
	{
		if (ScrollBy(e.WheelDelta.Y))
			e.Handled = true;
	}

	/// <summary>Scrolls a multiline field; false at its end.</summary>
	bool ScrollBy(double delta)
	{
		var scroll = Math.Clamp(_scrollY + delta, 0, MaxScrollY);
		if (MaxScrollY <= 0 || scroll == _scrollY)
			return false;
		_scrollY = scroll;
		Invalidate();
		return true;
	}

	double MaxScrollY => _isMultiline ? Math.Max(0, CurrentLayout.Size.Height - ContentRect.Height) : 0;

	// ── The remote backend's page (IMgPageScroll) ───────────────────────────

	Rect IMgPageScroll.ScrollViewport
	{
		get
		{
			// (as OnDraw clips the text)
			var content = ContentRect;
			var clip = Rect.FromLTRB(content.Left - 1, _padding.Top / 2, content.Right + 1, Height - _padding.Bottom / 2);
			return new Rect(ToRoot(clip.Location), clip.Size);
		}
	}

	Point IMgPageScroll.PageOffset => new(0, _scrollY);
	Size IMgPageScroll.PageRange => new(0, MaxScrollY);
	bool IMgPageScroll.TurnsWheel => false;
	double IMgPageScroll.SnapLength => 0;
	IEnumerable<Rect> IMgPageScroll.VisibleBars => [];
	IEnumerable<(bool Vertical, Rect Track, Rect Thumb)> IMgPageScroll.DragBars => [];
	bool IMgPageScroll.PanBy(bool vertical, double delta) => vertical && ScrollBy(delta);

	void IMgPageScroll.BeginPan()
	{
	}

	void IMgPageScroll.EndPan()
	{
	}

	// ── Keyboard ────────────────────────────────────────────────────────────

	protected override void OnKeyDown(MgKeyEventArgs e)
	{
		var shift = e.Shift;
		var command = e.Command;
		var word = e.WordModifier;
		var apple = OperatingSystem.IsMacOS() || OperatingSystem.IsIOS() || MgPlatform.IsApple;

		if (command && !e.Modifiers.HasFlag(MgKeyModifiers.Alt))
		{
			switch (e.Key.ToLowerInvariant())
			{
				case "a":
					Select(0, _text.Length);
					e.Handled = true;
					return;
				case "c":
					Copy();
					e.Handled = true;
					return;
				case "x":
					Cut();
					e.Handled = true;
					return;
				case "v":
					if (Root?.Host.Clipboard is IBrowserClipboard)
						return; // The browser pastes into its text input; the text arrives as text input.
					_ = PasteAsync();
					e.Handled = true;
					return;
				case "z":
					if (shift)
						Redo();
					else
						Undo();
					e.Handled = true;
					return;
				case "y" when !apple:
					Redo();
					e.Handled = true;
					return;
			}
		}

		switch (e.Key)
		{
			case "ArrowLeft":
			case "ArrowRight":
			{
				// Left and right move as drawn (visually, as AppKit and browsers do): across a right-to-left run the
				// caret still goes the way the arrow points. Words and line ends follow the line's direction.
				var right = e.Key == "ArrowRight";
				var forward = right != CaretLineIsRightToLeft();
				if (HasSelection && !shift)
					MoveCaret(forward ? SelectionEnd : SelectionStart, false);
				else if (apple && command)
					MoveCaret(forward ? LineAt(_caret).End : LineAt(_caret).Start, shift);
				else if (word)
					MoveCaret(forward ? NextWord(_caret) : PreviousWord(_caret), shift);
				else
					MoveCaret(CurrentLayout.MoveVisually(_caret, right ? 1 : -1), shift);
				break;
			}
			case "ArrowUp":
				if (!_isMultiline || (apple && command))
					MoveCaret(0, shift);
				else
					MoveCaret(VerticalMove(-1), shift);
				break;
			case "ArrowDown":
				if (!_isMultiline || (apple && command))
					MoveCaret(_text.Length, shift);
				else
					MoveCaret(VerticalMove(1), shift);
				break;
			case "Home":
				MoveCaret(command || !_isMultiline ? 0 : LineAt(_caret).Start, shift);
				break;
			case "End":
				MoveCaret(command || !_isMultiline ? _text.Length : LineAt(_caret).End, shift);
				break;
			case "Backspace":
				if (_isReadOnly)
					return;
				if (HasSelection)
					Replace(SelectionStart, SelectionEnd, "", coalesce: false);
				else if (_caret > 0)
					Replace(word ? PreviousWord(_caret) : apple && command ? LineAt(_caret).Start : PreviousCharacter(_caret), _caret, "", coalesce: false);
				break;
			case "Delete":
				if (_isReadOnly)
					return;
				if (HasSelection)
					Replace(SelectionStart, SelectionEnd, "", coalesce: false);
				else if (_caret < _text.Length)
					Replace(_caret, word ? NextWord(_caret) : NextCharacter(_caret), "", coalesce: false);
				break;
			case "Enter":
				if (_isMultiline && !_isReadOnly)
					InsertText("\n");
				else if (!_isMultiline)
					Completed?.Invoke(this, EventArgs.Empty);
				break;
			default:
				return;
		}
		e.Handled = true;
	}

	protected internal override void OnTextInput(string text)
	{
		if (_isReadOnly)
			return;
		if (_composition.Length > 0)
		{
			_composition = "";
			_layout = null;
		}
		if (!_isMultiline)
			text = text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
		InsertText(text);
	}

	protected internal override void OnCompositionChanged(string text, int cursor)
	{
		if (_isReadOnly)
			return;
		_composition = text;
		_compositionCursor = Math.Clamp(cursor, 0, text.Length);
		TextChanged();
		Root?.UpdateTextInputState();
	}

	// ── Editing ─────────────────────────────────────────────────────────────

	void InsertText(string text)
	{
		var room = _maxLength - (_text.Length - SelectionLength);
		if (room <= 0)
			return;
		if (text.Length > room)
			text = text[..room];
		Replace(SelectionStart, SelectionEnd, text, coalesce: text.Length == 1 && !char.IsWhiteSpace(text[0]));
	}

	void Replace(int start, int end, string text, bool coalesce)
	{
		if (!coalesce || !_coalesceTyping)
		{
			_undo.Add((_text, _caret));
			if (_undo.Count > 100)
				_undo.RemoveAt(0);
		}
		_redo.Clear();
		_coalesceTyping = coalesce;
		SetTextFromEdit(_text[..start] + text + _text[end..], start + text.Length);
	}

	void SetTextFromEdit(string text, int caret)
	{
		_text = text;
		_anchor = _caret = Math.Clamp(caret, 0, _text.Length);
		TextChanged();
		ResetBlink();
		EnsureCaretVisible();
		TextEdited?.Invoke(this, _text);
		SelectionChanged?.Invoke(this, EventArgs.Empty);
		Root?.UpdateTextInputState();
		if (_isMultiline)
			InvalidateLayout();
	}

	void Undo()
	{
		if (_undo.Count == 0 || _isReadOnly)
			return;
		_redo.Add((_text, _caret));
		var (text, caret) = _undo[^1];
		_undo.RemoveAt(_undo.Count - 1);
		_coalesceTyping = false;
		SetTextFromEdit(text, caret);
	}

	void Redo()
	{
		if (_redo.Count == 0 || _isReadOnly)
			return;
		_undo.Add((_text, _caret));
		var (text, caret) = _redo[^1];
		_redo.RemoveAt(_redo.Count - 1);
		_coalesceTyping = false;
		SetTextFromEdit(text, caret);
	}

	void Copy()
	{
		if (!HasSelection || _isPassword)
			return;
		_ = Root?.Host.Clipboard.SetTextAsync(_text[SelectionStart..SelectionEnd]);
	}

	void Cut()
	{
		if (!HasSelection || _isPassword || _isReadOnly)
			return;
		Copy();
		Replace(SelectionStart, SelectionEnd, "", coalesce: false);
	}

	// The menu's Delete: the selection only (the Delete key also removes the next character).
	void DeleteSelection()
	{
		if (!HasSelection || _isReadOnly)
			return;
		Replace(SelectionStart, SelectionEnd, "", coalesce: false);
	}

	/// <summary>Whether an input method is composing: its Enter confirms the text.</summary>
	internal bool IsComposing => _composition.Length > 0;

	/// <summary>Takes a paste in place of the text box (files, a picture); returns whether it did.</summary>
	internal Func<IMgClipboard, Task<bool>>? PasteOverride { get; set; }

	async Task PasteAsync(bool fromMenu = false)
	{
		if (_isReadOnly || Root?.Host.Clipboard is not { } clipboard)
			return;
		// A menu's Paste: no paste key told the browser to hand over the system clipboard, so it is read first.
		if (fromMenu)
			await clipboard.RefreshAsync();
		if (PasteOverride is { } paste && await paste(clipboard))
			return;
		var text = await clipboard.GetTextAsync();
		if (!string.IsNullOrEmpty(text))
			OnTextInput(text);
	}

	// ── Text navigation ─────────────────────────────────────────────────────

	// One grapheme cluster: an emoji ZWJ sequence, a flag, or a letter and its marks go as one.
	int PreviousCharacter(int index) => TextBoundaries.PreviousGrapheme(_text, index);

	int NextCharacter(int index) => TextBoundaries.NextGrapheme(_text, index);

	bool CaretLineIsRightToLeft()
	{
		var layout = CurrentLayout;
		return layout.Lines[layout.LineIndexOf(_caret)].IsRightToLeft;
	}

	static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '\'';

	int PreviousWord(int index)
	{
		var i = Math.Min(index, _text.Length);
		while (i > 0 && !IsWordChar(_text[i - 1]))
			i--;
		while (i > 0 && IsWordChar(_text[i - 1]))
			i--;
		return i;
	}

	int NextWord(int index)
	{
		var i = Math.Max(index, 0);
		while (i < _text.Length && !IsWordChar(_text[i]))
			i++;
		while (i < _text.Length && IsWordChar(_text[i]))
			i++;
		return i;
	}

	(int Start, int End) WordAt(int index)
	{
		if (_text.Length == 0 || _isPassword)
			return (0, _text.Length);
		index = Math.Clamp(index, 0, _text.Length);
		var probe = index < _text.Length ? index : index - 1;
		var wordy = IsWordChar(_text[probe]);
		var start = probe;
		while (start > 0 && IsWordChar(_text[start - 1]) == wordy && !char.IsWhiteSpace(_text[start - 1]) == !char.IsWhiteSpace(_text[probe]))
			start--;
		var end = probe + 1;
		while (end < _text.Length && IsWordChar(_text[end]) == wordy && !char.IsWhiteSpace(_text[end]) == !char.IsWhiteSpace(_text[probe]))
			end++;
		return (start, end);
	}

	/// <summary>The visual line around <paramref name="index"/>, without its trailing line break.</summary>
	(int Start, int End) LineAt(int index)
	{
		var layout = CurrentLayout;
		var line = layout.Lines[layout.LineIndexOf(index)];
		var end = line.End;
		while (end > line.Start && end <= _text.Length && (_text[end - 1] == '\n' || _text[end - 1] == '\r'))
			end--;
		return (line.Start, Math.Min(end, _text.Length));
	}

	int VerticalMove(int direction)
	{
		var layout = CurrentLayout;
		var content = ContentRect;
		var lineIndex = layout.LineIndexOf(_caret);
		var target = lineIndex + direction;
		if (target < 0)
			return 0;
		if (target >= layout.Lines.Count)
			return _text.Length;
		var caret = layout.CaretBounds(_caret, (float)content.Width);
		var line = layout.Lines[target];
		return Math.Clamp(layout.IndexAt(new Point(caret.X, line.Top + line.Height / 2), (float)content.Width), 0, _text.Length);
	}
}

/// <summary>
/// A clipboard where the platform's own paste delivers the text (the browser pastes into the host's hidden text input),
/// so text fields leave Ctrl/⌘+V to it instead of reading the clipboard themselves.
/// </summary>
public interface IBrowserClipboard : IMgClipboard
{
}
