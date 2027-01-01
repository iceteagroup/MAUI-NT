// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Globalization;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Suite;

/// <summary>What a <see cref="LookupBox"/> shows: a text box of the theme, with tokens before its text and buttons after it.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class LookupSurface : MgTextBoxView
{
	const double Inset = 5;
	const double Gap = 4;
	const double TextInset = 12;
	const double UsualWidth = 160;
	const double Slop = 8;
	const double Caret = 12;

	/// <summary>The places of everything for a width.</summary>
	sealed record FieldLayout(double Width, List<LookupPart> Parts, int Tokens, int Lines, double TextStart, double TextEnd);

	readonly LookupBox _owner;
	readonly LookupPainter _painter;
	FieldLayout _layout = new(0, [], 0, 1, TextInset, TextInset);
	LookupPart? _hot;
	bool _hotClose;
	bool _isComposing;
	(LookupPart? Part, bool OnClose, Point At)? _press;
	IDispatcherTimer? _toolTipTimer;
	MgToolTip? _toolTip;

	internal LookupSurface(LookupBox owner)
	{
		_owner = owner;
		_painter = new LookupPainter(owner);
		Semantics.Role = MgSemanticRole.ComboBox;
		TextEdited += (_, text) => _owner.OnUserText(text);
		OnFontChanged();
		OnWritableChanged();
		ShowText();
	}

	internal LookupPainter Painter => _painter;

	internal int TokenCount => _layout.Tokens;

	/// <summary>Whether it is in a window, and nothing that it is in is hidden.</summary>
	internal bool IsSeen
	{
		get
		{
			for (MgView? view = this; view is not null; view = view.Parent)
			{
				if (!view.IsVisible || view.Opacity <= 0)
					return false;
			}
			return Root is not null && Width > 0 && Height > 0;
		}
	}

	static bool IsTouch => DeviceInfo.Idiom == DeviceIdiom.Phone || DeviceInfo.Idiom == DeviceIdiom.Tablet;

	protected override void OnAttached()
	{
		base.OnAttached();
		_owner.OnAttached();
	}

	protected override void OnDetached()
	{
		HideToolTip();
		_press = null;
		_owner.OnDetached();
		base.OnDetached();
	}

	// ── The text ─

	internal void OnFontChanged()
	{
		Font = new Microsoft.Maui.Font().WithSize(_owner.FontSize > 0 ? _owner.FontSize : 0) is var font && string.IsNullOrEmpty(_owner.FontFamily) ? font : Microsoft.Maui.Font.OfSize(_owner.FontFamily, font.Size);
		TextColor = _owner.TextColor;
		Refresh();
	}

	internal void OnWritableChanged()
	{
		IsReadOnly = !_owner.CanWrite;
		Cursor = _owner.CanWrite || _owner.IsReadOnly ? MgCursor.IBeam : MgCursor.Default;
		Root?.UpdateTextInputState();
		Refresh();
	}

	/// <summary>Without writing there is no soft keyboard either: letters come as keys.</summary>
	public override bool AcceptsTextInput => _owner?.CanWrite != false;

	internal void ShowText()
	{
		if (Text == _owner.Written)
			return;
		Text = _owner.Written;
		if (IsFocused)
			SelectAll();
		else
			SemanticSetTextSelection(0, 0);
	}

	internal void SelectAll() => SemanticSetTextSelection(0, Text.Length);

	internal void MoveToEnd() => SemanticSetTextSelection(Text.Length, 0);

	protected override void OnFocusChanged(bool focused)
	{
		base.OnFocusChanged(focused);
		if (focused)
		{
			_owner.OnFocused();
			return;
		}
		_isComposing = false;
		// Its own menu, or a dialog of the application: what was written stays.
		for (var view = Root?.FocusedView; view is not null; view = view.Parent)
		{
			if (view is MgOverlay overlay && !overlay.IsAncestorOf(this))
				return;
		}
		_owner.Leave();
		SemanticSetTextSelection(0, 0);
	}

	protected override void OnTextInput(string text)
	{
		_isComposing = false;
		if (!IsReadOnly && _owner.SelectionMode == LookupSelectionMode.Multiple && text.AsSpan().TrimEnd().ContainsAny('\n', '\r', '\t'))
		{
			// A text box of one line would make spaces of what is between several items.
			var written = string.Concat(Text.AsSpan(0, SelectionStart), text, Text.AsSpan(SelectionStart + SelectionLength));
			Text = written;
			_owner.OnUserText(written);
			return;
		}
		base.OnTextInput(text);
	}

	protected override void OnCompositionChanged(string text, int cursor)
	{
		_isComposing = text.Length > 0;
		base.OnCompositionChanged(text, cursor);
	}

	protected override void OnKeyDown(MgKeyEventArgs e)
	{
		HideToolTip();
		// (the keys of an input method are its own)
		if (!_isComposing && _owner.OnBoxKey(e))
			e.Handled = true;
		else
			base.OnKeyDown(e);
	}

	// ── Places ─

	double OneLine => Math.Max(MgTheme.Current.ControlHeight, _painter.LineHeight + 16);

	double TokenHeight => Math.Max(12, Math.Min(OneLine - 8, _painter.LineHeight + 7));

	/// <summary>As high as its lines of tokens.</summary>
	public override Size Measure(double widthConstraint, double heightConstraint)
	{
		if (_owner is null)
			return base.Measure(widthConstraint, heightConstraint);
		// Where the field doesn't fill its place, the lines are those of the width that it gets.
		var fills = double.IsFinite(widthConstraint) && (_owner.HorizontalOptions.Alignment == LayoutAlignment.Fill || _owner.WidthRequest >= 0);
		var width = fills ? widthConstraint : Math.Min(widthConstraint, Math.Max(UsualWidth, _owner.MinimumWidthRequest));
		var lines = LayOut(width).Lines;
		return new Size(fills ? Math.Min(width, UsualWidth) : width, Math.Min(heightConstraint, OneLine + ((lines - 1) * (TokenHeight + Gap))));
	}

	protected override void OnSizeChanged()
	{
		base.OnSizeChanged();
		Refresh();
	}

	protected override void OnThemeChanged()
	{
		base.OnThemeChanged();
		_painter?.Forget();
		Refresh();
	}

	/// <summary>Something else is selected, or looks different.</summary>
	internal void Refresh()
	{
		if (_painter is null)
			return;
		Placeholder = _owner.SelectedCount == 0 ? _owner.PlaceholderText ?? "" : "";
		if (Width > 0)
		{
			var lines = _layout.Lines;
			_layout = LayOut(Width);
			var above = (_layout.Lines - 1) * (TokenHeight + Gap);
			var (start, end) = (_layout.TextStart, Width - _layout.TextEnd);
			var padding = IsRightToLeft ? new Thickness(end, above, start, 0) : new Thickness(start, above, end, 0);
			if (Padding != padding)
				Padding = padding;
			if (lines != _layout.Lines)
				((IView)_owner).InvalidateMeasure();
		}
		else
			((IView)_owner).InvalidateMeasure();
		_hot = null;
		Invalidate();
	}

	/// <summary>Finds the place of every part. The height follows the lines of tokens.</summary>
	FieldLayout LayOut(double width)
	{
		_painter.IsRightToLeft = IsRightToLeft;
		List<LookupPart> parts = [];
		double oneLine = OneLine, height = TokenHeight, first = Math.Round((oneLine - height) / 2), x = 0;
		var (line, count, shown) = (0, _owner.SelectedCount, 0);
		var button = Math.Min(Math.Max(24, height), Math.Max(0, width - 2));
		var end = width - Inset - button;
		List<LookupPart> buttons = [new(LookupPartKind.Button, new Rect(end, first, button, height))];
		if (_owner.CanClear)
		{
			end -= LookupPart.CloseWidth + 2;
			buttons.Insert(0, new(LookupPartKind.Clear, new Rect(end, first, LookupPart.CloseWidth, height)));
		}
		var room = Math.Max(0, end - Inset - 2);
		var write = _owner.CanWrite ? Math.Min(52, room / 3) : 0;
		var most = Math.Max(1, _owner.MaxTokenLines);
		if (_owner.SelectionMode == LookupSelectionMode.Multiple && count > 0)
		{
			if (_owner.SelectionDisplay == LookupSelectionDisplay.Tokens)
			{
				for (var i = 0; i < count; i++)
				{
					var (text, closes) = (_owner.SelectedText(i), _owner.CanRemove);
					double natural = _painter.WidthOf(LookupPartKind.Token, text, closes), wanted = Math.Min(room, natural);
					var after = i < count - 1 ? MoreWidth(count - i - 1) + Gap : 0;
					if (x > 0 && line < most - 1 && x + wanted > room)
						(x, line) = (0, line + 1);
					var free = room - x - (line == most - 1 ? write + after : 0);
					if (wanted > free)
					{
						// The first one is made narrower, the others are counted.
						if (x > 0 || free < 40)
						{
							var rest = count - i;
							var wide = Math.Max(0, Math.Min(MoreWidth(rest), room - x));
							parts.Add(new(LookupPartKind.More, new Rect(Inset + x, TopOf(line), wide, height), MoreText(rest)));
							x += wide + Gap;
							break;
						}
						wanted = free;
					}
					parts.Add(new(LookupPartKind.Token, new Rect(Inset + x, TopOf(line), wanted, height), text, i) { HasClose = closes, IsCut = wanted < natural - 1 });
					shown++;
					x += wanted + Gap;
				}
				// (what is written gets a line of its own only when it needs it)
				var needed = _owner.CanWrite ? _owner.Written.Length == 0 ? Caret : Math.Min(room, _painter.WidthOf(LookupPartKind.Summary, _owner.Written) + Caret) : 0;
				if (x > 0 && room - x < needed && line < most - 1)
					(x, line) = (0, line + 1);
			}
			else
			{
				var text = _owner.SelectionDisplay == LookupSelectionDisplay.Count && count > 1 ? SuiteText.Format("Lookup_Count", count)
					: string.Join(", ", Enumerable.Range(0, Math.Min(count, 50)).Select(_owner.SelectedText));
				var wanted = Math.Max(0, Math.Min(room - write - TextInset + Inset, _painter.WidthOf(LookupPartKind.Summary, text)));
				parts.Add(new(LookupPartKind.Summary, new Rect(TextInset - 2, TopOf(0), wanted, height), text));
				x = wanted + TextInset - Inset;
			}
		}
		parts.AddRange(buttons);
		if (IsRightToLeft)
			parts = [.. parts.Select(p => p with { Bounds = new Rect(width - p.Bounds.Right, p.Bounds.Y, p.Bounds.Width, p.Bounds.Height) })];
		return new(width, parts, shown, line + 1, x > 0 ? Inset + x + 2 : Math.Min(TextInset, width), end);

		double TopOf(int line) => first + (line * (height + Gap));
		double MoreWidth(int rest) => _painter.WidthOf(LookupPartKind.More, MoreText(rest));
	}

	static string MoreText(int count) => "+" + count.ToString("N0", CultureInfo.CurrentCulture);

	LookupPart? PartAt(Point point, bool finger)
	{
		var slack = finger || IsTouch ? 6 : 0;
		LookupPart? near = null;
		foreach (var part in _layout.Parts)
		{
			if (part.Kind == LookupPartKind.Summary)
				continue;
			// (the button goes to the edge)
			var bounds = part.Kind == LookupPartKind.Button ? IsRightToLeft ? Rect.FromLTRB(0, 0, part.Bounds.Right, Height) : Rect.FromLTRB(part.Bounds.X, 0, Width, Height) : part.Bounds;
			if (bounds.Contains(point))
				return part;
			if (slack > 0 && bounds.Inflate(0, slack).Contains(point))
				near ??= part;
		}
		return near;
	}

	bool IsOnClose(LookupPart part, Point point, bool finger) => part.HasClose && part.CloseBounds(IsRightToLeft).Inflate(finger ? 6 : 0, 8).Contains(point);

	// ── Drawing ─

	protected override void OnDraw(MgCanvas canvas)
	{
		var opacity = IsEffectivelyEnabled ? 1 : MgTheme.Current.DisabledOpacity;
		foreach (var part in _layout.Parts)
		{
			var hot = _hot is { } over && over.Kind == part.Kind && over.Index == part.Index && IsEffectivelyEnabled;
			_painter.Draw(canvas, part, hot, hot && _hotClose, opacity);
		}
		base.OnDraw(canvas);
		_owner.DropDown?.Follow();
	}

	// ── The mouse and a finger ─

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		HideToolTip();
		_press = null;
		var finger = e.Device != MgPointerDevice.Mouse;
		var part = PartAt(e.Position, finger);
		if (e.Buttons == MgPointerButtons.Secondary && !finger)
		{
			if (part is null && _owner.CanWrite)
				base.OnPointerPressed(e);
			return;
		}
		if (part is { } pressed)
		{
			e.Handled = true;
			var onClose = IsOnClose(pressed, e.Position, finger);
			// (a finger may begin to scroll the page with it)
			if (finger)
				_press = (pressed, onClose, e.Position);
			else
				_owner.OnPartPressed(pressed, onClose);
			return;
		}
		if (finger)
			_press = (null, false, e.Position);
		if (_owner.CanWrite || _owner.IsReadOnly)
			base.OnPointerPressed(e);
		e.Handled = true;
		if (!finger)
			_owner.OnTextPressed(finger: false);
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		var press = _press;
		_press = null;
		if (press?.Part is null && !(e.Buttons.HasFlag(MgPointerButtons.Secondary) && !_owner.CanWrite))
			base.OnPointerReleased(e);
		if (press is not { } down || Math.Max(Math.Abs(e.Position.X - down.At.X), Math.Abs(e.Position.Y - down.At.Y)) > Slop)
			return;
		if (down.Part is { } part)
			_owner.OnPartPressed(part, down.OnClose);
		else
			_owner.OnTextPressed(finger: true);
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e)
	{
		_press = null;
		base.OnPointerCanceled(e);
	}

	protected override void OnPointerMoved(MgPointerEventArgs e)
	{
		if (!IsPressed)
			Hover(e);
		if (_press?.Part is null)
			base.OnPointerMoved(e);
	}

	void Hover(MgPointerEventArgs e)
	{
		var part = IsEffectivelyEnabled ? PartAt(e.Position, finger: false) : null;
		var onClose = part is { } over && IsOnClose(over, e.Position, finger: false);
		if (part == _hot && onClose == _hotClose)
			return;
		if (part != _hot)
			ToolTipLater(part, e.WindowPosition);
		(_hot, _hotClose) = (part, onClose);
		var cursor = part is null && (_owner.CanWrite || _owner.IsReadOnly) ? MgCursor.IBeam : MgCursor.Default;
		if (Cursor != cursor)
			Cursor = cursor;
		Invalidate();
	}

	protected override void OnPointerExited(MgPointerEventArgs e)
	{
		base.OnPointerExited(e);
		HideToolTip();
		_hot = null;
		Invalidate();
	}

	/// <summary>The whole text of a token that is cut off.</summary>
	void ToolTipLater(LookupPart? part, Point window)
	{
		HideToolTip();
		if (part is not { IsCut: true } token || Dispatcher.GetForCurrentThread()?.CreateTimer() is not { } timer)
			return;
		_toolTipTimer = timer;
		timer.Interval = TimeSpan.FromMilliseconds(600);
		timer.IsRepeating = false;
		timer.Tick += (_, _) =>
		{
			if (_toolTipTimer == timer && _hot == token && Root is { } root)
				root.ShowOverlay(_toolTip = new MgToolTip(token.Text, window));
		};
		timer.Start();
	}

	void HideToolTip()
	{
		_toolTipTimer?.Stop();
		_toolTipTimer = null;
		var shown = _toolTip;
		_toolTip = null;
		shown?.Root?.HideOverlay(shown);
	}

	// ── Screen readers ─

	protected override bool? SemanticExpanded => _owner.IsDropDownOpen;

	protected override string? SemanticValue => _owner.ShownValue;

	protected override bool SemanticSetText(string text) => !IsReadOnly && IsEffectivelyEnabled && (_owner.TakeText(text) || base.SemanticSetText(text));

	protected override bool OnSemanticAction(MgSemanticAction action)
	{
		switch (action)
		{
			case MgSemanticAction.Expand or MgSemanticAction.Collapse:
				_owner.SetOpen(action == MgSemanticAction.Expand);
				return true;
			case MgSemanticAction.Activate when !_owner.IsReadOnly:
				Root?.Focus(this);
				_owner.SetOpen(!_owner.IsDropDownOpen);
				return true;
			default:
				return base.OnSemanticAction(action);
		}
	}

	IEnumerable<LookupPart> SpokenParts => _layout.Parts.Where(p => p.Kind != LookupPartKind.Summary);

	protected override void AddVirtualSemantics(List<MgVirtualSemantic> items)
	{
		if (Root is null)
			return;
		foreach (var part in SpokenParts)
			items.Add(SemanticOf(part, this, _owner));
	}

	internal static MgVirtualSemantic SemanticOf(LookupPart part, MgView view, LookupBox owner)
	{
		var (a, b) = (view.ToRoot(part.Bounds.Location), view.ToRoot(new Point(part.Bounds.Right, part.Bounds.Bottom)));
		var token = part.Kind == LookupPartKind.Token;
		return new MgVirtualSemantic(token ? MgSemanticRole.ListItem : part.Kind == LookupPartKind.All ? MgSemanticRole.CheckBox : MgSemanticRole.Button, part.SpokenName(owner),
			new Rect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y)), token ? true : null)
		{
			Enabled = view.IsEffectivelyEnabled && !owner.IsReadOnly,
			Checked = part.Kind == LookupPartKind.All ? part.State == true : null,
			Value = part.Kind == LookupPartKind.All && part.State is null ? SuiteText.Get("PartlyChecked") : null,
			Hint = part.HasClose ? SuiteText.Get("Lookup_Remove") : null,
			CollectionItem = token ? new MgSemanticCollectionItem(part.Index, owner.SelectedCount) : null,
			IsFocused = token && view.IsFocused && owner.CurrentToken == part.Index,
		};
	}

	protected override bool OnVirtualSemanticAction(int index, MgSemanticAction action)
	{
		if (action != MgSemanticAction.Activate || SpokenParts.Skip(index).Take(1).ToArray() is not [var part])
			return false;
		_owner.OnPartPressed(part, onClose: true);
		return true;
	}
}
