// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.Browser;

/// <summary>
/// The ARIA elements of a window from the nodes of an <see cref="AccessibilitySnapshot"/> (docs/ACCESSIBILITY.md, "Browser"),
/// without the layouts that say nothing, and with the rows a grid of ARIA needs around its cells.
/// </summary>
internal sealed class AriaMapping(AccessibilitySnapshot snapshot, double css, AriaIds ids)
{
	/// <summary>Builds the elements of a window; <paramref name="css"/>: CSS pixels per unit of the scene.</summary>
	public static AriaNode Build(AccessibilitySnapshot snapshot, AccessibleNode window, double css, AriaIds ids)
	{
		var size = window.Window.Root.Host.Size;
		var root = new AriaNode(ids.IdOf(window.Id)) { Role = "region", Bounds = (0, 0, size.Width * css, size.Height * css) };
		root.Set("aria-label", window.Name);
		new AriaMapping(snapshot, css, ids).AddChildren(window, root);
		return root;
	}

	IEnumerable<AccessibleNode> ChildrenOf(AccessibleNode node) => node.Children.Select(id => snapshot.Nodes[id]);

	void AddChildren(AccessibleNode container, AriaNode parent)
	{
		foreach (var child in ChildrenOf(container))
			Add(child, parent);
	}

	/// <summary>The role of a node: null for static text, "" for a node without an element of its own.</summary>
	string? RoleOf(AccessibleNode node, string? parentRole)
	{
		var item = node.Item!;
		return item.Role switch
		{
			MgSemanticRole.Text => null,
			MgSemanticRole.Button => "button",
			MgSemanticRole.TextField => "textbox",
			MgSemanticRole.CheckBox => "checkbox",
			MgSemanticRole.Switch => "switch",
			MgSemanticRole.Slider => "slider",
			MgSemanticRole.ProgressBar => "progressbar",
			MgSemanticRole.Image => "img",
			MgSemanticRole.Header => "heading",
			MgSemanticRole.Link => "link",
			// The content of an option is only its name for assistive technologies: items with more in them make a plain list.
			MgSemanticRole.List when item.Collection is { SelectionMode: not MgSemanticSelectionMode.None } or { IsHierarchical: true } && ChildrenOf(node).All(c => c.Children.Count == 0)
				=> item.Collection is { IsHierarchical: true } ? "tree" : "listbox",
			MgSemanticRole.List => "list",
			MgSemanticRole.ListItem => parentRole switch { "listbox" => "option", "tree" => "treeitem", "list" => "listitem", _ => "group" },
			MgSemanticRole.Tab => "tab",
			MgSemanticRole.TabList => "tablist",
			MgSemanticRole.RadioButton => "radio",
			MgSemanticRole.RadioGroup => "radiogroup",
			MgSemanticRole.Stepper => "spinbutton",
			MgSemanticRole.MenuBar => "menubar",
			MgSemanticRole.Menu => "menu",
			MgSemanticRole.MenuItem => item.Checked is not null ? "menuitemcheckbox" : "menuitem",
			MgSemanticRole.Dialog => "dialog",
			MgSemanticRole.Alert => "alertdialog",
			MgSemanticRole.Grid => "grid",
			MgSemanticRole.Cell => parentRole is "row" ? "gridcell" : "group",
			MgSemanticRole.ComboBox => "combobox",
			MgSemanticRole.Toolbar => "toolbar",
			_ => LandmarkOf(item.Landmark) ?? (node.Name.Length > 0 || item.Capabilities.HasFlag(MgSemanticCapabilities.Activate) ? "group" : ""),
		};
	}

	static string? LandmarkOf(MgLandmark landmark) => landmark switch
	{
		MgLandmark.None => null,
		MgLandmark.Main => "main",
		MgLandmark.Navigation => "navigation",
		MgLandmark.Search => "search",
		MgLandmark.Banner => "banner",
		MgLandmark.Complementary => "complementary",
		MgLandmark.ContentInfo => "contentinfo",
		_ => "region",
	};

	(double, double, double, double) BoundsOf(MgSemanticNode item) => (item.Bounds.X * css, item.Bounds.Y * css, item.Bounds.Width * css, item.Bounds.Height * css);

	void Add(AccessibleNode node, AriaNode parent)
	{
		var item = node.Item!;
		var role = RoleOf(node, parent.Role);
		if (role is "" || (role is null && node.Name.Length == 0))
		{
			AddChildren(node, parent);
			return;
		}

		var result = new AriaNode(ids.IdOf(node.Id)) { Role = role, Bounds = BoundsOf(item) };
		parent.Children.Add(result);
		result.Set("aria-description", DescriptionOf(node, role));
		if (role is null or "heading")
			result.Text = node.Name;
		else
			result.Set("aria-label", node.Name);
		if (!item.Enabled)
			result.Set("aria-disabled", true);
		// An open menu's entry has the focus without being focusable by itself.
		if (item.Enabled && (item.IsFocusable || item.IsFocused))
			result.Flags |= AriaNodeFlags.Focusable;
		if (item.Capabilities.HasFlag(MgSemanticCapabilities.Activate) && item.Role != MgSemanticRole.TextField)
			result.Flags |= AriaNodeFlags.Clickable;
		if (role is null)
			return;
		AddState(node, item, role, result);
		if (role is "grid")
			AddRows(node, result);
		else
			AddChildren(node, result);
	}

	static string DescriptionOf(AccessibleNode node, string? role)
	{
		var value = role is null or "textbox" or "combobox" or "slider" or "spinbutton" or "progressbar" ? null : node.Item!.Value;
		return string.IsNullOrEmpty(value) || value == node.Name ? node.Description : node.Description.Length == 0 ? value : value + ". " + node.Description;
	}

	/// <summary>
	/// The cells of a grid by row; what is not a cell stays in the grid. A calendar of two months has two cells for a place:
	/// the second begins another row.
	/// </summary>
	void AddRows(AccessibleNode grid, AriaNode parent)
	{
		var rows = new Dictionary<int, (AriaNode Element, int LastColumn, int Count)>();
		foreach (var child in ChildrenOf(grid))
		{
			if (child.Cell is not { } cell)
			{
				Add(child, parent);
				continue;
			}
			var bounds = child.Item!.Bounds;
			var found = rows.TryGetValue(cell.Row, out var last);
			var row = last.Element;
			if (!found || cell.Column <= last.LastColumn)
			{
				last.Count++;
				row = new AriaNode(ids.IdOf($"{grid.Id}_row{cell.Row}_{last.Count}")) { Role = "row", Bounds = BoundsOf(child.Item) };
				row.Set("aria-rowindex", cell.Row + 1);
				parent.Children.Add(row);
			}
			rows[cell.Row] = (row, cell.Column, last.Count);
			var (x, y, width, height) = row.Bounds;
			double left = Math.Min(x, bounds.X * css), top = Math.Min(y, bounds.Y * css);
			row.Bounds = (left, top, Math.Max(x + width, bounds.Right * css) - left, Math.Max(y + height, bounds.Bottom * css) - top);
			Add(child, row);
		}
	}

	static void AddState(AccessibleNode node, MgSemanticNode item, string role, AriaNode result)
	{
		switch (role)
		{
			case "checkbox" or "switch" or "menuitemcheckbox":
				result.Set("aria-checked", item.Checked == true);
				break;
			case "radio":
				result.Set("aria-checked", item.Checked ?? item.Selected ?? false);
				break;
			case "button" when (item.Checked ?? item.Selected) is { } pressed:
				result.Set("aria-pressed", pressed);
				break;
			case "listitem" or "group" when item.Selected == true:
				result.Set("aria-current", true);
				break;
			case "option" or "treeitem" or "gridcell" or "tab" when item.Selected is { } selected:
				result.Set("aria-selected", selected);
				break;
			case "listbox" or "grid" or "tree" when node.IsMultipleSelection:
				result.Set("aria-multiselectable", true);
				break;
			case "heading":
				result.Set("aria-level", Math.Max(item.HeadingLevel, 1));
				break;
			case "dialog" or "alertdialog" when item.IsModal:
				result.Set("aria-modal", true);
				break;
			case "textbox":
				result.Flags |= AriaNodeFlags.TextField | (item.IsPassword ? AriaNodeFlags.Password : 0);
				result.Text = item.IsPassword ? null : item.Value?.Replace("\r\n", "\n", StringComparison.Ordinal);
				if (item.Placeholder != node.Name)
					result.Set("aria-placeholder", item.Placeholder);
				if (item.IsReadOnly)
					result.Set("aria-readonly", true);
				if (item.IsMultiline)
					result.Set("aria-multiline", true);
				break;
			case "combobox":
				result.Text = item.Value;
				result.Set("aria-haspopup", "listbox");
				result.Set("aria-expanded", item.Expanded == true);
				break;
			case "slider" or "progressbar" or "spinbutton":
				if (item.Range is { } range)
				{
					result.Set("aria-valuemin", range.Minimum);
					result.Set("aria-valuemax", range.Maximum);
					result.Set("aria-valuenow", Math.Round(range.Current, 6));
				}
				result.Set("aria-valuetext", item.Value);
				break;
		}

		if (item.Expanded is { } expanded && role is not "combobox")
			result.Set("aria-expanded", expanded);
		if (item.IsRequired)
			result.Set("aria-required", true);
		if (item.IsInvalid)
			result.Set("aria-invalid", true);
		if (role is "grid" && node.Table is { } table)
		{
			result.Set("aria-rowcount", table.Rows);
			result.Set("aria-colcount", table.Columns);
		}
		if (node.Cell is { } cell)
		{
			result.Set("aria-colindex", cell.Column + 1);
			if (cell.RowSpan > 1)
				result.Set("aria-rowspan", cell.RowSpan);
			if (cell.ColumnSpan > 1)
				result.Set("aria-colspan", cell.ColumnSpan);
		}
		else if (item.CollectionItem is { } place && role is "option" or "listitem" or "treeitem" or "tab" or "radio" or "menuitem" or "menuitemcheckbox")
		{
			result.Set("aria-posinset", place.PositionInSet);
			result.Set("aria-setsize", place.SetSize);
		}
	}
}
