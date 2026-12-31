// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.ComponentModel;
using System.Windows.Input;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Suite;

/// <summary>
/// A tree of nodes that the user expands, selects, checks, renames and drags. The nodes are written in XAML or code
/// (<see cref="Nodes"/>) or come from a hierarchy of items (<see cref="ItemsSource"/>, <see cref="ChildrenBinding"/>), and can be
/// loaded when they are needed (<see cref="LoadChildren"/>). <see cref="FilterText"/> searches the whole tree. Palette names
/// <c>TreeView.Text</c>, <c>TreeView.Muted</c>, <c>TreeView.Selected</c>, <c>TreeView.SelectedText</c>, <c>TreeView.Hover</c>,
/// <c>TreeView.Accent</c>, <c>TreeView.Line</c>, <c>TreeView.Match</c>.
/// </summary>
[Category("Suite")]
[ToolboxItem(true)]
[DefaultProperty(nameof(Nodes))]
[DefaultEvent(nameof(SelectionChanged))]
[ContentProperty(nameof(Nodes))]
[ElementHandler<TreeViewHandler>]
public partial class TreeView : View
{
	static BindableProperty Prop<T>(string name, T defaultValue, Action<TreeView>? changed = null, BindingMode mode = BindingMode.OneWay)
		=> BindableProperty.Create(name, typeof(T), typeof(TreeView), defaultValue, mode, propertyChanged: (b, _, _) => (changed ?? (static t => t.Redraw()))((TreeView)b));

	public static readonly BindableProperty ItemsSourceProperty = Prop<IEnumerable?>(nameof(ItemsSource), null, t => t.OnItemsSourceChanged());
	public static readonly BindableProperty ItemTemplateProperty = Prop<DataTemplate?>(nameof(ItemTemplate), null, t => t.Surface?.TemplateChanged());
	public static readonly BindableProperty SelectionModeProperty = Prop(nameof(SelectionMode), SelectionMode.Single, t => t.OnSelectionModeChanged());
	public static readonly BindableProperty SelectedNodeProperty = Prop<TreeNode?>(nameof(SelectedNode), null, t => t.OnSelectedNodeChanged(), BindingMode.TwoWay);
	public static readonly BindableProperty SelectedItemProperty = Prop<object?>(nameof(SelectedItem), null, t => t.OnSelectedItemChanged(), BindingMode.TwoWay);
	public static readonly BindableProperty SelectionChangedCommandProperty = Prop<ICommand?>(nameof(SelectionChangedCommand), null);
	public static readonly BindableProperty NodeActivatedCommandProperty = Prop<ICommand?>(nameof(NodeActivatedCommand), null);
	public static readonly BindableProperty CheckBoxesProperty = Prop(nameof(CheckBoxes), false, t => t.OnCheckBoxesChanged());
	public static readonly BindableProperty CascadeChecksProperty = Prop(nameof(CascadeChecks), true, t => t.OnCheckBoxesChanged());
	public static readonly BindableProperty LabelEditProperty = Prop(nameof(LabelEdit), false);
	public static readonly BindableProperty CanReorderNodesProperty = Prop(nameof(CanReorderNodes), false);
	public static readonly BindableProperty ExpandOnTapProperty = Prop(nameof(ExpandOnTap), false);
	public static readonly BindableProperty FilterTextProperty = Prop<string?>(nameof(FilterText), null, t => t.OnFilterChanged());
	public static readonly BindableProperty FilterProperty = Prop<Func<TreeNode, bool>?>(nameof(Filter), null, t => t.OnFilterChanged());
	public static readonly BindableProperty NodeSorterProperty = Prop<IComparer<TreeNode>?>(nameof(NodeSorter), null, t => t.InvalidateRows());
	public static readonly BindableProperty LoadChildrenProperty = Prop<Func<TreeNode, CancellationToken, Task<IEnumerable?>>?>(nameof(LoadChildren), null, t => t.InvalidateRows());
	public static readonly BindableProperty ItemHeightProperty = Prop(nameof(ItemHeight), -1.0, t => t.InvalidateSize());
	public static readonly BindableProperty IndentProperty = Prop(nameof(Indent), 20.0);
	public static readonly BindableProperty ShowLinesProperty = Prop(nameof(ShowLines), false);
	public static readonly BindableProperty FontFamilyProperty = Prop<string?>(nameof(FontFamily), null);
	public static readonly BindableProperty FontSizeProperty = Prop(nameof(FontSize), -1.0, t => t.InvalidateSize());
	public static readonly BindableProperty TextColorProperty = Prop<Color?>(nameof(TextColor), null);
	public static readonly BindableProperty PathSeparatorProperty = Prop(nameof(PathSeparator), "\\");

	/// <summary>Creates a tree.</summary>
	public TreeView() => Nodes = new TreeNodeCollection(this, null);

	internal TreeSurface? Surface => Handler?.PlatformView as TreeSurface;

	/// <summary>Gets the nodes at the top.</summary>
	[Category("Data"), Description("The nodes at the top of the tree.")]
	public TreeNodeCollection Nodes { get; }

	/// <summary>Gets or sets the items at the top. The tree makes a node for each; observable collections are followed.</summary>
	[Category("Data"), Description("The items at the top of the tree.")]
	public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }

	/// <summary>Gets or sets the view of a node, in place of the icon and the text. The item is its binding context, or the node when it has none.</summary>
	[Category("Appearance"), Description("The view of a node, in place of the icon and the text.")]
	public DataTemplate? ItemTemplate { get => (DataTemplate?)GetValue(ItemTemplateProperty); set => SetValue(ItemTemplateProperty, value); }

	/// <summary>Gets or sets how many nodes can be selected.</summary>
	[Category("Behavior"), Description("How many nodes can be selected.")]
	public SelectionMode SelectionMode { get => (SelectionMode)GetValue(SelectionModeProperty); set => SetValue(SelectionModeProperty, value); }

	/// <summary>Gets or sets the selected node, the last one of several.</summary>
	[Browsable(false)]
	public TreeNode? SelectedNode { get => (TreeNode?)GetValue(SelectedNodeProperty); set => SetValue(SelectedNodeProperty, value); }

	/// <summary>Gets or sets the item of the selected node. For a node without an item it is the node.</summary>
	[Browsable(false)]
	public object? SelectedItem { get => GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }

	/// <summary>Gets or sets the command that runs after the selection changed, with <see cref="SelectedItem"/>.</summary>
	[Category("Behavior"), Description("Runs after the selection changed, with the selected item.")]
	public ICommand? SelectionChangedCommand { get => (ICommand?)GetValue(SelectionChangedCommandProperty); set => SetValue(SelectionChangedCommandProperty, value); }

	/// <summary>Gets or sets the command that runs on a double click or Enter, with the item of the node.</summary>
	[Category("Behavior"), Description("Runs on a double click or Enter, with the item of the node.")]
	public ICommand? NodeActivatedCommand { get => (ICommand?)GetValue(NodeActivatedCommandProperty); set => SetValue(NodeActivatedCommandProperty, value); }

	/// <summary>Gets or sets whether the nodes have check boxes.</summary>
	[Category("Appearance"), Description("Whether the nodes have check boxes.")]
	public bool CheckBoxes { get => (bool)GetValue(CheckBoxesProperty); set => SetValue(CheckBoxesProperty, value); }

	/// <summary>Gets or sets whether a check goes to all nodes below, and the nodes above show whether all, some or none are checked.</summary>
	[Category("Behavior"), Description("Whether a check goes to the nodes below, and shows in those above.")]
	public bool CascadeChecks { get => (bool)GetValue(CascadeChecksProperty); set => SetValue(CascadeChecksProperty, value); }

	/// <summary>Gets or sets whether the user can change the texts (F2, or <see cref="BeginEdit"/> from a menu).</summary>
	[Category("Behavior"), Description("Whether the user can change the texts with F2.")]
	public bool LabelEdit { get => (bool)GetValue(LabelEditProperty); set => SetValue(LabelEditProperty, value); }

	/// <summary>Gets or sets whether the user can move nodes: with the mouse, a finger that holds a node first, or Alt and an arrow key.</summary>
	[Category("Behavior"), Description("Whether the user can move nodes.")]
	public bool CanReorderNodes { get => (bool)GetValue(CanReorderNodesProperty); set => SetValue(CanReorderNodesProperty, value); }

	/// <summary>Gets or sets whether a click anywhere on a node with children expands or collapses it.</summary>
	[Category("Behavior"), Description("Whether a click anywhere on a node with children expands or collapses it.")]
	public bool ExpandOnTap { get => (bool)GetValue(ExpandOnTapProperty); set => SetValue(ExpandOnTapProperty, value); }

	/// <summary>
	/// Gets or sets a text to search for. While there is one, only the nodes that contain it and those above them show, and the
	/// text is marked. What the user had expanded comes back afterwards.
	/// </summary>
	[Category("Behavior"), Description("Shows only the nodes that contain this text, and those above them.")]
	public string? FilterText { get => (string?)GetValue(FilterTextProperty); set => SetValue(FilterTextProperty, value); }

	/// <summary>Gets or sets which nodes show, null for all. Those above them show too. <see cref="RefreshFilter"/> asks again.</summary>
	[Browsable(false)]
	public Func<TreeNode, bool>? Filter { get => (Func<TreeNode, bool>?)GetValue(FilterProperty); set => SetValue(FilterProperty, value); }

	/// <summary>Gets or sets the order of siblings, null for the order they are in.</summary>
	[Browsable(false)]
	public IComparer<TreeNode>? NodeSorter { get => (IComparer<TreeNode>?)GetValue(NodeSorterProperty); set => SetValue(NodeSorterProperty, value); }

	/// <summary>
	/// Gets or sets what loads the children of a node when it is expanded for the first time: it gives their items, or nodes, or null
	/// when it has added them itself. Meanwhile the node shows that it is loading; collapsing it cancels.
	/// </summary>
	[Browsable(false)]
	public Func<TreeNode, CancellationToken, Task<IEnumerable?>>? LoadChildren { get => (Func<TreeNode, CancellationToken, Task<IEnumerable?>>?)GetValue(LoadChildrenProperty); set => SetValue(LoadChildrenProperty, value); }

	/// <summary>Gets or sets the height of every node, -1 for one that fits the text: at least 32, on phones and tablets 44.</summary>
	[Category("Appearance"), Description("The height of every node, -1 for one that fits the text.")]
	public double ItemHeight { get => (double)GetValue(ItemHeightProperty); set => SetValue(ItemHeightProperty, value); }

	/// <summary>Gets or sets how far children are moved in.</summary>
	[Category("Appearance"), Description("How far children are moved in.")]
	public double Indent { get => (double)GetValue(IndentProperty); set => SetValue(IndentProperty, value); }

	/// <summary>Gets or sets whether lines connect the nodes with their parents.</summary>
	[Category("Appearance"), Description("Whether lines connect the nodes with their parents.")]
	public bool ShowLines { get => (bool)GetValue(ShowLinesProperty); set => SetValue(ShowLinesProperty, value); }

	/// <summary>Gets or sets the font, null for the theme's.</summary>
	[Category("Appearance"), Description("The font. Empty: the theme's.")]
	public string? FontFamily { get => (string?)GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }

	/// <summary>Gets or sets the size of the texts, -1 for the theme's.</summary>
	[Category("Appearance"), Description("The size of the texts, -1 for the theme's.")]
	public double FontSize { get => (double)GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }

	/// <summary>Gets or sets the color of the texts, null for the theme's.</summary>
	[Category("Appearance"), Description("The color of the texts. Empty: the theme's.")]
	public Color? TextColor { get => (Color?)GetValue(TextColorProperty); set => SetValue(TextColorProperty, value); }

	/// <summary>Gets or sets what is between the texts of <see cref="TreeNode.FullPath"/>.</summary>
	[Category("Data"), Description("What is between the texts of a node's full path.")]
	public string PathSeparator { get => (string)GetValue(PathSeparatorProperty); set => SetValue(PathSeparatorProperty, value); }

	// The bindings go from the item to the node, as Picker.ItemDisplayBinding.

	BindingBase? _text;
	BindingBase? _icon;
	BindingBase? _children;
	BindingBase? _expanded;
	BindingBase? _checked;
	BindingBase? _enabled;
	BindingBase? _leaf;

	/// <summary>Gets or sets the binding that finds the text in an item. Two-way ones get the user's changes.</summary>
	[Category("Data"), Description("Finds the text in an item.")]
	public BindingBase? TextBinding { get => _text; set => SetNodeBinding(ref _text, value); }

	/// <summary>Gets or sets the binding that finds the icon in an item, see <see cref="TreeNode.Icon"/>.</summary>
	[Category("Data"), Description("Finds the icon in an item.")]
	public BindingBase? IconBinding { get => _icon; set => SetNodeBinding(ref _icon, value); }

	/// <summary>Gets or sets the binding that finds the children in an item, a collection.</summary>
	[Category("Data"), Description("Finds the children in an item.")]
	public BindingBase? ChildrenBinding { get => _children; set => SetNodeBinding(ref _children, value); }

	/// <summary>Gets or sets the binding between an item and <see cref="TreeNode.IsExpanded"/>.</summary>
	[Category("Data"), Description("Whether the node of an item is expanded.")]
	public BindingBase? IsExpandedBinding { get => _expanded; set => SetNodeBinding(ref _expanded, value); }

	/// <summary>Gets or sets the binding between an item and <see cref="TreeNode.IsChecked"/>.</summary>
	[Category("Data"), Description("Whether the node of an item is checked.")]
	public BindingBase? IsCheckedBinding { get => _checked; set => SetNodeBinding(ref _checked, value); }

	/// <summary>Gets or sets the binding that says whether the user can use the node of an item.</summary>
	[Category("Data"), Description("Whether the user can use the node of an item.")]
	public BindingBase? IsEnabledBinding { get => _enabled; set => SetNodeBinding(ref _enabled, value); }

	/// <summary>Gets or sets the binding that says that an item has no children to load.</summary>
	[Category("Data"), Description("Says that an item has no children to load.")]
	public BindingBase? IsLeafBinding { get => _leaf; set => SetNodeBinding(ref _leaf, value); }

	// Events

	/// <summary>Raised when other nodes are selected, by the user or in code.</summary>
	public event EventHandler<TreeSelectionChangedEventArgs>? SelectionChanged;

	/// <summary>Raised on a double click or Enter.</summary>
	public event EventHandler<TreeNodeEventArgs>? NodeActivated;

	/// <summary>Raised before the user expands a node.</summary>
	public event EventHandler<TreeNodeCancelEventArgs>? NodeExpanding;

	/// <summary>Raised after a node was expanded, by the user or in code.</summary>
	public event EventHandler<TreeNodeEventArgs>? NodeExpanded;

	/// <summary>Raised before the user collapses a node.</summary>
	public event EventHandler<TreeNodeCancelEventArgs>? NodeCollapsing;

	/// <summary>Raised after a node was collapsed, by the user or in code.</summary>
	public event EventHandler<TreeNodeEventArgs>? NodeCollapsed;

	/// <summary>Raised after a node was checked or unchecked: once, when the nodes above and below have followed.</summary>
	public event EventHandler<TreeNodeEventArgs>? NodeCheckedChanged;

	/// <summary>Raised before the user changes the text of a node.</summary>
	public event EventHandler<TreeNodeCancelEventArgs>? LabelEditing;

	/// <summary>Raised when the user has changed the text of a node, before the node gets it.</summary>
	public event EventHandler<TreeNodeLabelEditEventArgs>? LabelEdited;

	/// <summary>Raised while the user drags a node, for each new place, and before it moves there: <see cref="TreeNodeCancelEventArgs.Cancel"/> says no to the place.</summary>
	public event EventHandler<TreeNodeDropEventArgs>? NodeDropping;

	/// <summary>Raised after the user moved a node.</summary>
	public event EventHandler<TreeNodeEventArgs>? NodeMoved;

	/// <summary>Raised when <see cref="LoadChildren"/> failed. The node is collapsed; expanding it tries again.</summary>
	public event EventHandler<TreeNodeLoadFailedEventArgs>? LoadFailed;

	/// <summary>Gets the node that a context menu is for: the one under the pointer or the finger, or the one the keyboard is on.</summary>
	[Browsable(false)]
	public TreeNode? ContextNode { get; internal set; }

	/// <summary>Draws again.</summary>
	internal void Redraw() => Surface?.Update();

	internal void InvalidateSize()
	{
		InvalidateMeasure();
		Redraw();
	}

	protected override void OnBindingContextChanged()
	{
		base.OnBindingContextChanged();
		foreach (var node in Nodes)
		{
			if (node.Item is null)
				SetInheritedBindingContext(node, BindingContext);
		}
	}

	/// <summary>Shows the nodes above a node, and scrolls to it.</summary>
	public void ScrollTo(TreeNode node, bool animate = false)
	{
		ArgumentNullException.ThrowIfNull(node);
		if (node.TreeView != this)
			return;
		for (var above = node.Parent; above is not null; above = above.Parent)
		{
			if (IsFiltering)
			{
				if (!above.FilterExpanded)
				{
					above.FilterExpanded = true;
					InvalidateRows();
				}
			}
			else
				above.IsExpanded = true;
		}
		Surface?.Reveal(node, animate);
	}

	/// <summary>Expands every node whose children are loaded.</summary>
	public void ExpandAll()
	{
		foreach (var node in Nodes.ToList())
			node.ExpandAll();
	}

	/// <summary>Collapses every node.</summary>
	public void CollapseAll()
	{
		foreach (var node in AllNodes(make: false).ToList())
			node.IsExpanded = false;
	}

	/// <summary>All nodes from the top down, those of items too. What has to be loaded first is left out.</summary>
	public IEnumerable<TreeNode> GetAllNodes() => AllNodes(make: true);

	IEnumerable<TreeNode> AllNodes(bool make) => Nodes.SelectMany(n => n.SelfAndDescendants(make));

	/// <summary>Finds the node of an item.</summary>
	public TreeNode? FindNode(object item)
	{
		// First among the nodes that exist, then in the whole hierarchy.
		return AllNodes(make: false).FirstOrDefault(n => Equals(n.Item, item)) ?? AllNodes(make: true).FirstOrDefault(n => Equals(n.Item, item));
	}

	/// <summary>Finds the node with a <see cref="TreeNode.FullPath"/>.</summary>
	public TreeNode? FindPath(string path)
	{
		ArgumentNullException.ThrowIfNull(path);
		return Find(Nodes, path);

		// A text can contain the separator itself.
		TreeNode? Find(TreeNodeCollection nodes, string rest)
		{
			foreach (var node in nodes)
			{
				if (node.Text == rest)
					return node;
				if (rest.StartsWith(node.Text + PathSeparator, StringComparison.Ordinal) && Find(node.Nodes, rest[(node.Text.Length + PathSeparator.Length)..]) is { } found)
					return found;
			}
			return null;
		}
	}
}
