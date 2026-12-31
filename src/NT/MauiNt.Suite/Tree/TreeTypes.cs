// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Controls;

namespace MauiNt.Suite;

/// <summary>Where a node is dropped, seen from the node under the pointer.</summary>
public enum TreeDropPosition
{
	/// <summary>Before it, as its sibling.</summary>
	Before,

	/// <summary>Into it, as its last child.</summary>
	Into,

	/// <summary>After it, as its sibling.</summary>
	After,
}

/// <summary>An event of a <see cref="TreeNode"/>.</summary>
public class TreeNodeEventArgs(TreeNode node) : EventArgs
{
	/// <summary>Gets the node.</summary>
	public TreeNode Node { get; } = node;

	/// <summary>Gets the item that the node shows, null for a node without one.</summary>
	public object? Item => Node.Item;
}

/// <summary>An event that comes before something the user does with a node.</summary>
public class TreeNodeCancelEventArgs(TreeNode node) : TreeNodeEventArgs(node)
{
	/// <summary>Gets or sets whether it doesn't happen.</summary>
	public bool Cancel { get; set; }
}

/// <summary>The user changed the text of a node.</summary>
public class TreeNodeLabelEditEventArgs(TreeNode node, string oldText, string newText) : TreeNodeCancelEventArgs(node)
{
	/// <summary>Gets the text before.</summary>
	public string OldText { get; } = oldText;

	/// <summary>Gets or sets the text that the node gets.</summary>
	public string NewText { get; set; } = newText;
}

/// <summary>The user moves a node.</summary>
public class TreeNodeDropEventArgs(TreeNode node, TreeNode? newParent, int newIndex) : TreeNodeCancelEventArgs(node)
{
	/// <summary>Gets the node that takes it, null for the top of the tree.</summary>
	public TreeNode? NewParent { get; } = newParent;

	/// <summary>Gets its place among the children there, counted before it leaves its old place.</summary>
	public int NewIndex { get; } = newIndex;
}

/// <summary>The children of a node couldn't be loaded.</summary>
public class TreeNodeLoadFailedEventArgs(TreeNode node, Exception exception) : TreeNodeEventArgs(node)
{
	/// <summary>Gets what <see cref="TreeView.LoadChildren"/> threw.</summary>
	public Exception Exception { get; } = exception;
}

/// <summary>Other nodes are selected.</summary>
public class TreeSelectionChangedEventArgs(IReadOnlyList<TreeNode> added, IReadOnlyList<TreeNode> removed) : EventArgs
{
	/// <summary>Gets the nodes that are selected now and weren't before.</summary>
	public IReadOnlyList<TreeNode> AddedNodes { get; } = added;

	/// <summary>Gets the nodes that were selected before and aren't now.</summary>
	public IReadOnlyList<TreeNode> RemovedNodes { get; } = removed;
}
