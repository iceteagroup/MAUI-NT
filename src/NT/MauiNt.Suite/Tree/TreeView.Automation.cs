// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Controls;

namespace MauiNt.Suite;

// What an agent (docs/MCP.md), a script or a UI test can do with a tree and read from it.
public partial class TreeView : IAutomationActions, IAutomationData
{
	IEnumerable<AutomationActionInfo> IAutomationActions.GetActions()
	{
		AutomationActionParameter[] node = [new("node", typeof(string), "The node: its full path (data gives it), its text, or the number of its row.")];
		yield return new("expand", "Shows the children of a node, and loads them when they aren't there yet.", node);
		yield return new("collapse", "Hides the children of a node.", node);
		yield return new("expand_all", "Expands every node whose children are loaded.", []);
		yield return new("collapse_all", "Collapses every node.", []);
		yield return new("scroll_to", "Expands the nodes above a node and scrolls to it.", node);
		if (SelectionMode != SelectionMode.None)
		{
			yield return new("select", "Selects a node (one more, with several and add).", [.. node, new("add", typeof(bool), "Keeps the others selected, when several can be.", false)]);
			yield return new("clear_selection", "Selects nothing.", []);
		}
		yield return new("activate", "Does what a double click does (NodeActivated).", node);
		if (CheckBoxes)
			yield return new("set_checked", "Checks a node or takes the check away.", [.. node, new("checked", typeof(bool), "Checked.")]);
		if (LabelEdit)
			yield return new("rename", "Changes the text of a node.", [.. node, new("text", typeof(string), "The new text.")]);
		if (CanReorderNodes)
			yield return new("move", "Moves a node with everything below it.", [.. node, new("parent", typeof(string), "Its new parent, empty for the top.", false), new("index", typeof(int), "Its place there, the end when left out.", false)]);
		yield return new("filter", "Shows only the nodes that contain a text, and those above them. An empty text shows all.", [new("text", typeof(string), "The text.", false)]);
	}

	object? IAutomationActions.Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (!IsEnabled)
			throw new AutomationException("the TreeView is disabled");
		TreeNode Node(bool enabled = true)
		{
			var node = NodeOf(arguments.GetValueOrDefault("node"));
			return !enabled || node.IsEnabled ? node : throw new AutomationException($"the node '{node.FullPath}' is disabled");
		}
		switch (action)
		{
			case "expand" or "collapse":
			{
				var node = Node(enabled: false);
				if (action == "expand" && !node.HasChildren)
					throw new AutomationException($"the node '{node.FullPath}' has no children");
				UserExpand(node, action == "expand");
				// Loading begins with the rows.
				_ = Rows;
				return Report(node, ("expanded", ShowsChildren(node)), ("loading", node.IsLoading));
			}
			case "expand_all":
				ExpandAll();
				return new Dictionary<string, object?> { ["rows"] = Rows.Count };
			case "collapse_all":
				CollapseAll();
				return new Dictionary<string, object?> { ["rows"] = Rows.Count };
			case "scroll_to":
			{
				var node = Node(enabled: false);
				ScrollTo(node);
				return Report(node, ("row", IsRow(node) ? node.Row : null));
			}
			case "select" when SelectionMode != SelectionMode.None:
			{
				var node = Node();
				var add = arguments.GetValueOrDefault("add") is true && SelectionMode == SelectionMode.Multiple;
				if (!add || !node.IsSelected)
					UserSelect(node, toggle: add, extend: false);
				ScrollTo(node);
				return Report(node, ("selected", SelectedNodes.Select(n => n.FullPath).ToList()));
			}
			case "clear_selection":
				ClearSelection();
				return new Dictionary<string, object?> { ["selected"] = Array.Empty<string>() };
			case "activate":
			{
				var node = Node();
				Activate(node);
				return Report(node);
			}
			case "set_checked" when CheckBoxes:
			{
				var node = Node();
				node.IsChecked = arguments.GetValueOrDefault("checked") is not false;
				return Report(node, ("checked", node.IsChecked));
			}
			case "rename" when LabelEdit:
			{
				var node = Node();
				var editing = new TreeNodeCancelEventArgs(node);
				LabelEditing?.Invoke(this, editing);
				var text = arguments.GetValueOrDefault("text") as string ?? "";
				if (editing.Cancel || (text != node.Text && !Rename(node, text)))
					throw new AutomationException($"the application doesn't let '{node.FullPath}' be renamed to '{text}'");
				return Report(node);
			}
			case "move" when CanReorderNodes:
			{
				var node = Node();
				var parent = arguments.GetValueOrDefault("parent") is string { Length: > 0 } name ? NodeOf(name) : null;
				var index = arguments.GetValueOrDefault("index") is int i ? i : -1;
				index = index < 0 ? (parent?.Nodes ?? Nodes).Count : index;
				if (!AllowsDrop([node], parent, index) || !Drop([node], parent, index))
					throw new AutomationException($"the node '{node.FullPath}' can't go there");
				return Report(node, ("index", node.Index));
			}
			case "filter":
				FilterText = arguments.GetValueOrDefault("text") as string;
				return new Dictionary<string, object?> { ["found"] = GetMatchCount(), ["rows"] = Rows.Count };
			default:
				throw new AutomationException($"unknown action '{action}'");
		}
	}

	static Dictionary<string, object?> Report(TreeNode node, params (string Key, object? Value)[] fields)
	{
		var report = new Dictionary<string, object?> { ["node"] = node.FullPath };
		foreach (var (key, value) in fields)
			report[key] = value;
		return report;
	}

	TreeNode NodeOf(object? value)
	{
		var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
		if (FindPath(text) is { } path)
			return path;
		if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var row) && row < Rows.Count)
			return Rows[row];
		foreach (var nodes in new[] { Rows, AllNodes(make: true) })
		{
			var found = nodes.Where(n => string.Equals(n.Text, text, StringComparison.OrdinalIgnoreCase)).Take(2).ToList();
			if (found.Count == 1)
				return found[0];
			if (found.Count > 1)
				throw new AutomationException($"several nodes are called '{text}': use the full path, such as '{found[0].FullPath}'");
		}
		throw new AutomationException($"no node '{text}'");
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var rows = Rows;
		var page = rows.Skip(offset).Take(limit).Select(n => (IReadOnlyList<object?>)
			[n.FullPath, n.Text, n.RowLevel, n.HasChildren ? ShowsChildren(n) : null, CheckBoxes ? n.IsChecked is { } check ? check : "partly" : null, n.IsSelected, n.IsEnabled]).ToList();
		return new AutomationDataPage(["Path", "Text", "Level", "Expanded", "Checked", "Selected", "Enabled"], page, rows.Count)
		{
			Details = new Dictionary<string, object?>
			{
				["kind"] = "tree",
				["note"] = "The rows are the nodes that show. Expand a node or filter to see others.",
				["selection_mode"] = SelectionMode.ToString(),
				["filter"] = FilterText,
				["path_separator"] = PathSeparator,
			},
		};
	}
}
