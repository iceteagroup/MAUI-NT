// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.ComponentModel;
using Microsoft.Maui.Controls;

namespace MauiNt.Suite;

/// <summary>
/// A node of a <see cref="TreeView"/>: a text with an icon, a check box and children. The application writes the nodes itself,
/// in XAML or in code, or the tree makes them for the items of <see cref="TreeView.ItemsSource"/>; then <see cref="Item"/> is
/// the item and the binding context.
/// </summary>
[ContentProperty(nameof(Nodes))]
public class TreeNode : BindableObject
{
	public static readonly BindableProperty TextProperty = BindableProperty.Create(nameof(Text), typeof(string), typeof(TreeNode), null, BindingMode.TwoWay, propertyChanged: (b, _, _) => ((TreeNode)b).TreeView?.OnTextChanged((TreeNode)b));
	public static readonly BindableProperty IconProperty = BindableProperty.Create(nameof(Icon), typeof(string), typeof(TreeNode), null, propertyChanged: (b, _, _) => ((TreeNode)b).TreeView?.Redraw());
	public static readonly BindableProperty IsExpandedProperty = BindableProperty.Create(nameof(IsExpanded), typeof(bool), typeof(TreeNode), false, BindingMode.TwoWay, propertyChanged: (b, _, _) => ((TreeNode)b).TreeView?.OnExpandedChanged((TreeNode)b));
	public static readonly BindableProperty IsCheckedProperty = BindableProperty.Create(nameof(IsChecked), typeof(bool?), typeof(TreeNode), false, BindingMode.TwoWay, propertyChanged: (b, _, _) => ((TreeNode)b).TreeView?.OnCheckedChanged((TreeNode)b));
	public static readonly BindableProperty IsEnabledProperty = BindableProperty.Create(nameof(IsEnabled), typeof(bool), typeof(TreeNode), true, propertyChanged: (b, _, _) => ((TreeNode)b).TreeView?.Redraw());
	public static readonly BindableProperty IsLeafProperty = BindableProperty.Create(nameof(IsLeaf), typeof(bool), typeof(TreeNode), false, propertyChanged: (b, _, _) => ((TreeNode)b).TreeView?.InvalidateRows());

	/// <summary>The collection that <see cref="TreeView.ChildrenBinding"/> finds in the item.</summary>
	internal static readonly BindableProperty ChildrenSourceProperty = BindableProperty.Create("ChildrenSource", typeof(IEnumerable), typeof(TreeNode), null, propertyChanged: (b, _, n) => ((TreeNode)b).OnChildrenSource((IEnumerable?)n));

	TreeNodeCollection? _nodes;
	TreeNodeCollection? _owner;
	SourceWatch? _watch;

	/// <summary>Creates a node.</summary>
	public TreeNode()
	{
	}

	/// <summary>Creates a node with a text and children.</summary>
	public TreeNode(string text, params TreeNode[] children)
	{
		Text = text;
		if (children.Length > 0)
			Nodes.AddRange(children);
	}

	/// <summary>Gets or sets the text. Without one, a node with an <see cref="Item"/> shows what its ToString gives.</summary>
	[Category("Appearance"), Description("The text of the node.")]
	public string Text { get => (string?)GetValue(TextProperty) ?? Item?.ToString() ?? ""; set => SetValue(TextProperty, value); }

	/// <summary>Gets or sets the icon before the text: path data of a 24 unit grid, SVG markup, a data URI, or an SVG or image file of the application.</summary>
	[Category("Appearance"), Description("The icon: path data of a 24 unit grid, SVG, or an image file of the application.")]
	public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }

	/// <summary>Gets or sets whether the children show.</summary>
	[Category("Behavior"), Description("Whether the children show.")]
	public bool IsExpanded { get => (bool)GetValue(IsExpandedProperty); set => SetValue(IsExpandedProperty, value); }

	/// <summary>Gets or sets whether the node is checked, null when only some of its children are (<see cref="TreeView.CheckBoxes"/>).</summary>
	[Category("Behavior"), Description("Whether the node is checked. Empty: some of its children are.")]
	public bool? IsChecked { get => (bool?)GetValue(IsCheckedProperty); set => SetValue(IsCheckedProperty, value); }

	/// <summary>Gets or sets whether the user can select, check, move and edit the node. Its children can still be reached.</summary>
	[Category("Behavior"), Description("Whether the user can select, check, move and edit the node.")]
	public bool IsEnabled { get => (bool)GetValue(IsEnabledProperty); set => SetValue(IsEnabledProperty, value); }

	/// <summary>Gets or sets that the node never has children: <see cref="TreeView.LoadChildren"/> isn't asked for them.</summary>
	[Category("Behavior"), Description("The node never has children, so none are loaded.")]
	public bool IsLeaf { get => (bool)GetValue(IsLeafProperty); set => SetValue(IsLeafProperty, value); }

	/// <summary>Gets the children.</summary>
	[Category("Data"), Description("The children of the node.")]
	public TreeNodeCollection Nodes
	{
		get
		{
			Materialize();
			return _nodes ??= new TreeNodeCollection(null, this);
		}
	}

	/// <summary>Gets the item that the node shows, null for a node that the application wrote.</summary>
	[Browsable(false)]
	public object? Item { get; internal set; }

	/// <summary>Gets or sets anything the application keeps with the node.</summary>
	[Browsable(false)]
	public object? Tag { get; set; }

	/// <summary>Gets the node that this one is a child of, null at the top.</summary>
	[Browsable(false)]
	public TreeNode? Parent => _owner?.Parent;

	/// <summary>Gets the tree that the node is in.</summary>
	[Browsable(false)]
	public TreeView? TreeView
	{
		get
		{
			var collection = _owner;
			while (collection?.Parent is { } parent)
				collection = parent._owner;
			return collection?.Tree;
		}
	}

	/// <summary>Gets how many nodes are above it: 0 at the top.</summary>
	[Browsable(false)]
	public int Level
	{
		get
		{
			var level = 0;
			for (var above = Parent; above is not null; above = above.Parent)
				level++;
			return level;
		}
	}

	/// <summary>Gets its place among its siblings, -1 outside of a tree.</summary>
	[Browsable(false)]
	public int Index => _owner?.IndexOfNode(this) ?? -1;

	/// <summary>Gets the texts from the top down to this node, with <see cref="TreeView.PathSeparator"/> between them.</summary>
	[Browsable(false)]
	public string FullPath
	{
		get
		{
			var texts = new List<string>();
			for (var node = this; node is not null; node = node.Parent)
				texts.Add(node.Text);
			texts.Reverse();
			return string.Join(TreeView?.PathSeparator ?? "\\", texts);
		}
	}

	/// <summary>Gets whether it has children, or may have some that aren't loaded.</summary>
	[Browsable(false)]
	public bool HasChildren => HasLoadedChildren || NeedsLoad;

	/// <summary>Gets whether its children are being loaded.</summary>
	[Browsable(false)]
	public bool IsLoading => Loading is not null;

	/// <summary>Gets why its children couldn't be loaded, null when they could.</summary>
	[Browsable(false)]
	public Exception? LoadError { get; internal set; }

	/// <summary>Gets or sets whether the node is selected.</summary>
	[Browsable(false)]
	public bool IsSelected
	{
		get => Selected;
		set
		{
			if (value != Selected)
				TreeView?.SetSelected(this, value);
		}
	}

	/// <summary>Shows the children.</summary>
	public void Expand() => IsExpanded = true;

	/// <summary>Hides the children.</summary>
	public void Collapse() => IsExpanded = false;

	/// <summary>Shows everything below the node that is loaded.</summary>
	public void ExpandAll()
	{
		foreach (var node in SelfAndDescendants())
		{
			if (node.HasLoadedChildren)
				node.IsExpanded = true;
		}
	}

	/// <summary>Shows the nodes above it, and scrolls to it.</summary>
	public void EnsureVisible() => TreeView?.ScrollTo(this);

	/// <summary>Lets the user change the text.</summary>
	public bool BeginEdit() => TreeView?.BeginEdit(this) == true;

	/// <summary>Takes the node out of the tree.</summary>
	public void Remove() => _owner?.Remove(this);

	/// <summary>Forgets the children that <see cref="TreeView.LoadChildren"/> gave, and asks for them again when the node is expanded.</summary>
	public void Reload() => TreeView?.Reload(this);

	/// <summary>Whether the node is below another one.</summary>
	public bool IsDescendantOf(TreeNode node)
	{
		for (var above = Parent; above is not null; above = above.Parent)
		{
			if (above == node)
				return true;
		}
		return false;
	}

	public override string ToString() => Text;

	// ── Inside the tree ─

	internal enum FilterState : byte
	{
		Hidden,
		Path,
		Match,
	}

	/// <summary>The place in <see cref="Owner"/>, valid through <see cref="TreeNodeCollection.IndexOfNode"/>.</summary>
	internal int Position;

	/// <summary>The row and the level in the rows that show. Valid while the tree's row is this node.</summary>
	internal int Row = -1;

	internal int RowLevel;

	internal FilterState Filtered;

	internal bool FilterExpanded;

	internal bool Selected;

	internal bool Loaded;

	internal CancellationTokenSource? Loading;

	internal IEnumerable? Source;

	bool _pending;

	internal TreeNodeCollection? Owner
	{
		get => _owner;
		set
		{
			_owner = value;
			if (Item is null)
				SetInheritedBindingContext(this, value is null ? null : value.Parent?.BindingContext ?? value.Tree?.BindingContext);
		}
	}

	/// <summary>The children made so far.</summary>
	internal TreeNodeCollection? MadeNodes => _nodes;

	internal bool HasLoadedChildren => _pending ? HasAny(Source) : _nodes is { Count: > 0 };

	internal bool NeedsLoad => !Loaded && !IsLeaf && !HasLoadedChildren && TreeView?.LoadChildren is not null;

	static bool HasAny(IEnumerable? source)
	{
		if (source is null)
			return false;
		if (source is ICollection collection)
			return collection.Count > 0;
		var all = source.GetEnumerator();
		try
		{
			return all.MoveNext();
		}
		finally
		{
			(all as IDisposable)?.Dispose();
		}
	}

	void OnChildrenSource(IEnumerable? source)
	{
		SetSource(source);
		TreeView?.InvalidateRows();
	}

	/// <summary>The items of the children. Their nodes are made when they are needed.</summary>
	internal void SetSource(IEnumerable? source)
	{
		Source = source;
		_watch?.End();
		_watch = SourceWatch.Follow(source, this);
		if (_nodes is { Count: > 0 } && TreeView is { } tree)
			tree.SyncNodes(_nodes, source);
		else
			_pending = source is not null;
	}

	/// <summary>Makes the nodes of the children, when that hasn't happened.</summary>
	internal void Materialize()
	{
		if (!_pending || TreeView is not { } tree)
			return;
		_pending = false;
		_nodes ??= new TreeNodeCollection(null, this);
		tree.SyncNodes(_nodes, Source);
	}

	/// <summary>The collection of the items changed.</summary>
	internal void OnSourceChanged(System.Collections.Specialized.NotifyCollectionChangedEventArgs? e)
	{
		if (TreeView is not { } tree)
		{
			// Out of the tree: read again when it is back.
			_pending = Source is not null;
			return;
		}
		if (_pending || _nodes is null)
		{
			_pending = Source is not null;
			tree.InvalidateRows();
		}
		else
			tree.SyncNodes(_nodes, Source, e);
	}

	/// <summary>This node and all below it, those of items too, that don't have to be loaded.</summary>
	internal IEnumerable<TreeNode> SelfAndDescendants(bool make = true)
	{
		var stack = new Stack<TreeNode>();
		stack.Push(this);
		while (stack.TryPop(out var node))
		{
			yield return node;
			if (make)
				node.Materialize();
			if (node._nodes is not { } nodes)
				continue;
			for (var i = nodes.Count - 1; i >= 0; i--)
				stack.Push(nodes[i]);
		}
	}

	protected override void OnBindingContextChanged()
	{
		base.OnBindingContextChanged();
		if (_nodes is null)
			return;
		foreach (var node in _nodes)
		{
			if (node.Item is null)
				SetInheritedBindingContext(node, BindingContext);
		}
	}
}
