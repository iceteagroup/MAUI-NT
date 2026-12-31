# The Suite package

`IceTeaGroup.MAUI-NT.Suite` (`src/NT/MauiNt.Suite`, assembly and namespace `MauiNt.Suite`, XAML namespace
`http://schemas.iceteagroup.com/maui-nt/suite`) holds the larger controls of business applications, for those that need
them. The controls are drawn as all controls of MAUI NT, follow its themes, and need no line in `MauiProgram`.

- [TreeView](#treeview): a hierarchy of nodes
- [The package](#the-package)

## TreeView

![A tree with icons, one with check boxes and lines, a search, and a drag between two nodes](images/suite/tree.png)

Nodes can be written down:

```xml
<suite:TreeView xmlns:suite="http://schemas.iceteagroup.com/maui-nt/suite" SelectionChanged="OnSelected">
  <suite:TreeNode Text="Animals" IsExpanded="True">
    <suite:TreeNode Text="Cat" />
    <suite:TreeNode Text="Dog" />
  </suite:TreeNode>
  <suite:TreeNode Text="Plants" />
</suite:TreeView>
```

or come from items:

```xml
<suite:TreeView ItemsSource="{Binding Folders}"
                TextBinding="{Binding Name}"
                ChildrenBinding="{Binding Folders}"
                IsExpandedBinding="{Binding IsOpen}"
                SelectedItem="{Binding Selected}" />
```

The bindings are read on each item: `TextBinding`, `IconBinding`, `ChildrenBinding`, `IsExpandedBinding`,
`IsCheckedBinding`, `IsEnabledBinding` and `IsLeafBinding`. Collections with change notification are followed, also from
other threads, and a node whose item moves in its collection keeps its state. The nodes of items are made when their
parent opens. `TreeNode.Item` is the item of a node, `FindNode(item)` the node of an item. Nodes of items are added and
removed in the collection, not in `Nodes`.

### Selecting

`SelectionMode` is MAUI's: `None`, `Single` (the default) or `Multiple`. `SelectedNode` and `SelectedItem` bind both ways;
`SelectedNodes` and `SelectedItems` have all of them, `SelectNodes` sets them. `SelectionChanged` tells which nodes came and
went, `SelectionChangedCommand` gets the item. A double click or Enter raises `NodeActivated` and runs
`NodeActivatedCommand`.

| Key | |
|---|---|
| Up, Down, Home, End, Page Up, Page Down | go to another node; with Shift select up to it, with Ctrl (⌘) only go there |
| Right, Left | expand and go in, go out and collapse; the other way round from right to left |
| letters | go to the next node that begins with them |
| Space | checks the node, or selects it |
| `+`, `-`, `*` | expand, collapse, expand all siblings |
| F2 | edits the text (`LabelEdit`) |
| Ctrl+A (⌘A) | selects all nodes that show |
| Alt+arrows | move the node (`CanReorderNodes`) |

`ContextNode` is the node under the last press, for a `FlyoutBase.ContextFlyout` on the tree.

### Check boxes

`CheckBoxes` shows them. With `CascadeChecks` (the default) a check goes to all nodes below, and the nodes above show whether
all or some of theirs are checked (`IsChecked` is then `null`). A click raises `NodeCheckedChanged` once, for the node that
was clicked. `GetCheckedNodes` finds the checked ones. With `IsCheckedBinding`
the items say what is checked, and get what the user checks.

### Searching and sorting

`FilterText` shows the nodes that contain the text, in any case and without regard to accents, opens the way to them and
marks what was found. `Filter` is a function for other conditions. Without them the tree is as it was before.
`NodeSorter` orders the children of each node; the order of the collections stays.

### Loading on demand

```csharp
tree.LoadChildren = async (node, cancel) => await service.GetFoldersAsync((Folder)node.Item!, cancel);
```

Every node can then be expanded, except those with `IsLeaf`. Children are asked for the first time a node opens; a spinner
shows meanwhile, and collapsing the node cancels. When it fails the node closes with a mark, `LoadFailed` has the
exception, and expanding it tries again. `Reload` on a node asks once more.

### Editing and moving

`LabelEdit` lets the user change a text with F2, or `BeginEdit` starts it. `LabelEditing` can refuse it, `LabelEdited` can
refuse or change the new text.

`CanReorderNodes` lets the user drag nodes with the mouse, or with a finger after holding it: before, after or into another
node. All selected nodes come along. A closed node opens when the drag rests on it, and the tree scrolls at its edges.
`NodeDropping` can refuse a place, `NodeMoved` comes after the move. Items move in their collections, which must be able to
change (`IList`). `MoveNode` does the same in code.

### Appearance

`ItemTemplate` (also a `DataTemplateSelector`) shows a view in place of the icon and the text. Only the views in sight exist;
their binding context is the item, or the node when it has none. All rows have the same height, `ItemHeight`.

`Icon` is path data of a 24 unit grid, SVG, or an image file of the application, as in the [modern controls](MODERN.md).
`Indent`, `ShowLines`, `FontFamily`, `FontSize` and `TextColor` do what they say. The colors come from the theme; an
application resource changes one of them: `TreeView.Text`, `TreeView.Muted`, `TreeView.Accent`, `TreeView.Selected`,
`TreeView.SelectedText`, `TreeView.Hover`, `TreeView.Line`, `TreeView.Match`, `TreeView.Error`.

### Screen readers and agents

Each node in sight is an item of a list with its level, its place among its siblings and whether it is open, and its check
box is a part of its own; a screen reader can expand, select and check. The built-in texts are translated into 13 languages.

With the [MCP server](MCP.md) an agent reads the rows that show (`get_data`) and can expand, collapse, select, check, rename, move
and filter nodes (`invoke`). A node is named by its full path (`Animals\Cat`), its text or its row.

### Speed

Measured with 100,100 nodes in a Release build without a window, on a virtual machine with 4 cores (Linux x64), with the
time to draw and write a picture of the window included, which alone takes 9 ms, in the second round:

| | |
|---|---|
| show the tree | 19 ms |
| expand all nodes | 23 ms |
| one scroll step, or a jump | 12 ms |
| find one node by its text | 24 ms |
| select all nodes | 34 ms |

With items the nodes are made when their parent opens: 1,000 take 14 ms, all 100,100 at once 1.5 seconds.

## The package

```shell
eng/NT/sdk/pack-suite.sh --version 0.1.0-dev
```

builds and packs it into `artifacts/packages/NT`. It depends on the `IceTeaGroup.MAUI-NT` package of the same version.
