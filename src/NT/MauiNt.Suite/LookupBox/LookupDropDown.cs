// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Modern;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Suite;

/// <summary>
/// The list of a <see cref="LookupBox"/> over the page, and a line below it with what can be done with all. It never has the
/// focus: the keyboard stays in the field.
/// </summary>
sealed class LookupDropDown : MgOverlay
{
	const double Pad = 4;
	const double GripSize = 16;
	const double Margin = 8;
	const double Distance = 3;

	readonly LookupBox _owner;
	readonly LookupSurface _field;
	readonly MgView _node;
	readonly List<LookupPart> _parts = [];
	LookupPart? _hot;
	LookupPart? _press;
	(Point Mouse, Size Size)? _sizing;
	Size? _size;
	Size _window;
	Rect _anchor;
	Rect _card;
	bool _above;
	bool _stale = true;

	internal LookupDropDown(LookupBox owner, LookupSurface field, IMauiContext context)
	{
		(_owner, _field) = (owner, field);
		_node = (MgView)owner.List.ToPlatform(context);
		_node.IsFocusable = false;
		KeepsFocus = true;
		HandlesInput = true;
		FlowDirection = field.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
		Add(_node);
	}

	public override bool IsModal => false;

	/// <summary>Where it is in the window.</summary>
	internal Rect Card => _card;

	/// <summary>Whether it is above the field: there is more room.</summary>
	internal bool IsAbove => _above;

	internal IReadOnlyList<LookupPart> Parts
	{
		get
		{
			EnsureParts();
			return _parts;
		}
	}

	static bool IsTouch => DeviceInfo.Idiom == DeviceIdiom.Phone || DeviceInfo.Idiom == DeviceIdiom.Tablet;

	bool HasLine => _owner.SelectionMode == LookupSelectionMode.Multiple || _owner.AllowNewItems;

	double LineHeight => HasLine ? Math.Max(IsTouch ? 44 : 0, _field.Painter.LineHeight + 16) : _owner.DropDownResizable ? GripSize : 0;

	internal void Close(bool keepsFocus)
	{
		if (Root is { } root)
		{
			// (the window gives the focus back to where it was, but the user has gone on)
			var focusable = _field.IsFocusable;
			_field.IsFocusable = keepsFocus && focusable;
			root.HideOverlay(this);
			_field.IsFocusable = focusable;
		}
		Remove(_node);
	}

	/// <summary>Items came or went, or others are selected.</summary>
	internal void Refresh()
	{
		_stale = true;
		Invalidate();
	}

	/// <summary>The field was drawn: the list goes with it when it has another place.</summary>
	internal void Follow()
	{
		if (Root is not { } root || _card.IsEmpty || _field.BoundsInRoot() == _anchor)
			return;
		root.RequestAnimationFrame(_ => Root?.InvalidateLayout());
		Invalidate();
	}

	// ── Places ─

	public override void Layout(Size windowSize)
	{
		Frame = new Rect(Point.Zero, windowSize);
		var safe = SafeBounds(windowSize);
		_anchor = _field.BoundsInRoot();
		if (!_field.IsSeen || !_anchor.IntersectsWith(safe))
		{
			_owner.Dispatcher.Dispatch(() =>
			{
				if (Root is not null)
					_owner.SetOpen(false);
			});
			return;
		}
		double below = safe.Bottom - _anchor.Bottom - Distance - Margin, above = _anchor.Top - safe.Top - Distance - Margin;
		if (_size is not { } size)
		{
			size = _size ??= FirstSize();
			_above = size.Height > below && above > below;
		}
		else if (_window != windowSize)
			_above = size.Height > below && above > below;
		_window = windowSize;
		var width = Math.Max(1, Math.Min(Math.Max(size.Width, _anchor.Width), safe.Width - (Margin * 2)));
		// (it stays a list over the page, not a page of its own)
		var height = Math.Max(1, Math.Min(Math.Min(size.Height, safe.Height * 0.72), Math.Max(80, _above ? above : below)));
		var left = Math.Clamp(IsRightToLeft ? _anchor.Right - width : _anchor.Left, safe.Left, Math.Max(safe.Left, safe.Right - width));
		_card = new Rect(left, _above ? _anchor.Top - Distance - height : _anchor.Bottom + Distance, width, height);
		var list = new Rect(_card.X + 1 + Pad, _card.Y + 1 + Pad, Math.Max(0, _card.Width - 2 - (Pad * 2)), Math.Max(0, _card.Height - 2 - LineHeight - (HasLine ? Pad : Pad * 2)));
		((IView)_owner.List).Measure(list.Width, list.Height);
		((IView)_owner.List).Arrange(list);
		_stale = true;
	}

	/// <summary>All columns, and as many rows as there can be.</summary>
	Size FirstSize()
	{
		if (_owner.DropDownResizable && _owner.ListSize is { } own)
			return own;
		var most = Math.Max(1, _owner.MaxDropDownItems);
		var count = _owner.SearchProvider is null ? _owner.CountItems(most) : most;
		if (_owner.CurrentSearch is not null)
			// It opened with a search: there can be more when the user takes letters away.
			count = Math.Min(most, Math.Max(count, 5));
		var list = _owner.List.Surface!.SizeFor(count);
		return new Size(_owner.DropDownWidth > 0 && double.IsFinite(_owner.DropDownWidth) ? _owner.DropDownWidth : Math.Min(list.Width + 2 + (Pad * 2), 900), list.Height + LineHeight + 2 + (HasLine ? Pad : Pad * 2));
	}

	/// <summary>The texts and the state of what is below the list.</summary>
	void EnsureParts()
	{
		if (!_stale)
			return;
		_stale = false;
		_parts.Clear();
		var painter = _field.Painter;
		var grip = _owner.DropDownResizable && !_above;
		if (HasLine)
		{
			double left = _card.X + 1 + Pad, right = _card.Right - 1 - (grip ? GripSize : Pad), top = _card.Bottom - 1 - LineHeight + 4, height = LineHeight - 7;
			if (_owner.SelectionMode == LookupSelectionMode.Multiple && _owner.List.Rows.Count > 0)
				left += Put(LookupPartKind.All, SuiteText.Get("Lookup_All"), atEnd: false, _owner.AllState);
			if (_owner.SelectionMode == LookupSelectionMode.Multiple && _owner.SelectedCount > 0)
				right -= Put(LookupPartKind.Selected, SuiteText.Format("Lookup_Selected", _owner.SelectedCount), atEnd: true);
			if (_owner.NewText is { } added)
				Put(LookupPartKind.New, SuiteText.Format("Lookup_New", added), atEnd: false);

			double Put(LookupPartKind kind, string text, bool atEnd, bool? state = false)
			{
				double natural = painter.WidthOf(kind, text), width = Math.Min(natural, Math.Max(0, right - left));
				_parts.Add(new(kind, Mirror(new Rect(atEnd ? right - width : left, top, width, height)), text) { State = state, IsCut = width < natural - 1 });
				return width + 2;
			}
		}
		if (grip)
			_parts.Add(new(LookupPartKind.Grip, Mirror(new Rect(_card.Right - 1 - GripSize, _card.Bottom - 1 - GripSize, GripSize, GripSize))));

		Rect Mirror(Rect place) => IsRightToLeft ? new Rect(_card.X + _card.Right - place.Right, place.Y, place.Width, place.Height) : place;
	}

	// ── Drawing ─

	protected override bool DrawsDefaultFocusRing => false;

	protected override void DrawBackground(MgCanvas canvas)
	{
		if (_card.IsEmpty)
			return;
		EnsureParts();
		var theme = MgTheme.Current;
		var radius = Math.Min(theme.PopupCornerRadius, 12);
		var card = MgPaints.RoundRect(_card, radius);
		var (back, ink) = (_field.Painter.Popup, LookupPainter.Ink(_owner));
		canvas.DrawRoundRect(card, new RenderPaint { IsAntialias = true, ImageFilter = RenderImageFilter.CreateDropShadowOnly(0, 4, 10, 10, new RenderColor(0, 0, 0, 0x40)) });
		canvas.DrawRoundRect(card, TreeDataGridSurface.Fill(back));
		if (HasLine)
		{
			var line = new Rect(_card.X, _card.Bottom - 1 - LineHeight, _card.Width, LineHeight + 1);
			var save = canvas.Save();
			canvas.ClipRect(line.ToRenderRect());
			canvas.DrawRoundRect(card, TreeDataGridSurface.Fill(TreeDataGridSurface.Mix(ink, back, ModernTheme.IsDark ? 0.07 : 0.04)));
			canvas.RestoreToCount(save);
			canvas.DrawRect(new Rect(line.X, line.Y, line.Width, 1).ToRenderRect(), TreeDataGridSurface.Flat(TreeDataGridSurface.Mix(ink, back, 0.12)));
		}
		canvas.DrawRoundRect(MgPaints.RoundRect(_card.Inflate(-0.5, -0.5), radius), new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = 1, StrokeJoin = RenderStrokeJoin.Round, Color = theme.Outline.WithOpacity(0.7) });
		foreach (var part in _parts)
			_field.Painter.Draw(canvas, part, _hot?.Kind == part.Kind, false, 1);
	}

	// ── The mouse and a finger ─

	/// <summary>Everything but the field: a press beside the list only closes it.</summary>
	protected override bool HitTestSelf(Point point) => _card.Contains(point) || !_field.BoundsInRoot().Contains(ToRoot(point));

	LookupPart? PartAt(Point point)
	{
		EnsureParts();
		foreach (var part in _parts)
		{
			if (part.Bounds.Inflate(0, 3).Contains(point))
				return part;
		}
		return null;
	}

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		e.Handled = true;
		_press = null;
		if (!_card.Contains(e.Position))
		{
			_owner.SetOpen(false);
			return;
		}
		if (e.Device == MgPointerDevice.Mouse && e.Buttons != MgPointerButtons.Primary || PartAt(e.Position) is not { } part)
			return;
		if (part.Kind == LookupPartKind.Grip)
			_sizing = (e.Position, _card.Size);
		else
			_press = part;
	}

	protected override void OnPointerMoved(MgPointerEventArgs e)
	{
		if (_sizing is not { } sizing)
		{
			var part = e.Device == MgPointerDevice.Mouse ? PartAt(e.Position) : null;
			Cursor = part is { Kind: LookupPartKind.Grip } ? MgCursor.Move : MgCursor.Default;
			if (part != _hot)
			{
				_hot = part;
				Invalidate();
			}
			return;
		}
		var wider = (e.Position.X - sizing.Mouse.X) * (IsRightToLeft ? -1 : 1);
		_size = _owner.ListSize = new Size(Math.Max(120, sizing.Size.Width + wider), Math.Max(80, sizing.Size.Height + e.Position.Y - sizing.Mouse.Y));
		Root?.InvalidateLayout();
		Invalidate();
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		_sizing = null;
		var press = _press;
		_press = null;
		if (press is { } part && PartAt(e.Position)?.Kind == part.Kind)
			_owner.OnPartPressed(part, onClose: false);
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e)
	{
		base.OnPointerCanceled(e);
		_sizing = null;
		_press = null;
	}

	protected override void OnPointerExited(MgPointerEventArgs e)
	{
		base.OnPointerExited(e);
		_hot = null;
		Invalidate();
	}

	/// <summary>At the end of the list the page below doesn't scroll; beside it, it would scroll away under the list.</summary>
	protected override void OnPointerWheel(MgPointerEventArgs e)
	{
		e.Handled = true;
		if (!_card.Contains(e.Position))
			_owner.SetOpen(false);
	}

	public override bool DismissOnEscape()
	{
		_owner.SetOpen(false);
		return true;
	}

	// ── Screen readers ─

	protected override void AddVirtualSemantics(List<MgVirtualSemantic> items)
	{
		foreach (var part in Parts)
		{
			if (part.Kind != LookupPartKind.Grip)
				items.Add(LookupSurface.SemanticOf(part, this, _owner));
		}
	}

	protected override bool OnVirtualSemanticAction(int index, MgSemanticAction action)
	{
		if (action != MgSemanticAction.Activate || index >= Parts.Count || _parts[index].Kind == LookupPartKind.Grip)
			return false;
		_owner.OnPartPressed(_parts[index], onClose: false);
		return true;
	}
}

/// <summary>The list of a <see cref="LookupBox"/>: a tree grid that leaves the focus in the field and has check boxes for several items.</summary>
sealed class LookupGrid : TreeDataGrid
{
	readonly LookupBox _owner;

	internal LookupGrid(LookupBox owner)
	{
		_owner = owner;
		GridLines = TreeDataGridLines.None;
		IsReadOnly = true;
		RowActivationGestures = TreeDataGridActivationGestures.None;
		SelectionMode = TreeDataGridSelectionMode.Single;
		PreserveSelectionOnSourceReset = false;
	}

	internal override bool LeavesFocus => true;

	internal override bool HasRowChecks => _owner?.SelectionMode == LookupSelectionMode.Multiple;

	internal override bool IsRowChecked(TreeDataGridRow row) => _owner.IsSelected(row.Item);

	internal override bool IsRowUsable(TreeDataGridRow row) => _owner.IsUsable(row.Item);

	internal override void OnRowClicked(TreeDataGridRow row) => _owner.OnRowClicked(row);

	internal override Color? OwnBack => _owner.Field?.Painter.Popup;

	/// <summary>What was searched for gets another background.</summary>
	internal override IEnumerable<(int Start, int Length)> MarksOf(TreeDataGridColumn column, string text)
		=> _owner.CurrentSearch is { } search && column.Definition.IsTextSearchEnabled ? search.PartsOf(text) : [];

	/// <summary>The colors of a box with a check mark: its back, its border and the accent.</summary>
	internal (Color Back, Color Border, Color Accent) CheckColors => TreeDataGridSurface.CheckColorsOf(this);

	/// <summary>The row that Enter takes.</summary>
	internal TreeDataGridRow? CurrentItem => ActualSource.SelectedRows is [{ Index: >= 0 } row] ? row : null;

	internal void SetCurrent(TreeDataGridRow? row)
	{
		if (row is not null && ScrollIntoView(row))
		{
			ActualSource.SelectRows([row]);
			ActualSource.CurrentRow = row;
			return;
		}
		ActualSource.ClearSelection();
		ActualSource.CurrentRow = null;
		Surface?.ScrollToTop();
	}

	internal void TakeKey(TreeDataGridKey key)
	{
		Surface?.EnsureLayout();
		Controller.KeyDown(key, default);
	}

	internal void TypeText(string text) => Controller.Type(text);
}
