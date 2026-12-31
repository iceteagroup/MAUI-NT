// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;
using MauiNt.Automation;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>The kind of value of a <see cref="FilterField"/>: it picks the operators and how values are compared.</summary>
public enum FilterFieldType
{
	Text,
	Number,
	Date,
	Boolean,
	Choice,
}

/// <summary>A field a <see cref="QueryBuilder"/> filters on.</summary>
public sealed class FilterField
{
	/// <summary>Gets or sets the property or key compared.</summary>
	public required string Name { get; set; }

	/// <summary>Gets or sets the label (default: the name).</summary>
	public string? Text { get; set; }

	/// <summary>Gets or sets the kind of value.</summary>
	public FilterFieldType Type { get; set; } = FilterFieldType.Text;

	/// <summary>Gets or sets the values a <see cref="FilterFieldType.Choice"/> field offers.</summary>
	public IReadOnlyList<string> Choices { get; set; } = [];

	/// <summary>The label.</summary>
	public string Label => Text ?? Name;

	public override string ToString() => Label;
}

/// <summary>A condition of a <see cref="QueryBuilder"/>: field, operator, value.</summary>
public sealed class FilterCondition
{
	/// <summary>Gets or sets the field's name.</summary>
	public required string Field { get; set; }

	/// <summary>Gets or sets the operator ("=", "≠", "contains", "starts with", "&gt;", "≥", "&lt;", "≤", "is empty", "is not empty").</summary>
	public string Operator { get; set; } = "=";

	/// <summary>Gets or sets the value, as typed.</summary>
	public string? Value { get; set; }
}

/// <summary>
/// A filter editor: rows of field, operator and value, joined by "all" or "any", with a
/// row to add a condition and a remove button on each. The operators follow the field's type (text, number, date,
/// yes/no, a list of choices). <see cref="Text"/> is the filter as a sentence, <see cref="Matches"/> applies it to an
/// object (its properties) or a dictionary (its keys), <see cref="Filter{T}"/> to a list. <see cref="QueryChanged"/>
/// is raised on every change.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public class QueryBuilder : ContentView, IAutomationActions, IAutomationData
{
	static readonly string[] s_textOps = ["contains", "=", "≠", "starts with", "is empty", "is not empty"];
	static readonly string[] s_numberOps = ["=", "≠", ">", "≥", "<", "≤", "is empty", "is not empty"];
	static readonly string[] s_choiceOps = ["=", "≠", "is empty", "is not empty"];
	static readonly string[] s_boolOps = ["is true", "is false"];

	readonly VerticalStackLayout _rows = new() { Spacing = 8 };
	readonly SegmentedButton _match = new() { AutomationId = "QueryMatch" };
	readonly Label _summary = new() { FontSize = 12, Opacity = 0.75, LineBreakMode = LineBreakMode.WordWrap };
	readonly ObservableCollection<FilterField> _fields = [];
	bool _matchAll = true;
	bool _building;

	public QueryBuilder()
	{
		_match.Segments.Add(new Segment("Match all"));
		_match.Segments.Add(new Segment("Match any"));
		_match.SelectedIndex = 0;
		_match.SelectedIndexChanged += (s, e) =>
		{
			if (_matchAll == (_match.SelectedIndex == 0))
				return;
			_matchAll = _match.SelectedIndex == 0;
			Changed();
		};
		var add = new Button { Text = "+ Add condition", HorizontalOptions = LayoutOptions.Start, AutomationId = "QueryAdd", IsEnabled = false };
		add.Clicked += (s, e) => AddCondition();
		var clear = new Button { Text = "Clear", HorizontalOptions = LayoutOptions.Start };
		clear.Clicked += (s, e) => Clear();
		Content = new VerticalStackLayout
		{
			Spacing = 10,
			Children =
			{
				_match,
				_rows,
				new HorizontalStackLayout { Spacing = 8, Children = { add, clear } },
				_summary,
			},
		};
		Conditions.CollectionChanged += (s, e) => Rebuild();
		_fields.CollectionChanged += (s, e) =>
		{
			add.IsEnabled = _fields.Count > 0;
			if (Conditions.Count > 0)
				Rebuild();
		};
	}

	/// <summary>The fields offered. They can come after the conditions: a condition has no row and no effect while there are none.</summary>
	public IList<FilterField> Fields => _fields;

	/// <summary>The conditions.</summary>
	public ObservableCollection<FilterCondition> Conditions { get; } = [];

	/// <summary>Gets or sets whether every condition must match (else any).</summary>
	public bool MatchAll
	{
		get => _matchAll;
		set
		{
			_matchAll = value;
			_match.SelectedIndex = value ? 0 : 1;
		}
	}

	/// <summary>Raised when the filter changed.</summary>
	public event EventHandler? QueryChanged;

	/// <summary>The filter as a sentence ("Status = Open and Amount &gt; 100"); empty when there are no conditions.</summary>
	public string Text => string.Join(_matchAll ? " and " : " or ", Complete.Select(c =>
	{
		var label = FieldOf(c.Field)?.Label ?? c.Field;
		return c.Operator is "is empty" or "is not empty" or "is true" or "is false" ? $"{label} {c.Operator}" : $"{label} {c.Operator} {c.Value}";
	}));

	IEnumerable<FilterCondition> Complete => Conditions.Where(c => FieldOf(c.Field) is not null && (c.Operator is "is empty" or "is not empty" or "is true" or "is false" || !string.IsNullOrEmpty(c.Value)));

	FilterField? FieldOf(string name) => Fields.FirstOrDefault(f => f.Name == name);

	static IReadOnlyList<string> OperatorsOf(FilterField field) => field.Type switch
	{
		FilterFieldType.Number or FilterFieldType.Date => s_numberOps,
		FilterFieldType.Boolean => s_boolOps,
		FilterFieldType.Choice => s_choiceOps,
		_ => s_textOps,
	};

	/// <summary>Adds a condition (the first field by default); returns it.</summary>
	public FilterCondition AddCondition(string? field = null, string? op = null, string? value = null)
	{
		var f = field is null ? Fields.FirstOrDefault() : Fields.FirstOrDefault(x => x.Name == field || string.Equals(x.Label, field, StringComparison.OrdinalIgnoreCase));
		if (f is null)
			throw new ArgumentException(field is null ? "No fields." : $"No field '{field}'.", nameof(field));
		value ??= f.Type == FilterFieldType.Choice ? f.Choices.FirstOrDefault() : null;
		var ops = OperatorsOf(f);
		if (op is not null && !ops.Contains(op))
			throw new ArgumentException($"The operator '{op}' does not apply to {f.Label} (it takes {string.Join(", ", ops)}).", nameof(op));
		var condition = new FilterCondition { Field = f.Name, Operator = op ?? ops[0], Value = value };
		Conditions.Add(condition);
		return condition;
	}

	/// <summary>Removes every condition.</summary>
	public void Clear() => Conditions.Clear();

	void Changed()
	{
		if (_building)
			return;
		_summary.Text = Conditions.Count == 0 ? "No conditions: everything matches." : Text.Length == 0 ? "Fill in a value." : "Showing rows where " + Text + ".";
		QueryChanged?.Invoke(this, EventArgs.Empty);
	}

	void Rebuild()
	{
		_building = true;
		_rows.Clear();
		foreach (var condition in _fields.Count == 0 ? [] : Conditions)
			_rows.Add(Row(condition));
		_building = false;
		Changed();
	}

	View Row(FilterCondition condition)
	{
		var field = FieldOf(condition.Field) ?? Fields.First();
		var fieldPicker = new Picker { ItemsSource = Fields.Select(f => f.Label).ToList(), SelectedIndex = Fields.IndexOf(field), WidthRequest = 150 };
		var ops = OperatorsOf(field);
		var opPicker = new Picker { ItemsSource = ops.ToList(), SelectedIndex = Math.Max(0, ops.ToList().IndexOf(condition.Operator)), WidthRequest = 130 };
		View value;
		if (field.Type == FilterFieldType.Choice)
		{
			var choice = new Picker { ItemsSource = field.Choices.ToList(), SelectedIndex = Math.Max(0, field.Choices.ToList().IndexOf(condition.Value ?? "")) };
			choice.SelectedIndexChanged += (s, e) => { condition.Value = choice.SelectedItem as string; Changed(); };
			value = choice;
		}
		else
		{
			var entry = new Entry
			{
				Text = condition.Value,
				Placeholder = field.Type == FilterFieldType.Date ? "yyyy-mm-dd" : "Value",
				Keyboard = field.Type == FilterFieldType.Number ? Keyboard.Numeric : Keyboard.Default,
			};
			entry.TextChanged += (s, e) => { condition.Value = e.NewTextValue; Changed(); };
			value = entry;
		}
		value.IsVisible = condition.Operator is not ("is empty" or "is not empty" or "is true" or "is false");
		fieldPicker.SelectedIndexChanged += (s, e) =>
		{
			if (fieldPicker.SelectedIndex < 0)
				return;
			var f = Fields[fieldPicker.SelectedIndex];
			condition.Field = f.Name;
			condition.Operator = OperatorsOf(f)[0];
			condition.Value = f.Type == FilterFieldType.Choice ? f.Choices.FirstOrDefault() : null;
			Rebuild();
		};
		opPicker.SelectedIndexChanged += (s, e) =>
		{
			if (opPicker.SelectedIndex < 0)
				return;
			condition.Operator = ops[opPicker.SelectedIndex];
			value.IsVisible = condition.Operator is not ("is empty" or "is not empty" or "is true" or "is false");
			Changed();
		};
		var remove = new Button { Text = "✕", WidthRequest = 40, Padding = 0 };
		// Named for screen readers: a picker reads only its choice, the button a cross.
		SemanticProperties.SetDescription(fieldPicker, ModernText.FilterField);
		SemanticProperties.SetDescription(opPicker, ModernText.FilterOperator);
		SemanticProperties.SetDescription(value, ModernText.FilterValue);
		SemanticProperties.SetDescription(remove, ModernText.RemoveCondition);
		remove.Clicked += (s, e) => Conditions.Remove(condition);
		var grid = new Grid
		{
			ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) },
			ColumnSpacing = 8,
		};
		grid.Add(fieldPicker, 0);
		grid.Add(opPicker, 1);
		grid.Add(value, 2);
		grid.Add(remove, 3);
		return grid;
	}

	/// <summary>Whether <paramref name="item"/> (an object's properties, or a dictionary's keys) matches the filter.</summary>
	public bool Matches(object? item)
	{
		var conditions = Complete.ToList();
		if (conditions.Count == 0)
			return true;
		return _matchAll ? conditions.All(c => Test(item, c)) : conditions.Any(c => Test(item, c));
	}

	/// <summary>The items that match.</summary>
	public IEnumerable<T> Filter<T>(IEnumerable<T> items) => items.Where(i => Matches(i));

	bool Test(object? item, FilterCondition condition)
	{
		var field = FieldOf(condition.Field)!;
		var value = item switch
		{
			null => null,
			IDictionary<string, object?> map => map.TryGetValue(field.Name, out var v) ? v : null,
			IDictionary map => map.Contains(field.Name) ? map[field.Name] : null,
			_ => item.GetType().GetProperty(field.Name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(item),
		};
		var text = Convert.ToString(value, CultureInfo.CurrentCulture) ?? "";
		switch (condition.Operator)
		{
			case "is empty":
				return string.IsNullOrEmpty(text);
			case "is not empty":
				return !string.IsNullOrEmpty(text);
			case "is true":
				return value is true;
			case "is false":
				return value is false or null;
		}
		var wanted = condition.Value ?? "";
		int? order = field.Type switch
		{
			FilterFieldType.Number when TryNumber(value, out var a) && double.TryParse(wanted, NumberStyles.Float, CultureInfo.CurrentCulture, out var b) => a.CompareTo(b),
			FilterFieldType.Date when value is DateTime d && DateTime.TryParse(wanted, CultureInfo.CurrentCulture, DateTimeStyles.None, out var w) => d.Date.CompareTo(w.Date),
			_ => null,
		};
		return condition.Operator switch
		{
			"contains" => text.Contains(wanted, StringComparison.CurrentCultureIgnoreCase),
			"starts with" => text.StartsWith(wanted, StringComparison.CurrentCultureIgnoreCase),
			"=" => order is { } o ? o == 0 : string.Equals(text, wanted, StringComparison.CurrentCultureIgnoreCase),
			"≠" => order is { } o2 ? o2 != 0 : !string.Equals(text, wanted, StringComparison.CurrentCultureIgnoreCase),
			">" => order > 0,
			"≥" => order >= 0,
			"<" => order < 0,
			"≤" => order <= 0,
			_ => false,
		};
	}

	static bool TryNumber(object? value, out double number)
	{
		number = 0;
		if (value is null or string)
			return value is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.CurrentCulture, out number);
		try
		{
			number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
			return true;
		}
		catch (Exception ex) when (ex is InvalidCastException or FormatException)
		{
			return false;
		}
	}

	IEnumerable<AutomationActionInfo> IAutomationActions.GetActions() =>
	[
		new("add_condition", "Adds a condition. Fields: " + string.Join(", ", Fields.Select(f => $"{f.Label} ({string.Join(" | ", OperatorsOf(f))})")) + ".",
			[new("field", typeof(string), "The field's name or label."), new("operator", typeof(string), "The operator.", Required: false), new("value", typeof(string), "The value.", Required: false)]),
		new("remove_condition", "Removes a condition by its index.", [new("index", typeof(int), "The index, from 0.")]),
		new("set_match", "Every condition must match (all) or one (any).", [new("match", typeof(string), "all or any.")]),
		new("clear", "Removes every condition."),
	];

	object? IAutomationActions.Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		string? Text(string name) => arguments.GetValueOrDefault(name) as string;
		try
		{
			switch (action)
			{
				case "add_condition":
					AddCondition(Text("field"), Text("operator"), Text("value"));
					break;
				case "remove_condition":
					var index = Convert.ToInt32(arguments.GetValueOrDefault("index") ?? -1, CultureInfo.InvariantCulture);
					if (index < 0 || index >= Conditions.Count)
						throw new AutomationException($"index {index} is out of range ({Conditions.Count} conditions)");
					Conditions.RemoveAt(index);
					break;
				case "set_match":
					MatchAll = !string.Equals(Text("match"), "any", StringComparison.OrdinalIgnoreCase);
					break;
				case "clear":
					Clear();
					break;
				default:
					throw new AutomationException($"unknown action '{action}'");
			}
		}
		catch (ArgumentException ex)
		{
			throw new AutomationException(ex.Message);
		}
		return new Dictionary<string, object?> { ["query"] = this.Text, ["match"] = _matchAll ? "all" : "any", ["conditions"] = Conditions.Count };
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var rows = Conditions.Select(c => (IReadOnlyList<object?>)[FieldOf(c.Field)?.Label ?? c.Field, c.Operator, c.Value]).ToList();
		return new AutomationDataPage(["Field", "Operator", "Value"], rows.Skip(offset).Take(limit).ToList(), rows.Count)
		{
			Details = new Dictionary<string, object?> { ["kind"] = "query", ["match"] = _matchAll ? "all" : "any", ["query"] = Text },
		};
	}
}
