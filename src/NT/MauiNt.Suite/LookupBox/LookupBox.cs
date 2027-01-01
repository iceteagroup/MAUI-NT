// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;

namespace MauiNt.Suite;

/// <summary>
/// A field that takes one or several items of a list: the list drops down with columns or as a tree, and what the user writes
/// searches in it. It keeps a value whose item isn't in the list (yet), and stays fast with hundreds of thousands of items.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="ItemsSource"/> has the items, <see cref="DisplayMemberPath"/> says what the field shows of one, and
/// <see cref="ValueMemberPath"/> what <see cref="SelectedValue"/> is. With <see cref="SearchProvider"/> the items come from a
/// server while the user writes.
/// </para>
/// <para>
/// Keys: Down, F4 or Alt+Down open the list, the arrows move in it, Enter takes an item, Tab takes the one that was searched for
/// and goes on, Escape leaves all as it was. With several items Enter checks and the list stays open; Left goes to the tokens,
/// Delete and Backspace take one away.
/// </para>
/// <para>
/// Palette names: <c>LookupBox.Token</c>, <c>Accent</c>, <c>Popup</c>, and those of the <see cref="TreeDataGrid"/> for its list.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// &lt;LookupBox ItemsSource="{Binding People}" DisplayMemberPath="Name" ValueMemberPath="Id" SelectedValue="{Binding ManagerId}"&gt;
///   &lt;TreeDataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*"/&gt;
///   &lt;TreeDataGridTextColumn Header="City" Binding="{Binding City}" Width="110"/&gt;
/// &lt;/LookupBox&gt;
/// </code>
/// </example>
[Category("Suite")]
[ToolboxItem(true)]
[DefaultProperty(nameof(ItemsSource))]
[DefaultEvent(nameof(SelectionChanged))]
[ContentProperty(nameof(Columns))]
[Description("A field that takes one or several items of a list with columns or of a tree, which is searched while the user writes.")]
[ElementHandler<LookupBoxHandler>]
public partial class LookupBox : View, IAutomationActions, IAutomationData
{
	/// <summary>A selected item, or a value whose item wasn't found yet.</summary>
	sealed class Entry
	{
		internal object? Item;
		internal object? Value;
		internal bool IsFromValue;
		internal ItemWatch? Watch;
	}

	static BindableProperty Prop<T>(string name, T defaultValue, Action<LookupBox>? changed = null, BindingMode mode = BindingMode.OneWay)
		=> BindableProperty.Create(name, typeof(T), typeof(LookupBox), defaultValue, mode, propertyChanged: changed is null ? null : (b, _, _) => changed((LookupBox)b));

	/// <summary>Identifies the <see cref="ItemsSource"/> property.</summary>
	public static readonly BindableProperty ItemsSourceProperty = Prop<object?>(nameof(ItemsSource), null, static b => b.OnItemsSourceChanged());

	/// <summary>Identifies the <see cref="DisplayMemberPath"/> property.</summary>
	public static readonly BindableProperty DisplayMemberPathProperty = Prop<string?>(nameof(DisplayMemberPath), null, static b => b.OnDisplayPathChanged());

	/// <summary>Identifies the <see cref="DisplaySelector"/> property.</summary>
	public static readonly BindableProperty DisplaySelectorProperty = Prop<Func<object, string?>?>(nameof(DisplaySelector), null, static b => b.OnTextsChanged());

	/// <summary>Identifies the <see cref="ValueMemberPath"/> property.</summary>
	public static readonly BindableProperty ValueMemberPathProperty = Prop<string?>(nameof(ValueMemberPath), null, static b => b.OnValuePathChanged());

	/// <summary>Identifies the <see cref="ChildrenMemberPath"/> property.</summary>
	public static readonly BindableProperty ChildrenMemberPathProperty = Prop<string?>(nameof(ChildrenMemberPath), null, static b => b.OnChildrenPathChanged());

	/// <summary>Identifies the <see cref="ColumnHeadersVisible"/> property.</summary>
	public static readonly BindableProperty ColumnHeadersVisibleProperty = Prop<bool>(nameof(ColumnHeadersVisible), true);

	/// <summary>Identifies the <see cref="Filter"/> property.</summary>
	public static readonly BindableProperty FilterProperty = Prop<Func<object, bool>?>(nameof(Filter), null, static b => b.ApplySearch());

	/// <summary>Identifies the <see cref="IsEnabledSelector"/> property.</summary>
	public static readonly BindableProperty IsEnabledSelectorProperty = Prop<Func<object, bool>?>(nameof(IsEnabledSelector), null, static b => b.RefreshList());

	/// <summary>Identifies the <see cref="SelectionMode"/> property.</summary>
	public static readonly BindableProperty SelectionModeProperty = Prop<LookupSelectionMode>(nameof(SelectionMode), LookupSelectionMode.Single, static b => b.OnSelectionModeChanged());

	/// <summary>Identifies the <see cref="MaxSelectionCount"/> property.</summary>
	public static readonly BindableProperty MaxSelectionCountProperty = Prop<int>(nameof(MaxSelectionCount), 0);

	/// <summary>Identifies the <see cref="SelectedItem"/> property.</summary>
	public static readonly BindableProperty SelectedItemProperty = BindableProperty.Create(nameof(SelectedItem), typeof(object), typeof(LookupBox), null, BindingMode.TwoWay,
		propertyChanged: static (b, _, value) => ((LookupBox)b).OnSelectedItemSet(value));

	/// <summary>Identifies the <see cref="SelectedValue"/> property.</summary>
	public static readonly BindableProperty SelectedValueProperty = BindableProperty.Create(nameof(SelectedValue), typeof(object), typeof(LookupBox), null, BindingMode.TwoWay,
		propertyChanged: static (b, _, value) => ((LookupBox)b).OnSelectedValueSet(value));

	/// <summary>Identifies the <see cref="SelectedItems"/> property.</summary>
	public static readonly BindableProperty SelectedItemsProperty = BindableProperty.Create(nameof(SelectedItems), typeof(IList), typeof(LookupBox), null, BindingMode.TwoWay,
		propertyChanged: static (b, old, value) => ((LookupBox)b).OnListSet(SelectedItemsProperty!, (IList?)old, (IList?)value));

	/// <summary>Identifies the <see cref="SelectedValues"/> property.</summary>
	public static readonly BindableProperty SelectedValuesProperty = BindableProperty.Create(nameof(SelectedValues), typeof(IList), typeof(LookupBox), null, BindingMode.TwoWay,
		propertyChanged: static (b, old, value) => ((LookupBox)b).OnListSet(SelectedValuesProperty!, (IList?)old, (IList?)value));

	/// <summary>Identifies the <see cref="IsDropDownOpen"/> property.</summary>
	public static readonly BindableProperty IsDropDownOpenProperty = Prop<bool>(nameof(IsDropDownOpen), false, static b => b.OnIsDropDownOpenChanged(), BindingMode.TwoWay);

	/// <summary>Identifies the <see cref="SearchMode"/> property.</summary>
	public static readonly BindableProperty SearchModeProperty = Prop<LookupSearchMode>(nameof(SearchMode), LookupSearchMode.Words, static b => b.OnWritableChanged());

	/// <summary>Identifies the <see cref="SearchProvider"/> property.</summary>
	public static readonly BindableProperty SearchProviderProperty = Prop<Func<string, CancellationToken, Task<IEnumerable>>?>(nameof(SearchProvider), null, static b => b.OnProviderChanged());

	/// <summary>Identifies the <see cref="SearchDelay"/> property.</summary>
	public static readonly BindableProperty SearchDelayProperty = Prop<int>(nameof(SearchDelay), 250);

	/// <summary>Identifies the <see cref="AllowNewItems"/> property.</summary>
	public static readonly BindableProperty AllowNewItemsProperty = Prop<bool>(nameof(AllowNewItems), false);

	/// <summary>Identifies the <see cref="AllowClear"/> property.</summary>
	public static readonly BindableProperty AllowClearProperty = Prop<bool>(nameof(AllowClear), true, static b => b.InvalidateField());

	/// <summary>Identifies the <see cref="Separators"/> property.</summary>
	public static readonly BindableProperty SeparatorsProperty = Prop<string?>(nameof(Separators), ";");

	/// <summary>Identifies the <see cref="IsReadOnly"/> property.</summary>
	public static readonly BindableProperty IsReadOnlyProperty = Prop<bool>(nameof(IsReadOnly), false, static b => b.OnIsReadOnlyChanged());

	/// <summary>Identifies the <see cref="SelectionDisplay"/> property.</summary>
	public static readonly BindableProperty SelectionDisplayProperty = Prop<LookupSelectionDisplay>(nameof(SelectionDisplay), LookupSelectionDisplay.Tokens, static b => b.InvalidateField());

	/// <summary>Identifies the <see cref="MaxTokenLines"/> property.</summary>
	public static readonly BindableProperty MaxTokenLinesProperty = Prop<int>(nameof(MaxTokenLines), 1, static b => b.InvalidateField());

	/// <summary>Identifies the <see cref="PlaceholderText"/> property.</summary>
	public static readonly BindableProperty PlaceholderTextProperty = Prop<string?>(nameof(PlaceholderText), null, static b => b.InvalidateField());

	/// <summary>Identifies the <see cref="ShowClearButton"/> property.</summary>
	public static readonly BindableProperty ShowClearButtonProperty = Prop<bool>(nameof(ShowClearButton), false, static b => b.InvalidateField());

	/// <summary>Identifies the <see cref="MaxDropDownItems"/> property.</summary>
	public static readonly BindableProperty MaxDropDownItemsProperty = Prop<int>(nameof(MaxDropDownItems), 10);

	/// <summary>Identifies the <see cref="DropDownWidth"/> property.</summary>
	public static readonly BindableProperty DropDownWidthProperty = Prop<double>(nameof(DropDownWidth), 0.0);

	/// <summary>Identifies the <see cref="DropDownResizable"/> property.</summary>
	public static readonly BindableProperty DropDownResizableProperty = Prop<bool>(nameof(DropDownResizable), false);

	/// <summary>Identifies the <see cref="FontFamily"/> property.</summary>
	public static readonly BindableProperty FontFamilyProperty = Prop<string?>(nameof(FontFamily), null, static b => b.OnFontChanged());

	/// <summary>Identifies the <see cref="FontSize"/> property.</summary>
	public static readonly BindableProperty FontSizeProperty = Prop<double>(nameof(FontSize), -1.0, static b => b.OnFontChanged());

	/// <summary>Identifies the <see cref="TextColor"/> property.</summary>
	public static readonly BindableProperty TextColorProperty = Prop<Color?>(nameof(TextColor), null, static b => b.OnFontChanged());

	static readonly BindablePropertyKey s_textKey = BindableProperty.CreateReadOnly(nameof(Text), typeof(string), typeof(LookupBox), "");

	/// <summary>Identifies the <see cref="Text"/> property.</summary>
	public static readonly BindableProperty TextProperty = s_textKey.BindableProperty;

	static readonly object s_noValue = new();

	readonly HashSet<object> _keys = [];
	readonly LookupGrid _grid;
	List<Entry> _entries = [];
	TreeDataGridAccessor? _display;
	TreeDataGridAccessor? _value;
	BindableProperty? _given;
	ListWatch? _itemsWatch;
	ListWatch? _valuesWatch;
	bool _syncing;
	bool _lost;
	bool _renewed;
	bool _posted;

	/// <summary>Creates an empty field.</summary>
	public LookupBox()
	{
		_grid = new LookupGrid(this);
		// Resources and the direction of the text are the field's.
		AddLogicalChild(_grid);
		_grid.ActualSource.Columns.Add(new TreeDataGridColumnDefinition(TreeDataGridColumnKind.Text)
		{
			Accessor = TreeDataGridAccessor.FromDelegate<object, string>(TextOf),
			Width = TreeDataGridLength.Star(),
		});
		_grid.ActualSource.RowsChanged += OnRowsChanged;
		_grid.ActualSource.RowChanged += OnRowChanged;
	}

	// ── The items ─

	/// <summary>The items to choose from: a list, a DataTable. Lists that tell of their changes are followed.</summary>
	[Category("Data"), Description("The items to choose from: a list, a DataTable. Lists that tell of their changes are followed.")]
	public object? ItemsSource { get => (object?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }

	/// <summary>The property of an item that the field shows, also of an object in the item: <c>Customer.Name</c>. Empty for the first column, or the item itself.</summary>
	[Category("Data"), Description("The property of an item that the field shows, also of an object in the item: Customer.Name. Empty for the first column, or the item itself.")]
	public string? DisplayMemberPath { get => (string?)GetValue(DisplayMemberPathProperty); set => SetValue(DisplayMemberPathProperty, value); }

	/// <summary>Makes the text of an item, null for <see cref="DisplayMemberPath"/>.</summary>
	[Browsable(false)]
	public Func<object, string?>? DisplaySelector { get => (Func<object, string?>?)GetValue(DisplaySelectorProperty); set => SetValue(DisplaySelectorProperty, value); }

	/// <summary>The property of an item that <see cref="SelectedValue"/> has. Empty for the item itself.</summary>
	[Category("Data"), Description("The property of an item that SelectedValue has. Empty for the item itself.")]
	public string? ValueMemberPath { get => (string?)GetValue(ValueMemberPathProperty); set => SetValue(ValueMemberPathProperty, value); }

	/// <summary>The property of an item that has its children, empty for a list without a hierarchy.</summary>
	[Category("Data"), Description("The property of an item that has its children, empty for a list without a hierarchy.")]
	public string? ChildrenMemberPath { get => (string?)GetValue(ChildrenMemberPathProperty); set => SetValue(ChildrenMemberPathProperty, value); }

	/// <summary>The columns of the list. Without any it has one, with the texts that the field shows.</summary>
	[Category("Data"), Description("The columns of the list. Without any it has one, with the texts that the field shows.")]
	public TreeDataGridColumnCollection Columns => _grid.Columns;

	/// <summary>Whether the headers of <see cref="Columns"/> show.</summary>
	[Category("Appearance"), Description("Whether the headers of the columns show.")]
	public bool ColumnHeadersVisible { get => (bool)GetValue(ColumnHeadersVisibleProperty); set => SetValue(ColumnHeadersVisibleProperty, value); }

	/// <summary>Which items the list has, null for all: those that go with what other fields say.</summary>
	[Browsable(false)]
	public Func<object, bool>? Filter { get => (Func<object, bool>?)GetValue(FilterProperty); set => SetValue(FilterProperty, value); }

	/// <summary>Says for each item whether the user can take it, null for all.</summary>
	[Browsable(false)]
	public Func<object, bool>? IsEnabledSelector { get => (Func<object, bool>?)GetValue(IsEnabledSelectorProperty); set => SetValue(IsEnabledSelectorProperty, value); }

	/// <summary>The text of an item.</summary>
	public string GetItemText(object item)
	{
		ArgumentNullException.ThrowIfNull(item);
		return TextOf(item);
	}

	string TextOf(object item)
	{
		if (DisplaySelector is { } selector)
			return selector(item) ?? "";
		if (_display is null)
		{
			foreach (var column in Columns)
			{
				if (column is TreeDataGridTextColumn && column.Definition.Accessor is not null)
					return column.Definition.GetItemText(item);
			}
		}
		return Convert.ToString(_display is null ? item : _display.GetValue(item), CultureInfo.CurrentCulture) ?? "";
	}

	object? ValueOf(object item) => _value is null ? item : _value.GetValue(item);

	/// <summary>What two values are compared by: a number of a table is the same as that of a list, whatever its type.</summary>
	static object KeyOf(object? value) => value switch
	{
		null or DBNull => s_noValue,
		byte or sbyte or short or ushort or int or uint or long or ulong => Convert.ToDecimal(value, CultureInfo.InvariantCulture),
		_ => value,
	};

	object KeyOfItem(object item) => _value is null ? item : KeyOf(_value.GetValue(item));

	/// <summary>All items, also those below others.</summary>
	IEnumerable<object> AllItems()
	{
		if (_grid.ActualSource.Items is not { } top)
			yield break;
		Stack<IEnumerator> open = new();
		open.Push(top.GetEnumerator());
		while (open.TryPeek(out var level))
		{
			if (!level.MoveNext())
			{
				open.Pop();
				(level as IDisposable)?.Dispose();
				continue;
			}
			if (level.Current is not { } item)
				continue;
			yield return item;
			if (_grid.ActualSource.ChildrenSelector?.Invoke(item) is { } children)
				open.Push(children.GetEnumerator());
		}
	}

	void OnItemsSourceChanged()
	{
		_renewed = true;
		if (SearchProvider is null)
			SetItems(ItemsSource);
		Refind();
	}

	void OnProviderChanged()
	{
		StopProvider();
		_failure = null;
		if (SearchProvider is null)
		{
			SetItems(ItemsSource);
			_renewed = true;
			Refind();
		}
		ApplySearch();
	}

	void SetItems(object? items) => _grid.ActualSource.Items = items switch
	{
		null => null,
		IEnumerable list => list,
		IListSource list => list.GetList(),
		_ => throw new ArgumentException("Items are a list or a table."),
	};

	void OnDisplayPathChanged()
	{
		_display = string.IsNullOrEmpty(DisplayMemberPath) ? null : TreeDataGridAccessor.FromPath(DisplayMemberPath);
		OnTextsChanged();
	}

	void OnChildrenPathChanged()
	{
		_grid.ChildrenMemberPath = ChildrenMemberPath;
		_renewed = true;
		Refind();
	}

	void OnValuePathChanged()
	{
		_value = string.IsNullOrEmpty(ValueMemberPath) ? null : TreeDataGridAccessor.FromPath(ValueMemberPath);
		foreach (var entry in _entries)
		{
			if (entry.IsFromValue)
				// It was given before the property was known.
				entry.Item = _value is null ? entry.Value : null;
			else
				entry.Value = ValueOf(entry.Item!);
		}
		NoteKeys();
		_byText = null;
		if (_entries.Count > 0)
		{
			_renewed = true;
			Publish();
		}
		Refind();
	}

	// ── The selection ─

	/// <summary>Whether the field takes one item or several.</summary>
	[Category("Behavior"), Description("Whether the field takes one item or several.")]
	public LookupSelectionMode SelectionMode { get => (LookupSelectionMode)GetValue(SelectionModeProperty); set => SetValue(SelectionModeProperty, value); }

	/// <summary>The most items that the user can take, 0 for any number.</summary>
	[Category("Behavior"), Description("The most items that the user can take, 0 for any number.")]
	public int MaxSelectionCount { get => (int)GetValue(MaxSelectionCountProperty); set => SetValue(MaxSelectionCountProperty, value); }

	/// <summary>
	///  The item, the first of several, null for none. It is null too while the list doesn't have the item of
	///  <see cref="SelectedValue"/>. An item that isn't in the list can be set.
	/// </summary>
	[Browsable(false)]
	public object? SelectedItem
	{
		get
		{
			FindItems();
			return GetValue(SelectedItemProperty);
		}
		set => SetValue(SelectedItemProperty, value);
	}

	/// <summary>
	///  The <see cref="ValueMemberPath"/> of the item, null for none. A value stays when the list doesn't have its item: it can be
	///  set before the list, and a record isn't changed by a list that is too short.
	/// </summary>
	[Browsable(false)]
	public object? SelectedValue { get => (object?)GetValue(SelectedValueProperty); set => SetValue(SelectedValueProperty, value); }

	/// <summary>
	///  The items, in the order in which they were taken. A list of the application that can change is kept the same as the
	///  selection, both ways; without one it is a new list after each change (which a binding gets with <c>Mode=TwoWay</c>).
	/// </summary>
	[Browsable(false)]
	public IList SelectedItems
	{
		get
		{
			FindItems();
			return (IList?)GetValue(SelectedItemsProperty) ?? Array.Empty<object>();
		}
		set => SetValue(SelectedItemsProperty, value);
	}

	/// <summary>The <see cref="ValueMemberPath"/> of all items, in the order in which they were taken, with lists as in <see cref="SelectedItems"/>.</summary>
	[Browsable(false)]
	public IList SelectedValues { get => (IList?)GetValue(SelectedValuesProperty) ?? Array.Empty<object>(); set => SetValue(SelectedValuesProperty, value); }

	/// <summary>Whether an item is selected.</summary>
	public bool IsSelected(object item) => item is not null && _keys.Contains(KeyOfItem(item));

	/// <summary>Selects nothing.</summary>
	public void ClearSelection() => Change([], byUser: false);

	Entry EntryOf(object item) => new() { Item = item, Value = ValueOf(item) };

	Entry EntryOfValue(object value) => new() { Value = value, IsFromValue = true, Item = _value is null ? value : null };

	object KeyOf(Entry entry) => _value is null ? entry.Item ?? s_noValue : KeyOf(entry.Value);

	void NoteKeys()
	{
		_keys.Clear();
		foreach (var entry in _entries)
			_keys.Add(KeyOf(entry));
	}

	void OnSelectedItemSet(object? value)
	{
		if (!_syncing)
			Change(value is null or DBNull ? [] : [EntryOf(value)], byUser: false);
	}

	void OnSelectedValueSet(object? value)
	{
		if (!_syncing)
			Change(value is null or DBNull ? [] : [EntryOfValue(value)], byUser: false);
	}

	void OnSelectionModeChanged()
	{
		CloseList(settle: false);
		StopSearch();
		Write("");
		_currentToken = -1;
		_grid.OnColumnsChanged();
		if (SelectionMode == LookupSelectionMode.Single && _entries.Count > 1)
			Change([_entries[0]], byUser: false);
		else if (SelectionMode == LookupSelectionMode.Multiple && _given is { } given)
			// The list came before the mode.
			TakeList(given);
		ShowSelection();
	}

	void OnListSet(BindableProperty property, IList? old, IList? value)
	{
		ref var watch = ref property == SelectedValuesProperty ? ref _valuesWatch : ref _itemsWatch;
		watch?.End();
		watch = value is INotifyCollectionChanged list ? new ListWatch(list, this, property) : null;
		if (_syncing)
			return;
		if (old is null && value is { Count: 0 } && _entries.Count > 0)
		{
			// A new list, bound together with a selected item or value: it gets the selection, it doesn't clear it.
			Publish();
			return;
		}
		TakeList(property);
	}

	/// <summary>Hears a list of the application without holding the field.</summary>
	sealed class ListWatch
	{
		readonly INotifyCollectionChanged _list;
		readonly WeakReference<LookupBox> _box;
		readonly BindableProperty _property;

		internal ListWatch(INotifyCollectionChanged list, LookupBox box, BindableProperty property)
		{
			(_list, _box, _property) = (list, new(box), property);
			list.CollectionChanged += OnChanged;
		}

		internal void End() => _list.CollectionChanged -= OnChanged;

		void OnChanged(object? sender, NotifyCollectionChangedEventArgs e)
		{
			if (!_box.TryGetTarget(out var box))
				End();
			else if (box.Dispatcher.IsDispatchRequired)
				box.Dispatcher.Dispatch(() => box.TakeList(_property));
			else if (!box._syncing)
				box.TakeList(_property);
		}
	}

	/// <summary>Hears a selected item without holding the field.</summary>
	sealed class ItemWatch
	{
		readonly INotifyPropertyChanged _item;
		readonly WeakReference<LookupBox> _box;

		internal ItemWatch(INotifyPropertyChanged item, LookupBox box)
		{
			(_item, _box) = (item, new(box));
			item.PropertyChanged += OnChanged;
		}

		internal void End() => _item.PropertyChanged -= OnChanged;

		void OnChanged(object? sender, PropertyChangedEventArgs e)
		{
			if (!_box.TryGetTarget(out var box))
				End();
			else if (box.Dispatcher.IsDispatchRequired)
				box.Dispatcher.Dispatch(box.ShowSelection);
			else
				box.ShowSelection();
		}
	}

	/// <summary>What is in a list of the application is selected.</summary>
	void TakeList(BindableProperty property)
	{
		List<Entry> entries = [];
		foreach (var value in (IList?)GetValue(property) ?? Array.Empty<object>())
		{
			if (value is not (null or DBNull))
				entries.Add(property == SelectedValuesProperty ? EntryOfValue(value) : EntryOf(value));
		}
		Change(entries, byUser: false, property);
	}

	/// <param name="entries">What is selected now.</param>
	/// <param name="byUser">Whether the user did it.</param>
	/// <param name="from">The list of the application that it comes from.</param>
	void Change(List<Entry> entries, bool byUser, BindableProperty? from = null)
	{
		_given = null;
		if (SelectionMode == LookupSelectionMode.Single && entries.Count > 1)
		{
			// Perhaps the mode comes later: nothing is taken out of the list of the application.
			_given = from;
			entries.RemoveRange(1, entries.Count - 1);
		}
		// Each one once.
		HashSet<object> seen = [];
		entries.RemoveAll(e => !seen.Add(KeyOf(e)));
		var same = entries.Count == _entries.Count && !entries.Where((e, i) => !Equals(KeyOf(e), KeyOf(_entries[i]))).Any();
		if (!(same && entries.Zip(_entries).All(p => p.First.Item is null || ReferenceEquals(p.First.Item, p.Second.Item))))
		{
			HashSet<Entry> kept = [.. entries];
			foreach (var entry in _entries)
			{
				if (!kept.Contains(entry))
					Unwatch(entry);
			}
			_entries = entries;
			_currentToken = -1;
			NoteKeys();
			_lost = _entries.Exists(e => e.Item is null);
		}
		StopSearch(keepText: byUser && !same && SelectionMode == LookupSelectionMode.Multiple);
		FindItems();
		var now = _entries;
		Publish();
		ShowSelection();
		if (same || now != _entries)
			// Another object for the same value, or the application has changed it again.
			return;
		OnSelectionChanged(EventArgs.Empty);
		if (byUser)
			OnSelectionChangeCommitted(EventArgs.Empty);
	}

	/// <summary>Sets a property and keeps its binding.</summary>
	void Set(BindableProperty property, object? value) => ((IElementController)this).SetValueFromRenderer(property, value);

	/// <summary>The properties say what is selected.</summary>
	void Publish()
	{
		if (_syncing)
			return;
		object? item = _entries.Count == 0 ? null : _entries[0].Item, value = _entries.Count == 0 ? null : _entries[0].Value;
		_syncing = true;
		try
		{
			Set(SelectedValueProperty, value);
			Set(SelectedItemProperty, item);
			PublishList(SelectedItemsProperty, _entries.Where(e => e.Item is not null).Select(e => e.Item!), static i => i);
			PublishList(SelectedValuesProperty, _entries.Where(e => e.Value is not null).Select(e => e.Value!), KeyOf);
		}
		finally
		{
			_syncing = false;
		}
		// A view model can answer with something else.
		if (GetValue(SelectedValueProperty) is var other && !Equals(KeyOf(other), KeyOf(value)))
			Change(other is null or DBNull ? [] : [EntryOfValue(other)], byUser: false);
		else if (GetValue(SelectedItemProperty) is var another && !Equals(another is DBNull ? null : another, item))
			Change(another is null or DBNull ? [] : [EntryOf(another)], byUser: false);
	}

	void PublishList(BindableProperty property, IEnumerable<object> selected, Func<object, object> keyOf)
	{
		if (_given == property)
			return;
		List<object> now = [.. selected];
		var list = (IList?)GetValue(property);
		if (list is { IsReadOnly: false, IsFixedSize: false })
		{
			HashSet<object> missing = [.. now.Select(keyOf)];
			for (var i = list.Count - 1; i >= 0; i--)
			{
				if (list[i] is not { } had || !missing.Remove(keyOf(had)))
					list.RemoveAt(i);
			}
			foreach (var one in now)
			{
				if (missing.Contains(keyOf(one)))
					list.Add(one);
			}
			return;
		}
		if (list is null ? now.Count == 0 : list.Count == now.Count && list.Cast<object?>().SequenceEqual(now))
			return;
		// An array of their type goes into a property of a view model that wants one.
		var type = now.Count > 0 ? now[0].GetType() : list?.GetType().GetElementType();
		var array = Array.CreateInstance(type is null || now.Exists(o => o.GetType() != type) ? typeof(object) : type, now.Count);
		((ICollection)now).CopyTo(array, 0);
		Set(property, array);
	}

	static void Unwatch(Entry entry)
	{
		entry.Watch?.End();
		entry.Watch = null;
	}

	/// <summary>The list has other items: those of the values are looked for again, once, when they are needed.</summary>
	void Refind()
	{
		_lost |= _renewed || _entries.Exists(e => e.Item is null);
		if (!_lost || _entries.Count == 0)
		{
			_lost = _renewed = false;
			return;
		}
		if (_posted)
			return;
		_posted = true;
		Dispatcher.Dispatch(() =>
		{
			_posted = false;
			ShowSelection();
		});
	}

	void FindItems()
	{
		if (!_lost)
			return;
		_lost = false;
		var all = _renewed;
		_renewed = false;
		if (_value is null || _entries.Count == 0)
			return;
		Dictionary<object, Entry> wanted = [];
		foreach (var entry in _entries)
		{
			if (all || entry.Item is null)
				wanted.TryAdd(KeyOf(entry), entry);
		}
		var found = false;
		foreach (var item in AllItems())
		{
			if (wanted.Count == 0)
				break;
			if (wanted.Remove(KeyOfItem(item), out var entry) && !ReferenceEquals(entry.Item, item))
			{
				Unwatch(entry);
				entry.Item = item;
				found = true;
			}
		}
		if (found)
			Publish();
	}

	void OnRowsChanged(object? sender, EventArgs e)
	{
		if (_applying)
			return;
		ForgetTexts();
		if (_entries.Exists(static entry => entry.Item is null))
			Refind();
		_dropDown?.Refresh();
	}

	void OnRowChanged(object? sender, TreeDataGridRowEventArgs e)
	{
		_texts?.Remove(e.Item);
		_byText = null;
	}

	void OnTextsChanged()
	{
		ForgetTexts();
		_grid.OnColumnsChanged();
		ShowSelection();
	}

	string TextOf(Entry entry)
		=> entry.Item is { } item ? TextOf(item)
			// Before there is a list nobody can say what the value means.
			: _grid.ActualSource.Rows.Count > 0 || SearchProvider is not null ? Convert.ToString(entry.Value, CultureInfo.CurrentCulture) ?? "" : "";

	// (nobody reads more than these)
	const int ShownTexts = 1000;

	/// <summary>The field shows what is selected.</summary>
	void ShowSelection()
	{
		FindItems();
		if (SelectionMode == LookupSelectionMode.Single && !_searching)
			Write(_entries.Count == 0 ? "" : TextOf(_entries[0]));
		// (many can be selected with one click: only those are followed that the field can show)
		for (var i = 0; i < _entries.Count && i < 100; i++)
		{
			if (_entries[i] is { Watch: null, Item: INotifyPropertyChanged item } entry)
				entry.Watch = new ItemWatch(item, this);
		}
		InvalidateField();
		_grid.Redraw();
		_dropDown?.Refresh();
		var text = _entries.Count switch
		{
			0 => "",
			1 => TextOf(_entries[0]),
			_ => string.Join(", ", _entries.Take(ShownTexts).Select(TextOf)) + (_entries.Count > ShownTexts ? ", ..." : ""),
		};
		if (text != (string)GetValue(TextProperty))
			SetValue(s_textKey, text);
	}

	/// <summary>
	/// The text of what is selected, with commas between several (the first 1,000). Setting it selects the item with this text;
	/// without one nothing changes.
	/// </summary>
	[Browsable(false)]
	public string Text
	{
		get
		{
			if (_lost)
				ShowSelection();
			return (string)GetValue(TextProperty);
		}
		set
		{
			if (string.IsNullOrEmpty(value))
				ClearSelection();
			else if (FindByText(value) is { } item)
				Change([EntryOf(item)], byUser: false);
		}
	}

	// ── Behavior and look ─

	/// <summary>Which items are found for what the user writes.</summary>
	[Category("Behavior"), Description("Which items are found for what the user writes.")]
	public LookupSearchMode SearchMode { get => (LookupSearchMode)GetValue(SearchModeProperty); set => SetValue(SearchModeProperty, value); }

	/// <summary>
	///  Finds the items for what the user writes, on a server or in a database, in place of <see cref="ItemsSource"/>. It is asked
	///  with an empty text when the list opens. The token is cancelled when the user goes on writing.
	/// </summary>
	[Browsable(false)]
	public Func<string, CancellationToken, Task<IEnumerable>>? SearchProvider { get => (Func<string, CancellationToken, Task<IEnumerable>>?)GetValue(SearchProviderProperty); set => SetValue(SearchProviderProperty, value); }

	/// <summary>How long the user stops writing before <see cref="SearchProvider"/> is asked, in milliseconds.</summary>
	[Category("Behavior"), Description("How long the user stops writing before the search provider is asked, in milliseconds.")]
	public int SearchDelay { get => (int)GetValue(SearchDelayProperty); set => SetValue(SearchDelayProperty, value); }

	/// <summary>Whether the user can write what isn't in the list: <see cref="NewItemRequested"/> makes the item for it.</summary>
	[Category("Behavior"), Description("Whether the user can write what isn't in the list: NewItemRequested makes the item for it.")]
	public bool AllowNewItems { get => (bool)GetValue(AllowNewItemsProperty); set => SetValue(AllowNewItemsProperty, value); }

	/// <summary>Whether the user can select nothing.</summary>
	[Category("Behavior"), Description("Whether the user can select nothing.")]
	public bool AllowClear { get => (bool)GetValue(AllowClearProperty); set => SetValue(AllowClearProperty, value); }

	/// <summary>Characters that end an item while several are written or pasted. The end of a line and a tab always do.</summary>
	[Category("Behavior"), Description("Characters that end an item while several are written or pasted. The end of a line and a tab always do.")]
	public string? Separators { get => (string?)GetValue(SeparatorsProperty); set => SetValue(SeparatorsProperty, value); }

	/// <summary>Whether the user can't change what is selected.</summary>
	[Category("Behavior"), Description("Whether the user can't change what is selected.")]
	public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

	/// <summary>How several items are shown.</summary>
	[Category("Appearance"), Description("How several items are shown.")]
	public LookupSelectionDisplay SelectionDisplay { get => (LookupSelectionDisplay)GetValue(SelectionDisplayProperty); set => SetValue(SelectionDisplayProperty, value); }

	/// <summary>How many lines of tokens there can be. The field gets as high as it needs; what has no place is counted at the end.</summary>
	[Category("Appearance"), Description("How many lines of tokens there can be. The field gets as high as it needs.")]
	public int MaxTokenLines { get => (int)GetValue(MaxTokenLinesProperty); set => SetValue(MaxTokenLinesProperty, value); }

	/// <summary>What the field shows when nothing is selected.</summary>
	[Category("Appearance"), Description("What the field shows when nothing is selected.")]
	public string? PlaceholderText { get => (string?)GetValue(PlaceholderTextProperty); set => SetValue(PlaceholderTextProperty, value); }

	/// <summary>Whether there is a button that selects nothing.</summary>
	[Category("Appearance"), Description("Whether there is a button that selects nothing.")]
	public bool ShowClearButton { get => (bool)GetValue(ShowClearButtonProperty); set => SetValue(ShowClearButtonProperty, value); }

	/// <summary>How many rows the list shows without scrolling.</summary>
	[Category("Behavior"), Description("How many rows the list shows without scrolling.")]
	public int MaxDropDownItems { get => (int)GetValue(MaxDropDownItemsProperty); set => SetValue(MaxDropDownItemsProperty, value); }

	/// <summary>The width of the list, 0 for what its columns need. It is never narrower than the field.</summary>
	[Category("Layout"), Description("The width of the list, 0 for what its columns need. It is never narrower than the field.")]
	public double DropDownWidth { get => (double)GetValue(DropDownWidthProperty); set => SetValue(DropDownWidthProperty, value); }

	/// <summary>Whether the user can give the list another size. It keeps it while the application runs.</summary>
	[Category("Behavior"), Description("Whether the user can give the list another size.")]
	public bool DropDownResizable { get => (bool)GetValue(DropDownResizableProperty); set => SetValue(DropDownResizableProperty, value); }

	/// <summary>Gets or sets the font, without a value that of the theme.</summary>
	[Category("Appearance"), Description("The font, without a value that of the theme.")]
	public string? FontFamily { get => (string?)GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }

	/// <summary>Gets or sets the size of the texts, -1 for that of the theme.</summary>
	[Category("Appearance"), Description("The size of the texts, -1 for that of the theme.")]
	public double FontSize { get => (double)GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }

	/// <summary>Gets or sets the color of the texts, without a value that of the theme.</summary>
	[Category("Appearance"), Description("The color of the texts, without a value that of the theme.")]
	public Color? TextColor { get => (Color?)GetValue(TextColorProperty); set => SetValue(TextColorProperty, value); }

	/// <summary>Whether the list is open.</summary>
	[Browsable(false)]
	public bool IsDropDownOpen { get => (bool)GetValue(IsDropDownOpenProperty); set => SetValue(IsDropDownOpenProperty, value); }

	// ── Events ─

	/// <summary>Something else is selected.</summary>
	[Category("Behavior"), Description("Something else is selected.")]
	public event EventHandler? SelectionChanged;

	/// <summary>The user selected something else. It isn't raised for what the application does.</summary>
	[Category("Behavior"), Description("The user selected something else.")]
	public event EventHandler? SelectionChangeCommitted;

	/// <summary>The list opens. The application can still give it its items.</summary>
	[Category("Behavior"), Description("The list opens. The application can still give it its items.")]
	public event EventHandler? DropDownOpened;

	/// <summary>The list has closed.</summary>
	[Category("Behavior"), Description("The list has closed.")]
	public event EventHandler? DropDownClosed;

	/// <summary>The user wrote what isn't in the list, with <see cref="AllowNewItems"/>.</summary>
	[Category("Behavior"), Description("The user wrote what isn't in the list, with AllowNewItems.")]
	public event EventHandler<LookupNewItemEventArgs>? NewItemRequested;

	/// <summary>Raises <see cref="SelectionChanged"/>.</summary>
	protected virtual void OnSelectionChanged(EventArgs e) => SelectionChanged?.Invoke(this, e);

	/// <summary>Raises <see cref="SelectionChangeCommitted"/>.</summary>
	protected virtual void OnSelectionChangeCommitted(EventArgs e) => SelectionChangeCommitted?.Invoke(this, e);

	/// <summary>Raises <see cref="DropDownOpened"/>.</summary>
	protected virtual void OnDropDownOpened(EventArgs e) => DropDownOpened?.Invoke(this, e);

	/// <summary>Raises <see cref="DropDownClosed"/>.</summary>
	protected virtual void OnDropDownClosed(EventArgs e) => DropDownClosed?.Invoke(this, e);

	/// <summary>Raises <see cref="NewItemRequested"/>.</summary>
	protected virtual void OnNewItemRequested(LookupNewItemEventArgs e) => NewItemRequested?.Invoke(this, e);
}
