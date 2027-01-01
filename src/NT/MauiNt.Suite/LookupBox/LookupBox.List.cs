// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Suite;

// The list that drops down, and the search in it.
public partial class LookupBox
{
	LookupDropDown? _dropDown;
	Dictionary<object, string>? _texts;
	Dictionary<string, object>? _byText;
	LookupSearch? _search;
	IDispatcherTimer? _delay;
	CancellationTokenSource? _asked;
	bool _searching;
	bool _applying;
	bool _selectedOnly;
	bool _open;
	bool _keepsTexts;
	bool _waiting;
	string? _failure;

	/// <summary>The list in the drop-down.</summary>
	internal LookupGrid List => _grid;

	/// <summary>The drop-down, while it is open.</summary>
	internal LookupDropDown? DropDown => _dropDown;

	/// <summary>The size that the user gave the list, null for none.</summary>
	internal Size? ListSize { get; set; }

	/// <summary>Whether the list shows only what is selected.</summary>
	internal bool ShowsSelectedOnly => _selectedOnly;

	/// <summary>What was searched for, null when nothing was.</summary>
	internal LookupSearch? CurrentSearch => _search;

	void OnIsDropDownOpenChanged()
	{
		if (IsDropDownOpen == _open)
			return;
		if (_open)
			CloseList(settle: true);
		else if (Field?.Root is not null)
			// (before that it opens when it comes into a window)
			OpenList();
	}

	internal void SetOpen(bool open)
	{
		if (IsDropDownOpen != open)
			Set(IsDropDownOpenProperty, open);
	}

	void ToggleList() => SetOpen(!_open);

	void OpenList()
	{
		if (!IsEnabled || IsReadOnly || Field is not { } field || field.Root is not { } root || !field.IsSeen || Handler?.MauiContext is not { } context)
		{
			SetOpen(false);
			return;
		}
		if (!field.IsFocused)
			root.Focus(field);
		_open = true;
		_currentToken = -1;
		OnDropDownOpened(EventArgs.Empty);
		if (!_open)
			return;
		// Items may have changed without telling.
		ForgetTexts();
		_grid.HeadersVisible = Columns.Count > 0 && ColumnHeadersVisible;
		if (SearchProvider is not null)
			AskProvider(_searching ? _written : "", wait: false);
		_dropDown = new LookupDropDown(this, field, context);
		ApplySearch();
		root.ShowOverlay(_dropDown);
		// (it has its size then: what is selected can be scrolled into view)
		root.UpdateLayout();
		ShowCurrent();
		field.Invalidate();
	}

	/// <param name="settle">Whether a text that was only searched for goes.</param>
	void CloseList(bool settle)
	{
		if (!_open)
			return;
		_open = false;
		_selectedOnly = false;
		var closed = _dropDown;
		_dropDown = null;
		closed?.Close(keepsFocus: !_leaving);
		StopProvider();
		ApplySearch();
		if (settle)
			Revert();
		// (a hundred thousand of them aren't kept for a closed list)
		ForgetTexts();
		SetOpen(false);
		Field?.Invalidate();
		OnDropDownClosed(EventArgs.Empty);
	}

	/// <summary>How many rows there can be, those that are closed too, up to a number.</summary>
	internal int CountItems(int most)
	{
		var rows = _grid.ActualSource.Rows.Count;
		return rows == 0 || rows >= most || !_grid.ActualSource.IsHierarchical ? Math.Min(rows, most) : Math.Max(rows, AllItems().Take(most).Count());
	}

	void ForgetTexts()
	{
		_texts = null;
		_byText = null;
	}

	void RefreshList()
	{
		_grid.Redraw();
		_dropDown?.Refresh();
	}

	// ── The search ─

	/// <summary>The user wrote something.</summary>
	internal void OnUserText(string text)
	{
		_written = text;
		_currentToken = -1;
		_searching = SelectionMode == LookupSelectionMode.Single || text.Length > 0;
		InvalidateField();
		if (SelectionMode == LookupSelectionMode.Multiple && TakeParts())
			return;
		if (!_open)
		{
			// It asks for the items itself.
			SetOpen(true);
			return;
		}
		if (SearchProvider is not null)
			AskProvider(text, wait: true);
		ApplySearch();
		ShowCurrent();
	}

	/// <summary>The search is over; what it hid shows again when the list opens.</summary>
	void StopSearch(bool keepText = false)
	{
		if (keepText)
		{
			// The next letter begins a new search.
			Field?.SelectAll();
			return;
		}
		var asks = _searching && _open && !_leaving && SelectionMode == LookupSelectionMode.Multiple && SearchProvider is not null && _written.Length > 0;
		_searching = false;
		if (SelectionMode == LookupSelectionMode.Multiple)
			Write("");
		if (asks)
			AskProvider("", wait: false);
		if (_search is not null)
			ApplySearch();
	}

	/// <summary>The field shows what is selected, not what was written.</summary>
	void Revert()
	{
		if (!_searching)
			return;
		StopSearch();
		ShowSelection();
	}

	void ApplySearch()
	{
		var search = _searching && _open && SearchMode != LookupSearchMode.None ? new LookupSearch(_written, SearchMode) : null;
		_search = search is { IsEmpty: false } ? search : null;
		var finds = SearchProvider is null ? _search : null;
		var filter = Filter;
		var selected = _open && _selectedOnly;
		_applying = true;
		try
		{
			_grid.ActualSource.Filter = finds is null && !selected ? filter
				: i => (filter is null || filter(i)) && (!selected || IsSelected(i)) && (finds is null || finds.Matches(FoldedOf(i)));
		}
		finally
		{
			_applying = false;
		}
		SyncEmptyText();
		_grid.Redraw();
		_dropDown?.Refresh();
	}

	void SyncEmptyText()
		=> _grid.EmptyText = _failure ?? SuiteText.Get(_waiting ? "Lookup_Searching" : _search is not null ? "Lookup_NotFound" : "Lookup_Empty");

	/// <summary>What of an item is searched: the columns with texts, or the text in the field.</summary>
	string FoldedOf(object item)
	{
		_texts ??= new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
		if (_texts.TryGetValue(item, out var folded))
			return folded;
		var text = "";
		var any = false;
		foreach (var column in _grid.VisibleColumns)
		{
			var definition = column.Definition;
			var part = !definition.IsTextSearchEnabled ? null : definition.TextSearchSelector is { } selector ? selector(item) ?? ""
				: definition.Kind == TreeDataGridColumnKind.Text ? definition.GetItemText(item) : null;
			if (part is null)
				continue;
			text = any ? text + LookupSearch.Border + part : part;
			any = true;
		}
		return _texts[item] = LookupSearch.Fold(any ? text : TextOf(item));
	}

	/// <summary>The item whose text is the one that was written.</summary>
	object? FindByText(string text)
	{
		text = LookupSearch.Fold(text.Trim());
		if (text.Length == 0)
			return null;
		if (_byText is null || !(_open || _keepsTexts))
		{
			// Texts first: a value that is the text of another item is that item.
			_byText = [];
			List<(string, object)> values = [];
			foreach (var item in AllItems())
			{
				_byText.TryAdd(LookupSearch.Fold(TextOf(item)).Trim(), item);
				if (_value?.GetValue(item) is { } value)
					values.Add((LookupSearch.Fold(Convert.ToString(value, CultureInfo.CurrentCulture) ?? ""), item));
			}
			foreach (var (value, item) in values)
				_byText.TryAdd(value, item);
		}
		return _byText.GetValueOrDefault(text) is { } found && CanTake(found) ? found : null;
	}

	bool CanTake(object item) => (Filter?.Invoke(item) ?? true) && IsUsable(item);

	internal bool IsUsable(object item) => IsEnabledSelector?.Invoke(item) ?? true;

	/// <summary>The row that Enter takes: what is selected, or what fits best to the search.</summary>
	void ShowCurrent()
	{
		if (!_open)
			return;
		TreeDataGridRow? found = null;
		if (_search is { } search)
		{
			var written = LookupSearch.Fold(_written.Trim());
			foreach (var row in _grid.ActualSource.Rows)
			{
				// (one that doesn't match can be there only for one below it)
				if (!_grid.IsRowUsable(row) || (SearchProvider is null && !row.MatchesFilter))
					continue;
				var text = LookupSearch.Fold(TextOf(row.Item));
				// Enter must be able to take what was written when that can be a new item.
				if (AllowNewItems ? text == written : search.Begins(text))
				{
					found = row;
					break;
				}
				if (!AllowNewItems)
					found ??= row;
			}
		}
		else if (_entries.Count > 0 && SelectionMode == LookupSelectionMode.Single && _entries[0].Item is { } item && !(_searching && _written.Length == 0))
			found = _grid.ActualSource.FindRow(item);
		_grid.SetCurrent(found);
	}

	void MoveInList(TreeDataGridKey key)
	{
		_grid.TakeKey(key);
		if (_grid.CurrentItem is { } row)
			this.Announce(SelectionMode == LookupSelectionMode.Multiple && IsSelected(row.Item) ? SuiteText.Format("Lookup_Checked", TextOf(row.Item)) : TextOf(row.Item));
	}

	// ── Taking items ─

	/// <summary>The user clicked a row.</summary>
	internal void OnRowClicked(TreeDataGridRow row)
	{
		if (_open && _grid.IsRowUsable(row))
			Take(row.Item);
	}

	void TakeCurrent()
	{
		if (_grid.CurrentItem is { } row)
			OnRowClicked(row);
		else if (_searching && _written.Length == 0)
		{
			Settle();
			SetOpen(false);
		}
		else
			TakeNew(_written);
	}

	void Take(object item)
	{
		if (SelectionMode == LookupSelectionMode.Single)
		{
			Change([EntryOf(item)], byUser: true);
			SetOpen(false);
			return;
		}
		var key = KeyOfItem(item);
		if (_keys.Contains(key))
		{
			if (!AllowClear && _entries.Count <= 1)
				return;
			Change([.. _entries.Where(e => !KeyOf(e).Equals(key))], byUser: true);
			this.Announce(SuiteText.Format("Lookup_Removed", TextOf(item)));
		}
		else if (MaxSelectionCount <= 0 || _entries.Count < MaxSelectionCount)
		{
			Change([.. _entries, EntryOf(item)], byUser: true);
			this.Announce(SuiteText.Format("Lookup_Checked", TextOf(item)));
		}
	}

	object? MakeItem(string text)
	{
		LookupNewItemEventArgs e = new(text);
		OnNewItemRequested(e);
		_byText = null;
		return e.Item;
	}

	/// <summary>What was written becomes an item, when the application makes one.</summary>
	/// <returns>Whether it did.</returns>
	bool TakeNew(string text)
	{
		text = text.Trim();
		if (!AllowNewItems || text.Length == 0 || (FindByText(text) ?? MakeItem(text)) is not { } item)
			return false;
		if (!IsSelected(item))
			Take(item);
		if (SelectionMode == LookupSelectionMode.Multiple)
			StopSearch();
		ShowSelection();
		return true;
	}

	/// <summary>Several items written or pasted with something between them.</summary>
	bool TakeParts()
	{
		char[] ends = [.. Separators ?? "", '\t', '\n', '\r'];
		if (_written.LastIndexOfAny(ends) < 0)
			return false;
		List<Entry> entries = [.. _entries];
		HashSet<object> keys = [.. _keys];
		List<string> unknown = [];
		_byText = null;
		// (the texts are read once for all parts)
		_keepsTexts = true;
		try
		{
			foreach (var part in _written.Split(ends, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
			{
				var item = FindByText(part) ?? (AllowNewItems ? MakeItem(part) : null);
				if (item is null || (MaxSelectionCount > 0 && keys.Count >= MaxSelectionCount && !keys.Contains(KeyOfItem(item))))
					unknown.Add(part);
				else if (keys.Add(KeyOfItem(item)))
					entries.Add(EntryOf(item));
			}
		}
		finally
		{
			_keepsTexts = false;
		}
		if (entries.Count > _entries.Count)
			Change(entries, byUser: true);
		// What wasn't found stays, so that the user sees it.
		_searching = unknown.Count > 0;
		Write(string.Join(' ', unknown));
		Field?.MoveToEnd();
		if (_open && SearchProvider is not null)
			AskProvider(_written, wait: false);
		ApplySearch();
		ShowCurrent();
		return true;
	}

	/// <summary>The user leaves the field, or presses Enter in it: what was written is an item, or it goes.</summary>
	void Settle()
	{
		if (!_searching || IsReadOnly)
			return;
		var text = _written;
		if (string.IsNullOrWhiteSpace(text))
		{
			StopSearch();
			if (SelectionMode == LookupSelectionMode.Single)
				ClearByUser();
		}
		else if (FindByText(text) is { } item)
		{
			if (!IsSelected(item))
				Take(item);
			StopSearch();
		}
		else if (!TakeNew(text))
			StopSearch();
		ShowSelection();
	}

	// ── All, and only the selected ones ─

	/// <summary>Whether all (true), some (null) or none (false) of the rows in the list are selected.</summary>
	internal bool? AllState
	{
		get
		{
			bool some = false, all = true;
			foreach (var row in Offered())
			{
				if (_keys.Contains(KeyOfItem(row.Item)))
					some = true;
				else
					all = false;
				if (some && !all)
					return null;
			}
			return some;
		}
	}

	/// <summary>The rows that the search found and that can be taken.</summary>
	IEnumerable<TreeDataGridRow> Offered()
		=> _grid.ActualSource.Rows.Where(r => (_search is null || SearchProvider is not null || r.MatchesFilter) && _grid.IsRowUsable(r));

	internal int SelectedCount => _entries.Count;

	/// <summary>Takes all that the list shows, or takes them away when all are selected.</summary>
	void ToggleAll()
	{
		List<TreeDataGridRow> rows = [.. Offered()];
		if (rows.Count == 0 || SelectionMode == LookupSelectionMode.Single)
			return;
		if (AllState == true)
		{
			HashSet<object> gone = [.. rows.Select(r => KeyOfItem(r.Item))];
			List<Entry> rest = [.. _entries.Where(e => !gone.Contains(KeyOf(e)))];
			if (rest.Count > 0 || AllowClear)
				Change(rest, byUser: true);
			return;
		}
		List<Entry> entries = [.. _entries];
		HashSet<object> keys = [.. _keys];
		foreach (var row in rows)
		{
			if (MaxSelectionCount > 0 && keys.Count >= MaxSelectionCount)
				break;
			if (keys.Add(KeyOfItem(row.Item)))
				entries.Add(EntryOf(row.Item));
		}
		if (entries.Count > _entries.Count)
			Change(entries, byUser: true);
	}

	/// <summary>The list shows only what is selected, or all again.</summary>
	void ShowSelectedOnly()
	{
		var show = !(_open && _selectedOnly);
		if (show && _entries.Count == 0)
			return;
		SetOpen(true);
		if (!_open)
			return;
		_selectedOnly = show;
		ApplySearch();
		ShowCurrent();
	}

	/// <summary>The text for which a new item could be made, null for none.</summary>
	internal string? NewText => AllowNewItems && _searching && _written.Trim() is { Length: > 0 } text && FindByText(text) is null ? text : null;

	// ── Items from a server ─

	void AskProvider(string text, bool wait)
	{
		StopProvider();
		_waiting = true;
		_failure = null;
		SyncEmptyText();
		if (!wait || SearchDelay <= 0)
		{
			Ask(text);
			return;
		}
		if (_delay is null)
		{
			_delay = Dispatcher.CreateTimer();
			_delay.IsRepeating = false;
			_delay.Tick += (_, _) => Ask(_searching ? _written : "");
		}
		_delay.Interval = TimeSpan.FromMilliseconds(SearchDelay);
		_delay.Start();
	}

	void StopProvider()
	{
		_delay?.Stop();
		_asked?.Cancel();
		_asked = null;
		_waiting = false;
	}

	async void Ask(string text)
	{
		_delay?.Stop();
		if (SearchProvider is not { } provider)
		{
			_waiting = false;
			return;
		}
		var asked = _asked = new CancellationTokenSource();
		IEnumerable? items = null;
		string? failure = null;
		try
		{
			items = await provider(text.Trim(), asked.Token);
			items = items as ICollection ?? items?.Cast<object>().ToList();
		}
		catch (Exception e) when (e is not OutOfMemoryException)
		{
			// (one that was cancelled isn't looked at any more)
			failure = SuiteText.Format("Lookup_Failed", e.Message);
		}
		if (Dispatcher.IsDispatchRequired)
			Dispatcher.Dispatch(() => OnAnswer(asked, items, failure));
		else
			OnAnswer(asked, items, failure);
	}

	void OnAnswer(CancellationTokenSource asked, IEnumerable? items, string? failure)
	{
		if (_asked != asked)
			return;
		_asked = null;
		_waiting = false;
		_failure = failure;
		_applying = true;
		try
		{
			SetItems(items);
			ForgetTexts();
		}
		finally
		{
			_applying = false;
		}
		if (_entries.Exists(e => e.Item is null))
			Refind();
		ApplySearch();
		ShowCurrent();
	}
}
