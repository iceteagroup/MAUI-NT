// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Collections.Specialized;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Suite;

// Selecting, checking, renaming and moving.
public partial class TreeView
{
	List<TreeNode> _selection = [];
	TreeNode? _current;
	TreeNode? _anchor;
	bool _selecting;
	bool _cascading;

	// ── Selection ─

	/// <summary>Gets the selected nodes, in the order in which they were selected.</summary>
	public IReadOnlyList<TreeNode> SelectedNodes => _selection.AsReadOnly();

	/// <summary>Gets the items of the selected nodes. For a node without an item it is the node.</summary>
	public IReadOnlyList<object> SelectedItems => _selection.ConvertAll(ItemOf);

	/// <summary>The node that the keyboard is on.</summary>
	internal TreeNode? Current
	{
		get => _current ?? (SelectedNode is { } selected && IsRow(selected) ? selected : null);
		set => _current = value;
	}

	static object ItemOf(TreeNode node) => node.Item ?? node;

	/// <summary>Selects these nodes and no others.</summary>
	public void SelectNodes(IEnumerable<TreeNode> nodes)
	{
		ArgumentNullException.ThrowIfNull(nodes);
		var list = nodes.Where(n => n.TreeView == this).Distinct().ToList();
		_current = _anchor = null;
		Select(SelectionMode switch
		{
			SelectionMode.None => [],
			SelectionMode.Single => list.Take(1).ToList(),
			_ => list,
		});
	}

	/// <summary>Selects nothing.</summary>
	public void ClearSelection() => Select([]);

	internal void SetSelected(TreeNode node, bool selected)
	{
		if (!selected)
			Select(_selection.Where(n => n != node).ToList());
		else if (SelectionMode == SelectionMode.Multiple)
			Select([.. _selection, node]);
		else if (SelectionMode == SelectionMode.Single)
			Select([node]);
	}

	void Select(List<TreeNode> nodes)
	{
		var old = _selection;
		foreach (var node in old)
			node.Selected = false;
		var before = new HashSet<TreeNode>(old, ReferenceEqualityComparer.Instance);
		var added = new List<TreeNode>();
		foreach (var node in nodes)
		{
			node.Selected = true;
			if (!before.Contains(node))
				added.Add(node);
		}
		var removed = old.Where(n => !n.Selected).ToList();
		_selection = nodes;
		var last = nodes.Count > 0 ? nodes[^1] : null;
		_selecting = true;
		try
		{
			SelectedNode = last;
			SelectedItem = last is null ? null : ItemOf(last);
		}
		finally
		{
			_selecting = false;
		}
		if (added.Count == 0 && removed.Count == 0)
			return;
		Redraw();
		SelectionChanged?.Invoke(this, new TreeSelectionChangedEventArgs(added, removed));
		if (SelectionChangedCommand is { } command && command.CanExecute(SelectedItem))
			command.Execute(SelectedItem);
	}

	void OnSelectionModeChanged()
	{
		if (SelectionMode == SelectionMode.None)
			Select([]);
		else if (SelectionMode == SelectionMode.Single && _selection.Count > 1)
			Select([_selection[^1]]);
	}

	void OnSelectedNodeChanged()
	{
		if (_selecting)
			return;
		var node = SelectedNode;
		// A click takes the keyboard along, a selection in code too.
		_current = _anchor = null;
		Select(node is not null && node.TreeView == this && SelectionMode != SelectionMode.None ? [node] : []);
	}

	void OnSelectedItemChanged()
	{
		if (_selecting)
			return;
		var item = SelectedItem;
		if (SelectedNode is { } selected && Equals(ItemOf(selected), item))
			return;
		var node = item switch
		{
			null => null,
			TreeNode own when own.TreeView == this => own,
			_ => FindNode(item),
		};
		if (node is null && item is not null)
		{
			// Its node isn't there yet: SyncNodes looks again.
			if (_selection.Count > 0)
			{
				Select([]);
				_selecting = true;
				SelectedItem = item;
				_selecting = false;
			}
			return;
		}
		_current = _anchor = null;
		Select(node is null || SelectionMode == SelectionMode.None ? [] : [node]);
	}

	/// <summary>The user picks a node: alone, in addition (Ctrl), or up to it (Shift).</summary>
	internal void UserSelect(TreeNode node, bool toggle, bool extend)
	{
		if (extend)
			_anchor ??= Current;
		_current = node;
		if (SelectionMode == SelectionMode.None || (!node.IsEnabled && !extend))
		{
			Redraw();
			return;
		}
		if (SelectionMode == SelectionMode.Single)
		{
			_anchor = node;
			Select([node]);
			return;
		}
		if (extend)
		{
			var from = _anchor is { } anchor && IsRow(anchor) ? anchor.Row : IsRow(node) ? node.Row : 0;
			var (first, last) = (Math.Min(from, node.Row), Math.Max(from, node.Row));
			var range = Rows.GetRange(first, last - first + 1);
			if (node.Row < from)
				range.Reverse();
			range.RemoveAll(n => !n.IsEnabled);
			if (toggle)
				range = _selection.Except(range).Concat(range).ToList();
			Select(range);
			return;
		}
		_anchor = node;
		if (toggle)
			SetSelected(node, !node.Selected);
		else
			Select([node]);
	}

	internal void SelectAllRows()
	{
		if (SelectionMode == SelectionMode.Multiple)
			Select(Rows.Where(n => n.IsEnabled).ToList());
	}

	internal void Activate(TreeNode node)
	{
		if (!node.IsEnabled)
			return;
		NodeActivated?.Invoke(this, new TreeNodeEventArgs(node));
		if (NodeActivatedCommand is { } command && command.CanExecute(ItemOf(node)))
			command.Execute(ItemOf(node));
	}

	// ── Checks ─

	/// <summary>All nodes that are checked, among those whose items were read.</summary>
	public IEnumerable<TreeNode> GetCheckedNodes() => AllNodes(make: false).Where(n => n.IsChecked == true);

	/// <summary>The user checks a node: one that is partly checked becomes checked.</summary>
	internal void UserCheck(TreeNode node)
	{
		if (node.IsEnabled)
			node.IsChecked = node.IsChecked != true;
	}

	internal void OnCheckedChanged(TreeNode node)
	{
		if (_cascading)
			return;
		if (CheckBoxes && CascadeChecks)
		{
			if (node.IsChecked is { } value)
				CheckBelow(node, value);
			if (node.Parent is { } parent)
				CheckAbove(parent);
		}
		Redraw();
		NodeCheckedChanged?.Invoke(this, new TreeNodeEventArgs(node));
	}

	void CheckBelow(TreeNode node, bool value)
	{
		var was = _cascading;
		_cascading = true;
		try
		{
			foreach (var below in node.SelfAndDescendants())
				below.IsChecked = value;
		}
		finally
		{
			_cascading = was;
		}
	}

	void CheckAbove(TreeNode? node)
	{
		var was = _cascading;
		_cascading = true;
		try
		{
			for (; node is not null; node = node.Parent)
			{
				if (node.MadeNodes is not { Count: > 0 } nodes)
					continue;
				var state = StateOf(nodes);
				if (node.IsChecked == state)
					break;
				node.IsChecked = state;
			}
		}
		finally
		{
			_cascading = was;
		}
	}

	void OnCheckBoxesChanged()
	{
		Redraw();
		if (!CheckBoxes || !CascadeChecks || ItemsSource is not null)
			return;
		// Nodes that the application wrote with some checks: those above them show it.
		SettleChecks(Nodes);
	}

	/// <summary>
	/// Nodes come with checks of their own: a checked one above unchecked ones checks them, otherwise those above show what is
	/// below them.
	/// </summary>
	void SettleChecks(IEnumerable<TreeNode> nodes)
	{
		var parents = nodes.SelectMany(n => n.SelfAndDescendants(make: false)).Where(n => n.MadeNodes is { Count: > 0 }).ToList();
		var was = _cascading;
		_cascading = true;
		try
		{
			// From the top down: parents come before their children.
			foreach (var node in parents)
			{
				if (node.IsChecked == true && node.MadeNodes!.All(n => n.IsChecked == false))
				{
					foreach (var child in node.MadeNodes!)
						child.IsChecked = true;
				}
			}
			for (var i = parents.Count - 1; i >= 0; i--)
				parents[i].IsChecked = StateOf(parents[i].MadeNodes!);
		}
		finally
		{
			_cascading = was;
		}
	}

	/// <summary>What the checks of siblings are together: null when they differ.</summary>
	static bool? StateOf(TreeNodeCollection nodes)
	{
		var first = nodes[0].IsChecked;
		return first is not null && nodes.All(n => n.IsChecked == first) ? first : null;
	}

	// ── Labels ─

	/// <summary>Lets the user change the text of a node, also when <see cref="LabelEdit"/> is off for the keyboard.</summary>
	public bool BeginEdit(TreeNode node)
	{
		ArgumentNullException.ThrowIfNull(node);
		if (node.TreeView != this || !node.IsEnabled || !IsEnabled || Surface is null)
			return false;
		var e = new TreeNodeCancelEventArgs(node);
		LabelEditing?.Invoke(this, e);
		if (e.Cancel)
			return false;
		ScrollTo(node);
		return Surface.BeginEdit(node);
	}

	/// <summary>Ends the change of a text.</summary>
	/// <param name="cancel">Whether the node keeps its text.</param>
	public void EndEdit(bool cancel) => Surface?.EndEdit(cancel);

	/// <summary>The node gets the text that the user wrote.</summary>
	internal bool Rename(TreeNode node, string text)
	{
		if (text == node.Text)
			return false;
		var e = new TreeNodeLabelEditEventArgs(node, node.Text, text);
		LabelEdited?.Invoke(this, e);
		if (e.Cancel)
			return false;
		node.Text = e.NewText;
		return true;
	}

	// ── Moving ─

	/// <summary>
	/// Moves a node with everything below it. Nodes of items move in the collections of the application.
	/// </summary>
	/// <param name="node">The node.</param>
	/// <param name="parent">Its new parent, null for the top.</param>
	/// <param name="index">Its place among the children there, counted before it leaves its old place; -1 for the end.</param>
	/// <returns>False when it can't go there: into itself, or a collection that doesn't take the item.</returns>
	public bool MoveNode(TreeNode node, TreeNode? parent, int index = -1)
	{
		ArgumentNullException.ThrowIfNull(node);
		if (!CanMove(node, parent))
			return false;
		var from = node.Owner!;
		var to = parent?.Nodes ?? Nodes;
		var oldIndex = node.Index;
		index = index < 0 || index > to.Count ? to.Count : index;
		if (from == to && index > oldIndex)
			index--;
		if (from == to && index == oldIndex)
			return true;
		var (selection, current, anchor) = (_selection, _current, _anchor);
		_moving = node;
		bool moved;
		try
		{
			TakeOut(from, oldIndex);
			moved = PutIn(to, index, node);
			if (!moved)
				PutIn(from, oldIndex, node);
		}
		finally
		{
			_moving = null;
		}
		// The way through the collections took it out of the tree for a moment.
		(_selection, _current, _anchor) = (selection, current, anchor);
		foreach (var selected in _selection)
			selected.Selected = true;
		DropLost();
		if (CheckBoxes && CascadeChecks)
		{
			CheckAbove(from.Parent);
			CheckAbove(to.Parent);
		}
		InvalidateRows();
		return moved;
	}

	IList? ListOf(TreeNodeCollection nodes) => (nodes.Parent is { } parent ? parent.Source : ItemsSource) as IList;

	/// <summary>Whether a node can go below another one, as far as the collections say.</summary>
	internal bool CanMove(TreeNode node, TreeNode? parent)
	{
		if (node.TreeView != this || (parent is not null && (parent.TreeView != this || parent == node || parent.IsDescendantOf(node))))
			return false;
		if (parent is { NeedsLoad: true })
			return false;
		bool Takes(TreeNodeCollection? nodes, bool bound) => !bound || ListOf(nodes!) is { IsReadOnly: false, IsFixedSize: false };
		var target = parent is null ? Nodes : parent.Nodes;
		// A node of an item only goes where items are, and one without an item only where none are.
		var targetBound = target.IsBound || (parent?.Item is not null);
		return node.Owner!.IsBound == targetBound && Takes(node.Owner, node.Owner.IsBound) && Takes(target, targetBound);
	}

	void TakeOut(TreeNodeCollection nodes, int index)
	{
		if (!nodes.IsBound)
		{
			nodes.RemoveAt(index);
			return;
		}
		var list = ListOf(nodes)!;
		list.RemoveAt(index);
		if (list is not INotifyCollectionChanged)
			SyncNodes(nodes, list);
	}

	bool PutIn(TreeNodeCollection nodes, int index, TreeNode node)
	{
		if (!nodes.IsBound && node.Item is null)
		{
			nodes.Insert(index, node);
			return true;
		}
		var list = ListOf(nodes)!;
		try
		{
			list.Insert(index, node.Item ?? node);
		}
		catch (Exception e) when (e is ArgumentException or InvalidCastException or NotSupportedException)
		{
			// A list of another type.
			return false;
		}
		if (list is not INotifyCollectionChanged)
			SyncNodes(nodes, list);
		return true;
	}

	/// <summary>Whether the user can drop nodes at a place, asking the application.</summary>
	internal bool AllowsDrop(IReadOnlyList<TreeNode> nodes, TreeNode? parent, int index)
	{
		foreach (var node in nodes)
		{
			if (!CanMove(node, parent))
				return false;
			var e = new TreeNodeDropEventArgs(node, parent, index);
			NodeDropping?.Invoke(this, e);
			if (e.Cancel)
				return false;
		}
		return nodes.Count > 0;
	}

	/// <summary>The user drops nodes at a place that <see cref="AllowsDrop"/> allowed.</summary>
	internal bool Drop(IReadOnlyList<TreeNode> nodes, TreeNode? parent, int index)
	{
		var moved = false;
		var target = parent?.Nodes ?? Nodes;
		// The node that they go before stays the same while they leave their places.
		var before = index >= 0 && index < target.Count ? target.Skip(index).FirstOrDefault(n => !nodes.Contains(n)) : null;
		foreach (var node in nodes)
		{
			if (!MoveNode(node, parent, before?.Index ?? -1))
				continue;
			moved = true;
			NodeMoved?.Invoke(this, new TreeNodeEventArgs(node));
		}
		if (moved && parent is not null)
			UserExpand(parent, true);
		return moved;
	}
}
