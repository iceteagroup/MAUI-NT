// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Windows.Input;
using MauiNt.Automation;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>A command of a <see cref="CommandPalette"/>.</summary>
public sealed class PaletteCommand
{
	/// <summary>Gets or sets what the command is called.</summary>
	public required string Title { get; set; }

	/// <summary>Gets or sets the group or description shown under the title.</summary>
	public string? Category { get; set; }

	/// <summary>Gets or sets the shortcut shown on the right ("Ctrl+S").</summary>
	public string? Shortcut { get; set; }

	/// <summary>Gets or sets other words the command is found by.</summary>
	public string? Keywords { get; set; }

	/// <summary>Gets or sets what runs.</summary>
	public Action? Execute { get; set; }

	/// <summary>Gets or sets the command that runs (with <see cref="Parameter"/>).</summary>
	public ICommand? Command { get; set; }

	/// <summary>Gets or sets the parameter of <see cref="Command"/>.</summary>
	public object? Parameter { get; set; }

	public override string ToString() => Title;
}

/// <summary>
/// A command palette (as in code editors): <see cref="Open"/> shows a search box over
/// the window, the commands that match what is typed (title, category, keywords; every word must match) list under it,
/// Enter or a click runs one and closes the palette; a press outside closes it. The overlay is modal.
/// </summary>
public class CommandPalette : IAutomationActions
{
	readonly SuggestionList _list = new() { EmptyText = "No matching commands", MaxRows = 9, AutomationId = "CommandPaletteList" };
	readonly Entry _search = new() { Placeholder = "Type a command", ReturnType = ReturnType.Go, AutomationId = "CommandPaletteSearch" };
	ModernOverlay? _overlay;

	public CommandPalette()
	{
		_search.TextChanged += (s, e) => Filter(e.NewTextValue ?? "");
		_search.Completed += (s, e) => _list.PickHighlighted();
		_list.RowPicked += (s, row) => Run((PaletteCommand)row.Item!);
	}

	/// <summary>The commands.</summary>
	public IList<PaletteCommand> Commands { get; } = new List<PaletteCommand>();

	/// <summary>Whether the palette is open.</summary>
	public bool IsOpen => _overlay is not null;

	/// <summary>Raised after a command ran.</summary>
	public event EventHandler<PaletteCommand>? CommandExecuted;

	/// <summary>Adds a command; returns the palette.</summary>
	public CommandPalette Add(string title, Action execute, string? category = null, string? shortcut = null, string? keywords = null)
	{
		Commands.Add(new PaletteCommand { Title = title, Execute = execute, Category = category, Shortcut = shortcut, Keywords = keywords });
		return this;
	}

	/// <summary>Opens the palette over the window of <paramref name="anchor"/>.</summary>
	public void Open(VisualElement anchor, string? text = null)
	{
		if (_overlay is not null)
			return;
		_search.Text = text ?? "";
		Filter(_search.Text);
		var card = new Border
		{
			StrokeShape = new RoundRectangle { CornerRadius = 12 },
			Stroke = ModernTones.Border(anchor, "Suggestions"),
			BackgroundColor = ModernTones.Background(anchor, "Suggestions"),
			Shadow = new Shadow { Radius = 30, Opacity = 0.28f, Offset = new Point(0, 10), Brush = Colors.Black },
			HorizontalOptions = LayoutOptions.Center,
			VerticalOptions = LayoutOptions.Start,
			MaximumWidthRequest = 560,
			Margin = new Thickness(16, 72, 16, 16),
			Padding = new Thickness(8),
			Content = new VerticalStackLayout { Spacing = 6, Children = { _search, new BoxView { HeightRequest = 1, Color = ModernTones.Border(anchor, "Suggestions") }, _list } },
		};
		var root = new Grid { BackgroundColor = Color.FromRgba(0, 0, 0, 0.32), Children = { card } };
		_overlay = ModernOverlay.Show(anchor, root, modal: true);
		if (_overlay is null)
			return;
		_overlay.CardView = card;
		_overlay.BackdropTapped += (s, e) => Close();
		card.WidthRequest = 560;
		_search.Focus();
	}

	/// <summary>Closes the palette.</summary>
	public void Close()
	{
		_overlay?.Close();
		_overlay = null;
	}

	/// <summary>The commands that match <paramref name="text"/>, best first.</summary>
	public IEnumerable<PaletteCommand> Match(string text)
	{
		var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		return Commands
			.Where(c => words.All(w => $"{c.Title} {c.Category} {c.Keywords}".Contains(w, StringComparison.OrdinalIgnoreCase)))
			.OrderBy(c => words.Length == 0 ? 0 : c.Title.StartsWith(words[0], StringComparison.OrdinalIgnoreCase) ? 0 : c.Title.Contains(words[0], StringComparison.OrdinalIgnoreCase) ? 1 : 2);
	}

	void Filter(string text)
	{
		_list.Match = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
		_list.Rows = Match(text).Select(c => new SuggestionRow(c.Title, c.Category, c.Shortcut, c)).ToList();
	}

	/// <summary>Runs a command and closes the palette.</summary>
	public void Run(PaletteCommand command)
	{
		Close();
		command.Execute?.Invoke();
		if (command.Command?.CanExecute(command.Parameter) == true)
			command.Command.Execute(command.Parameter);
		CommandExecuted?.Invoke(this, command);
	}

	IEnumerable<AutomationActionInfo> IAutomationActions.GetActions() =>
	[
		new("run", "Runs a command by its title (or the best match of the words).", [new("command", typeof(string), "The command's title or words.")]),
		new("list", "Lists the commands that match the words.", [new("text", typeof(string), "Words to match.", Required: false)]),
	];

	object? IAutomationActions.Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		var text = arguments.GetValueOrDefault(action == "run" ? "command" : "text") as string ?? "";
		switch (action)
		{
			case "run":
				var command = Commands.FirstOrDefault(c => string.Equals(c.Title, text, StringComparison.OrdinalIgnoreCase)) ?? Match(text).FirstOrDefault()
					?? throw new AutomationException($"no command matches '{text}'");
				Run(command);
				return new Dictionary<string, object?> { ["ran"] = command.Title };
			case "list":
				return Match(text).Select(c => c.Title).ToList();
			default:
				throw new AutomationException($"unknown action '{action}'");
		}
	}
}
