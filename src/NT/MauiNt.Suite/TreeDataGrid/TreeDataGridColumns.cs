// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Suite;

/// <summary>
/// A column of a <see cref="TreeDataGrid"/>. Its properties can be bound: the columns have the binding context of the grid.
/// </summary>
public abstract class TreeDataGridColumn : Element, ITreeDataGridViewColumn
{
	// (first: the properties below note themselves here)
	static (BindableProperty Property, Func<TreeDataGridColumnDefinition, object?> Get)[] s_synced = [];

	/// <summary>Identifies the <see cref="Header"/> property.</summary>
	public static readonly BindableProperty HeaderProperty = Register<object?>(nameof(Header), typeof(TreeDataGridColumn), null, d => d.Header, (d, v) => d.Header = v);

	/// <summary>Identifies the <see cref="Width"/> property.</summary>
	public static readonly BindableProperty WidthProperty = Register(nameof(Width), typeof(TreeDataGridColumn), TreeDataGridLength.Auto, d => d.Width, (d, v) => d.Width = v);

	/// <summary>Identifies the <see cref="MinWidth"/> property.</summary>
	public static readonly BindableProperty MinWidthProperty = Register(nameof(MinWidth), typeof(TreeDataGridColumn), 24.0, d => d.MinWidth, (d, v) => d.MinWidth = v);

	/// <summary>Identifies the <see cref="MaxWidth"/> property.</summary>
	public static readonly BindableProperty MaxWidthProperty = Register(nameof(MaxWidth), typeof(TreeDataGridColumn), double.PositiveInfinity, d => d.MaxWidth, (d, v) => d.MaxWidth = v);

	/// <summary>Identifies the <see cref="IsVisible"/> property.</summary>
	public static readonly BindableProperty IsVisibleProperty = Register(nameof(IsVisible), typeof(TreeDataGridColumn), true, d => d.IsVisible, (d, v) => d.IsVisible = v);

	/// <summary>Identifies the <see cref="ShowsExpander"/> property.</summary>
	public static readonly BindableProperty ShowsExpanderProperty = Register(nameof(ShowsExpander), typeof(TreeDataGridColumn), false, d => d.ShowsExpander, (d, v) => d.ShowsExpander = v);

	/// <summary>Identifies the <see cref="TextAlignment"/> property.</summary>
	public static readonly BindableProperty TextAlignmentProperty = Register(nameof(TextAlignment), typeof(TreeDataGridColumn), TreeDataGridTextAlignment.Start, d => d.TextAlignment, (d, v) => d.TextAlignment = v);

	/// <summary>Identifies the <see cref="CanUserResize"/> property.</summary>
	public static readonly BindableProperty CanUserResizeProperty = Register(nameof(CanUserResize), typeof(TreeDataGridColumn), true, d => d.CanUserResize, (d, v) => d.CanUserResize = v);

	/// <summary>Identifies the <see cref="CanUserSort"/> property.</summary>
	public static readonly BindableProperty CanUserSortProperty = Register(nameof(CanUserSort), typeof(TreeDataGridColumn), true, d => d.CanUserSort, (d, v) => d.CanUserSort = v);

	/// <summary>Identifies the <see cref="AllowTriStateSorting"/> property.</summary>
	public static readonly BindableProperty AllowTriStateSortingProperty = Register<bool?>(nameof(AllowTriStateSorting), typeof(TreeDataGridColumn), null, d => d.AllowTriStateSorting, (d, v) => d.AllowTriStateSorting = v);

	/// <summary>Identifies the <see cref="SortMemberPath"/> property.</summary>
	public static readonly BindableProperty SortMemberPathProperty = Register<string?>(nameof(SortMemberPath), typeof(TreeDataGridColumn), null, d => d.SortMemberPath, (d, v) => d.SortMemberPath = v);

	/// <summary>Identifies the <see cref="HeaderTemplate"/> property.</summary>
	public static readonly BindableProperty HeaderTemplateProperty = BindableProperty.Create(nameof(HeaderTemplate), typeof(DataTemplate), typeof(TreeDataGridColumn), propertyChanged: OnLookChanged);

	/// <summary>Identifies the <see cref="TextColor"/> property.</summary>
	public static readonly BindableProperty TextColorProperty = BindableProperty.Create(nameof(TextColor), typeof(Color), typeof(TreeDataGridColumn), propertyChanged: OnLookChanged);

	/// <summary>Identifies the <see cref="BackgroundColor"/> property.</summary>
	public static readonly BindableProperty BackgroundColorProperty = BindableProperty.Create(nameof(BackgroundColor), typeof(Color), typeof(TreeDataGridColumn), propertyChanged: OnLookChanged);

	/// <summary>Identifies the <see cref="FontAttributes"/> property.</summary>
	public static readonly BindableProperty FontAttributesProperty = BindableProperty.Create(nameof(FontAttributes), typeof(FontAttributes), typeof(TreeDataGridColumn), FontAttributes.None, propertyChanged: OnLookChanged);

	readonly DefinitionWatch _watch;
	BindingBase? _isEnabledBinding;
	bool _syncing;

	private protected TreeDataGridColumn(TreeDataGridColumnDefinition definition)
	{
		Definition = definition;
		foreach (var (property, get) in s_synced)
			Sync(property, get);
		if (definition.AutomationId is { } id)
			AutomationId = id;
		_watch = new DefinitionWatch(this);
	}

	/// <summary>A definition of a view model doesn't hold the grids that show it.</summary>
	sealed class DefinitionWatch
	{
		readonly WeakReference<TreeDataGridColumn> _column;

		internal DefinitionWatch(TreeDataGridColumn column)
		{
			_column = new(column);
			column.Definition.PropertyChanged += OnChanged;
		}

		void OnChanged(object? sender, PropertyChangedEventArgs e)
		{
			if (_column.TryGetTarget(out var column))
				column.OnDefinitionChanged(e.PropertyName);
			else
				((TreeDataGridColumnDefinition)sender!).PropertyChanged -= OnChanged;
		}
	}

	void OnDefinitionChanged(string? name)
	{
		if (Array.Find(s_synced, s => s.Property.PropertyName == name && s.Property.DeclaringType.IsInstanceOfType(this)) is { Property: not null } synced)
			Sync(synced.Property, synced.Get);
		Grid?.OnColumnChanged(this, name);
	}

	/// <summary>The definition may be one of a view model: the property follows, and keeps its binding.</summary>
	void Sync(BindableProperty property, Func<TreeDataGridColumnDefinition, object?> get)
	{
		if (!property.DeclaringType.IsInstanceOfType(this) || get(Definition) is var value && Equals(GetValue(property), value))
			return;
		_syncing = true;
		try
		{
			((IElementController)this).SetValueFromRenderer(property, value);
		}
		finally
		{
			_syncing = false;
		}
	}

	private protected static BindableProperty Register<T>(string name, Type owner, T fallback, Func<TreeDataGridColumnDefinition, T> get, Action<TreeDataGridColumnDefinition, T> set)
	{
		var property = BindableProperty.Create(name, typeof(T), owner, fallback, propertyChanged: (b, _, value) =>
		{
			var column = (TreeDataGridColumn)b;
			if (!column._syncing)
				set(column.Definition, (T)value);
		});
		s_synced = [.. s_synced, (property, d => get(d))];
		return property;
	}

	private protected static void OnLookChanged(BindableObject b, object? oldValue, object? newValue) => ((TreeDataGridColumn)b).Grid?.OnColumnLookChanged((TreeDataGridColumn)b);

	/// <inheritdoc/>
	protected override void OnPropertyChanged(string? propertyName = null)
	{
		base.OnPropertyChanged(propertyName);
		if (propertyName == nameof(AutomationId) && Definition is not null)
			Definition.AutomationId = AutomationId;
	}

	internal static TreeDataGridColumn From(TreeDataGridColumnDefinition definition) => definition.Kind switch
	{
		TreeDataGridColumnKind.CheckBox => new TreeDataGridCheckBoxColumn(definition),
		TreeDataGridColumnKind.Template => new TreeDataGridTemplateColumn(definition),
		TreeDataGridColumnKind.RowNumber => new TreeDataGridRowNumberColumn(definition),
		TreeDataGridColumnKind.RowHeader => new TreeDataGridRowHeaderColumn(definition),
		_ => new TreeDataGridTextColumn(definition),
	};

	/// <summary>What the column shows and how it behaves. The columns of a <see cref="TreeDataGridSource"/> are of this type.</summary>
	[Browsable(false)]
	public TreeDataGridColumnDefinition Definition { get; }

	/// <summary>The grid that shows the column.</summary>
	[Browsable(false)]
	public TreeDataGrid? Grid { get; internal set; }

	/// <summary>Gets or sets what is in the header: a text, a view, or something that <see cref="HeaderTemplate"/> shows.</summary>
	[Category("Appearance"), Description("What is in the header.")]
	public object? Header { get => GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }

	/// <summary>Gets or sets how the header is shown. Its binding context is <see cref="Header"/>, or without one that of the column.</summary>
	[Category("Appearance"), Description("How the header is shown.")]
	public DataTemplate? HeaderTemplate { get => (DataTemplate?)GetValue(HeaderTemplateProperty); set => SetValue(HeaderTemplateProperty, value); }

	/// <summary>Gets or sets the color of the texts, null for that of the grid.</summary>
	[Category("Appearance"), Description("The color of the texts, without a value that of the grid.")]
	public Color? TextColor { get => (Color?)GetValue(TextColorProperty); set => SetValue(TextColorProperty, value); }

	/// <summary>Gets or sets the background of the cells, null for that of the row.</summary>
	[Category("Appearance"), Description("The background of the cells, without a value that of the row.")]
	public Color? BackgroundColor { get => (Color?)GetValue(BackgroundColorProperty); set => SetValue(BackgroundColorProperty, value); }

	/// <summary>Gets or sets whether the texts are bold or italic.</summary>
	[Category("Appearance"), Description("Whether the texts are bold or italic.")]
	public FontAttributes FontAttributes { get => (FontAttributes)GetValue(FontAttributesProperty); set => SetValue(FontAttributesProperty, value); }

	/// <summary>Gets or sets the width: Auto, a number, or a share of the free room such as 2*.</summary>
	[Category("Layout"), Description("The width: Auto, a number, or a share of the free room such as 2*.")]
	public TreeDataGridLength Width { get => (TreeDataGridLength)GetValue(WidthProperty); set => SetValue(WidthProperty, value); }

	/// <summary>Gets or sets the least width.</summary>
	[Category("Layout"), Description("The least width.")]
	public double MinWidth { get => (double)GetValue(MinWidthProperty); set => SetValue(MinWidthProperty, value); }

	/// <summary>Gets or sets the greatest width.</summary>
	[Category("Layout"), Description("The greatest width.")]
	public double MaxWidth { get => (double)GetValue(MaxWidthProperty); set => SetValue(MaxWidthProperty, value); }

	/// <summary>The width that the column has now.</summary>
	[Browsable(false)]
	public double ActualWidth
	{
		get
		{
			Grid?.Surface?.EnsureLayout();
			return ((ITreeDataGridViewColumn)this).ActualWidth;
		}
	}

	/// <summary>Gets or sets whether the column shows.</summary>
	[Category("Appearance"), Description("Whether the column shows.")]
	public bool IsVisible { get => (bool)GetValue(IsVisibleProperty); set => SetValue(IsVisibleProperty, value); }

	/// <summary>Gets or sets whether the arrows of the hierarchy are in this column. When none says so, they are in the first one that can have them.</summary>
	[Category("Appearance"), Description("Whether the arrows of the hierarchy are in this column. When none says so, they are in the first one that can have them.")]
	public bool ShowsExpander { get => (bool)GetValue(ShowsExpanderProperty); set => SetValue(ShowsExpanderProperty, value); }

	/// <summary>Gets or sets where the texts and the header are.</summary>
	[Category("Appearance"), Description("Where the texts and the header are, seen in the direction in which they are read.")]
	public TreeDataGridTextAlignment TextAlignment { get => (TreeDataGridTextAlignment)GetValue(TextAlignmentProperty); set => SetValue(TextAlignmentProperty, value); }

	/// <summary>Gets or sets whether the user can change the width.</summary>
	[Category("Behavior"), Description("Whether the user can change the width.")]
	public bool CanUserResize { get => (bool)GetValue(CanUserResizeProperty); set => SetValue(CanUserResizeProperty, value); }

	/// <summary>Gets or sets whether a click on the header orders the rows.</summary>
	[Category("Behavior"), Description("Whether a click on the header orders the rows.")]
	public bool CanUserSort { get => (bool)GetValue(CanUserSortProperty); set => SetValue(CanUserSortProperty, value); }

	/// <summary>Gets or sets whether a third click on the header takes the order away; null as the grid says.</summary>
	[Category("Behavior"), Description("Whether a third click on the header takes the order away; without a value as the grid says.")]
	public bool? AllowTriStateSorting { get => (bool?)GetValue(AllowTriStateSortingProperty); set => SetValue(AllowTriStateSortingProperty, value); }

	/// <summary>Gets or sets the property that the rows are ordered by, null for the one that the column shows.</summary>
	[Category("Data"), Description("The property that the rows are ordered by, without a value the one that the column shows.")]
	public string? SortMemberPath { get => (string?)GetValue(SortMemberPathProperty); set => SetValue(SortMemberPathProperty, value); }

	/// <summary>Gets or sets what compares the values when rows are ordered, null for their own order.</summary>
	[Browsable(false)]
	public IComparer? SortComparer { get => Definition.SortComparer; set => Definition.SortComparer = value; }

	/// <summary>Gets or sets what says for each item whether its cell can be used, null for all.</summary>
	[Browsable(false)]
	public Func<object, bool>? IsEnabledSelector { get => Definition.IsEnabledSelector; set => Definition.IsEnabledSelector = value; }

	/// <summary>Gets or sets a binding to an item that says whether its cell can be used.</summary>
	[Category("Behavior"), DefaultValue(null), Description("A binding to an item that says whether its cell can be used.")]
	public BindingBase? IsEnabledBinding
	{
		get => _isEnabledBinding;
		set
		{
			_isEnabledBinding = value;
			var read = TreeDataGridBinding.Read(value);
			IsEnabledSelector = read is null ? null : item => read.GetValue(item) is not false;
		}
	}

	double ITreeDataGridViewColumn.NaturalWidth { get; set; }

	double ITreeDataGridViewColumn.ActualWidth { get; set; }

	double ITreeDataGridViewColumn.Offset { get; set; }

	bool ITreeDataGridViewColumn.IsFrozen { get; set; }

	/// <inheritdoc/>
	public override string ToString() => $"{GetType().Name} {{ {Definition.HeaderText} }}";
}

/// <summary>A column with values of the items that the user can change: texts or check boxes.</summary>
public abstract class TreeDataGridBoundColumn : TreeDataGridColumn
{
	/// <summary>Identifies the <see cref="IsReadOnly"/> property.</summary>
	public static readonly BindableProperty IsReadOnlyProperty = Register(nameof(IsReadOnly), typeof(TreeDataGridBoundColumn), false, d => d.IsReadOnly, (d, v) => d.IsReadOnly = v);

	BindingBase? _binding;

	// (so that the properties are there before the first column)
	static TreeDataGridBoundColumn()
	{
	}

	private protected TreeDataGridBoundColumn(TreeDataGridColumnDefinition definition) : base(definition)
	{
	}

	/// <summary>Gets or sets whether the user can't change the values.</summary>
	[Category("Behavior"), Description("Whether the user can't change the values.")]
	public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

	/// <summary>
	/// Gets or sets the value of an item that the column shows and changes. On a page with <c>x:DataType</c> the binding says the type
	/// of the items: <c>{Binding Name, x:DataType=model:Project}</c>.
	/// </summary>
	[Category("Data"), DefaultValue(null), Description("The value of an item that the column shows and changes.")]
	public BindingBase? Binding
	{
		get => _binding;
		set
		{
			_binding = value;
			// (that of a MultiBinding is for its parts)
			if (value is not MultiBinding && value is { StringFormat: { Length: > 0 } format })
				Definition.StringFormat = format;
			if (value is Binding { ConverterCulture: { } culture })
				Definition.Culture = culture;
			Definition.Accessor = TreeDataGridBinding.Read(value);
		}
	}
}

/// <summary>A column of texts, which can be written.</summary>
public class TreeDataGridTextColumn : TreeDataGridBoundColumn
{
	/// <summary>Identifies the <see cref="StringFormat"/> property.</summary>
	public static readonly BindableProperty StringFormatProperty = Register<string?>(nameof(StringFormat), typeof(TreeDataGridTextColumn), null, d => d.StringFormat, (d, v) => d.StringFormat = v);

	/// <summary>Identifies the <see cref="WrapsText"/> property.</summary>
	public static readonly BindableProperty WrapsTextProperty = Register(nameof(WrapsText), typeof(TreeDataGridTextColumn), false, d => d.WrapsText, (d, v) => d.WrapsText = v);

	/// <summary>Identifies the <see cref="TrimsText"/> property.</summary>
	public static readonly BindableProperty TrimsTextProperty = Register(nameof(TrimsText), typeof(TreeDataGridTextColumn), true, d => d.TrimsText, (d, v) => d.TrimsText = v);

	/// <summary>Identifies the <see cref="BeginEditGestures"/> property.</summary>
	public static readonly BindableProperty BeginEditGesturesProperty = Register(nameof(BeginEditGestures), typeof(TreeDataGridTextColumn), TreeDataGridEditGestures.Default, d => d.BeginEditGestures, (d, v) => d.BeginEditGestures = v);

	/// <summary>Identifies the <see cref="IsTextSearchEnabled"/> property.</summary>
	public static readonly BindableProperty IsTextSearchEnabledProperty = Register(nameof(IsTextSearchEnabled), typeof(TreeDataGridTextColumn), true, d => d.IsTextSearchEnabled, (d, v) => d.IsTextSearchEnabled = v);

	// (so that the properties are there before the first column)
	static TreeDataGridTextColumn()
	{
	}

	/// <summary>Creates a column.</summary>
	public TreeDataGridTextColumn() : this(new TreeDataGridColumnDefinition())
	{
	}

	/// <summary>Creates a column that shows a property.</summary>
	public TreeDataGridTextColumn(object? header, string path) : this() => (Header, Binding) = (header, new Binding(path));

	internal TreeDataGridTextColumn(TreeDataGridColumnDefinition definition) : base(definition)
	{
	}

	/// <summary>Gets or sets how the value is written: a format such as C2, or {}{0:C2} net.</summary>
	[Category("Appearance"), Description("How the value is written: a format such as C2, or {}{0:C2} net.")]
	public string? StringFormat { get => (string?)GetValue(StringFormatProperty); set => SetValue(StringFormatProperty, value); }

	/// <summary>Gets or sets the culture for texts and what the user writes, null for the current one.</summary>
	[Browsable(false)]
	public CultureInfo? Culture { get => Definition.Culture; set => Definition.Culture = value; }

	/// <summary>Gets or sets whether the texts go on in further lines. The rows get the height that they need.</summary>
	[Category("Appearance"), Description("Whether the texts go on in further lines. The rows get the height that they need.")]
	public bool WrapsText { get => (bool)GetValue(WrapsTextProperty); set => SetValue(WrapsTextProperty, value); }

	/// <summary>Gets or sets whether a text that is too long ends with dots.</summary>
	[Category("Appearance"), Description("Whether a text that is too long ends with dots.")]
	public bool TrimsText { get => (bool)GetValue(TrimsTextProperty); set => SetValue(TrimsTextProperty, value); }

	/// <summary>Gets or sets what starts the editing.</summary>
	[Category("Behavior"), Description("What starts the editing.")]
	public TreeDataGridEditGestures BeginEditGestures { get => (TreeDataGridEditGestures)GetValue(BeginEditGesturesProperty); set => SetValue(BeginEditGesturesProperty, value); }

	/// <summary>Gets or sets whether letters that are typed search in this column.</summary>
	[Category("Behavior"), Description("Whether letters that are typed search in this column.")]
	public bool IsTextSearchEnabled { get => (bool)GetValue(IsTextSearchEnabledProperty); set => SetValue(IsTextSearchEnabledProperty, value); }

	/// <summary>Gets or sets what finds the text of an item for the search, null for the one that the column shows.</summary>
	[Browsable(false)]
	public Func<object, string?>? TextSearchSelector { get => Definition.TextSearchSelector; set => Definition.TextSearchSelector = value; }
}

/// <summary>A column of check boxes.</summary>
public class TreeDataGridCheckBoxColumn : TreeDataGridBoundColumn
{
	/// <summary>Identifies the <see cref="IsThreeState"/> property.</summary>
	public static readonly BindableProperty IsThreeStateProperty = Register(nameof(IsThreeState), typeof(TreeDataGridCheckBoxColumn), false, d => d.IsThreeState, (d, v) => d.IsThreeState = v);

	// (so that the properties are there before the first column)
	static TreeDataGridCheckBoxColumn()
	{
	}

	/// <summary>Creates a column.</summary>
	public TreeDataGridCheckBoxColumn() : this(new TreeDataGridColumnDefinition(TreeDataGridColumnKind.CheckBox))
	{
	}

	/// <summary>Creates a column that shows a property.</summary>
	public TreeDataGridCheckBoxColumn(object? header, string path) : this() => (Header, Binding) = (header, new Binding(path));

	internal TreeDataGridCheckBoxColumn(TreeDataGridColumnDefinition definition) : base(definition)
	{
	}

	/// <summary>Gets or sets whether the user can also choose the third state, a null.</summary>
	[Category("Behavior"), Description("Whether the user can also choose the third state, a null.")]
	public bool IsThreeState { get => (bool)GetValue(IsThreeStateProperty); set => SetValue(IsThreeStateProperty, value); }
}

/// <summary>A column whose cells are made by a template of the application.</summary>
[ContentProperty(nameof(CellTemplate))]
public class TreeDataGridTemplateColumn : TreeDataGridColumn
{
	/// <summary>Identifies the <see cref="CellTemplate"/> property.</summary>
	public static readonly BindableProperty CellTemplateProperty = BindableProperty.Create(nameof(CellTemplate), typeof(DataTemplate), typeof(TreeDataGridTemplateColumn), propertyChanged: OnLookChanged);

	/// <summary>Identifies the <see cref="CellEditingTemplate"/> property.</summary>
	public static readonly BindableProperty CellEditingTemplateProperty = BindableProperty.Create(nameof(CellEditingTemplate), typeof(DataTemplate), typeof(TreeDataGridTemplateColumn), propertyChanged: OnLookChanged);

	/// <summary>Identifies the <see cref="SizesRow"/> property.</summary>
	public static readonly BindableProperty SizesRowProperty = BindableProperty.Create(nameof(SizesRow), typeof(bool), typeof(TreeDataGridTemplateColumn), true, propertyChanged: OnLookChanged);

	/// <summary>Identifies the <see cref="IsReadOnly"/> property.</summary>
	public static readonly BindableProperty IsReadOnlyProperty = Register(nameof(IsReadOnly), typeof(TreeDataGridTemplateColumn), false, d => d.IsReadOnly, (d, v) => d.IsReadOnly = v);

	/// <summary>Identifies the <see cref="BeginEditGestures"/> property.</summary>
	public static readonly BindableProperty BeginEditGesturesProperty = Register(nameof(BeginEditGestures), typeof(TreeDataGridTemplateColumn), TreeDataGridEditGestures.Default, d => d.BeginEditGestures, (d, v) => d.BeginEditGestures = v);

	// (so that the properties are there before the first column)
	static TreeDataGridTemplateColumn()
	{
	}

	/// <summary>Creates a column.</summary>
	public TreeDataGridTemplateColumn() : this(new TreeDataGridColumnDefinition(TreeDataGridColumnKind.Template))
	{
	}

	internal TreeDataGridTemplateColumn(TreeDataGridColumnDefinition definition) : base(definition)
	{
	}

	/// <summary>Gets or sets what a cell shows, or a <see cref="DataTemplateSelector"/> that chooses it. Its binding context is the item.</summary>
	[Category("Appearance"), Description("What a cell shows. Its binding context is the item.")]
	public DataTemplate? CellTemplate { get => (DataTemplate?)GetValue(CellTemplateProperty); set => SetValue(CellTemplateProperty, value); }

	/// <summary>Gets or sets what a cell shows while the user edits it. It writes the item itself, with bindings.</summary>
	[Category("Appearance"), Description("What a cell shows while the user edits it. It writes the item itself, with bindings.")]
	public DataTemplate? CellEditingTemplate { get => (DataTemplate?)GetValue(CellEditingTemplateProperty); set => SetValue(CellEditingTemplateProperty, value); }

	/// <summary>Gets or sets whether the rows get the height that the template needs.</summary>
	[Category("Layout"), Description("Whether the rows get the height that the template needs.")]
	public bool SizesRow { get => (bool)GetValue(SizesRowProperty); set => SetValue(SizesRowProperty, value); }

	/// <summary>Gets or sets whether the user can't change the values with <see cref="CellEditingTemplate"/>.</summary>
	[Category("Behavior"), Description("Whether the user can't change the values with the template for editing.")]
	public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

	/// <summary>Gets or sets what starts the editing.</summary>
	[Category("Behavior"), Description("What starts the editing.")]
	public TreeDataGridEditGestures BeginEditGestures { get => (TreeDataGridEditGestures)GetValue(BeginEditGesturesProperty); set => SetValue(BeginEditGesturesProperty, value); }

	/// <summary>Gets or sets what finds the text of an item, for the search with letters, for copying and for screen readers.</summary>
	[Browsable(false)]
	public Func<object, string?>? TextSearchSelector { get => Definition.TextSearchSelector; set => Definition.TextSearchSelector = value; }

	/// <summary>The template: its own, or the one whose key a view model gave.</summary>
	internal DataTemplate? Template => CellTemplate ?? ByKey(Definition.TemplateKey);

	internal DataTemplate? EditingTemplate => CellEditingTemplate ?? ByKey(Definition.EditingTemplateKey);

	DataTemplate? ByKey(string? key)
	{
		if (string.IsNullOrEmpty(key))
			return null;
		for (Element? e = Grid; e is not null; e = e.Parent)
		{
			if (e is VisualElement { Resources: { } resources } && resources.TryGetValue(key, out var value))
				return value as DataTemplate;
		}
		return Application.Current?.Resources.TryGetValue(key, out var found) == true ? found as DataTemplate : null;
	}
}

/// <summary>A column with the numbers of the rows, as they are shown.</summary>
public class TreeDataGridRowNumberColumn : TreeDataGridColumn
{
	/// <summary>Creates a column.</summary>
	public TreeDataGridRowNumberColumn() : this(new TreeDataGridColumnDefinition(TreeDataGridColumnKind.RowNumber))
	{
	}

	internal TreeDataGridRowNumberColumn(TreeDataGridColumnDefinition definition) : base(definition)
	{
	}
}

/// <summary>A column of row headers: a click selects the whole row, also when cells are selected.</summary>
public class TreeDataGridRowHeaderColumn : TreeDataGridColumn
{
	BindingBase? _binding;

	/// <summary>Creates a column.</summary>
	public TreeDataGridRowHeaderColumn() : this(new TreeDataGridColumnDefinition(TreeDataGridColumnKind.RowHeader))
	{
	}

	internal TreeDataGridRowHeaderColumn(TreeDataGridColumnDefinition definition) : base(definition)
	{
	}

	/// <summary>Gets or sets the value of an item that is in its header, null for an empty one.</summary>
	[Category("Data"), DefaultValue(null), Description("The value of an item that is in its header, without a value for an empty one.")]
	public BindingBase? Binding
	{
		get => _binding;
		set
		{
			_binding = value;
			Definition.Accessor = TreeDataGridBinding.Read(value);
		}
	}
}

/// <summary>The columns of a <see cref="TreeDataGrid"/>.</summary>
public sealed class TreeDataGridColumnCollection : ObservableCollection<TreeDataGridColumn>
{
	readonly TreeDataGrid _grid;

	internal TreeDataGridColumnCollection(TreeDataGrid grid) => _grid = grid;

	/// <summary>The first column with an <see cref="Element.AutomationId"/>, a name or a header.</summary>
	public TreeDataGridColumn? this[string name] => this.FirstOrDefault(c => c.AutomationId == name || c.StyleId == name) ?? this.FirstOrDefault(c => c.Header as string == name);

	/// <summary>Adds a column of texts.</summary>
	public TreeDataGridTextColumn AddText(object? header, string path, TreeDataGridLength width = default)
	{
		TreeDataGridTextColumn column = new(header, path) { Width = width };
		Add(column);
		return column;
	}

	/// <summary>Adds a column of check boxes.</summary>
	public TreeDataGridCheckBoxColumn AddCheckBox(object? header, string path, TreeDataGridLength width = default)
	{
		TreeDataGridCheckBoxColumn column = new(header, path) { Width = width };
		Add(column);
		return column;
	}

	/// <summary>Adds a column with a template.</summary>
	public TreeDataGridTemplateColumn AddTemplate(object? header, DataTemplate cellTemplate, TreeDataGridLength width = default)
	{
		TreeDataGridTemplateColumn column = new() { Header = header, CellTemplate = cellTemplate, Width = width };
		Add(column);
		return column;
	}

	/// <inheritdoc/>
	protected override void InsertItem(int index, TreeDataGridColumn item)
	{
		ArgumentNullException.ThrowIfNull(item);
		if (item.Grid is not null)
			throw new InvalidOperationException("The column is in a grid already.");
		_grid.OnColumnCame(item);
		base.InsertItem(index, item);
		_grid.OnColumnsChanged();
	}

	/// <inheritdoc/>
	protected override void SetItem(int index, TreeDataGridColumn item)
	{
		ArgumentNullException.ThrowIfNull(item);
		if (item.Grid is not null && item != this[index])
			throw new InvalidOperationException("The column is in a grid already.");
		_grid.OnColumnLeft(this[index]);
		_grid.OnColumnCame(item);
		base.SetItem(index, item);
		_grid.OnColumnsChanged();
	}

	/// <inheritdoc/>
	protected override void RemoveItem(int index)
	{
		var column = this[index];
		base.RemoveItem(index);
		_grid.OnColumnLeft(column);
		_grid.OnColumnsChanged();
	}

	/// <inheritdoc/>
	protected override void ClearItems()
	{
		var columns = this.ToList();
		base.ClearItems();
		columns.ForEach(_grid.OnColumnLeft);
		_grid.OnColumnsChanged();
	}

	/// <inheritdoc/>
	protected override void MoveItem(int oldIndex, int newIndex)
	{
		base.MoveItem(oldIndex, newIndex);
		_grid.OnColumnsChanged();
	}
}
