# The Suite package

`IceTeaGroup.MAUI-NT.Suite` (`src/NT/MauiNt.Suite`, assembly and namespace `MauiNt.Suite`, XAML namespace
`http://schemas.iceteagroup.com/maui-nt/suite`) holds the larger controls of business applications, for those that need
them. The controls are drawn as all controls of MAUI NT, follow its themes, and need no line in `MauiProgram`.

- [TreeView](#treeview): a hierarchy of nodes
- [TreeDataGrid](#treedatagrid): a tree with columns, or a flat table
- [LookupBox](#lookupbox): a field that takes one or several items of a list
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

## TreeDataGrid

![A plan of projects as a tree with columns](images/suite/treedatagrid.png)

A `TreeDataGrid` is a grid whose rows can have children: a tree with columns, or a flat table. It orders and filters the
rows, selects rows or cells, lets the user change values and drag rows to other places, and stays fast with hundreds of
thousands of rows.

```xml
<suite:TreeDataGrid xmlns:suite="http://schemas.iceteagroup.com/maui-nt/suite" ItemsSource="{Binding Projects}" ChildrenMemberPath="Tasks">
  <suite:TreeDataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*" />
  <suite:TreeDataGridTextColumn Header="Cost" Binding="{Binding Cost, StringFormat='{0:C0}'}" Width="110" TextAlignment="End" />
  <suite:TreeDataGridCheckBoxColumn Header="Approved" Binding="{Binding Approved}" />
</suite:TreeDataGrid>
```

The sample is the page "Table" of `samples/SuiteGallery`.

### Rows

`ItemsSource` takes a list or a `DataTable`. Lists that tell of their changes (`ObservableCollection`, `BindingList`) are
followed, also when another thread changes them, and so are the items that are in view (`INotifyPropertyChanged`).

| Property | |
|---|---|
| `ChildrenMemberPath` | the property with the children; without it the rows are flat |
| `HasChildrenMemberPath` | says whether there are children, so that they are read only when the row is opened (folders of a disk) |
| `IsExpandedMemberPath` | a `bool` of the item that says whether it is open, and gets what the user does |

A view model can own the rows instead. A `TreeDataGridSource<T>` has the items, the columns, the order, the filter and the
selection, without a control; one or several grids show it:

```csharp
Files = new TreeDataGridSource<FileNode>(roots, f => f.Children, f => f.IsFolder)
    .WithTextColumn("Name", f => f.Name, (f, v) => f.Name = v, c => c.Width = TreeDataGridLength.Star())
    .WithTextColumn("Size", f => f.Size, configure: c => c.StringFormat = "N0")
    .WithCheckBoxColumn("Hidden", f => f.IsHidden, (f, v) => f.IsHidden = v);
```

```xml
<suite:TreeDataGrid Source="{Binding Files}" />
```

Its members work without a grid too, for tests of the view model: `Rows`, `Expand`, `ExpandAll`, `CollapseAll`, `SortBy`,
`Filter`, `SelectedItems`, `MoveRows`, `FindRow`, `FindPath`. A `TreeDataGridPath` such as `2.0.5` says where an item is
in the hierarchy of the application, whatever the order on the screen is.

### Columns

| Column | |
|---|---|
| `TreeDataGridTextColumn` | a text, with a `StringFormat` (or that of its binding), `TextAlignment`, `WrapsText` (the rows get the height that they need) and `TrimsText` |
| `TreeDataGridCheckBoxColumn` | a check box, `IsThreeState` for a null |
| `TreeDataGridTemplateColumn` | a `CellTemplate` for each cell in view, and a `CellEditingTemplate` |
| `TreeDataGridRowNumberColumn` | the number of the row |
| `TreeDataGridRowHeaderColumn` | selects the whole row, also when cells are selected |

A `Width` is `Auto` (as wide as the cells that were in view), pixels, or a share such as `2*`, within `MinWidth` and
`MaxWidth`. `ColumnFitting = FitToViewport` makes all fit in the width of the grid. `FrozenColumnCount` keeps the first
ones in view. `ShowsExpander` puts the arrows of the hierarchy into another column than the first.

A `Binding` is one of MAUI, with its converter and format, also a `MultiBinding`. The columns have the binding context of
the grid, so that `IsVisible`, `Header` or `Width` can be bound too, and a `HeaderTemplate`. On a page with `x:DataType` the
binding of a column names the type of the items, since it is read on them and not on the page:

```xml
<suite:TreeDataGridTextColumn Header="Name" Binding="{Binding Name, x:DataType=model:Project}" />
```

Texts and check boxes are drawn, without a view for each cell. A template has views only for the cells in view, which are
used again while the grid scrolls; it can be a `DataTemplateSelector`. `TextColor`, `BackgroundColor` and `FontAttributes`
of a column change its look, `CellFormatting` gives one cell another text, color or icon, and with `CellPainting` and
`HeaderPainting` the application draws. `CellPrepared`, `CellClearing`, `RowPrepared` and `RowClearing` tell when a view or a
row gets and loses its item.

### Order and filter

A click on a header orders the rows, another one the other way round, and with `AllowTriStateSorting` a third one takes
the order away. Shift and a click add a column to the order, Ctrl (⌘) and a click take every order away. Siblings are ordered
among themselves. `ColumnSorting` can change or cancel it, `SortMemberPath` and `SortComparer` say by what; in code there
are `SortBy`, `ClearSort` and the commands `SortCommand` and `ResetSortCommand` of the source.

`Filter` says which items show. Those above one that shows do too, and are opened; when the filter goes, the rows are as
open as before.

### Selection

`SelectionUnit` is `Row` or `Cell`, `SelectionMode` is `None`, `Single` or `Multiple`. `SelectedItem` and `SelectedItems`
can be bound, `SelectedItems` to an `ObservableCollection` that follows the selection and is followed; items can be
selected before they are in the list. The selection stays when rows are ordered, filtered or moved, and with
`PreserveSelectionOnSourceReset` also when a list is filled again with the same items.

### Editing

F2 and a double click open the editor of a cell; `BeginEditGestures` of a column can be another combination of `F2`,
`DoubleTap`, `Tap`, `Enter`, `Space`, `Typing` and `WhenSelected`. Enter keeps the value, Escape leaves the item as it
was, Tab goes on in the next cell. A text that can't become a value stays in the editor, with the reason below it.
`CellEditStarting`, `CellEditEnding`, `CellEditEnded` and `CellEditFailed` tell of it, an `IEditableObject` is told too.
`IsEnabledSelector` turns single cells off; an editor that is open in one closes. In XAML that is `IsEnabledBinding`.

`RowActivated` and `RowActivationCommand` run with a double click or Enter (`RowActivationGestures`), not from a button
inside a cell, nor from a view with `suite:TreeDataGrid.IgnoreRowActivation="True"`.

### Moving rows

With `CanUserReorderRows` the user drags rows before, after or into others, and they move in the lists of the application.
Nothing moves until the button is released, and Escape leaves everything as it was. The grid scrolls near its edges and
opens a closed row when the pointer rests on it. A finger holds a row for a moment before it drags, otherwise it scrolls.
`RowDragStarting`, `RowDragOver` and `RowDrop` can change the place, refuse it or do it another way. Rows stay in their
grid: to drag to other controls, give the view of a template a `DragGestureRecognizer`. Between ordered rows there is no
place to drop, but into one there is.

### Keyboard

| Keys | |
|---|---|
| arrows, Page Up, Page Down, Home, End | move; with Shift they select, with Ctrl they move without selecting |
| Right, Left | open and close a row, or go to the first child and to the parent |
| `+`, `-`, `*` | open, close, open all siblings |
| letters | go to the next row that begins with them |
| F2, Enter, Space | edit, activate, select or check |
| Ctrl+A, Ctrl+C | select all, copy as a table for a spreadsheet |
| Ctrl+Left, Ctrl+Right | go to another column |
| F3, Shift+F3, Ctrl+F3 | order by it, add it to the order, take the order away |
| Ctrl+Plus, Ctrl+Minus | make it wider and narrower |
| Alt+Up, Alt+Down, Alt+Right, Alt+Left | move the row among its siblings, into the one above, out of its parent |

### Appearance

![Dark, with an order and a text that is no date](images/suite/treedatagrid-dark.png)

`GridLines`, `AlternatingRows`, `ShowSelectionHighlight`, `RowHeight`, `HeaderHeight`, `HeadersVisible`, `Indent`,
`FontFamily`, `FontSize`, `TextColor` and `EmptyText` change the look. The colors come from the theme; a resource of the
application or of a page changes one of them: `TreeDataGrid.Back`, `.Text`, `.Muted`, `.Line`, `.Header`, `.HeaderText`,
`.HeaderHover`, `.Alternating`, `.Hover`, `.Selected`, `.SelectedText`, `.Accent` and `.Error`. From right to left the
columns, the arrows and the keys are the other way round.

### Screen readers and agents

The headers and the cells in view are parts of their own, with their row and column; the first cell says the level of its
row and whether it is open, and a screen reader can open, select, check and order. The built-in texts are translated into 13
languages. Through the MCP server
([MCP.md](MCP.md)) an agent reads the rows with their paths, and has the actions `expand`, `collapse`, `expand_all`,
`collapse_all`, `scroll_to`, `select`, `clear_selection`, `activate`, `set_value`, `sort`, `clear_sort` and `move`.

### Speed

Measured with 1,000 groups of 99 items, 100,000 rows in all, in a window of 800 x 600, in a Release build without a window
on a virtual machine with 4 cores (Linux x64); a scroll includes the time to draw and write a picture of the window:

| | |
|---|---|
| open all groups | 82 ms |
| order by a number | 79 ms |
| filter | 110 ms |
| scroll to a far row | 31 ms |

## LookupBox

![Several people as tokens, and the list with what was searched for](images/suite/lookupbox.png)

A `LookupBox` is a field that takes one or several items of a list. The list drops down with columns or as a tree, and
what the user writes searches in it. It stays fast with a hundred thousand items.

```xml
<suite:LookupBox xmlns:suite="http://schemas.iceteagroup.com/maui-nt/suite" ItemsSource="{Binding People}" DisplayMemberPath="Name" ValueMemberPath="Id"
                 SelectedValue="{Binding ManagerId}" PlaceholderText="Name or city">
  <suite:TreeDataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*" />
  <suite:TreeDataGridTextColumn Header="City" Binding="{Binding City}" Width="110" />
</suite:LookupBox>

<suite:LookupBox ItemsSource="{Binding People}" DisplayMemberPath="Name" SelectionMode="Multiple"
                 SelectedItems="{Binding Team}" MaxTokenLines="3" />
```

The sample is the page "Lookup" of `samples/SuiteGallery`.

### Items

`ItemsSource` is a list or a `DataTable`; what the list and its items tell of their changes shows at once.
`DisplayMemberPath` or `DisplaySelector` say what the field shows of an item, `ValueMemberPath` what its value is. The
`Columns` are those of the [TreeDataGrid](#columns); without any the list shows the texts. `ChildrenMemberPath` makes
it a tree. `Filter` leaves items out, for a field that depends on another one, and `IsEnabledSelector` shows items that
can't be taken.

### What is selected

| | |
|---|---|
| `SelectedItem`, `SelectedValue` | the item and its value, for one |
| `SelectedItems`, `SelectedValues` | all of them, in the order in which they were taken |
| `SelectionChanged` | after every change |
| `SelectionChangeCommitted` | after one by the user |

**A value stays when the list doesn't have its item.** It can be set before the list, the field shows the item as soon
as there is one, and a record isn't changed by a list that is too short.

`SelectionMode` is `Single` or `Multiple`. With several the list has check boxes and stays open, and has a line with
"Select all", which means everything that was found, and with the number of selected ones: a click on it shows only
those. `MaxSelectionCount` is a limit for the user. The field shows them as `Tokens`, as `Text` or as their `Count`
(`SelectionDisplay`); tokens take up to `MaxTokenLines` lines, the field grows with them, and "+3" stands for those
that have no room.

All four can be bound. A list of the view model that can change (`ObservableCollection`) follows the selection and is
followed; an array or a list without changes is replaced (with `Mode=TwoWay`).

### Search

Upper and lower case and accents make no difference. `SearchMode` is `Words` (every word somewhere, in any column: `ber
smi` finds Smith in Berlin), `Contains`, `StartsWith`, or `None` for a field that nobody can write in.

`SearchProvider` asks a server or a database instead of a list, when the user has stopped writing for `SearchDelay`
milliseconds. A search that is no longer wanted is cancelled, and a late answer doesn't replace a newer one:

```xml
<suite:LookupBox SearchProvider="{Binding FindCustomers}" />
```

```csharp
public Func<string, CancellationToken, Task<IEnumerable>> FindCustomers => async (text, cancel) => await service.FindCustomersAsync(text, cancel);
```

With `AllowNewItems` the user can write what isn't in the list. `NewItemRequested` makes the item:

```csharp
labels.AllowNewItems = true;
labels.NewItemRequested += (s, e) => { names.Add(e.Text); e.Item = e.Text; };
```

Several can be pasted, one on each line or with one of the `Separators` between them.

### Keyboard

| Keys | |
|---|---|
| Down, F4, Alt+Down | open the list; F4 and Alt+Up close it |
| Up, Down, Page Up, Page Down, Ctrl+Home, Ctrl+End | move in it |
| Right, Left | open and close a row of a tree, while nothing is written |
| Enter | takes the item, with several it checks or unchecks it |
| Tab | takes the item that was searched for, and goes on to the next field |
| Escape | closes the list and leaves everything as it was; with several, those that were checked stay |
| Ctrl+Enter | makes a new item of what was written |
| Ctrl+A | with several, checks everything that was found, while nothing is written |
| F6 | with several, shows only those that are selected |
| Left, Right, Delete, Backspace | go over the tokens and take one away |

With a finger a tap on the field opens the list too, rows are as high as a finger needs on a phone, and the list moves
above the field when there is more room.

### Look

![Dark, with a tree](images/suite/lookupbox-dark.png)

The field has the look and the height of an `Entry` of the theme in use, and the list its check boxes and colors; both
follow `FlowDirection`. `BackgroundColor`, `TextColor`, `FontFamily` and `FontSize` can be set, and the resources `LookupBox.Token`, `.Accent` and
`.Popup` change single colors.
`PlaceholderText`, `ShowClearButton`, `ColumnHeadersVisible`, `MaxDropDownItems`, `DropDownWidth` and
`DropDownResizable`, with which the user changes the size of the list, change the look. The texts are translated into
13 languages.

### Screen readers and agents

The field is a combo box that says its text and whether it is open; tokens, buttons and the rows of the list are its
children. Through the MCP server ([MCP.md](MCP.md)) an agent reads the items with their values, and has the actions
`select`, `unselect`, `clear`, `search`, `expand` and `collapse`.

### Large lists

Measured with 100,000 items in two columns, in a Release build without a window on a virtual machine with 4 cores (Linux
x64); each includes the time to draw and write a picture of the window:

| | |
|---|---|
| open the list | 190 ms |
| the first letter that is written | 220 ms |
| eight more letters, one after the other | 160 ms |
| select all | 300 ms |
| set `SelectedValue` | 170 ms |

## The package

```shell
eng/NT/sdk/pack-suite.sh --version 0.1.0-dev
```

builds and packs it into `artifacts/packages/NT`. It depends on the `IceTeaGroup.MAUI-NT` package of the same version.
