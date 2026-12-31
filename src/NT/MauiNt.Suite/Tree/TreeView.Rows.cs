// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using System.Text;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Suite;

// The nodes of items, and the rows that show.
public partial class TreeView
{
	SourceWatch? _watch;
	DataTemplate? _nodeTemplate;
	TreeNode? _moving;
	List<TreeNode> _rows = [];
	readonly List<TreeNode> _toLoad = [];
	bool _rowsDirty = true;
	bool _filterDirty;
	bool _building;

	// ── The nodes of items ─

	void SetNodeBinding(ref BindingBase? field, BindingBase? value)
	{
		if (field == value)
			return;
		OnPropertyChanging(nameof(ItemsSource));
		field = value;
		_nodeTemplate = null;
		OnPropertyChanged(nameof(ItemsSource));
		if (ItemsSource is not null)
			OnItemsSourceChanged();
	}

	TreeNode CreateNode(object? item)
	{
		if (item is TreeNode own)
			return own;
		if (_moving is { Owner: null } moving && Equals(moving.Item, item))
			return moving;
		if (_nodeTemplate is null)
		{
			// The template clones the bindings for each node.
			_nodeTemplate = new DataTemplate(static () => new TreeNode());
			void Bind(BindableProperty property, BindingBase? binding)
			{
				if (binding is not null)
					_nodeTemplate.SetBinding(property, binding);
			}
			Bind(TreeNode.TextProperty, _text);
			Bind(TreeNode.IconProperty, _icon);
			Bind(TreeNode.ChildrenSourceProperty, _children);
			Bind(TreeNode.IsExpandedProperty, _expanded);
			Bind(TreeNode.IsCheckedProperty, _checked);
			Bind(TreeNode.IsEnabledProperty, _enabled);
			Bind(TreeNode.IsLeafProperty, _leaf);
		}
		var node = (TreeNode)_nodeTemplate.CreateContent();
		node.Item = item;
		node.BindingContext = item;
		return node;
	}

	void OnItemsSourceChanged()
	{
		_watch?.End();
		_watch = SourceWatch.Follow(ItemsSource, this);
		// Other bindings or another hierarchy: nothing of the old nodes is kept.
		Nodes.IsBound = false;
		Nodes.Clear();
		if (ItemsSource is null)
			return;
		SyncNodes(Nodes, ItemsSource);
		OnSelectedItemChanged();
	}

	internal void OnSourceChanged(NotifyCollectionChangedEventArgs? e) => SyncNodes(Nodes, ItemsSource, e);

	/// <summary>Makes the nodes follow the items. A node whose item stays keeps what is expanded, checked and selected in it.</summary>
	internal void SyncNodes(TreeNodeCollection nodes, IEnumerable? source, NotifyCollectionChangedEventArgs? e = null)
	{
		nodes.IsBound = true;
		nodes.Syncing = true;
		try
		{
			if (e is null || !TrySync(nodes, source, e))
			{
				var before = new Dictionary<object, Queue<TreeNode>>();
				foreach (var node in nodes)
				{
					if ((node.Item ?? node) is not { } key)
						continue;
					if (!before.TryGetValue(key, out var same))
						before[key] = same = new Queue<TreeNode>();
					same.Enqueue(node);
				}
				var made = new List<TreeNode>();
				foreach (var entry in source ?? Array.Empty<object>())
					made.Add(entry is not null && before.TryGetValue(entry, out var same) && same.TryDequeue(out var node) ? node : CreateNode(entry));
				if (made.Count > 0 || nodes.Count > 0)
					nodes.ReplaceAll(made);
			}
		}
		finally
		{
			nodes.Syncing = false;
		}
		// A node that was selected by its item before it was there.
		if (SelectedItem is { } item && SelectedNode is null && SelectionMode != SelectionMode.None
			&& nodes.SelectMany(n => n.SelfAndDescendants(make: false)).FirstOrDefault(n => Equals(n.Item, item)) is { } wanted)
			Select([wanted]);
	}

	bool TrySync(TreeNodeCollection nodes, IEnumerable? source, NotifyCollectionChangedEventArgs e)
	{
		// Only when the collection has changed by exactly this since the last time.
		if (source is not ICollection collection || collection.Count != nodes.Count + (e.NewItems?.Count ?? 0) - (e.OldItems?.Count ?? 0))
			return false;
		switch (e.Action)
		{
			case NotifyCollectionChangedAction.Add when e.NewStartingIndex >= 0 && e.NewStartingIndex <= nodes.Count && e.NewItems!.Count < 100:
				for (var i = 0; i < e.NewItems.Count; i++)
					nodes.Insert(e.NewStartingIndex + i, CreateNode(e.NewItems[i]));
				return true;
			case NotifyCollectionChangedAction.Remove when e.OldStartingIndex >= 0 && e.OldItems!.Count == 1 && e.OldStartingIndex < nodes.Count && Equals(nodes[e.OldStartingIndex].Item, e.OldItems[0]):
				nodes.RemoveAt(e.OldStartingIndex);
				return true;
			default:
				return false;
		}
	}

	/// <summary>Nodes came or went.</summary>
	internal void OnNodesChanged(TreeNodeCollection nodes, NotifyCollectionChangedEventArgs e)
	{
		if (_building)
			return;
		InvalidateRows();
		if (e.Action != NotifyCollectionChangedAction.Add && _moving is null)
			DropLost();
		if (!CheckBoxes || !CascadeChecks || _cascading || _moving is not null || (nodes.IsBound && _checked is not null))
			return;
		if (e.Action == NotifyCollectionChangedAction.Add)
			SettleChecks(e.NewItems!.Cast<TreeNode>());
		else if (e.Action != NotifyCollectionChangedAction.Remove)
			SettleChecks(nodes);
		CheckAbove(nodes.Parent);
	}

	/// <summary>Forgets nodes that have left the tree.</summary>
	void DropLost()
	{
		if (_selection.Count > 0 && _selection.Exists(n => n.TreeView != this))
			Select(_selection.Where(n => n.TreeView == this).ToList());
		if (_current is { } current && current.TreeView != this)
			_current = null;
		if (ContextNode is { } context && context.TreeView != this)
			ContextNode = null;
	}

	// ── The rows ─

	internal void InvalidateRows()
	{
		_rowsDirty = true;
		_filterDirty = true;
		if (!_building)
			Surface?.RowsChanged();
	}

	/// <summary>The nodes that show, from the top down. Read again after a change, when they are needed.</summary>
	internal List<TreeNode> Rows
	{
		get
		{
			if (_rowsDirty && !_building)
				BuildRows();
			return _rows;
		}
	}

	internal bool IsRow(TreeNode node) => Rows is var rows && node.Row >= 0 && node.Row < rows.Count && rows[node.Row] == node;

	internal bool IsFiltering => !string.IsNullOrEmpty(FilterText) || Filter is not null;

	/// <summary>Whether the children of a node show, also while a filter opens nodes itself.</summary>
	internal bool ShowsChildren(TreeNode node) => IsFiltering ? node.FilterExpanded : node.IsExpanded;

	void BuildRows()
	{
		_building = true;
		_toLoad.Clear();
		try
		{
			var filtering = IsFiltering;
			if (filtering && _filterDirty)
				Match();
			_filterDirty = false;
			_rowsDirty = false;
			var rows = new List<TreeNode>(_rows.Count);
			var levels = new Stack<(IReadOnlyList<TreeNode> Nodes, int Next)>();
			levels.Push((View(Nodes, filtering), 0));
			while (levels.TryPop(out var level))
			{
				var (nodes, next) = level;
				while (next < nodes.Count)
				{
					var node = nodes[next++];
					node.Row = rows.Count;
					node.RowLevel = levels.Count;
					rows.Add(node);
					if (!ShowsChildren(node))
						continue;
					if (node.NeedsLoad)
					{
						if (!node.IsLoading)
							_toLoad.Add(node);
						continue;
					}
					if (!node.HasLoadedChildren)
						continue;
					levels.Push((nodes, next));
					(nodes, next) = (View(node.Nodes, filtering), 0);
				}
			}
			_rows = rows;
		}
		finally
		{
			_building = false;
		}
		// Not here: the rows are also read while drawing, and the application may answer at once.
		if (_toLoad.Count > 0)
			Dispatcher.Dispatch(StartLoads);
	}

	/// <summary>Loads the children of the nodes that opened.</summary>
	void StartLoads()
	{
		_ = Rows;
		foreach (var node in _toLoad.ToArray())
		{
			if (node.TreeView == this && node.NeedsLoad)
				_ = Load(node);
		}
	}

	/// <summary>The siblings that show, in their order.</summary>
	IReadOnlyList<TreeNode> View(TreeNodeCollection nodes, bool filtering)
	{
		IReadOnlyList<TreeNode> view = nodes;
		if (NodeSorter is { } sorter)
		{
			if (nodes.Sorted is not { } sorted || sorted.Sorter != sorter)
				nodes.Sorted = sorted = (sorter, nodes.OrderBy(n => n, sorter).ToList());
			view = sorted.Nodes;
		}
		if (!filtering)
			return view;
		// Below a node that was found itself everything can be reached.
		var found = view.Where(n => n.Filtered != TreeNode.FilterState.Hidden).ToList();
		return found.Count > 0 || nodes.Parent is null ? found : view;
	}

	void OnFilterChanged()
	{
		var was = _current ?? SelectedNode;
		InvalidateRows();
		// Back from a search the node that the user picked stays in view.
		if (was is not null && IsRow(was))
			Surface?.Reveal(was, false);
		OnPropertyChanged(nameof(IsFiltering));
	}

	/// <summary>Asks <see cref="Filter"/> again.</summary>
	public void RefreshFilter() => InvalidateRows();

	/// <summary>Gets how many nodes the filter finds, those above them not counted.</summary>
	public int GetMatchCount()
	{
		if (!IsFiltering)
			return 0;
		_ = Rows;
		return AllNodes(make: false).Count(n => n.Filtered == TreeNode.FilterState.Match);
	}

	void Match()
	{
		var all = AllNodes(make: true).ToList();
		var text = FilterText;
		foreach (var node in all)
		{
			node.Filtered = (string.IsNullOrEmpty(text) || Find(node.Text, text).Index >= 0) && Filter?.Invoke(node) != false ? TreeNode.FilterState.Match : TreeNode.FilterState.Hidden;
			node.FilterExpanded = false;
		}
		// Children come after their parent: backwards each one is done before its parent is.
		for (var i = all.Count - 1; i >= 0; i--)
		{
			if (all[i].Filtered == TreeNode.FilterState.Hidden || all[i].Parent is not { } parent)
				continue;
			parent.FilterExpanded = true;
			if (parent.Filtered == TreeNode.FilterState.Hidden)
				parent.Filtered = TreeNode.FilterState.Path;
		}
	}

	/// <summary>The place of a text in another one, in any case and without accents.</summary>
	internal static (int Index, int Length) Find(string text, string part)
	{
		if (Ascii.IsValid(text) && Ascii.IsValid(part))
			return (text.IndexOf(part, StringComparison.OrdinalIgnoreCase), part.Length);
		var index = CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, part, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace, out var length);
		return (index, length);
	}

	internal void OnTextChanged(TreeNode node)
	{
		if (node.Owner is { Sorted: not null } nodes)
		{
			nodes.Sorted = null;
			InvalidateRows();
		}
		else if (IsFiltering)
			InvalidateRows();
		else
			Redraw();
	}

	// ── Expanding ─

	internal void OnExpandedChanged(TreeNode node)
	{
		if (!node.IsExpanded)
			node.Loading?.Cancel();
		else
			node.LoadError = null;
		_rowsDirty = true;
		if (!node.IsExpanded && !IsFiltering)
		{
			// What the user is on doesn't vanish: the node that closes over it takes its place, as in the other trees.
			if (_current?.IsDescendantOf(node) == true)
				_current = node;
			if (SelectionMode == SelectionMode.Single && SelectedNode?.IsDescendantOf(node) == true)
				Select(node.IsEnabled ? [node] : []);
		}
		if (!_building)
			Surface?.RowsChanged();
		(node.IsExpanded ? NodeExpanded : NodeCollapsed)?.Invoke(this, new TreeNodeEventArgs(node));
	}

	/// <summary>The user expands or collapses a node.</summary>
	internal bool UserExpand(TreeNode node, bool expand)
	{
		if (ShowsChildren(node) == expand || (expand && !node.HasChildren))
			return false;
		var e = new TreeNodeCancelEventArgs(node);
		(expand ? NodeExpanding : NodeCollapsing)?.Invoke(this, e);
		if (e.Cancel)
			return false;
		if (IsFiltering)
		{
			node.FilterExpanded = expand;
			if (!expand && _current?.IsDescendantOf(node) == true)
				_current = node;
			_rowsDirty = true;
			Surface?.RowsChanged();
		}
		else
			node.IsExpanded = expand;
		return true;
	}

	// ── Loading ─

	async Task Load(TreeNode node)
	{
		if (node.IsLoading || LoadChildren is not { } load)
			return;
		var cancel = node.Loading = new CancellationTokenSource();
		node.LoadError = null;
		Redraw();
		IEnumerable? items = null;
		Exception? error = null;
		try
		{
			items = await load(node, cancel.Token);
		}
		catch (OperationCanceledException) when (cancel.IsCancellationRequested)
		{
		}
		catch (Exception e)
		{
			error = e;
		}
		if (Dispatcher.IsDispatchRequired)
			Dispatcher.Dispatch(() => EndLoad(node, cancel, items, error));
		else
			EndLoad(node, cancel, items, error);
	}

	void EndLoad(TreeNode node, CancellationTokenSource cancel, IEnumerable? items, Exception? error)
	{
		var canceled = cancel.IsCancellationRequested;
		cancel.Dispose();
		if (node.Loading == cancel)
			node.Loading = null;
		if (node.TreeView != this)
			return;
		if (canceled)
		{
			// Expanded again in the meantime: it starts over.
			InvalidateRows();
			return;
		}
		if (error is not null)
		{
			node.IsExpanded = false;
			node.LoadError = error;
			Redraw();
			this.Announce(SuiteText.Format("LoadFailed", node.Text));
			LoadFailed?.Invoke(this, new TreeNodeLoadFailedEventArgs(node, error));
			return;
		}
		node.Loaded = true;
		if (items is not null && ItemsSource is null && items is IEnumerable<TreeNode> own and not INotifyCollectionChanged && !node.HasLoadedChildren)
			// The application's own nodes: it can change them later.
			node.Nodes.AddRange(own);
		else if (items is not null)
		{
			node.SetSource(items);
			node.Materialize();
		}
		if (CheckBoxes && CascadeChecks && node.IsChecked == true)
			CheckBelow(node, true);
		InvalidateRows();
	}

	internal void Reload(TreeNode node)
	{
		if (LoadChildren is null)
			return;
		node.Loading?.Cancel();
		if (node.Loaded)
		{
			if (node.MadeNodes is { } nodes)
			{
				nodes.IsBound = false;
				nodes.Clear();
			}
			node.SetSource((IEnumerable?)node.GetValue(TreeNode.ChildrenSourceProperty));
			node.Loaded = false;
		}
		node.LoadError = null;
		InvalidateRows();
	}
}
