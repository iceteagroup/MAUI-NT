// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Globalization;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Suite;

// The mouse, a finger, the keyboard and screen readers.
public sealed partial class TreeDataGridSurface
{
	const double Slop = 8;
	const double ScrollEdge = 40;

	sealed class Press
	{
		internal required TreeDataGridHitTestInfo Hit;
		internal required Point Origin;
		internal required Point Offset;
		internal required TreeDataGridModifiers Keys;
		internal required bool Finger;
		internal long Time = Environment.TickCount64;
		internal int Clicks;
		internal bool WasSelected;
		internal bool SelectsLater;
		internal bool SelectsCells;
		internal bool IsPassive;
		internal bool Moved;
		internal double Width;
	}

	TreeDataGridHitTestInfo _hot;
	bool _byKeyboard;
	bool _showsColumn;
	Press? _press;
	IDispatcherTimer? _holdTimer;

	static TreeDataGridModifiers Modifiers(MgKeyModifiers keys)
		=> new(keys.HasFlag(MgKeyModifiers.Shift), keys.HasFlag(MgPlatform.IsApple || OperatingSystem.IsMacOS() ? MgKeyModifiers.Meta : MgKeyModifiers.Control), keys.HasFlag(MgKeyModifiers.Alt));

	bool CanDrag => _grid.CanUserReorderRows || _grid.AsksForDrag;

	/// <summary>A click into a view of a cell, such as a button: its row is selected as well.</summary>
	protected override void OnPreviewPointerPressed(MgPointerEventArgs e)
	{
		base.OnPreviewPointerPressed(e);
		if (e.Device != MgPointerDevice.Mouse || !_grid.IsEnabled)
			return;
		var position = e.GetPosition(this);
		if (HitTest(position) is not { } under || under == this || (_editorNode is { } editor && (under == editor || editor.IsAncestorOf(under))))
			return;
		for (var node = under; node is not null && node != this; node = node.Parent)
		{
			if (!node.IsFocusable)
				continue;
			if (Controller.EndEdit(cancel: false) && PartAt(position, false) is { Row: { } row } hit && !(hit.Column is null ? row.IsSelected : Rows.IsCellSelected(row, hit.Column.Definition)))
				Rows.UserSelect(row, hit.Column?.Definition, toggle: false, extend: false);
			return;
		}
	}

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		StopHold();
		HideToolTip();
		_press = null;
		var finger = e.Device != MgPointerDevice.Mouse;
		if (!_grid.IsEnabled)
			return;
		if (!Controller.EndEdit(cancel: false))
		{
			// The text can't become a value: that comes first.
			if (_editorNode is { } editor && Fields(editor).FirstOrDefault() is { } field)
				Root?.Focus(field);
			e.Handled = true;
			return;
		}
		_byKeyboard = _showsColumn = false;
		var hit = PartAt(e.Position, finger);
		if (e.Buttons.HasFlag(MgPointerButtons.Secondary) && !finger)
		{
			// The menu is for what is under it, as in a file manager. The press goes on to open it.
			if (hit.Row is { } under && !(hit.Column is null ? under.IsSelected : Rows.IsCellSelected(under, hit.Column.Definition)))
				Rows.UserSelect(under, hit.Column?.Definition, toggle: false, extend: false);
			return;
		}
		if (hit.Area == TreeDataGridHitTestArea.ColumnResizeGrip && (finger || e.Buttons == MgPointerButtons.Primary))
		{
			e.Handled = true;
			if (e.ClickCount == 2)
			{
				// As wide as what is in view.
				hit.Column!.Width = TreeDataGridLength.Auto;
				ForgetSizes(hit.Column);
				return;
			}
			_press = new Press { Hit = hit, Origin = e.Position, Offset = ScrollOffset, Keys = default, Finger = finger, Clicks = 1, Width = ((ITreeDataGridViewColumn)hit.Column!).ActualWidth };
			return;
		}
		// The scroll bar, or the start of a scroll.
		base.OnPointerPressed(e);
		if (e.Handled && !finger || !finger && e.Buttons != MgPointerButtons.Primary)
			return;
		e.Handled = true;
		if (hit.Area == TreeDataGridHitTestArea.None)
			return;
		var keys = Modifiers(e.Modifiers);
		_press = new Press { Hit = hit, Origin = e.Position, Offset = ScrollOffset, Keys = keys, Finger = finger, Clicks = e.ClickCount % 2 == 0 ? 2 : 1, IsPassive = IsIgnored(e.Position) };
		if (hit.Row is not { } row)
			return;
		var column = hit.Column?.Definition;
		_press.WasSelected = column is null ? row.IsSelected : Rows.IsCellSelected(row, column);
		if (finger)
		{
			_press.SelectsLater = true;
			if (CanDrag && hit.Area is TreeDataGridHitTestArea.Cell or TreeDataGridHitTestArea.Row)
				StartHold();
			return;
		}
		if (hit.Area == TreeDataGridHitTestArea.Expander)
			return;
		if (_press.WasSelected && keys == default && _grid.SelectionMode == TreeDataGridSelectionMode.Multiple && Rows.SelectedRows.Count > 1 && CanDrag)
		{
			// All of them may be dragged; a click selects only this one.
			_press.SelectsLater = true;
			return;
		}
		Select(row, column, keys);
		_press.SelectsCells = column is not null and not { Kind: TreeDataGridColumnKind.RowHeader } && _grid.SelectionUnit == TreeDataGridSelectionUnit.Cell && _grid.SelectionMode == TreeDataGridSelectionMode.Multiple && !CanDrag;
	}

	/// <summary>Whether a view under the pointer says that it isn't part of a double click on the row.</summary>
	bool IsIgnored(Point position)
	{
		if (PartAt(position, false) is not { Row: { } row, Column: { } column } || !_cells.TryGetValue((row, column), out var hosted))
			return false;
		var point = ToRoot(position);
		return Ignores(hosted.View);

		// (by its place: a label isn't what a click is for)
		bool Ignores(Element element) => (TreeDataGrid.GetIgnoreRowActivation(element) && element is VisualElement { Handler.PlatformView: MgView node } && node.BoundsInRoot().Contains(point))
			|| ((IVisualTreeElement)element).GetVisualChildren().OfType<Element>().Any(Ignores);
	}

	void Select(TreeDataGridRow row, TreeDataGridColumnDefinition? column, TreeDataGridModifiers keys)
	{
		Rows.UserSelect(row, column, toggle: keys.Command, extend: keys.Shift && _grid.SelectionMode == TreeDataGridSelectionMode.Multiple, wholeRow: column is null or { Kind: TreeDataGridColumnKind.RowHeader });
		if (row.Index is >= 0 and var index && index < _heights.Count && (TopOf(index) < _header || TopOf(index + 1) > Height))
			ScrollTo(row, null);
		Invalidate();
	}

	void StartHold()
	{
		if (Dispatcher.GetForCurrentThread()?.CreateTimer() is not { } timer)
			return;
		_holdTimer = timer;
		timer.Interval = MgContextFlyouts.LongPressDelay;
		timer.IsRepeating = false;
		timer.Tick += (_, _) =>
		{
			if (_holdTimer == timer && _press is { Moved: false } press)
				StartDrag(press, press.Origin);
		};
		timer.Start();
	}

	void StopHold()
	{
		_holdTimer?.Stop();
		_holdTimer = null;
	}

	protected override void OnPointerMoved(MgPointerEventArgs e)
	{
		if (_dragged is not null)
		{
			DragTo(e.Position);
			return;
		}
		if (_press is not { } press)
		{
			base.OnPointerMoved(e);
			if (!IsPressed)
				Hover(e.Position, e.WindowPosition);
			return;
		}
		if (press.Hit.Area == TreeDataGridHitTestArea.ColumnResizeGrip)
		{
			Controller.Resize(press.Hit.Column!, press.Width + (IsRightToLeft ? press.Origin.X - e.Position.X : e.Position.X - press.Origin.X));
			EnsureLayout();
			return;
		}
		if (Math.Max(Math.Abs(e.Position.X - press.Origin.X), Math.Abs(e.Position.Y - press.Origin.Y)) > (press.Finger ? Slop : 4))
		{
			press.Moved = true;
			StopHold();
		}
		if (press is { Finger: false, Moved: true, Hit.Row: not null })
		{
			if (press.SelectsCells)
			{
				_dragPosition = e.Position;
				SelectTo(e.Position);
				ScrollLater();
				return;
			}
			if (CanDrag && press.Keys == default && press.Clicks == 1 && press.Hit.Area is TreeDataGridHitTestArea.Cell or TreeDataGridHitTestArea.Row)
			{
				StartDrag(press, e.Position);
				return;
			}
		}
		if (press.Finger)
			base.OnPointerMoved(e);
	}

	void SelectTo(Point p)
	{
		if (_heights.Count == 0 || Columns.Count == 0)
			return;
		var row = _rows[_heights.RowAt(Math.Clamp(p.Y, _header, Math.Max(_header, Height - 1)) - _header + ScrollOffset.Y)];
		var column = ColumnAt(Math.Clamp(p.X, 0, Width - 1)) ?? Columns[^1];
		if (Controller.Current == row && Controller.CurrentColumn == column.Definition)
			return;
		Rows.UserSelect(row, column.Definition, toggle: false, extend: true);
		Invalidate();
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		StopHold();
		var press = _press;
		_press = null;
		if (_dragged is { } rows)
		{
			base.OnPointerCanceled(e);
			var drop = _drop;
			EndDrag();
			if (drop is not null)
				Controller.Drop(rows, drop.TargetRow, drop.Position);
			return;
		}
		base.OnPointerReleased(e);
		if (press is null || press.Hit.Area == TreeDataGridHitTestArea.ColumnResizeGrip || press.Finger && press.Moved || Math.Abs(ScrollOffset.Y - press.Offset.Y) > Slop && press.Finger)
			return;
		var hit = PartAt(e.Position, press.Finger);
		if (press.Hit.Area == TreeDataGridHitTestArea.Header)
		{
			if (hit.Area == TreeDataGridHitTestArea.Header && hit.Column == press.Hit.Column && hit.Column is not null)
				Controller.ClickHeader(hit.Column.Definition, press.Keys);
			return;
		}
		if (press.Hit.Row is not { IsInSource: true } row || hit.Row != row || (hit.Column != press.Hit.Column && !_grid.LeavesFocus))
			return;
		// A long press that the application takes isn't a tap as well.
		if (press.Finger && Environment.TickCount64 - press.Time >= MgContextFlyouts.LongPressDelay.TotalMilliseconds && _grid.GestureRecognizers.Any(r => r is LongPressGestureRecognizer))
			return;
		if (press.Hit.Area == TreeDataGridHitTestArea.Expander)
		{
			if (hit.Area == TreeDataGridHitTestArea.Expander)
				Controller.Toggle(row);
			return;
		}
		var onBox = press.Hit.Area == TreeDataGridHitTestArea.CheckBox && hit.Area == TreeDataGridHitTestArea.CheckBox;
		if (press.SelectsLater)
		{
			// Taps add and take away when several can be selected. The second one of a double tap doesn't.
			var toggles = press.Finger && _grid.SelectionMode == TreeDataGridSelectionMode.Multiple;
			if (!toggles || (press.Clicks == 1 && !onBox))
				Select(row, press.Hit.Column?.Definition, new(false, toggles, false));
		}
		if (!press.IsPassive)
			Controller.Click(row, press.Hit.Column?.Definition, press.Keys, press.Clicks, press.WasSelected, onBox);
		_grid.OnRowClicked(row);
		Invalidate();
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e)
	{
		CancelDrag();
		base.OnPointerCanceled(e);
	}

	protected override void OnPointerExited(MgPointerEventArgs e)
	{
		base.OnPointerExited(e);
		_hot = default;
		HideToolTip();
		if (Cursor == MgCursor.ResizeHorizontal && _press is null)
			Cursor = MgCursor.Default;
		Invalidate();
	}

	void Hover(Point position, Point window)
	{
		var hit = _grid.IsEnabled ? PartAt(position, false) : default;
		if (hit != _hot)
		{
			_hot = hit;
			Invalidate();
			ToolTipLater(hit, window);
		}
		var cursor = hit.Area == TreeDataGridHitTestArea.ColumnResizeGrip ? MgCursor.ResizeHorizontal : MgCursor.Default;
		if (Cursor != cursor && (cursor != MgCursor.Default || Cursor == MgCursor.ResizeHorizontal))
			Cursor = cursor;
	}

	protected override void OnFocusChanged(bool focused)
	{
		base.OnFocusChanged(focused);
		// Tab comes in by the keyboard, a click says so itself.
		_byKeyboard = focused;
		Invalidate();
	}

	// ── The whole text of a cell that is cut off ─

	MgToolTip? _toolTip;
	IDispatcherTimer? _toolTipTimer;

	void ToolTipLater(TreeDataGridHitTestInfo hit, Point window)
	{
		HideToolTip();
		if (!_grid.ShowCellToolTips || hit is not { Area: TreeDataGridHitTestArea.Cell, Row: { } row, Column: TreeDataGridTextColumn { WrapsText: false } column } || Dispatcher.GetForCurrentThread()?.CreateTimer() is not { } timer)
			return;
		if (!_texts.TryGetValue((row, column), out var text) || text.Whole.Size.Width <= text.Key.Width + 0.5)
			return;
		_toolTipTimer = timer;
		timer.Interval = TimeSpan.FromMilliseconds(600);
		timer.IsRepeating = false;
		timer.Tick += (_, _) =>
		{
			if (_toolTipTimer != timer || _hot != hit || Root is not { } root)
				return;
			HideToolTip();
			root.ShowOverlay(_toolTip = new MgToolTip(text.Key.Text, window));
		};
		timer.Start();
	}

	void HideToolTip()
	{
		_toolTipTimer?.Stop();
		_toolTipTimer = null;
		if (_toolTip is not { } shown)
			return;
		_toolTip = null;
		shown.Root?.HideOverlay(shown);
	}

	// ── Dragging rows ─

	List<TreeDataGridRow>? _dragged;
	TreeDataGridRowDropEventArgs? _drop;
	TreeDataGridRow? _hoveredRow;
	Point _dragPosition;
	bool _scrollsAtEdge;
	IDispatcherTimer? _openTimer;

	string NameOf(TreeDataGridRow row)
	{
		var column = Columns.FirstOrDefault(c => c.Definition == Controller.ExpanderColumn) ?? Columns.FirstOrDefault(c => c is TreeDataGridTextColumn);
		return column is null ? "" : _grid.Format(row, column).Text;
	}

	void StartDrag(Press press, Point p)
	{
		var rows = Controller.RowsToDrag(press.Hit.Row!);
		var e = new TreeDataGridRowDragStartingEventArgs(rows);
		_grid.OnRowDragStarting(e);
		if (e.Cancel || !_grid.CanUserReorderRows)
		{
			// (not asked again while the button is down)
			_press = null;
			return;
		}
		HideToolTip();
		_dragged = rows;
		DragTo(p);
	}

	void DragTo(Point p)
	{
		_dragPosition = p;
		TreeDataGridRow? target = null;
		double part = 0;
		if (_heights.Count > 0 && p.Y - _header + ScrollOffset.Y < _heights.Total)
		{
			var y = Math.Clamp(p.Y, _header, Math.Max(_header, Height - 1)) - _header + ScrollOffset.Y;
			var index = _heights.RowAt(y);
			(target, part) = (_rows[index], (y - _heights.TopOf(index)) / _heights.HeightOf(index));
		}
		var drop = Bounds.Inflate(40, 40).Contains(p) ? Controller.PlaceAt(_dragged!, target, part) : new(_dragged!, null, TreeDataGridDropPosition.None);
		if (_drop is null || _drop.TargetRow != drop.TargetRow || _drop.Position != drop.Position)
			_drop = drop;
		OpenLater(drop.Position == TreeDataGridDropPosition.Inside ? target : null);
		ScrollLater();
		Invalidate();
	}

	/// <summary>A closed row opens when the user rests on it.</summary>
	void OpenLater(TreeDataGridRow? row)
	{
		if (row is not { HasChildren: true, ShowsChildren: false })
			row = null;
		if (row == _hoveredRow)
			return;
		_openTimer?.Stop();
		_openTimer = null;
		_hoveredRow = row;
		if (row is null || Dispatcher.GetForCurrentThread()?.CreateTimer() is not { } timer)
			return;
		_openTimer = timer;
		timer.Interval = TimeSpan.FromMilliseconds(700);
		timer.IsRepeating = false;
		timer.Tick += (_, _) =>
		{
			if (_dragged is null || _hoveredRow != row || !row.IsInSource)
				return;
			Controller.Toggle(row);
			if (_dragged is not null)
				DragTo(_dragPosition);
		};
		timer.Start();
	}

	double EdgeSpeed(double y)
	{
		var edge = Math.Min(ScrollEdge, BodyHeight / 4);
		return edge <= 0 ? 0 : y < _header + edge ? -Math.Min(1, (_header + edge - y) / edge) : y > Height - edge ? Math.Min(1, (y - Height + edge) / edge) : 0;
	}

	void ScrollLater()
	{
		if (_scrollsAtEdge || EdgeSpeed(_dragPosition.Y) == 0)
			return;
		_scrollsAtEdge = true;
		RequestAnimationFrame(ScrollAtEdge);
	}

	void ScrollAtEdge(TimeSpan now)
	{
		_scrollsAtEdge = false;
		var selecting = _press is { SelectsCells: true, Moved: true };
		var speed = _dragged is not null || selecting ? EdgeSpeed(_dragPosition.Y) : 0;
		if (speed == 0)
			return;
		EnsureLayout();
		var before = ScrollOffset.Y;
		ScrollTo(ScrollOffset.X, before + (speed * 10), false);
		if (selecting)
			SelectTo(_dragPosition);
		if (ScrollOffset.Y != before)
			ScrollLater();
	}

	void EndDrag()
	{
		_dragged = null;
		_drop = null;
		_hoveredRow = null;
		_openTimer?.Stop();
		_openTimer = null;
		Invalidate();
	}

	internal void CancelDrag()
	{
		StopHold();
		_press = null;
		EndDrag();
	}

	// ── The keyboard ─

	TreeDataGridKey KeyOf(MgKeyEventArgs e) => e.Key switch
	{
		"ArrowUp" => TreeDataGridKey.Up,
		"ArrowDown" => TreeDataGridKey.Down,
		"ArrowLeft" => IsRightToLeft ? TreeDataGridKey.Forward : TreeDataGridKey.Backward,
		"ArrowRight" => IsRightToLeft ? TreeDataGridKey.Backward : TreeDataGridKey.Forward,
		"PageUp" => TreeDataGridKey.PageUp,
		"PageDown" => TreeDataGridKey.PageDown,
		"Home" => TreeDataGridKey.Home,
		"End" => TreeDataGridKey.End,
		"Enter" => TreeDataGridKey.Enter,
		" " => TreeDataGridKey.Space,
		"F2" => TreeDataGridKey.F2,
		"F3" => TreeDataGridKey.F3,
		"+" => TreeDataGridKey.Plus,
		"=" when e.Command => TreeDataGridKey.Plus,
		"-" => TreeDataGridKey.Minus,
		"*" => TreeDataGridKey.Multiply,
		"a" or "A" when e.Command => TreeDataGridKey.A,
		"c" or "C" or "Insert" when e.Command => TreeDataGridKey.C,
		_ => TreeDataGridKey.None,
	};

	protected override void OnKeyDown(MgKeyEventArgs e)
	{
		if (_editor is not null || !_grid.IsEnabled)
			return;
		if (e.Key == "Escape" && (_dragged is not null || _press is not null))
		{
			// Nothing has moved yet.
			if (_press?.Hit is { Area: TreeDataGridHitTestArea.ColumnResizeGrip, Column: { } resized })
				resized.Width = Math.Round(_press.Width);
			CancelDrag();
			e.Handled = true;
			return;
		}
		if (_dragged is not null)
			return;
		EnsureLayout();
		var key = KeyOf(e);
		var keys = Modifiers(e.Modifiers);
		if (key != TreeDataGridKey.None && Controller.KeyDown(key, keys))
		{
			_showsColumn = (keys.Command && key is TreeDataGridKey.Forward or TreeDataGridKey.Backward or TreeDataGridKey.Plus or TreeDataGridKey.Minus) || key == TreeDataGridKey.F3 || (_showsColumn && key is TreeDataGridKey.Up or TreeDataGridKey.Down);
			e.Handled = true;
		}
		else
			e.Handled = (e.Modifiers & ~MgKeyModifiers.Shift) == MgKeyModifiers.None && e.Key.Length > 0 && StringInfo.ParseCombiningCharacters(e.Key).Length == 1 && !char.IsControl(e.Key[0]) && Controller.Type(e.Key);
		if (!e.Handled)
			return;
		_byKeyboard = true;
		Invalidate();
	}

	// ── Screen readers ─

	protected override MgSemanticCollection? SemanticCollection => new(_grid.Rows.Count, _grid.Rows.Count, Columns.Count, _grid.SelectionMode switch
	{
		TreeDataGridSelectionMode.None => MgSemanticSelectionMode.None,
		TreeDataGridSelectionMode.Single => MgSemanticSelectionMode.Single,
		_ => MgSemanticSelectionMode.Multiple,
	})
	{ IsHierarchical = Rows.IsHierarchical };

	protected override string? SemanticValue => Rows.SelectedRows is [.., { Index: >= 0 } last] ? NameOf(last) : null;

	protected override bool SemanticScrollToIndex(int index)
	{
		if (index < 0 || index >= _grid.Rows.Count)
			return false;
		ScrollTo(_grid.Rows[index], null);
		return true;
	}

	/// <summary>The headers in view, and the cells in view row by row.</summary>
	IEnumerable<(TreeDataGridRow? Row, TreeDataGridColumn Column, Rect Bounds)> SemanticParts()
	{
		foreach (var column in Columns)
		{
			if (GetHeaderBounds(column) is { IsEmpty: false } bounds)
				yield return (null, column, bounds);
		}
		for (var i = _firstRow; i <= _lastRow && i < _rows.Count; i++)
		{
			foreach (var column in Columns)
			{
				if (GetCellBounds(_rows[i], column) is { IsEmpty: false } bounds)
					yield return (_rows[i], column, bounds);
			}
		}
	}

	protected override void AddVirtualSemantics(List<MgVirtualSemantic> items)
	{
		if (Root is null)
			return;
		var columns = Columns;
		foreach (var (row, column, place) in SemanticParts())
		{
			var (a, b) = (ToRoot(place.Location), ToRoot(new Point(place.Right, place.Bottom)));
			var bounds = new Rect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
			var definition = column.Definition;
			var header = definition.HeaderText is { Length: > 0 } given && column.Header is not View ? given : _headers.TryGetValue(column, out var shown) ? TextsOf(shown.View) : "";
			if (row is null)
			{
				items.Add(new MgVirtualSemantic(MgSemanticRole.Header, header.Length > 0 ? header : SuiteText.Get("Grid_Empty"), bounds, null)
				{
					Enabled = _grid.IsEnabled,
					Value = Controller.DirectionOf(definition) is { } direction ? SuiteText.Get(direction == ListSortDirection.Ascending ? "Grid_Ascending" : "Grid_Descending") : null,
				});
				continue;
			}
			var box = definition.Kind == TreeDataGridColumnKind.CheckBox;
			var text = box ? header : _grid.Format(row, column).Text;
			if (text.Length == 0 && _cells.TryGetValue((row, column), out var hosted))
				text = TextsOf(hosted.View);
			var expander = Rows.IsHierarchical && definition == Controller.ExpanderColumn;
			var check = box ? definition.GetValue(row) as bool? : null;
			items.Add(new MgVirtualSemantic(box ? MgSemanticRole.CheckBox : MgSemanticRole.Cell, string.IsNullOrWhiteSpace(text) ? SuiteText.Get("Grid_Empty") : text, bounds, _grid.SelectionMode == TreeDataGridSelectionMode.None ? null : Rows.IsCellSelected(row, definition))
			{
				Enabled = _grid.IsEnabled && definition.IsEnabledFor(row.Item) && _grid.IsRowUsable(row),
				Checked = box ? check == true : HasRowCheck(column) ? _grid.IsRowChecked(row) : null,
				Expanded = expander && row.HasChildren ? row.ShowsChildren : null,
				CollectionItem = new MgSemanticCollectionItem(row.Index, _rows.Count, row.Index, columns.IndexOf(column)),
				Value = box ? check is null ? SuiteText.Get("PartlyChecked") : null : expander ? SuiteText.Format("Level", row.Level + 1) : null,
				Hint = box ? NameOf(row) : header.Length > 0 ? header : null,
				IsFocused = (IsFocused || _grid.LeavesFocus) && Controller.Current == row && (_grid.SelectionUnit == TreeDataGridSelectionUnit.Cell || _showsColumn ? Controller.CurrentColumn == definition : definition == (Controller.ExpanderColumn ?? columns.FirstOrDefault(c => c.Definition.HasCells)?.Definition)),
			});
		}
	}

	/// <summary>What the labels in a view say.</summary>
	static string TextsOf(View view) => string.Join(' ', ((IVisualTreeElement)view).GetVisualChildren().OfType<View>().Select(TextsOf)
		.Prepend(SemanticProperties.GetDescription(view) is { Length: > 0 } said ? said : view switch { Label label => label.Text ?? "", Button button => button.Text ?? "", _ => "" }).Where(t => t.Length > 0));

	protected override bool OnVirtualSemanticAction(int index, MgSemanticAction action)
	{
		if (action is not (MgSemanticAction.Expand or MgSemanticAction.Collapse) || !_grid.IsEnabled || SemanticParts().ElementAtOrDefault(index).Row is not { HasChildren: true } row)
			return false;
		// Answered also when the application keeps the row as it is: a tap instead would select it.
		if (row.ShowsChildren != (action == MgSemanticAction.Expand))
			Controller.Toggle(row);
		return true;
	}
}
