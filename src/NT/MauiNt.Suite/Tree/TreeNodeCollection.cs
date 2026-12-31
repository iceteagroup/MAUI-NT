// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace MauiNt.Suite;

/// <summary>The nodes at the top of a <see cref="TreeView"/>, or the children of a <see cref="TreeNode"/>.</summary>
public sealed class TreeNodeCollection : Collection<TreeNode>, INotifyCollectionChanged
{
	readonly TreeView? _tree;
	readonly TreeNode? _parent;
	bool _indexed = true;
	bool _batch;

	internal TreeNodeCollection(TreeView? tree, TreeNode? parent) : base(new List<TreeNode>()) => (_tree, _parent) = (tree, parent);

	/// <summary>Raised when nodes come or go.</summary>
	public event NotifyCollectionChangedEventHandler? CollectionChanged;

	internal TreeView? Tree => _tree ?? _parent?.TreeView;

	internal TreeNode? Parent => _parent;

	/// <summary>The nodes come from a collection of the application: only that one changes them.</summary>
	internal bool IsBound { get; set; }

	internal bool Syncing { get; set; }

	/// <summary>The nodes in the order of <see cref="TreeView.NodeSorter"/>, while nothing changed.</summary>
	internal (IComparer<TreeNode> Sorter, List<TreeNode> Nodes)? Sorted { get; set; }

	/// <summary>Adds a node with a text, and returns it.</summary>
	public TreeNode Add(string text, string? icon = null)
	{
		var node = new TreeNode { Text = text, Icon = icon };
		Add(node);
		return node;
	}

	/// <summary>Adds nodes at once.</summary>
	public void AddRange(IEnumerable<TreeNode> nodes)
	{
		ArgumentNullException.ThrowIfNull(nodes);
		var added = nodes.ToList();
		if (added.Count == 0)
			return;
		_batch = true;
		var before = Count;
		try
		{
			((List<TreeNode>)Items).EnsureCapacity(before + added.Count);
			foreach (var node in added)
				InsertItem(Count, node);
		}
		finally
		{
			_batch = false;
			if (Count != before)
				Changed(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
		}
	}

	/// <summary>Takes the place of all nodes. Those that stay keep everything.</summary>
	internal void ReplaceAll(List<TreeNode> nodes)
	{
		var stay = new HashSet<TreeNode>(nodes, ReferenceEqualityComparer.Instance);
		foreach (var node in Items)
		{
			if (!stay.Contains(node))
				Detach(node);
		}
		var list = (List<TreeNode>)Items;
		list.Clear();
		list.AddRange(nodes);
		foreach (var node in nodes)
		{
			if (node.Owner != this)
				Attach(node);
		}
		Changed(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
	}

	internal int IndexOfNode(TreeNode node)
	{
		if (!_indexed)
		{
			for (var i = 0; i < Items.Count; i++)
				Items[i].Position = i;
			_indexed = true;
		}
		return node.Position;
	}

	void Check()
	{
		if (IsBound && !Syncing)
			throw new InvalidOperationException("The nodes come from a collection: change that one (TreeView.ItemsSource, TreeView.ChildrenBinding).");
	}

	void Attach(TreeNode node) => node.Owner = this;

	static void Detach(TreeNode node) => node.Owner = null;

	void CheckNew(TreeNode node)
	{
		ArgumentNullException.ThrowIfNull(node);
		if (node.Owner is not null)
			throw new InvalidOperationException($"The node '{node.Text}' is in a tree already: remove it there first, or use TreeView.MoveNode.");
		for (var above = _parent; above is not null; above = above.Parent)
		{
			if (above == node)
				throw new InvalidOperationException($"The node '{node.Text}' can't be inside itself.");
		}
	}

	protected override void InsertItem(int index, TreeNode item)
	{
		Check();
		CheckNew(item);
		if (_indexed && index == Count)
			item.Position = index;
		else
			_indexed = false;
		base.InsertItem(index, item);
		Attach(item);
		Changed(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, item, index));
	}

	protected override void RemoveItem(int index)
	{
		Check();
		var node = this[index];
		_indexed &= index == Count - 1;
		base.RemoveItem(index);
		Detach(node);
		Changed(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, node, index));
	}

	protected override void SetItem(int index, TreeNode item)
	{
		Check();
		var old = this[index];
		if (old == item)
			return;
		CheckNew(item);
		base.SetItem(index, item);
		item.Position = index;
		Detach(old);
		Attach(item);
		Changed(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Replace, item, old, index));
	}

	protected override void ClearItems()
	{
		Check();
		if (Count == 0)
			return;
		foreach (var node in Items)
			Detach(node);
		base.ClearItems();
		Changed(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
	}

	void Changed(NotifyCollectionChangedEventArgs e)
	{
		if (e.Action == NotifyCollectionChangedAction.Reset)
			_indexed = false;
		Sorted = null;
		if (_batch)
			return;
		Tree?.OnNodesChanged(this, e);
		CollectionChanged?.Invoke(this, e);
	}
}
