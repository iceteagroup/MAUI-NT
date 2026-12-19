// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections;
using MauiNt.Automation;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>Raised by <see cref="AutoSuggestBox.QuerySubmitted"/>.</summary>
/// <param name="QueryText">The text submitted.</param>
/// <param name="ChosenSuggestion">The suggestion picked, or null when the text was submitted as typed.</param>
public sealed record AutoSuggestQuery(string QueryText, object? ChosenSuggestion);

/// <summary>
/// A text box with suggestions (as WinUI's <c>AutoSuggestBox</c>): as the user types, the items of
/// <see cref="ItemsSource"/> that contain the text (or those <see cref="SuggestionsRequested"/> gives) show in a list
/// under the box, over the page; a click on one, or the entry's Enter with one highlighted, chooses it
/// (<see cref="SuggestionChosen"/>, <see cref="QuerySubmitted"/>). The list is drawn by a <see cref="SuggestionList"/>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public class AutoSuggestBox : ContentView, IAutomationActions, IAutomationData
{
	public static readonly BindableProperty TextProperty = BindableProperty.Create(nameof(Text), typeof(string), typeof(AutoSuggestBox), "", BindingMode.TwoWay,
		propertyChanged: (b, o, n) => ((AutoSuggestBox)b).OnTextChanged((string?)n ?? ""));
	public static readonly BindableProperty PlaceholderProperty = BindableProperty.Create(nameof(Placeholder), typeof(string), typeof(AutoSuggestBox), null,
		propertyChanged: (b, o, n) => ((AutoSuggestBox)b)._entry.Placeholder = (string?)n);
	public static readonly BindableProperty ItemsSourceProperty = BindableProperty.Create(nameof(ItemsSource), typeof(IEnumerable), typeof(AutoSuggestBox));

	readonly Entry _entry;
	readonly SuggestionList _list = new() { EmptyText = null };
	ModernOverlay? _overlay;
	bool _choosing;

	public AutoSuggestBox()
	{
		_entry = new Entry { ReturnType = ReturnType.Search, ClearButtonVisibility = ClearButtonVisibility.WhileEditing };
		_entry.SetBinding(Entry.TextProperty, new Binding(nameof(Text), BindingMode.TwoWay, source: this));
		_entry.Completed += (s, e) => Submit();
		_entry.Unfocused += (s, e) => Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(150), CloseList);
		_list.RowPicked += (s, row) => Choose(row);
		Content = _entry;
	}

	/// <summary>Gets or sets the text.</summary>
	public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

	/// <summary>Gets or sets the hint shown while empty.</summary>
	public string? Placeholder { get => (string?)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }

	/// <summary>Gets or sets the items suggested (those whose text contains what is typed).</summary>
	public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }

	/// <summary>Gets or sets the text of an item (default: ToString).</summary>
	public Func<object, string>? TextOf { get; set; }

	/// <summary>Gets or sets the detail line of an item, or null for none.</summary>
	public Func<object, string?>? DetailOf { get; set; }

	/// <summary>Gets or sets how many characters open the list.</summary>
	public int MinimumPrefixLength { get; set; } = 1;

	/// <summary>Gets or sets the most suggestions shown.</summary>
	public int MaxSuggestions { get; set; } = 8;

	/// <summary>The entry.</summary>
	public Entry Entry => _entry;

	/// <summary>The suggestions shown now.</summary>
	public IReadOnlyList<SuggestionRow> Suggestions => _list.Rows;

	/// <summary>Whether the list is open.</summary>
	public bool IsSuggestionListOpen => _overlay is not null;

	/// <summary>Raised as the user types: set the suggestions to replace those of <see cref="ItemsSource"/>.</summary>
	public event EventHandler<SuggestionsRequestedEventArgs>? SuggestionsRequested;

	/// <summary>Raised when a suggestion is chosen (its text is put in the box).</summary>
	public event EventHandler<object?>? SuggestionChosen;

	/// <summary>Raised when the query is submitted (Enter, or a suggestion chosen).</summary>
	public event EventHandler<AutoSuggestQuery>? QuerySubmitted;

	string TextFor(object item) => TextOf?.Invoke(item) ?? item.ToString() ?? "";

	void OnTextChanged(string text)
	{
		if (_choosing)
			return;
		if (text.Length < MinimumPrefixLength)
		{
			CloseList();
			return;
		}
		var request = new SuggestionsRequestedEventArgs(text);
		SuggestionsRequested?.Invoke(this, request);
		var items = request.Suggestions ?? ItemsSource?.Cast<object>().Where(i => TextFor(i).Contains(text, StringComparison.OrdinalIgnoreCase));
		var rows = (items ?? []).Take(MaxSuggestions).Select(i => new SuggestionRow(TextFor(i), DetailOf?.Invoke(i), null, i)).ToList();
		_list.Match = text;
		_list.Rows = rows;
		if (rows.Count == 0)
			CloseList();
		else
			OpenList();
	}

	void OpenList()
	{
		if (ModernOverlay.BoundsInWindow(this) is not { } at)
			return;
		_list.MaxRows = MaxSuggestions;
		if (_overlay is not null)
		{
			_list.InvalidateMeasure();
			return;
		}
		var card = new Border
		{
			Content = _list,
			StrokeShape = new RoundRectangle { CornerRadius = 8 },
			Stroke = ModernTones.Border(this, "Suggestions"),
			BackgroundColor = ModernTones.Background(this, "Suggestions"),
			Shadow = new Shadow { Radius = 16, Opacity = 0.18f, Offset = new Point(0, 4), Brush = Colors.Black },
			HorizontalOptions = LayoutOptions.Start,
			VerticalOptions = LayoutOptions.Start,
			WidthRequest = at.Width,
			Margin = new Thickness(at.X, at.Bottom + 4, 0, 0),
		};
		var root = new Grid { card };
		_overlay = ModernOverlay.Show(this, root, modal: false);
		if (_overlay is not null)
			_overlay.CardView = card;
	}

	/// <summary>Closes the list.</summary>
	public void CloseList()
	{
		_overlay?.Close();
		_overlay = null;
	}

	void Choose(SuggestionRow row)
	{
		_choosing = true;
		try
		{
			Text = row.Text;
		}
		finally
		{
			_choosing = false;
		}
		CloseList();
		SuggestionChosen?.Invoke(this, row.Item);
		QuerySubmitted?.Invoke(this, new AutoSuggestQuery(row.Text, row.Item));
	}

	void Submit()
	{
		if (_overlay is not null && _list.PickHighlighted())
			return;
		CloseList();
		QuerySubmitted?.Invoke(this, new AutoSuggestQuery(Text, null));
	}

	IEnumerable<AutomationActionInfo> IAutomationActions.GetActions() =>
	[
		new("set_text", "Types text: the suggestions open.", [new("text", typeof(string), "The text.")]),
		new("choose", "Chooses a suggestion by its text or index.", [new("value", typeof(object), "The suggestion's text or index.")]),
		new("submit", "Submits the text as typed (Enter)."),
	];

	object? IAutomationActions.Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "set_text":
				Text = arguments.GetValueOrDefault("text") as string ?? "";
				return new Dictionary<string, object?> { ["text"] = Text, ["suggestions"] = _list.Rows.Select(r => r.Text).ToList() };
			case "choose":
				return ((IAutomationActions)_list).Invoke("pick", arguments);
			case "submit":
				CloseList();
				QuerySubmitted?.Invoke(this, new AutoSuggestQuery(Text, null));
				return new Dictionary<string, object?> { ["submitted"] = Text };
			default:
				throw new AutomationException($"unknown action '{action}'");
		}
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit) => ((IAutomationData)_list).GetData(offset, limit);
}

/// <summary>Raised by <see cref="AutoSuggestBox.SuggestionsRequested"/>.</summary>
public sealed class SuggestionsRequestedEventArgs(string text) : EventArgs
{
	/// <summary>The text typed.</summary>
	public string Text { get; } = text;

	/// <summary>Gets or sets the suggestions; null keeps those of the items.</summary>
	public IEnumerable<object>? Suggestions { get; set; }
}
