// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using MauiNt.Automation;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Suite;

/// <summary>
/// A grid whose rows can have children: a tree with columns, or a flat table. It orders and filters the rows, selects rows or
/// cells, lets the user change values and drag rows to other places, and stays fast with hundreds of thousands of rows.
/// </summary>
/// <remarks>
/// <para>
/// The rows come from <see cref="ItemsSource"/> with <see cref="ChildrenMemberPath"/> for the children, or from a
/// <see cref="TreeDataGridSource"/> of a view model, which can also bring the columns.
/// </para>
/// <para>
/// Keys: the arrows move and open rows, letters search, F2 edits, Enter activates, Ctrl+C copies. Ctrl+Left and Ctrl+Right go
/// to another column, F3 orders by it, Ctrl+Plus and Ctrl+Minus change its width. Alt with an arrow moves a row.
/// </para>
/// <para>
/// Palette names: <c>TreeDataGrid.Text</c>, <c>Muted</c>, <c>Accent</c>, <c>Line</c>, <c>Header</c>, <c>HeaderText</c>,
/// <c>HeaderHover</c>, <c>Alternating</c>, <c>Hover</c>, <c>Selected</c>, <c>SelectedText</c>, <c>Back</c>, <c>Error</c>.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// &lt;TreeDataGrid ItemsSource="{Binding Projects}" ChildrenMemberPath="Tasks"&gt;
///   &lt;TreeDataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*"/&gt;
///   &lt;TreeDataGridTextColumn Header="Cost" Binding="{Binding Cost}" StringFormat="C0"/&gt;
///   &lt;TreeDataGridCheckBoxColumn Header="Approved" Binding="{Binding Approved}"/&gt;
/// &lt;/TreeDataGrid&gt;
/// </code>
/// </example>
[Category("Suite")]
[ToolboxItem(true)]
[DefaultProperty(nameof(Columns))]
[DefaultEvent(nameof(SelectionChanged))]
[ContentProperty(nameof(Columns))]
[Description("A grid whose rows can have children, with sorting, filtering, editing and drag and drop.")]
[ElementHandler<TreeDataGridHandler>]
public partial class TreeDataGrid : View, ITreeDataGridView, IAutomationActions, IAutomationData
{
	static BindableProperty Prop<T>(string name, T defaultValue, Action<TreeDataGrid> changed, BindingMode mode = BindingMode.OneWay)
		=> BindableProperty.Create(name, typeof(T), typeof(TreeDataGrid), defaultValue, mode, propertyChanged: (b, _, _) =>
		{
			// (not while the grid passes on what it knows)
			if (!((TreeDataGrid)b)._syncing)
				changed((TreeDataGrid)b);
		});

	/// <summary>Identifies the <see cref="ItemsSource"/> property.</summary>
	public static readonly BindableProperty ItemsSourceProperty = Prop<object?>(nameof(ItemsSource), null, static g => g.OnItemsSourceChanged());

	/// <summary>Identifies the <see cref="Source"/> property.</summary>
	public static readonly BindableProperty SourceProperty = Prop<TreeDataGridSource?>(nameof(Source), null, static g => g.OnSourceSet());

	/// <summary>Identifies the <see cref="ChildrenMemberPath"/> property.</summary>
	public static readonly BindableProperty ChildrenMemberPathProperty = Prop<string?>(nameof(ChildrenMemberPath), null, static g => g.OnPathsChanged());

	/// <summary>Identifies the <see cref="HasChildrenMemberPath"/> property.</summary>
	public static readonly BindableProperty HasChildrenMemberPathProperty = Prop<string?>(nameof(HasChildrenMemberPath), null, static g => g.OnPathsChanged());

	/// <summary>Identifies the <see cref="IsExpandedMemberPath"/> property.</summary>
	public static readonly BindableProperty IsExpandedMemberPathProperty = Prop<string?>(nameof(IsExpandedMemberPath), null, static g => g.OnPathsChanged());

	/// <summary>Identifies the <see cref="Filter"/> property.</summary>
	public static readonly BindableProperty FilterProperty = Prop<Func<object, bool>?>(nameof(Filter), null, static g => g.PushFilter());

	/// <summary>Identifies the <see cref="ColumnFitting"/> property.</summary>
	public static readonly BindableProperty ColumnFittingProperty = Prop<TreeDataGridColumnFitting>(nameof(ColumnFitting), TreeDataGridColumnFitting.Standard, static g => g.ForgetSizes());

	/// <summary>Identifies the <see cref="FrozenColumnCount"/> property.</summary>
	public static readonly BindableProperty FrozenColumnCountProperty = Prop<int>(nameof(FrozenColumnCount), 0, static g => g.ForgetSizes());

	/// <summary>Identifies the <see cref="HeadersVisible"/> property.</summary>
	public static readonly BindableProperty HeadersVisibleProperty = Prop<bool>(nameof(HeadersVisible), true, static g => g.ForgetSizes());

	/// <summary>Identifies the <see cref="HeaderHeight"/> property.</summary>
	public static readonly BindableProperty HeaderHeightProperty = Prop<double>(nameof(HeaderHeight), 0.0, static g => g.ForgetSizes());

	/// <summary>Identifies the <see cref="RowHeight"/> property.</summary>
	public static readonly BindableProperty RowHeightProperty = Prop<double>(nameof(RowHeight), 0.0, static g => g.ForgetSizes());

	/// <summary>Identifies the <see cref="Indent"/> property.</summary>
	public static readonly BindableProperty IndentProperty = Prop<double>(nameof(Indent), 18.0, static g => g.ForgetSizes());

	/// <summary>Identifies the <see cref="GridLines"/> property.</summary>
	public static readonly BindableProperty GridLinesProperty = Prop<TreeDataGridLines>(nameof(GridLines), TreeDataGridLines.Horizontal, static g => g.Redraw());

	/// <summary>Identifies the <see cref="AlternatingRows"/> property.</summary>
	public static readonly BindableProperty AlternatingRowsProperty = Prop<bool>(nameof(AlternatingRows), false, static g => g.Redraw());

	/// <summary>Identifies the <see cref="AlternatingRowColor"/> property.</summary>
	public static readonly BindableProperty AlternatingRowColorProperty = Prop<Color?>(nameof(AlternatingRowColor), null, static g => g.Redraw());

	/// <summary>Identifies the <see cref="ShowSelectionHighlight"/> property.</summary>
	public static readonly BindableProperty ShowSelectionHighlightProperty = Prop<bool>(nameof(ShowSelectionHighlight), true, static g => g.Redraw());

	/// <summary>Identifies the <see cref="EmptyText"/> property.</summary>
	public static readonly BindableProperty EmptyTextProperty = Prop<string?>(nameof(EmptyText), null, static g => g.Redraw());

	/// <summary>Identifies the <see cref="FontFamily"/> property.</summary>
	public static readonly BindableProperty FontFamilyProperty = Prop<string?>(nameof(FontFamily), null, static g => g.ForgetSizes());

	/// <summary>Identifies the <see cref="FontSize"/> property.</summary>
	public static readonly BindableProperty FontSizeProperty = Prop<double>(nameof(FontSize), -1.0, static g => g.ForgetSizes());

	/// <summary>Identifies the <see cref="TextColor"/> property.</summary>
	public static readonly BindableProperty TextColorProperty = Prop<Color?>(nameof(TextColor), null, static g => g.Redraw());

	/// <summary>Identifies the <see cref="ShowCellToolTips"/> property.</summary>
	public static readonly BindableProperty ShowCellToolTipsProperty = Prop<bool>(nameof(ShowCellToolTips), true, static g => g.Redraw());

	/// <summary>Identifies the <see cref="IsReadOnly"/> property.</summary>
	public static readonly BindableProperty IsReadOnlyProperty = Prop<bool>(nameof(IsReadOnly), false, static g => g._controller.CheckEdit());

	/// <summary>Identifies the <see cref="CanUserSortColumns"/> property.</summary>
	public static readonly BindableProperty CanUserSortColumnsProperty = Prop<bool>(nameof(CanUserSortColumns), true, static g => g.Redraw());

	/// <summary>Identifies the <see cref="AllowTriStateSorting"/> property.</summary>
	public static readonly BindableProperty AllowTriStateSortingProperty = Prop<bool>(nameof(AllowTriStateSorting), false, static g => g.Redraw());

	/// <summary>Identifies the <see cref="CanUserResetSort"/> property.</summary>
	public static readonly BindableProperty CanUserResetSortProperty = Prop<bool>(nameof(CanUserResetSort), true, static g => g.Redraw());

	/// <summary>Identifies the <see cref="CanUserResizeColumns"/> property.</summary>
	public static readonly BindableProperty CanUserResizeColumnsProperty = Prop<bool>(nameof(CanUserResizeColumns), true, static g => g.Redraw());

	/// <summary>Identifies the <see cref="CanUserReorderRows"/> property.</summary>
	public static readonly BindableProperty CanUserReorderRowsProperty = Prop<bool>(nameof(CanUserReorderRows), false, static g => g.Redraw());

	/// <summary>Identifies the <see cref="IsTextSearchEnabled"/> property.</summary>
	public static readonly BindableProperty IsTextSearchEnabledProperty = Prop<bool>(nameof(IsTextSearchEnabled), true, static g => g.Redraw());

	/// <summary>Identifies the <see cref="RowActivationGestures"/> property.</summary>
	public static readonly BindableProperty RowActivationGesturesProperty = Prop<TreeDataGridActivationGestures>(nameof(RowActivationGestures), TreeDataGridActivationGestures.Default, static g => g.Redraw());

	/// <summary>Identifies the <see cref="RowActivationCommand"/> property.</summary>
	public static readonly BindableProperty RowActivationCommandProperty = Prop<ICommand?>(nameof(RowActivationCommand), null, static g => g.Redraw());

	/// <summary>Identifies the <see cref="RowActivationCommandParameter"/> property.</summary>
	public static readonly BindableProperty RowActivationCommandParameterProperty = Prop<object?>(nameof(RowActivationCommandParameter), null, static g => g.Redraw());

	/// <summary>Identifies the <see cref="SelectionMode"/> property.</summary>
	public static readonly BindableProperty SelectionModeProperty = Prop<TreeDataGridSelectionMode>(nameof(SelectionMode), TreeDataGridSelectionMode.Single, static g => g.PushChanged());

	/// <summary>Identifies the <see cref="SelectionUnit"/> property.</summary>
	public static readonly BindableProperty SelectionUnitProperty = Prop<TreeDataGridSelectionUnit>(nameof(SelectionUnit), TreeDataGridSelectionUnit.Row, static g => g.PushChanged());

	/// <summary>Identifies the <see cref="PreserveSelectionOnSourceReset"/> property.</summary>
	public static readonly BindableProperty PreserveSelectionOnSourceResetProperty = Prop<bool>(nameof(PreserveSelectionOnSourceReset), true, static g => g.PushChanged());

	/// <summary>Identifies the <see cref="SelectedItem"/> property.</summary>
	public static readonly BindableProperty SelectedItemProperty = Prop<object?>(nameof(SelectedItem), null, static g => g.OnSelectedItemSet(), BindingMode.TwoWay);

	/// <summary>Identifies the <see cref="SelectedItems"/> property.</summary>
	public static readonly BindableProperty SelectedItemsProperty = BindableProperty.Create(nameof(SelectedItems), typeof(IList), typeof(TreeDataGrid), null, BindingMode.TwoWay,
		propertyChanged: (b, old, value) => ((TreeDataGrid)b).OnSelectedItemsSet((IList?)old, (IList?)value));

	/// <summary>Identifies the attached property that says that a double click or tap on a view in a cell doesn't activate the row.</summary>
	public static readonly BindableProperty IgnoreRowActivationProperty = BindableProperty.CreateAttached("IgnoreRowActivation", typeof(bool), typeof(TreeDataGrid), false);

	readonly TreeDataGridController _controller;
	readonly TreeDataGridAutomation _automation;
	readonly TreeDataGridSource _own = new();
	readonly List<TreeDataGridColumn> _generated = [];
	readonly HashSet<BindableProperty> _taken = [];
	List<TreeDataGridColumn>? _visible;
	Relay _relay;
	TreeDataGridSource _source;
	object? _pendingSelection;
	ListWatch? _selectedList;
	bool _syncing;

	/// <summary>Creates an empty grid.</summary>
	public TreeDataGrid()
	{
		_controller = new TreeDataGridController(this);
		_automation = new TreeDataGridAutomation(this, _controller);
		Columns = new TreeDataGridColumnCollection(this);
		_source = _own;
		_relay = new Relay(this, _source);
	}

	internal TreeDataGridSurface? Surface => Handler?.PlatformView as TreeDataGridSurface;

	internal TreeDataGridController Controller => _controller;

	/// <summary>Whether a double click or tap on a view in a cell doesn't activate the row.</summary>
	public static bool GetIgnoreRowActivation(BindableObject view)
	{
		ArgumentNullException.ThrowIfNull(view);
		return (bool)view.GetValue(IgnoreRowActivationProperty);
	}

	/// <summary>Sets whether a double click or tap on a view in a cell doesn't activate the row.</summary>
	public static void SetIgnoreRowActivation(BindableObject view, bool value)
	{
		ArgumentNullException.ThrowIfNull(view);
		view.SetValue(IgnoreRowActivationProperty, value);
	}

	/// <summary>Gets or sets the items at the top: a list, a DataTable. Lists that tell of their changes are followed.</summary>
	[Category("Data"), Description("The items at the top: a list, a DataTable. Lists that tell of their changes are followed.")]
	public object? ItemsSource { get => (object?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }

	/// <summary>Gets or sets rows of a view model, with their order, filter and selection, and columns when <see cref="Columns"/> is empty. Several grids can show the same. Without a value those of <see cref="ItemsSource"/>.</summary>
	[Category("Data"), Description("Rows of a view model, with their order, filter and selection, and columns when Columns is empty. Several grids can show the same. Without a value those of ItemsSource.")]
	public TreeDataGridSource? Source { get => (TreeDataGridSource?)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }

	/// <summary>Gets or sets the property of an item that has its children, without a value for rows without a hierarchy.</summary>
	[Category("Data"), Description("The property of an item that has its children, without a value for rows without a hierarchy.")]
	public string? ChildrenMemberPath { get => (string?)GetValue(ChildrenMemberPathProperty); set => SetValue(ChildrenMemberPathProperty, value); }

	/// <summary>Gets or sets the property of an item that says whether it has children, so that they aren't read before it is opened.</summary>
	[Category("Data"), Description("The property of an item that says whether it has children, so that they aren't read before it is opened.")]
	public string? HasChildrenMemberPath { get => (string?)GetValue(HasChildrenMemberPathProperty); set => SetValue(HasChildrenMemberPathProperty, value); }

	/// <summary>Gets or sets the property of an item that says whether it is expanded, and gets what the user does.</summary>
	[Category("Data"), Description("The property of an item that says whether it is expanded, and gets what the user does.")]
	public string? IsExpandedMemberPath { get => (string?)GetValue(IsExpandedMemberPathProperty); set => SetValue(IsExpandedMemberPathProperty, value); }

	/// <summary>Gets or sets which items show, null for all. Those above one that shows do too, and are opened.</summary>
	[Browsable(false)]
	public Func<object, bool>? Filter { get => (Func<object, bool>?)GetValue(FilterProperty); set => SetValue(FilterProperty, value); }

	/// <summary>Gets or sets how the columns share the width.</summary>
	[Category("Layout"), Description("How the columns share the width.")]
	public TreeDataGridColumnFitting ColumnFitting { get => (TreeDataGridColumnFitting)GetValue(ColumnFittingProperty); set => SetValue(ColumnFittingProperty, value); }

	/// <summary>Gets or sets how many columns, from the first on, stay in view while the others scroll.</summary>
	[Category("Layout"), Description("How many columns, from the first on, stay in view while the others scroll.")]
	public int FrozenColumnCount { get => (int)GetValue(FrozenColumnCountProperty); set => SetValue(FrozenColumnCountProperty, value); }

	/// <summary>Gets or sets whether the headers of the columns show.</summary>
	[Category("Appearance"), Description("Whether the headers of the columns show.")]
	public bool HeadersVisible { get => (bool)GetValue(HeadersVisibleProperty); set => SetValue(HeadersVisibleProperty, value); }

	/// <summary>Gets or sets the height of the headers, 0 for that of the font.</summary>
	[Category("Layout"), Description("The height of the headers, 0 for that of the font.")]
	public double HeaderHeight { get => (double)GetValue(HeaderHeightProperty); set => SetValue(HeaderHeightProperty, value); }

	/// <summary>Gets or sets the height of all rows, 0 for what the font, wrapped texts and templates need.</summary>
	[Category("Layout"), Description("The height of all rows, 0 for what the font, wrapped texts and templates need.")]
	public double RowHeight { get => (double)GetValue(RowHeightProperty); set => SetValue(RowHeightProperty, value); }

	/// <summary>Gets or sets how far the rows of each level are moved in.</summary>
	[Category("Layout"), Description("How far the rows of each level are moved in.")]
	public double Indent { get => (double)GetValue(IndentProperty); set => SetValue(IndentProperty, value); }

	/// <summary>Gets or sets the lines between the cells.</summary>
	[Category("Appearance"), Description("The lines between the cells.")]
	public TreeDataGridLines GridLines { get => (TreeDataGridLines)GetValue(GridLinesProperty); set => SetValue(GridLinesProperty, value); }

	/// <summary>Gets or sets whether every other row has another background.</summary>
	[Category("Appearance"), Description("Whether every other row has another background.")]
	public bool AlternatingRows { get => (bool)GetValue(AlternatingRowsProperty); set => SetValue(AlternatingRowsProperty, value); }

	/// <summary>Gets or sets the background of every other row, without a value one that goes with the theme.</summary>
	[Category("Appearance"), Description("The background of every other row, without a value one that goes with the theme.")]
	public Color? AlternatingRowColor { get => (Color?)GetValue(AlternatingRowColorProperty); set => SetValue(AlternatingRowColorProperty, value); }

	/// <summary>Gets or sets whether selected rows and cells look different.</summary>
	[Category("Appearance"), Description("Whether selected rows and cells look different.")]
	public bool ShowSelectionHighlight { get => (bool)GetValue(ShowSelectionHighlightProperty); set => SetValue(ShowSelectionHighlightProperty, value); }

	/// <summary>Gets or sets what is written below the headers when there are no rows.</summary>
	[Category("Appearance"), Description("What is written below the headers when there are no rows.")]
	public string? EmptyText { get => (string?)GetValue(EmptyTextProperty); set => SetValue(EmptyTextProperty, value); }

	/// <summary>Gets or sets the font, without a value that of the theme.</summary>
	[Category("Appearance"), Description("The font, without a value that of the theme.")]
	public string? FontFamily { get => (string?)GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }

	/// <summary>Gets or sets the size of the texts, -1 for that of the theme.</summary>
	[Category("Appearance"), Description("The size of the texts, -1 for that of the theme.")]
	public double FontSize { get => (double)GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }

	/// <summary>Gets or sets the color of the texts, without a value that of the theme.</summary>
	[Category("Appearance"), Description("The color of the texts, without a value that of the theme.")]
	public Color? TextColor { get => (Color?)GetValue(TextColorProperty); set => SetValue(TextColorProperty, value); }

	/// <summary>Gets or sets whether a cut off text shows whole in a tooltip.</summary>
	[Category("Behavior"), Description("Whether a cut off text shows whole in a tooltip.")]
	public bool ShowCellToolTips { get => (bool)GetValue(ShowCellToolTipsProperty); set => SetValue(ShowCellToolTipsProperty, value); }

	/// <summary>Gets or sets whether the user can't change values.</summary>
	[Category("Behavior"), Description("Whether the user can't change values.")]
	public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

	/// <summary>Gets or sets whether a click on a header orders the rows. Shift adds a column to the order, Ctrl takes the order away.</summary>
	[Category("Behavior"), Description("Whether a click on a header orders the rows. Shift adds a column to the order, Ctrl takes the order away.")]
	public bool CanUserSortColumns { get => (bool)GetValue(CanUserSortColumnsProperty); set => SetValue(CanUserSortColumnsProperty, value); }

	/// <summary>Gets or sets whether a third click on a header takes the order away.</summary>
	[Category("Behavior"), Description("Whether a third click on a header takes the order away.")]
	public bool AllowTriStateSorting { get => (bool)GetValue(AllowTriStateSortingProperty); set => SetValue(AllowTriStateSortingProperty, value); }

	/// <summary>Gets or sets whether Ctrl and a click on a header take every order away.</summary>
	[Category("Behavior"), Description("Whether Ctrl and a click on a header take every order away.")]
	public bool CanUserResetSort { get => (bool)GetValue(CanUserResetSortProperty); set => SetValue(CanUserResetSortProperty, value); }

	/// <summary>Gets or sets whether the user can change the widths of columns.</summary>
	[Category("Behavior"), Description("Whether the user can change the widths of columns.")]
	public bool CanUserResizeColumns { get => (bool)GetValue(CanUserResizeColumnsProperty); set => SetValue(CanUserResizeColumnsProperty, value); }

	/// <summary>Gets or sets whether the user can drag rows to other places (a finger holds one first), or move them with Alt and the arrows. They move in the lists of the application.</summary>
	[Category("Behavior"), Description("Whether the user can drag rows to other places (a finger holds one first), or move them with Alt and the arrows. They move in the lists of the application.")]
	public bool CanUserReorderRows { get => (bool)GetValue(CanUserReorderRowsProperty); set => SetValue(CanUserReorderRowsProperty, value); }

	/// <summary>Gets or sets whether letters that are typed go to the next row that begins with them.</summary>
	[Category("Behavior"), Description("Whether letters that are typed go to the next row that begins with them.")]
	public bool IsTextSearchEnabled { get => (bool)GetValue(IsTextSearchEnabledProperty); set => SetValue(IsTextSearchEnabledProperty, value); }

	/// <summary>Gets or sets what activates a row.</summary>
	[Category("Behavior"), Description("What activates a row.")]
	public TreeDataGridActivationGestures RowActivationGestures { get => (TreeDataGridActivationGestures)GetValue(RowActivationGesturesProperty); set => SetValue(RowActivationGesturesProperty, value); }

	/// <summary>Gets or sets the command that runs when a row is activated.</summary>
	[Category("Behavior"), Description("Runs when a row is activated.")]
	public ICommand? RowActivationCommand { get => (ICommand?)GetValue(RowActivationCommandProperty); set => SetValue(RowActivationCommandProperty, value); }

	/// <summary>Gets or sets what the command gets, without a value the item of the row.</summary>
	[Category("Behavior"), Description("What the command gets, without a value the item of the row.")]
	public object? RowActivationCommandParameter { get => (object?)GetValue(RowActivationCommandParameterProperty); set => SetValue(RowActivationCommandParameterProperty, value); }

	/// <summary>Gets or sets how much the user can select.</summary>
	[Category("Behavior"), Description("How much the user can select.")]
	public TreeDataGridSelectionMode SelectionMode { get => (TreeDataGridSelectionMode)GetValue(SelectionModeProperty); set => SetValue(SelectionModeProperty, value); }

	/// <summary>Gets or sets whether the user selects rows or cells.</summary>
	[Category("Behavior"), Description("Whether the user selects rows or cells.")]
	public TreeDataGridSelectionUnit SelectionUnit { get => (TreeDataGridSelectionUnit)GetValue(SelectionUnitProperty); set => SetValue(SelectionUnitProperty, value); }

	/// <summary>Gets or sets whether the same items stay selected when other ones come in place of all.</summary>
	[Category("Behavior"), Description("Whether the same items stay selected when other ones come in place of all.")]
	public bool PreserveSelectionOnSourceReset { get => (bool)GetValue(PreserveSelectionOnSourceResetProperty); set => SetValue(PreserveSelectionOnSourceResetProperty, value); }

	/// <summary>Gets or sets the item that was selected last, null for none. Setting it selects only this item, also below a closed row.</summary>
	[Browsable(false)]
	public object? SelectedItem { get => (object?)GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }

	/// <summary>
	/// Gets or sets the items of the selected rows. A list of the application that can change is kept the same as the selection,
	/// both ways; without one it is a new list after each change.
	/// </summary>
	[Browsable(false)]
	public IList SelectedItems { get => (IList?)GetValue(SelectedItemsProperty) ?? Array.Empty<object>(); set => SetValue(SelectedItemsProperty, value); }

	/// <summary>The source that is shown: <see cref="Source"/>, or the grid's own with the items of <see cref="ItemsSource"/>.</summary>
	[Browsable(false)]
	public TreeDataGridSource ActualSource => _source;

	TreeDataGridSource ITreeDataGridView.Source => _source;

	/// <summary>The rows that show, from the top down.</summary>
	[Browsable(false)]
	public IReadOnlyList<TreeDataGridRow> Rows => _source.Rows;

	/// <summary>The columns. Empty: those of the <see cref="Source"/>.</summary>
	[Category("Data"), Description("The columns.")]
	public TreeDataGridColumnCollection Columns { get; }

	/// <summary>The selected rows.</summary>
	[Browsable(false)]
	public IReadOnlyList<TreeDataGridRow> SelectedRows => _source.SelectedRows;

	/// <summary>The selected cells, when cells are selected.</summary>
	[Browsable(false)]
	public IReadOnlyList<TreeDataGridCellInfo> SelectedCells => _source.SelectedCells;

	// ── Doing it from code ─

	/// <summary>Scrolls until a row is in view. The rows above it are opened.</summary>
	/// <returns>False when the item isn't in the source or was filtered out.</returns>
	public bool ScrollIntoView(object item) => item is TreeDataGridRow row ? Show(row) : _source.FindRow(item) is { } found && Show(found);

	/// <summary>Scrolls until the row at a place of the hierarchy is in view. The rows above it are opened.</summary>
	public bool ScrollIntoView(TreeDataGridPath path) => _source.RowAt(path) is { } row && Show(row);

	bool Show(TreeDataGridRow row)
	{
		if (!_source.Reveal(row))
			return false;
		((ITreeDataGridView)this).ScrollTo(row, null);
		return true;
	}

	/// <summary>Lets the user change a cell.</summary>
	/// <returns>False when it can't be changed.</returns>
	public bool BeginEdit(TreeDataGridRow row, TreeDataGridColumn column)
	{
		ArgumentNullException.ThrowIfNull(row);
		ArgumentNullException.ThrowIfNull(column);
		return Show(row) && _controller.BeginEdit(new TreeDataGridCellInfo(row, column.Definition));
	}

	/// <summary>The item gets what the user wrote.</summary>
	/// <returns>False when it didn't take it: the editor stays open.</returns>
	public bool CommitEdit() => _controller.EndEdit(cancel: false);

	/// <summary>Ends the editing and leaves the item as it was.</summary>
	public void CancelEdit() => _controller.EndEdit(cancel: true);

	/// <summary>Whether a cell is being edited.</summary>
	[Browsable(false)]
	public bool IsEditing => _controller.IsEditing;

	/// <summary>Copies the selected rows or cells as a table that a spreadsheet understands.</summary>
	public bool CopySelection() => _controller.Copy();

	/// <summary>The place of a row in the grid, empty when it isn't in view.</summary>
	public Rect GetRowBounds(TreeDataGridRow row)
	{
		ArgumentNullException.ThrowIfNull(row);
		return Surface?.GetRowBounds(row) ?? Rect.Zero;
	}

	/// <summary>The place of a cell in the grid, empty when it isn't in view.</summary>
	public Rect GetCellBounds(TreeDataGridRow row, TreeDataGridColumn column)
	{
		ArgumentNullException.ThrowIfNull(row);
		ArgumentNullException.ThrowIfNull(column);
		return Surface?.GetCellBounds(row, column) ?? Rect.Zero;
	}

	/// <summary>The place of the header of a column in the grid, empty when it isn't in view.</summary>
	public Rect GetHeaderBounds(TreeDataGridColumn column)
	{
		ArgumentNullException.ThrowIfNull(column);
		return Surface?.GetHeaderBounds(column) ?? Rect.Zero;
	}

	/// <summary>What is at a point of the grid.</summary>
	public TreeDataGridHitTestInfo HitTest(Point point) => Surface?.PartAt(point, finger: false) ?? default;

	// ── Events ─

	/// <summary>Another <see cref="ActualSource"/> is shown.</summary>
	[Category("Data"), Description("Another source is shown.")]
	public event EventHandler? SourceChanged;

	/// <summary>Other rows or cells are selected.</summary>
	[Category("Behavior"), Description("Other rows or cells are selected.")]
	public event EventHandler<TreeDataGridSelectionChangedEventArgs>? SelectionChanged;

	/// <summary>The user activated a row, with a double click or Enter.</summary>
	[Category("Action"), Description("The user activated a row, with a double click or Enter.")]
	public event EventHandler<TreeDataGridRowEventArgs>? RowActivated;

	/// <summary>The user expands a row.</summary>
	[Category("Behavior"), Description("The user expands a row.")]
	public event EventHandler<TreeDataGridRowCancelEventArgs>? RowExpanding;

	/// <summary>A row was expanded.</summary>
	[Category("Behavior"), Description("A row was expanded.")]
	public event EventHandler<TreeDataGridRowEventArgs>? RowExpanded;

	/// <summary>The user collapses a row.</summary>
	[Category("Behavior"), Description("The user collapses a row.")]
	public event EventHandler<TreeDataGridRowCancelEventArgs>? RowCollapsing;

	/// <summary>A row was collapsed.</summary>
	[Category("Behavior"), Description("A row was collapsed.")]
	public event EventHandler<TreeDataGridRowEventArgs>? RowCollapsed;

	/// <summary>The user orders the rows by a column.</summary>
	[Category("Behavior"), Description("The user orders the rows by a column.")]
	public event EventHandler<TreeDataGridSortingEventArgs>? ColumnSorting;

	/// <summary>The rows are in another order.</summary>
	[Category("Behavior"), Description("The rows are in another order.")]
	public event EventHandler? Sorted;

	/// <summary>The editing of a cell begins.</summary>
	[Category("Behavior"), Description("The editing of a cell begins.")]
	public event EventHandler<TreeDataGridCellEditStartingEventArgs>? CellEditStarting;

	/// <summary>An item gets a value from the user.</summary>
	[Category("Behavior"), Description("An item gets a value from the user.")]
	public event EventHandler<TreeDataGridCellEditEndingEventArgs>? CellEditEnding;

	/// <summary>The editing of a cell has ended; Cancel says that the item stayed as it was.</summary>
	[Category("Behavior"), Description("The editing of a cell has ended; Cancel says that the item stayed as it was.")]
	public event EventHandler<TreeDataGridCellEditStartingEventArgs>? CellEditEnded;

	/// <summary>An item didn't take a value.</summary>
	[Category("Behavior"), Description("An item didn't take a value.")]
	public event EventHandler<TreeDataGridCellEditFailedEventArgs>? CellEditFailed;

	/// <summary>The user starts to drag rows. In MAUI they always stay inside the grid: <see cref="TreeDataGridRowDragStartingEventArgs.Data"/> isn't used.</summary>
	[Category("Drag Drop"), Description("The user starts to drag rows.")]
	public event EventHandler<TreeDataGridRowDragStartingEventArgs>? RowDragStarting;

	/// <summary>The user drags rows over a place.</summary>
	[Category("Drag Drop"), Description("The user drags rows over a place.")]
	public event EventHandler<TreeDataGridRowDropEventArgs>? RowDragOver;

	/// <summary>The user drops rows.</summary>
	[Category("Drag Drop"), Description("The user drops rows.")]
	public event EventHandler<TreeDataGridRowDropEventArgs>? RowDrop;

	/// <summary>A row comes into view.</summary>
	[Category("Appearance"), Description("A row comes into view.")]
	public event EventHandler<TreeDataGridRowEventArgs>? RowPrepared;

	/// <summary>A row goes out of view.</summary>
	[Category("Appearance"), Description("A row goes out of view.")]
	public event EventHandler<TreeDataGridRowEventArgs>? RowClearing;

	/// <summary>A view of a template column begins to show an item.</summary>
	[Category("Appearance"), Description("A view of a template column begins to show an item.")]
	public event EventHandler<TreeDataGridCellViewEventArgs>? CellPrepared;

	/// <summary>A view of a template column no longer shows an item, and is used for another one.</summary>
	[Category("Appearance"), Description("A view of a template column no longer shows an item, and is used for another one.")]
	public event EventHandler<TreeDataGridCellViewEventArgs>? CellClearing;

	/// <summary>A cell is about to be drawn: another text, color, font or icon can be given.</summary>
	[Category("Appearance"), Description("A cell is about to be drawn: another text, color, font or icon can be given.")]
	public event EventHandler<TreeDataGridCellFormattingEventArgs>? CellFormatting;

	/// <summary>A cell is drawn. The application can draw it itself: with Handled the grid draws nothing more in it.</summary>
	[Category("Appearance"), Description("A cell is drawn. The application can draw it itself: with Handled the grid draws nothing more in it.")]
	public event EventHandler<TreeDataGridCellPaintingEventArgs>? CellPainting;

	/// <summary>The header of a column is drawn. The application can draw it itself: with Handled the grid draws nothing more in it.</summary>
	[Category("Appearance"), Description("The header of a column is drawn.")]
	public event EventHandler<TreeDataGridHeaderPaintingEventArgs>? HeaderPainting;

	// ── Changes of the properties ─

	void OnItemsSourceChanged()
	{
		_own.Items = ItemsSource switch
		{
			null => null,
			IEnumerable items => items,
			IListSource list => list.GetList(),
			_ => throw new ArgumentException("Items are a list or a table."),
		};
		TryPendingSelection();
	}

	void OnSourceSet()
	{
		var next = Source ?? _own;
		_controller.EndEdit(cancel: true);
		_relay.End();
		_source = next;
		_relay = new Relay(this, next);
		Surface?.ScrollToTop();
		TakeOptions();
		OnColumnsChanged();
		if (!TryPendingSelection())
			PublishSelection();
		SourceChanged?.Invoke(this, EventArgs.Empty);
	}

	void OnPathsChanged()
	{
		var children = Accessor(ChildrenMemberPath);
		var has = Accessor(HasChildrenMemberPath);
		_own.HasChildrenSelector = has is null ? null : item => has.GetValue(item) is true;
		_own.ExpandedAccessor = Accessor(IsExpandedMemberPath);
		_own.ChildrenSelector = children is null ? null : item => children.GetValue(item) as IEnumerable;
		TryPendingSelection();

		static TreeDataGridAccessor? Accessor(string? path) => string.IsNullOrEmpty(path) ? null : TreeDataGridAccessor.FromPath(path);
	}

	void PushFilter()
	{
		_taken.Remove(FilterProperty);
		_source.Filter = Filter;
	}

	void PushChanged()
	{
		_taken.Remove(SelectionModeProperty);
		_taken.Remove(SelectionUnitProperty);
		_taken.Remove(PreserveSelectionOnSourceResetProperty);
		_source.SelectionUnit = SelectionUnit;
		_source.SelectionMode = SelectionMode;
		_source.PreserveSelectionOnSourceReset = PreserveSelectionOnSourceReset;
		TryPendingSelection();
	}

	/// <summary>What is set for the grid goes to a new source, what isn't comes from it.</summary>
	void TakeOptions()
	{
		Take(SelectionUnitProperty, () => _source.SelectionUnit, v => _source.SelectionUnit = (TreeDataGridSelectionUnit)v!);
		Take(SelectionModeProperty, () => _source.SelectionMode, v => _source.SelectionMode = (TreeDataGridSelectionMode)v!);
		Take(PreserveSelectionOnSourceResetProperty, () => _source.PreserveSelectionOnSourceReset, v => _source.PreserveSelectionOnSourceReset = (bool)v!);
		Take(FilterProperty, () => _source.Filter, v => _source.Filter = (Func<object, bool>?)v);

		void Take(BindableProperty property, Func<object?> get, Action<object?> set)
		{
			if (IsSet(property) && !_taken.Contains(property))
			{
				set(GetValue(property));
				return;
			}
			_taken.Add(property);
			Publish(property, get());
		}
	}

	/// <summary>Sets a property and keeps its binding.</summary>
	void Publish(BindableProperty property, object? value)
	{
		var was = _syncing;
		_syncing = true;
		try
		{
			((IElementController)this).SetValueFromRenderer(property, value);
		}
		finally
		{
			_syncing = was;
		}
	}

	// ── The selection, both ways ─

	void OnSelectedItemSet()
	{
		_pendingSelection = SelectedItem;
		if (SelectedItem is null)
			_source.SelectedItem = null;
		else
			TryPendingSelection();
	}

	/// <summary>Hears a list of the application without holding the grid.</summary>
	sealed class ListWatch
	{
		readonly INotifyCollectionChanged _list;
		readonly WeakReference<TreeDataGrid> _grid;

		internal ListWatch(INotifyCollectionChanged list, TreeDataGrid grid)
		{
			(_list, _grid) = (list, new(grid));
			list.CollectionChanged += OnChanged;
		}

		internal void End() => _list.CollectionChanged -= OnChanged;

		void OnChanged(object? sender, NotifyCollectionChangedEventArgs e)
		{
			if (!_grid.TryGetTarget(out var grid))
				End();
			else if (!grid._syncing)
			{
				grid._pendingSelection = grid.SelectedItems;
				grid.TryPendingSelection();
			}
		}
	}

	void OnSelectedItemsSet(IList? old, IList? value)
	{
		_selectedList?.End();
		_selectedList = value is INotifyCollectionChanged list ? new ListWatch(list, this) : null;
		if (_syncing)
			return;
		if (old is null or object[] && value is { Count: 0 })
		{
			// A new list, bound together with a selected item: it gets the selection, it doesn't clear it.
			if (_pendingSelection is null)
				PublishSelection();
			return;
		}
		_pendingSelection = value;
		TryPendingSelection();
	}

	/// <summary>Selects what a view model asked for. Its items may come later than the wish.</summary>
	bool TryPendingSelection()
	{
		switch (_pendingSelection)
		{
			case null:
				return false;
			case IList list when list == SelectedItems:
				// (a copy: the list follows the selection)
				List<object> items = [.. list.Cast<object>()];
				if (items.Count > 0 && _source.Rows.Count == 0)
					return false;
				_pendingSelection = null;
				_source.SelectItems(items);
				return true;
			case { } item when _source.FindRow(item) is not null:
				_pendingSelection = null;
				_source.SelectedItem = item;
				return true;
			default:
				return false;
		}
	}

	void PublishSelection()
	{
		Publish(SelectedItemProperty, _source.SelectedItem);
		var now = _source.SelectedItems;
		if (SelectedItems is not { IsReadOnly: false, IsFixedSize: false } own)
		{
			Publish(SelectedItemsProperty, now.ToArray());
			return;
		}
		_syncing = true;
		try
		{
			HashSet<object> selected = new(now, TreeDataGridItemComparer.Instance);
			for (var i = own.Count - 1; i >= 0; i--)
			{
				if (own[i] is not { } item || !selected.Remove(item))
					own.RemoveAt(i);
			}
			foreach (var item in now)
			{
				if (selected.Contains(item))
					own.Add(item);
			}
		}
		finally
		{
			_syncing = false;
		}
	}

	// ── The columns ─

	/// <summary>The columns that show.</summary>
	internal List<TreeDataGridColumn> VisibleColumns
	{
		get
		{
			if (_visible is not null)
				return _visible;
			if (Columns.Count == 0 && _generated.Count != _source.Columns.Count)
			{
				foreach (var definition in _source.Columns)
				{
					var column = TreeDataGridColumn.From(definition);
					OnColumnCame(column);
					_generated.Add(column);
				}
			}
			_visible = [.. (Columns.Count > 0 ? (IEnumerable<TreeDataGridColumn>)Columns : _generated).Where(c => c.IsVisible)];
			foreach (var column in _visible.OfType<TreeDataGridTemplateColumn>())
				column.Definition.HasEditor = column.EditingTemplate is not null;
			return _visible;
		}
	}

	internal void OnColumnCame(TreeDataGridColumn column)
	{
		column.Grid = this;
		if (column.Parent != this)
			AddLogicalChild(column);
	}

	internal void OnColumnLeft(TreeDataGridColumn column)
	{
		column.Grid = null;
		RemoveLogicalChild(column);
		Surface?.DropViews(column);
	}

	internal void OnColumnsChanged()
	{
		_generated.ForEach(OnColumnLeft);
		_generated.Clear();
		_visible = null;
		Surface?.OnColumnsChanged();
		ForgetSizes();
		_controller.CheckEdit();
	}

	internal void OnColumnChanged(TreeDataGridColumn column, string? property)
	{
		switch (property)
		{
			case nameof(TreeDataGridColumnDefinition.Width) or nameof(TreeDataGridColumnDefinition.MinWidth) or nameof(TreeDataGridColumnDefinition.MaxWidth):
				if (column.Width.IsAuto)
					Surface?.ForgetSizes(column);
				Surface?.Relayout();
				return;
			case nameof(TreeDataGridColumnDefinition.IsVisible) or nameof(TreeDataGridColumnDefinition.Accessor):
				Surface?.OnColumnsChanged();
				break;
			case nameof(TreeDataGridColumnDefinition.Header):
				Surface?.DropHeader(column);
				break;
		}
		_visible = null;
		Surface?.ForgetSizes(column);
		_controller.CheckEdit();
	}

	internal void OnColumnLookChanged(TreeDataGridColumn column)
	{
		_visible = null;
		Surface?.DropViews(column);
		Surface?.ForgetSizes(column);
		_controller.CheckEdit();
	}

	void ForgetSizes()
	{
		Surface?.ForgetSizes(null);
		InvalidateMeasure();
	}

	internal void Redraw() => Surface?.Redraw();

	// ── What a grid that is the list of another control does differently ─

	/// <summary>Whether the focus stays in another control, for which the grid looks as if it had it.</summary>
	internal virtual bool LeavesFocus => false;

	/// <summary>Whether each row begins with a check box that isn't a value of its item.</summary>
	internal virtual bool HasRowChecks => false;

	internal virtual bool IsRowChecked(TreeDataGridRow row) => false;

	/// <summary>Whether the user can take a row. Others are pale.</summary>
	internal virtual bool IsRowUsable(TreeDataGridRow row) => true;

	/// <summary>A row was clicked, not its arrow.</summary>
	internal virtual void OnRowClicked(TreeDataGridRow row)
	{
	}

	/// <summary>The color behind the rows, null for that of the theme.</summary>
	internal virtual Color? OwnBack => null;

	/// <summary>The parts of a text that get another background.</summary>
	internal virtual IEnumerable<(int Start, int Length)> MarksOf(TreeDataGridColumn column, string text) => [];

	/// <inheritdoc/>
	protected override void OnPropertyChanged(string? propertyName = null)
	{
		base.OnPropertyChanged(propertyName);
		if (propertyName is nameof(IsEnabled) && !IsEnabled)
		{
			_controller?.EndEdit(cancel: true);
			Surface?.CancelDrag();
		}
		if (propertyName is nameof(IsEnabled) or nameof(FlowDirection))
			Surface?.Relayout();
	}

	// ── What the source tells ─

	/// <summary>Hears the source for the grid, without holding it: a source of a view model can live longer.</summary>
	sealed class Relay
	{
		readonly WeakReference<TreeDataGrid> _grid;
		readonly TreeDataGridSource _source;
		readonly Func<bool> _mustSwitch;

		internal Relay(TreeDataGrid grid, TreeDataGridSource source)
		{
			_grid = new(grid);
			_source = source;
			var weak = _grid;
			_mustSwitch = () => weak.TryGetTarget(out var target) && target.Dispatcher.IsDispatchRequired;
			source.Attach(_mustSwitch, action =>
			{
				if (weak.TryGetTarget(out var target))
					target.Dispatcher.Dispatch(action);
			});
			source.ColumnOrder = () => weak.TryGetTarget(out var target) ? [.. target.VisibleColumns.Select(c => c.Definition)] : [];
			source.RowsChanged += OnRowsChanged;
			source.RowChanged += OnRowChanged;
			source.SortChanged += OnSortChanged;
			source.SelectionChanged += OnSelectionChanged;
			source.RowExpanding += OnRowExpanding;
			source.RowExpanded += OnRowExpanded;
			source.RowCollapsing += OnRowCollapsing;
			source.RowCollapsed += OnRowCollapsed;
			source.Columns.CollectionChanged += OnColumnsChanged;
		}

		internal void End()
		{
			_source.Detach(_mustSwitch);
			_source.RowsChanged -= OnRowsChanged;
			_source.RowChanged -= OnRowChanged;
			_source.SortChanged -= OnSortChanged;
			_source.SelectionChanged -= OnSelectionChanged;
			_source.RowExpanding -= OnRowExpanding;
			_source.RowExpanded -= OnRowExpanded;
			_source.RowCollapsing -= OnRowCollapsing;
			_source.RowCollapsed -= OnRowCollapsed;
			_source.Columns.CollectionChanged -= OnColumnsChanged;
		}

		void Tell(Action<TreeDataGrid> action)
		{
			if (_grid.TryGetTarget(out var grid))
				action(grid);
			else
				End();
		}

		void OnRowsChanged(object? sender, EventArgs e) => Tell(static g => g.OnSourceRowsChanged());

		void OnRowChanged(object? sender, TreeDataGridRowEventArgs e) => Tell(g => g.OnSourceRowChanged(e.Row));

		void OnSortChanged(object? sender, EventArgs e) => Tell(static g => g.OnSourceSortChanged());

		void OnSelectionChanged(object? sender, TreeDataGridSelectionChangedEventArgs e) => Tell(g => g.OnSourceSelectionChanged(e));

		void OnRowExpanding(object? sender, TreeDataGridRowCancelEventArgs e) => Tell(g => g.RowExpanding?.Invoke(g, e));

		void OnRowExpanded(object? sender, TreeDataGridRowEventArgs e) => Tell(g => g.RowExpanded?.Invoke(g, e));

		void OnRowCollapsing(object? sender, TreeDataGridRowCancelEventArgs e) => Tell(g => g.RowCollapsing?.Invoke(g, e));

		void OnRowCollapsed(object? sender, TreeDataGridRowEventArgs e) => Tell(g => g.RowCollapsed?.Invoke(g, e));

		void OnColumnsChanged(object? sender, EventArgs e) => Tell(static g => g.OnColumnsChanged());
	}

	void OnSourceRowsChanged()
	{
		_controller.CheckEdit();
		Surface?.OnRowsChanged();
		TryPendingSelection();
	}

	void OnSourceRowChanged(TreeDataGridRow row)
	{
		_controller.CheckEdit();
		Surface?.OnRowChanged(row);
	}

	void OnSourceSortChanged()
	{
		Redraw();
		Sorted?.Invoke(this, EventArgs.Empty);
	}

	void OnSourceSelectionChanged(TreeDataGridSelectionChangedEventArgs e)
	{
		PublishSelection();
		Redraw();
		OnSelectionChanged(e);
	}

	/// <summary>Raises <see cref="SelectionChanged"/>.</summary>
	protected virtual void OnSelectionChanged(TreeDataGridSelectionChangedEventArgs e) => SelectionChanged?.Invoke(this, e);

	// ── What the controller asks for ─

	IReadOnlyList<ITreeDataGridViewColumn> ITreeDataGridView.VisibleColumns => VisibleColumns;

	int ITreeDataGridView.PageRows => Surface?.PageRows ?? 10;

	void ITreeDataGridView.ScrollTo(TreeDataGridRow? row, ITreeDataGridViewColumn? column) => Surface?.ScrollTo(row, column);

	bool ITreeDataGridView.OpenEditor(TreeDataGridCellInfo cell, string? text) => Surface?.OpenEditor(cell, text) == true;

	object? ITreeDataGridView.EditorValue => Surface?.EditorValue;

	void ITreeDataGridView.CloseEditor() => Surface?.CloseEditor();

	void ITreeDataGridView.ShowEditorError(string message) => Surface?.ShowEditorError(message);

	/// <summary>Raises <see cref="RowActivated"/>.</summary>
	protected virtual void OnRowActivated(TreeDataGridRowEventArgs e)
	{
		ArgumentNullException.ThrowIfNull(e);
		RowActivated?.Invoke(this, e);
		var parameter = RowActivationCommandParameter ?? e.Item;
		if (RowActivationCommand is { } command && command.CanExecute(parameter))
			command.Execute(parameter);
	}

	void ITreeDataGridView.OnRowActivated(TreeDataGridRowEventArgs e) => OnRowActivated(e);

	void ITreeDataGridView.OnColumnSorting(TreeDataGridSortingEventArgs e) => ColumnSorting?.Invoke(this, e);

	void ITreeDataGridView.OnCellEditStarting(TreeDataGridCellEditStartingEventArgs e) => CellEditStarting?.Invoke(this, e);

	void ITreeDataGridView.OnCellEditEnding(TreeDataGridCellEditEndingEventArgs e) => CellEditEnding?.Invoke(this, e);

	void ITreeDataGridView.OnCellEditEnded(TreeDataGridCellEditStartingEventArgs e) => CellEditEnded?.Invoke(this, e);

	void ITreeDataGridView.OnCellEditFailed(TreeDataGridCellEditFailedEventArgs e) => CellEditFailed?.Invoke(this, e);

	void ITreeDataGridView.OnRowDragOver(TreeDataGridRowDropEventArgs e) => RowDragOver?.Invoke(this, e);

	void ITreeDataGridView.OnRowDrop(TreeDataGridRowDropEventArgs e) => RowDrop?.Invoke(this, e);

	void ITreeDataGridView.SetClipboard(string text) => _ = Clipboard.Default.SetTextAsync(text);

	void ITreeDataGridView.Announce(string text) => this.Announce(text);

	void ITreeDataGridView.Redraw() => Redraw();

	internal bool AsksForDrag => RowDragStarting is not null;

	internal void OnRowDragStarting(TreeDataGridRowDragStartingEventArgs e) => RowDragStarting?.Invoke(this, e);

	internal void OnRowPrepared(TreeDataGridRow row) => RowPrepared?.Invoke(this, new TreeDataGridRowEventArgs(row));

	internal void OnRowClearing(TreeDataGridRow row) => RowClearing?.Invoke(this, new TreeDataGridRowEventArgs(row));

	internal void OnCellPrepared(TreeDataGridCellViewEventArgs e) => CellPrepared?.Invoke(this, e);

	internal void OnCellClearing(TreeDataGridCellViewEventArgs e) => CellClearing?.Invoke(this, e);

	internal bool PaintsCells => CellPainting is not null;

	internal void OnCellPainting(TreeDataGridCellPaintingEventArgs e) => CellPainting?.Invoke(this, e);

	internal bool PaintsHeaders => HeaderPainting is not null;

	internal void OnHeaderPainting(TreeDataGridHeaderPaintingEventArgs e) => HeaderPainting?.Invoke(this, e);

	internal TreeDataGridCellFormattingEventArgs Format(TreeDataGridRow row, TreeDataGridColumn column)
	{
		var definition = column.Definition;
		TreeDataGridCellFormattingEventArgs e = new(row, column, definition.Kind == TreeDataGridColumnKind.RowHeader && definition.Accessor is null ? ""
			: definition.Kind == TreeDataGridColumnKind.Template ? definition.TextSearchSelector?.Invoke(row.Item) ?? (definition.Accessor is null ? "" : definition.GetText(row))
			: definition.GetText(row));
		CellFormatting?.Invoke(this, e);
		return e;
	}

	// ── What an agent (docs/MCP.md), a script or a UI test can do ─

	IEnumerable<AutomationActionInfo> IAutomationActions.GetActions() => _automation.GetActions();

	object? IAutomationActions.Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		=> IsEnabled ? _automation.Invoke(action, arguments) : throw new AutomationException("the TreeDataGrid is disabled");

	AutomationDataPage IAutomationData.GetData(int offset, int limit) => _automation.GetData(offset, limit);
}
