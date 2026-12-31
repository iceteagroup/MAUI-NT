// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Suite;

public sealed partial class TreeSurface
{
	const double Slop = 8;
	const double ScrollEdge = 40;

	enum Part
	{
		None,
		Expander,
		Box,
		Row,
	}

	TreeNode? _hover;
	bool _hoverExpander;
	bool _byKeyboard;

	TreeNode? _pressed;
	Part _pressedPart;
	Point _pressedAt;
	Point _pressedOffset;
	bool _moved;
	bool _selectOnRelease;
	long _pressedTime;
	IDispatcherTimer? _holdTimer;
	int _clicks;

	(TreeNode? Node, Part Part) PartAt(Point position, bool finger)
	{
		if (position.X < 0 || position.X > Width || NodeAt(position.Y) is not { } node)
			return (null, Part.None);
		var parts = PartsOf(node);
		var x = IsRightToLeft ? Width - position.X : position.X;
		// A finger needs more room: what is before the expander belongs to it.
		if (node.HasChildren && x < parts.Expander + ExpanderSize && x >= parts.Expander - (finger ? 20 : 0))
			return (node, Part.Expander);
		if (_tree.CheckBoxes && x >= parts.Box - (finger && !node.HasChildren ? 12 : 1) && x < parts.Box + BoxSize + (finger ? Gap : 3))
			return (node, Part.Box);
		return (node, Part.Row);
	}

	protected override void OnPreviewPointerPressed(MgPointerEventArgs e)
	{
		base.OnPreviewPointerPressed(e);
		_tree.ContextNode = NodeAt(e.GetPosition(this).Y);
	}

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		StopHold();
		_pressed = null;
		var finger = e.Device != MgPointerDevice.Mouse;
		_tree.ContextNode = NodeAt(e.Position.Y);
		if (e.Buttons.HasFlag(MgPointerButtons.Secondary) && !finger)
		{
			// The menu is for the node under it, as in a file manager. The press goes on to open it.
			if (_tree.ContextNode is { Selected: false, IsEnabled: true } under)
				_tree.UserSelect(under, toggle: false, extend: false);
			return;
		}
		// The scroll bar, or the start of a scroll.
		base.OnPointerPressed(e);
		if (e.Handled && !finger)
			return;
		if (!finger && e.Buttons != MgPointerButtons.Primary)
			return;
		var (node, part) = PartAt(e.Position, finger);
		(_pressed, _pressedPart, _pressedAt, _pressedOffset, _moved, _selectOnRelease, _clicks) = (node, part, e.Position, ScrollOffset, false, finger, e.ClickCount);
		_pressedTime = Environment.TickCount64;
		_byKeyboard = false;
		e.Handled = true;
		if (node is null)
			return;
		if (finger)
		{
			if (_tree.CanReorderNodes && node.IsEnabled && part == Part.Row)
				StartHold();
			return;
		}
		if (part != Part.Row)
			return;
		var toggle = e.Modifiers.HasFlag(MgPlatform.IsApple || OperatingSystem.IsMacOS() ? MgKeyModifiers.Meta : MgKeyModifiers.Control);
		var extend = e.Modifiers.HasFlag(MgKeyModifiers.Shift);
		// One of several selected nodes: it may be the start of a drag of all of them.
		if (node.Selected && _tree.SelectedNodes.Count > 1 && !toggle && !extend)
			_selectOnRelease = true;
		else
			_tree.UserSelect(node, toggle, extend);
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
			if (_holdTimer != timer || _pressed is null || _moved)
				return;
			BeginDrag(_pressedAt);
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
		if (!IsPressed)
		{
			base.OnPointerMoved(e);
			SetHover(e.Position);
			return;
		}
		if (_dragging)
		{
			MoveDrag(e.Position);
			return;
		}
		if (_pressed is not null && Math.Max(Math.Abs(e.Position.X - _pressedAt.X), Math.Abs(e.Position.Y - _pressedAt.Y)) > Slop)
		{
			_moved = true;
			if (e.Device == MgPointerDevice.Mouse && _tree.CanReorderNodes && _pressed.IsEnabled && _pressedPart == Part.Row)
			{
				BeginDrag(e.Position);
				return;
			}
			StopHold();
		}
		base.OnPointerMoved(e);
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		StopHold();
		if (_dragging)
		{
			base.OnPointerCanceled(e);
			var (nodes, drop) = (_dragged, _drop);
			EndDrag();
			if (drop is { } at)
				_tree.Drop(nodes, at.Parent, at.Index);
			return;
		}
		base.OnPointerReleased(e);
		var (pressed, part) = (_pressed, _pressedPart);
		_pressed = null;
		var finger = e.Device != MgPointerDevice.Mouse;
		if (pressed is null || (_moved && finger) || Math.Abs(ScrollOffset.Y - _pressedOffset.Y) > Slop || PartAt(e.Position, finger) != (pressed, part))
			return;
		// A long press that the application takes isn't a tap as well.
		if (finger && Environment.TickCount64 - _pressedTime >= MgContextFlyouts.LongPressDelay.TotalMilliseconds && _tree.GestureRecognizers.Any(r => r is LongPressGestureRecognizer))
			return;
		Click(pressed, part, finger, e.Modifiers);
	}

	void Click(TreeNode node, Part part, bool finger, MgKeyModifiers modifiers)
	{
		switch (part)
		{
			case Part.Expander:
				_tree.UserExpand(node, !_tree.ShowsChildren(node));
				return;
			case Part.Box:
				_tree.Current = node;
				_tree.UserCheck(node);
				return;
		}
		if (_selectOnRelease)
			_tree.UserSelect(node, toggle: finger && _tree.SelectionMode == SelectionMode.Multiple, extend: false);
		if (modifiers != MgKeyModifiers.None)
			return;
		if (_clicks == 2)
		{
			_tree.Activate(node);
			if (!_tree.ExpandOnTap && node.IsEnabled)
				_tree.UserExpand(node, !_tree.ShowsChildren(node));
		}
		else if (_tree.ExpandOnTap && _clicks % 2 == 1)
			_tree.UserExpand(node, !_tree.ShowsChildren(node));
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e)
	{
		StopHold();
		EndDrag();
		_pressed = null;
		base.OnPointerCanceled(e);
	}

	protected override void OnPointerExited(MgPointerEventArgs e)
	{
		base.OnPointerExited(e);
		_hover = null;
		Invalidate();
	}

	void SetHover(Point position)
	{
		var (node, part) = PartAt(position, finger: false);
		var expander = part == Part.Expander;
		if (node == _hover && expander == _hoverExpander)
			return;
		(_hover, _hoverExpander) = (node, expander);
		Invalidate();
	}

	protected override void OnFocusChanged(bool focused)
	{
		base.OnFocusChanged(focused);
		// Tab comes in by the keyboard, a click says so itself.
		_byKeyboard = focused;
		if (focused)
			_tree.ContextNode = _tree.Current;
		Invalidate();
	}

	// ── Dragging nodes ─

	readonly record struct DropPlace(TreeNode Target, TreeDropPosition Position, TreeNode? Parent, int Index);

	bool _dragging;
	Point _dragPosition;
	IReadOnlyList<TreeNode> _dragged = [];
	DropPlace? _drop;
	DropPlace? _asked;
	bool _askedAnswer;
	bool _scrollsAtEdge;
	TreeNode? _opening;
	IDispatcherTimer? _openTimer;

	void BeginDrag(Point position)
	{
		if (_pressed is not { } node)
			return;
		// All selected nodes, without those that come along with one above them.
		_dragged = node.Selected ? _tree.SelectedNodes.Where(n => n.IsEnabled && !_tree.SelectedNodes.Any(n.IsDescendantOf)).OrderBy(n => _tree.IsRow(n) ? n.Row : int.MaxValue).ToList() : [node];
		(_dragging, _drop, _asked) = (true, null, null);
		_selectOnRelease = false;
		EndEdit(cancel: false);
		MoveDrag(position);
	}

	void EndDrag()
	{
		_dragging = false;
		_dragged = [];
		_drop = null;
		_asked = null;
		_openTimer?.Stop();
		_openTimer = null;
		_opening = null;
		Invalidate();
	}

	void MoveDrag(Point position)
	{
		_dragPosition = position;
		_drop = PlaceAt(position);
		OpenLater(_drop is { Position: TreeDropPosition.Into } into ? into.Target : null);
		if (EdgeSpeed(position.Y) != 0 && !_scrollsAtEdge)
		{
			_scrollsAtEdge = true;
			RequestAnimationFrame(ScrollAtEdge);
		}
		Invalidate();
	}

	DropPlace? PlaceAt(Point position)
	{
		var rows = _tree.Rows;
		if (rows.Count == 0 || position.X < 0 || position.X > Width)
			return null;
		// Below the last row: after the last node at the top.
		if (NodeAt(Math.Max(0, position.Y)) is not { } target)
			return _tree.Nodes.Count == 0 ? null : Allowed(new DropPlace(rows[^1], TreeDropPosition.After, null, _tree.Nodes.Count));
		var within = (position.Y - TopOf(target)) / RowHeight;
		// With a sorter the order isn't the user's: nodes only go into others.
		if (_tree.NodeSorter is not null || _tree.IsFiltering)
			return Allowed(Into(target));
		var before = new DropPlace(target, TreeDropPosition.Before, target.Parent, target.Index);
		var after = _tree.ShowsChildren(target) && target.HasLoadedChildren ? new DropPlace(target, TreeDropPosition.After, target, 0) : new DropPlace(target, TreeDropPosition.After, target.Parent, target.Index + 1);
		if (within >= 0.25 && within <= 0.75 && Allowed(Into(target)) is { } into)
			return into;
		return Allowed(within < 0.5 ? before : after);
	}

	static DropPlace Into(TreeNode target) => new(target, TreeDropPosition.Into, target, target.Nodes.Count);

	DropPlace? Allowed(DropPlace place)
	{
		if (_asked != place)
			(_asked, _askedAnswer) = (place, _tree.AllowsDrop(_dragged, place.Parent, place.Index));
		return _askedAnswer ? place : null;
	}

	/// <summary>A closed node opens when the user rests on it.</summary>
	void OpenLater(TreeNode? node)
	{
		if (node is { HasLoadedChildren: false } || (node is not null && _tree.ShowsChildren(node)))
			node = null;
		if (node == _opening)
			return;
		_openTimer?.Stop();
		_openTimer = null;
		_opening = node;
		if (node is null || Dispatcher.GetForCurrentThread()?.CreateTimer() is not { } timer)
			return;
		_openTimer = timer;
		timer.Interval = TimeSpan.FromMilliseconds(700);
		timer.IsRepeating = false;
		timer.Tick += (_, _) =>
		{
			if (_dragging && _opening == node)
				_tree.UserExpand(node, true);
		};
		timer.Start();
	}

	double EdgeSpeed(double y)
	{
		var edge = Math.Min(ScrollEdge, Height / 4);
		return y < edge ? -Math.Min(1, (edge - y) / edge) : y > Height - edge ? Math.Min(1, (y - Height + edge) / edge) : 0;
	}

	void ScrollAtEdge(TimeSpan now)
	{
		_scrollsAtEdge = false;
		var speed = _dragging ? EdgeSpeed(_dragPosition.Y) : 0;
		if (speed == 0)
			return;
		var before = ScrollOffset.Y;
		ScrollTo(0, before + (speed * 10), false);
		if (ScrollOffset.Y == before || _scrollsAtEdge)
			return;
		_scrollsAtEdge = true;
		RequestAnimationFrame(ScrollAtEdge);
	}

	// ── The keyboard ─

	string _typed = "";
	long _typedAt;
	bool _typing;

	protected override void OnKeyDown(MgKeyEventArgs e)
	{
		if (IsEditing || !_tree.IsEnabled)
			return;
		if (_dragging)
		{
			if (e.Key == "Escape")
			{
				EndDrag();
				_pressed = null;
				e.Handled = true;
			}
			return;
		}
		_typing = false;
		e.Handled = OnKey(e);
		// Another key ends the word.
		if (!_typing)
			_typed = "";
		if (!e.Handled)
			return;
		_byKeyboard = true;
		_tree.ContextNode = _tree.Current;
		Invalidate();
	}

	bool OnKey(MgKeyEventArgs e)
	{
		var rows = _tree.Rows;
		if (rows.Count == 0)
			return false;
		var current = _tree.Current is { } c && _tree.IsRow(c) ? c : null;
		if (e.Modifiers.HasFlag(MgKeyModifiers.Alt))
			return current is not null && e.Modifiers == MgKeyModifiers.Alt && MoveByKey(current, e.Key);
		var page = Math.Max(1, (int)(Height / RowHeight) - 1);
		var row = current?.Row ?? -1;
		var forward = IsRightToLeft ? "ArrowLeft" : "ArrowRight";
		var backward = IsRightToLeft ? "ArrowRight" : "ArrowLeft";
		switch (e.Key)
		{
			case "ArrowDown":
				return GoTo(Math.Min(rows.Count - 1, row + 1), e);
			case "ArrowUp":
				return GoTo(row < 0 ? rows.Count - 1 : Math.Max(0, row - 1), e);
			case "PageDown":
				return GoTo(Math.Min(rows.Count - 1, Math.Max(row, 0) + page), e);
			case "PageUp":
				return GoTo(Math.Max(0, row - page), e);
			case "Home":
				return GoTo(0, e);
			case "End":
				return GoTo(rows.Count - 1, e);
		}
		if (e.Command && (e.Key is "a" or "A") && _tree.SelectionMode == SelectionMode.Multiple)
		{
			_tree.SelectAllRows();
			return true;
		}
		if (current is null)
			return Type(e, 0);
		if (e.Key == forward && !e.Command)
		{
			if (!_tree.ShowsChildren(current))
				return _tree.UserExpand(current, true);
			return row + 1 < rows.Count && rows[row + 1].RowLevel > current.RowLevel && GoTo(row + 1, e);
		}
		if (e.Key == backward && !e.Command)
		{
			if (current.HasChildren && _tree.ShowsChildren(current))
				return _tree.UserExpand(current, false);
			return current.Parent is { } parent && _tree.IsRow(parent) && GoTo(parent.Row, e);
		}
		// What is being typed can have a space in it.
		if (e.Key == " " && _typed.Length > 0 && Environment.TickCount64 - _typedAt < 1000)
			return Type(e, row);
		switch (e.Key)
		{
			case " ":
				if (_tree.CheckBoxes)
					_tree.UserCheck(current);
				else
					_tree.UserSelect(current, toggle: _tree.SelectionMode == SelectionMode.Multiple, extend: e.Shift);
				return true;
			case "Enter":
				_tree.Activate(current);
				return true;
			case "F2":
				return _tree.LabelEdit && _tree.BeginEdit(current);
			case "*":
				foreach (var sibling in (current.Parent?.Nodes ?? _tree.Nodes).Where(n => n.HasChildren).ToList())
					_tree.UserExpand(sibling, true);
				return true;
			case "+":
				_tree.UserExpand(current, true);
				return true;
			case "-":
				_tree.UserExpand(current, false);
				return true;
		}
		return Type(e, row);
	}

	bool GoTo(int row, MgKeyEventArgs e)
	{
		var node = _tree.Rows[row];
		// Ctrl moves without selecting.
		if (e.Command && !e.Shift && _tree.SelectionMode == SelectionMode.Multiple)
			_tree.Current = node;
		else
			_tree.UserSelect(node, toggle: false, extend: e.Shift && _tree.SelectionMode == SelectionMode.Multiple);
		Reveal(node, false);
		return true;
	}

	/// <summary>Letters go to the next node that begins with them.</summary>
	bool Type(MgKeyEventArgs e, int row)
	{
		if ((e.Modifiers & ~MgKeyModifiers.Shift) != MgKeyModifiers.None || StringInfo.ParseCombiningCharacters(e.Key).Length != 1 || char.IsControl(e.Key[0]))
			return false;
		_typing = true;
		var now = Environment.TickCount64;
		if (now - _typedAt >= 1000)
			_typed = "";
		_typedAt = now;
		// The same letter again: the next one with it.
		var again = _typed.Length > 0 && _typed.Replace(e.Key, "", StringComparison.CurrentCultureIgnoreCase).Length == 0;
		_typed += e.Key;
		var text = again ? e.Key : _typed;
		var rows = _tree.Rows;
		var start = Math.Max(0, row) + (text.Length == 1 && row >= 0 ? 1 : 0);
		var compare = CultureInfo.CurrentCulture.CompareInfo;
		for (var i = 0; i < rows.Count; i++)
		{
			var node = rows[(start + i) % rows.Count];
			if (!node.IsEnabled || !compare.IsPrefix(node.Text, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace))
				continue;
			_tree.UserSelect(node, false, false);
			Reveal(node, false);
			return true;
		}
		return true;
	}

	/// <summary>Alt and an arrow: up and down among the siblings, in and out of the node above.</summary>
	bool MoveByKey(TreeNode node, string key)
	{
		if (!_tree.CanReorderNodes || !node.IsEnabled || _tree.IsFiltering)
			return false;
		if (IsRightToLeft)
			key = key switch { "ArrowLeft" => "ArrowRight", "ArrowRight" => "ArrowLeft", _ => key };
		var (parent, index) = (node.Parent, node.Index);
		var siblings = parent?.Nodes ?? _tree.Nodes;
		(TreeNode? Parent, int Index)? to = key switch
		{
			"ArrowUp" when index > 0 && _tree.NodeSorter is null => (parent, index - 1),
			"ArrowDown" when index < siblings.Count - 1 && _tree.NodeSorter is null => (parent, index + 2),
			"ArrowLeft" when parent is not null => (parent.Parent, parent.Index + 1),
			"ArrowRight" when index > 0 => (siblings[index - 1], siblings[index - 1].Nodes.Count),
			_ => null,
		};
		if (key is not ("ArrowUp" or "ArrowDown" or "ArrowLeft" or "ArrowRight"))
			return false;
		if (to is not { } place || !_tree.AllowsDrop([node], place.Parent, place.Index) || !_tree.Drop([node], place.Parent, place.Index))
			return true;
		_tree.Current = node;
		_tree.ScrollTo(node);
		_tree.Announce(SuiteText.Format("Moved", node.FullPath));
		return true;
	}

	// ── Screen readers ─

	protected override MgSemanticCollection? SemanticCollection => new(_tree.Rows.Count, _tree.Rows.Count, 1, _tree.SelectionMode switch
	{
		SelectionMode.None => MgSemanticSelectionMode.None,
		SelectionMode.Single => MgSemanticSelectionMode.Single,
		_ => MgSemanticSelectionMode.Multiple,
	})
	{ IsHierarchical = true };

	protected override string? SemanticValue => _tree.SelectedNode?.Text;

	protected override bool SemanticScrollToIndex(int index)
	{
		if (index < 0 || index >= _tree.Rows.Count)
			return false;
		Reveal(_tree.Rows[index], false);
		return true;
	}

	/// <summary>The rows in view, and with check boxes each box after its row.</summary>
	IEnumerable<(TreeNode Node, bool Box)> SemanticParts()
	{
		var (first, end) = InView;
		for (var i = first; i < end; i++)
		{
			yield return (_tree.Rows[i], false);
			if (_tree.CheckBoxes)
				yield return (_tree.Rows[i], true);
		}
	}

	protected override void AddVirtualSemantics(List<MgVirtualSemantic> items)
	{
		if (Root is null)
			return;
		foreach (var (node, box) in SemanticParts())
		{
			var place = box ? BoxRect(node, PartsOf(node)) : RowRect(node);
			var (a, b) = (ToRoot(place.Location), ToRoot(new Point(place.Right, place.Bottom)));
			var bounds = new Rect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
			// An empty text is still a node.
			var label = string.IsNullOrWhiteSpace(node.Text) ? SuiteText.Get("NoText") : node.Text;
			if (box)
			{
				items.Add(new MgVirtualSemantic(MgSemanticRole.CheckBox, label, bounds, null)
				{
					Enabled = node.IsEnabled,
					Checked = node.IsChecked == true,
					Value = node.IsChecked is null ? SuiteText.Get("PartlyChecked") : null,
				});
				continue;
			}
			items.Add(new MgVirtualSemantic(MgSemanticRole.ListItem, label, bounds, _tree.SelectionMode == SelectionMode.None ? null : node.Selected)
			{
				Enabled = node.IsEnabled,
				Expanded = node.HasChildren ? _tree.ShowsChildren(node) : null,
				CollectionItem = new MgSemanticCollectionItem(node.Index, (node.Parent?.Nodes ?? _tree.Nodes).Count),
				Value = SuiteText.Format("Level", node.RowLevel + 1),
				Hint = node.IsLoading ? SuiteText.Get("Loading") : node.LoadError is not null ? SuiteText.Format("LoadFailed", node.Text) : null,
				IsFocused = IsFocused && _tree.Current == node,
			});
		}
	}

	protected override bool OnVirtualSemanticAction(int index, MgSemanticAction action)
	{
		if (action is not (MgSemanticAction.Expand or MgSemanticAction.Collapse) || !_tree.IsEnabled)
			return false;
		if (SemanticParts().ElementAtOrDefault(index).Node is not { } node)
			return false;
		// Answered also when the application keeps the node as it is: a tap instead would select or check it.
		_tree.UserExpand(node, action == MgSemanticAction.Expand);
		return true;
	}
}
