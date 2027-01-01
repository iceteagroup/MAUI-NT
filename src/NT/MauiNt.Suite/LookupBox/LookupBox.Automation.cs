// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Automation;

namespace MauiNt.Suite;

// What an agent (docs/MCP.md), a script or a UI test can do with a field and read from it.
public partial class LookupBox
{
	IEnumerable<AutomationActionInfo> IAutomationActions.GetActions()
	{
		AutomationActionParameter[] item = [new("item", typeof(string), "The item: its text, or its value.")];
		yield return new("select", "Selects an item, and with several those that are selected stay.", item);
		yield return new("unselect", "Takes an item away.", item);
		yield return new("clear", "Selects nothing.", []);
		yield return new("search", "Writes a text and opens the list with what was found; read the data for the items.", [new("text", typeof(string), "The text.")]);
		yield return new("expand", "Opens the list.", []);
		yield return new("collapse", "Closes the list.", []);
	}

	object? IAutomationActions.Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (!IsEnabled)
			throw new AutomationException("the LookupBox is disabled");
		if (IsReadOnly && action != "collapse")
			throw new AutomationException("the LookupBox is read-only (IsReadOnly)");
		switch (action)
		{
			case "select":
			{
				var item = FindForAgent(arguments);
				if (IsSelected(item))
					return Report();
				if (SelectionMode == LookupSelectionMode.Multiple && MaxSelectionCount > 0 && _entries.Count >= MaxSelectionCount)
					throw new AutomationException($"no more than {MaxSelectionCount} items can be selected");
				Take(item);
				return Report();
			}
			case "unselect":
			{
				var key = KeyOfItem(FindForAgent(arguments));
				RemoveAt(_entries.FindIndex(e => KeyOf(e).Equals(key)));
				return Report();
			}
			case "clear":
				if (!AllowClear)
					throw new AutomationException("the selection can't be empty (AllowClear)");
				ClearByUser();
				return Report();
			case "search":
				if (!CanWrite)
					throw new AutomationException("nobody can write in this field (SearchMode): use select");
				Write(TextOf(arguments, "text"));
				Field?.MoveToEnd();
				OnUserText(_written);
				return new Dictionary<string, object?> { ["found"] = _grid.Rows.Count };
			case "expand":
				SetOpen(true);
				return new Dictionary<string, object?> { ["open"] = _open };
			case "collapse":
				SetOpen(false);
				return new Dictionary<string, object?> { ["open"] = _open };
			default:
				throw new AutomationException($"no action '{action}' ({string.Join(", ", ((IAutomationActions)this).GetActions().Select(a => a.Name))})");
		}
	}

	static string TextOf(IReadOnlyDictionary<string, object?> arguments, string parameter)
		=> arguments.GetValueOrDefault(parameter)?.ToString() ?? throw new AutomationException($"the parameter '{parameter}' is missing");

	object FindForAgent(IReadOnlyDictionary<string, object?> arguments)
	{
		var text = TextOf(arguments, "item");
		return FindByText(text) ?? throw new AutomationException($"no item '{text}' that can be taken");
	}

	Dictionary<string, object?> Report() => new() { ["text"] = Text, ["selected"] = _entries.Count };

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var columns = Columns.Count == 0 ? [] : _grid.VisibleColumns.FindAll(c => c.Definition.Kind is TreeDataGridColumnKind.Text or TreeDataGridColumnKind.CheckBox);
		List<IReadOnlyList<object?>> rows = [];
		var shown = _grid.Rows;
		for (var i = Math.Max(0, offset); i < shown.Count && rows.Count < limit; i++)
		{
			var item = shown[i].Item;
			var value = _value?.GetValue(item);
			rows.Add([TextOf(item), value is null or string or IConvertible ? value : value.ToString(), IsSelected(item), .. columns.Select(c => (object?)c.Definition.GetItemText(item))]);
		}
		return new AutomationDataPage(["Text", "Value", "Selected", .. columns.Select(c => c.Definition.HeaderText)], rows, shown.Count)
		{
			Details = new Dictionary<string, object?>
			{
				["kind"] = "LookupBox",
				["mode"] = SelectionMode.ToString(),
				["text"] = Text,
				["selected"] = _entries.Count,
				["open"] = _open,
			},
		};
	}
}
