// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Suite;

// What the field tells: the mouse, a finger and the keyboard in it.
public partial class LookupBox
{
	string _written = "";
	int _currentToken = -1;
	bool _leaving;

	/// <summary>What shows the field, while it is in a window.</summary>
	internal LookupSurface? Field => Handler?.PlatformView as LookupSurface;

	/// <summary>What is in the text of the field: the selected item, or what the user writes.</summary>
	internal string Written => _written;

	internal int CurrentToken => _currentToken;

	internal bool CanWrite => !IsReadOnly && SearchMode != LookupSearchMode.None;

	/// <summary>Whether the user can take tokens away.</summary>
	internal bool CanRemove => !IsReadOnly && IsEnabled && (AllowClear || _entries.Count > 1);

	internal bool CanClear => ShowClearButton && AllowClear && !IsReadOnly && IsEnabled && _entries.Count > 0;

	/// <summary>The text of the item at a place of the selection.</summary>
	internal string SelectedText(int index) => TextOf(_entries[index]);

	/// <summary>What a screen reader says that the field has.</summary>
	internal string ShownValue => _searching ? _written : (string)GetValue(TextProperty);

	/// <summary>A screen reader writes a text: that of an item selects it.</summary>
	internal bool TakeText(string text)
	{
		if (IsReadOnly || FindByText(text) is not { } item)
			return false;
		if (!IsSelected(item))
			Take(item);
		StopSearch();
		return true;
	}

	void InvalidateField() => Field?.Refresh();

	void Write(string text)
	{
		_written = text;
		Field?.ShowText();
	}

	void OnWritableChanged()
	{
		Revert();
		Field?.OnWritableChanged();
		ShowSelection();
	}

	void OnIsReadOnlyChanged()
	{
		SetOpen(false);
		OnWritableChanged();
	}

	void OnFontChanged()
	{
		(_grid.FontFamily, _grid.FontSize, _grid.TextColor) = (FontFamily, FontSize, TextColor);
		Field?.OnFontChanged();
	}

	/// <inheritdoc/>
	protected override void OnPropertyChanged(string? propertyName = null)
	{
		base.OnPropertyChanged(propertyName);
		switch (propertyName)
		{
			case nameof(IsEnabled) or nameof(IsVisible) or nameof(FlowDirection):
				CloseList(settle: true);
				InvalidateField();
				break;
		}
	}

	internal void OnAttached()
	{
		ShowSelection();
		if (!IsDropDownOpen || _open)
			return;
		Dispatcher.Dispatch(() =>
		{
			if (IsDropDownOpen && !_open)
				OpenList();
		});
	}

	internal void OnDetached() => CloseList(settle: true);

	internal void OnFocused()
	{
		if (SelectionMode == LookupSelectionMode.Single && !_searching)
			Field?.SelectAll();
	}

	/// <summary>The focus goes somewhere else.</summary>
	internal void Leave()
	{
		if (_leaving)
			return;
		_leaving = true;
		try
		{
			Settle();
			CloseList(settle: false);
		}
		finally
		{
			_leaving = false;
		}
		_currentToken = -1;
	}

	// ── The mouse ─

	/// <summary>The user clicked a part, or a screen reader did.</summary>
	internal void OnPartPressed(LookupPart part, bool onClose)
	{
		if (!IsEnabled)
			return;
		if (part.IsInField && Field is { IsFocused: false } field)
			field.Root?.Focus(field);
		if (IsReadOnly)
			return;
		switch (part.Kind)
		{
			case LookupPartKind.Button:
				ToggleList();
				break;
			case LookupPartKind.Clear:
				ClearByUser();
				break;
			case LookupPartKind.Token when onClose:
				RemoveAt(part.Index);
				break;
			case LookupPartKind.Token:
				GoToToken(part.Index);
				break;
			case LookupPartKind.More or LookupPartKind.Selected:
				ShowSelectedOnly();
				break;
			case LookupPartKind.All:
				ToggleAll();
				break;
			case LookupPartKind.New when NewText is { } text:
				TakeNew(text);
				break;
		}
	}

	/// <summary>A click on the text of the field. It opens the list when nobody can write in it, a finger does it always.</summary>
	internal void OnTextPressed(bool finger)
	{
		GoToToken(-1);
		if (IsReadOnly || !IsEnabled)
			return;
		if (!CanWrite)
			ToggleList();
		else if (finger)
			SetOpen(true);
	}

	// ── The keyboard ─

	/// <summary>Tab takes what was searched for, then the focus goes on.</summary>
	void OnTab()
	{
		if (_open && _searching && !string.IsNullOrWhiteSpace(_written) && _grid.CurrentItem is { } row && _grid.IsRowUsable(row) && !IsSelected(row.Item))
			Take(row.Item);
		// (it can be the only field: then nothing else gets the focus)
		Leave();
	}

	/// <returns>Whether the key was for the list or the tokens.</returns>
	internal bool OnBoxKey(MgKeyEventArgs e)
	{
		var alt = e.Modifiers.HasFlag(MgKeyModifiers.Alt);
		if (e.Key == "Tab")
		{
			if (!e.Command && !alt)
				OnTab();
			return false;
		}
		if (IsReadOnly || !IsEnabled)
			return false;
		var plain = e.Modifiers == MgKeyModifiers.None;
		if ((e.Key == "F4" && plain) || (e.Key is "ArrowDown" or "ArrowUp" && e.Modifiers == MgKeyModifiers.Alt))
		{
			ToggleList();
			return true;
		}
		if (alt)
			return false;
		if (TokenKey(e.Key, plain))
			return true;
		if (!_open)
			return ClosedKey(e.Key, plain) || TypeLetter(e);
		var empty = _written.Length == 0 || !CanWrite || (!_searching && SelectionMode == LookupSelectionMode.Single);
		var command = e.Command && !e.Shift;
		switch (e.Key)
		{
			case "ArrowUp" or "ArrowDown" or "PageUp" or "PageDown" when plain:
			case "Home" or "End" when command || (plain && !CanWrite):
			case "ArrowLeft" or "ArrowRight" when _grid.ActualSource.IsHierarchical && empty && plain:
				MoveInList(KeyOf(e.Key));
				return true;
			case "Enter" when command:
				TakeNew(_written);
				return true;
			case "Enter":
			case " " when !CanWrite && plain:
				TakeCurrent();
				return true;
			case "Escape":
				Revert();
				SetOpen(false);
				return true;
			case "F6" when SelectionMode == LookupSelectionMode.Multiple:
				ShowSelectedOnly();
				return true;
			case "a" or "A" when command && SelectionMode == LookupSelectionMode.Multiple && (_written.Length == 0 || !CanWrite):
				ToggleAll();
				return true;
			default:
				return TypeLetter(e);
		}
	}

	bool ClosedKey(string key, bool plain)
	{
		switch (key)
		{
			case "ArrowDown" when plain:
			case " " when plain && !CanWrite:
				SetOpen(true);
				return true;
			case "Escape" when _searching:
				Revert();
				return true;
			case "Enter" when _searching:
				Settle();
				return true;
			case "Delete" or "Backspace" when !CanWrite && SelectionMode == LookupSelectionMode.Single:
				ClearByUser();
				return true;
			default:
				return false;
		}
	}

	bool IsRightToLeft => ((IVisualElementController)this).EffectiveFlowDirection.HasFlag(EffectiveFlowDirection.RightToLeft);

	TreeDataGridKey KeyOf(string key) => key switch
	{
		"ArrowUp" => TreeDataGridKey.Up,
		"ArrowDown" => TreeDataGridKey.Down,
		"ArrowLeft" => IsRightToLeft ? TreeDataGridKey.Forward : TreeDataGridKey.Backward,
		"ArrowRight" => IsRightToLeft ? TreeDataGridKey.Backward : TreeDataGridKey.Forward,
		"PageUp" => TreeDataGridKey.PageUp,
		"PageDown" => TreeDataGridKey.PageDown,
		"Home" => TreeDataGridKey.Home,
		"End" => TreeDataGridKey.End,
		_ => TreeDataGridKey.None,
	};

	/// <summary>The keys that go over the tokens: they are before the text.</summary>
	bool TokenKey(string key, bool plain)
	{
		if (key is "Shift" or "Control" or "Alt" or "Meta")
			return false;
		var shown = Field?.TokenCount ?? 0;
		if (SelectionMode != LookupSelectionMode.Multiple || _entries.Count == 0 || !plain || Field is not { SelectionLength: 0, CursorPosition: 0 })
		{
			GoToToken(-1);
			return false;
		}
		// (from right to left the first one is on the right)
		var back = key == (IsRightToLeft ? "ArrowRight" : "ArrowLeft");
		var forward = key == (IsRightToLeft ? "ArrowLeft" : "ArrowRight");
		var list = _open && _grid.ActualSource.IsHierarchical && _currentToken < 0;
		if (back && !list && shown > 0)
		{
			GoToToken(_currentToken < 0 ? shown - 1 : Math.Max(0, _currentToken - 1));
			return true;
		}
		if (_currentToken < 0)
		{
			if (key != "Backspace" || _written.Length > 0)
				return false;
			RemoveAt(_entries.Count - 1);
			return true;
		}
		switch (key)
		{
			case "End":
			case var _ when forward:
				GoToToken(key == "End" || _currentToken + 1 >= shown ? -1 : _currentToken + 1);
				return true;
			case "Home":
				GoToToken(0);
				return true;
			case "Delete" or "Backspace":
				var at = _currentToken;
				RemoveAt(at);
				GoToToken(Math.Min(at, (Field?.TokenCount ?? 0) - 1));
				return true;
			default:
				GoToToken(-1);
				return false;
		}
	}

	void GoToToken(int index)
	{
		if (index == _currentToken)
			return;
		_currentToken = index;
		Field?.Invalidate();
		if (index >= 0 && index < _entries.Count)
			this.Announce(TextOf(_entries[index]));
	}

	/// <summary>A letter in a field that nobody can write in.</summary>
	bool TypeLetter(MgKeyEventArgs e)
	{
		if (CanWrite || (e.Modifiers & ~MgKeyModifiers.Shift) != MgKeyModifiers.None || StringInfo.ParseCombiningCharacters(e.Key).Length != 1 || char.IsControl(e.Key[0]))
			return false;
		SetOpen(true);
		_grid.TypeText(e.Key);
		return true;
	}

	void RemoveAt(int index)
	{
		if (index < 0 || index >= _entries.Count || !CanRemove)
			return;
		var text = TextOf(_entries[index]);
		List<Entry> rest = [.. _entries];
		rest.RemoveAt(index);
		Change(rest, byUser: true);
		this.Announce(SuiteText.Format("Lookup_Removed", text));
	}

	void ClearByUser()
	{
		if (AllowClear && !IsReadOnly && _entries.Count > 0)
			Change([], byUser: true);
	}
}
