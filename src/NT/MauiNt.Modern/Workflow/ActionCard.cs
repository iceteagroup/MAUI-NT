// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Windows.Input;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>A command button of an <see cref="ActionCard"/>.</summary>
public sealed class CardAction
{
	/// <summary>Gets or sets the button's text.</summary>
	public required string Text { get; set; }

	/// <summary>Gets or sets the name the action is known by (default: the text).</summary>
	public string? Name { get; set; }

	/// <summary>Gets or sets whether it is the card's main action (filled).</summary>
	public bool Primary { get; set; }

	/// <summary>Gets or sets whether it can be clicked.</summary>
	public bool Enabled { get; set; } = true;

	/// <summary>Gets or sets what runs (with <see cref="CardActionEventArgs"/> raised too).</summary>
	public ICommand? Command { get; set; }

	/// <summary>The name of the action.</summary>
	public string Key => Name ?? Text;

	public override string ToString() => Text;
}

/// <summary>Raised when an <see cref="ActionCard"/>'s action is clicked.</summary>
public sealed class CardActionEventArgs(CardAction action, int index) : EventArgs
{
	/// <summary>The action.</summary>
	public CardAction Action { get; } = action;

	/// <summary>Its index.</summary>
	public int Index { get; } = index;
}

/// <summary>
/// A card that asks for an action: an icon in a tinted circle (a glyph or initials), a title
/// with an optional badge, a wrapped description, a meta line ("Due Friday · 3 files") and a row of action buttons,
/// the primary one filled. Clicking the card raises <see cref="Clicked"/> (and toggles <see cref="IsSelected"/> when
/// <see cref="IsSelectable"/>); an action raises <see cref="ActionClicked"/>. Raised cards have a shadow. Palette names
/// <c>ActionCard.Background</c>, <c>ActionCard.Border</c>, <c>ActionCard.&lt;Tone&gt;</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class ActionCard : ModernView
{
	public static readonly BindableProperty TitleProperty = Prop<ActionCard, string?>(nameof(Title), null, measure: true);
	public static readonly BindableProperty DescriptionProperty = Prop<ActionCard, string?>(nameof(Description), null, measure: true);
	public static readonly BindableProperty MetaProperty = Prop<ActionCard, string?>(nameof(Meta), null, measure: true);
	public static readonly BindableProperty IconProperty = Prop<ActionCard, string?>(nameof(Icon), null, measure: true);
	public static readonly BindableProperty BadgeProperty = Prop<ActionCard, string?>(nameof(Badge), null);
	public static readonly BindableProperty IconToneProperty = Prop<ActionCard, ModernTone>(nameof(IconTone), ModernTone.Primary);
	public static readonly BindableProperty BadgeToneProperty = Prop<ActionCard, ModernTone>(nameof(BadgeTone), ModernTone.Neutral);
	public static readonly BindableProperty IsRaisedProperty = Prop<ActionCard, bool>(nameof(IsRaised), false);
	public static readonly BindableProperty IsSelectableProperty = Prop<ActionCard, bool>(nameof(IsSelectable), false);
	public static readonly BindableProperty IsSelectedProperty = Prop<ActionCard, bool>(nameof(IsSelected), false, mode: BindingMode.TwoWay,
		changed: (c, o, n) => c.SelectedChanged?.Invoke(c, EventArgs.Empty));
	public static readonly BindableProperty CommandProperty = Prop<ActionCard, ICommand?>(nameof(Command), null);

	public ActionCard()
	{
		Actions.CollectionChanged += (s, e) => { InvalidateMeasure(); Refresh(); };
	}

	/// <summary>Gets or sets the title.</summary>
	public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

	/// <summary>Gets or sets the description (wraps).</summary>
	public string? Description { get => (string?)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }

	/// <summary>Gets or sets the small line under the description.</summary>
	public string? Meta { get => (string?)GetValue(MetaProperty); set => SetValue(MetaProperty, value); }

	/// <summary>Gets or sets the icon: a glyph or emoji, or a name shown as initials; null for none.</summary>
	public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }

	/// <summary>Gets or sets the badge after the title.</summary>
	public string? Badge { get => (string?)GetValue(BadgeProperty); set => SetValue(BadgeProperty, value); }

	/// <summary>Gets or sets the icon's tone.</summary>
	public ModernTone IconTone { get => (ModernTone)GetValue(IconToneProperty); set => SetValue(IconToneProperty, value); }

	/// <summary>Gets or sets the badge's tone.</summary>
	public ModernTone BadgeTone { get => (ModernTone)GetValue(BadgeToneProperty); set => SetValue(BadgeToneProperty, value); }

	/// <summary>Gets or sets whether the card has a shadow.</summary>
	public bool IsRaised { get => (bool)GetValue(IsRaisedProperty); set => SetValue(IsRaisedProperty, value); }

	/// <summary>Gets or sets whether a click selects the card.</summary>
	public bool IsSelectable { get => (bool)GetValue(IsSelectableProperty); set => SetValue(IsSelectableProperty, value); }

	/// <summary>Gets or sets whether the card is selected.</summary>
	public bool IsSelected { get => (bool)GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }

	/// <summary>Gets or sets the command a click on the card runs.</summary>
	public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

	/// <summary>The action buttons.</summary>
	public ObservableCollection<CardAction> Actions { get; } = [];

	/// <summary>Raised when the card (not an action) is clicked.</summary>
	public event EventHandler? Clicked;

	/// <summary>Raised when an action is clicked.</summary>
	public event EventHandler<CardActionEventArgs>? ActionClicked;

	/// <summary>Raised when <see cref="IsSelected"/> changed.</summary>
	public event EventHandler? SelectedChanged;

	// Where the action buttons are drawn, also the disabled ones, which are no parts.
	readonly List<RectF> _buttons = new();

	const float Pad = 16, IconSize = 40, ButtonHeight = 32;

	float TextLeft => Pad + (string.IsNullOrEmpty(Icon) ? 0 : IconSize + 12);

	List<string> DescriptionLines(float width) => WrapText(Description, 13, Math.Max(60, width - TextLeft - Pad), maxLines: 4);

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var width = double.IsInfinity(widthConstraint) ? 360 : (float)widthConstraint;
		var height = Pad + 22 + DescriptionLines(width).Count * 18 + (string.IsNullOrEmpty(Meta) ? 0 : 20);
		height = Math.Max(height, string.IsNullOrEmpty(Icon) ? 0 : Pad + IconSize);
		if (Actions.Count > 0)
			height += 12 + ButtonHeight;
		return new Size(width, height + Pad);
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		_buttons.Clear();
		var card = new RectF(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, bounds.Height - (IsRaised ? 6 : 2));
		var accent = ModernTones.Strong(this, "ActionCard", ModernTone.Primary);
		if (IsRaised)
			canvas.SetShadow(new SizeF(0, 3), 10, Colors.Black.WithAlpha(0.14f));
		canvas.FillColor = ModernTones.Background(this, "ActionCard");
		canvas.FillRoundedRectangle(card, 10);
		canvas.SetShadow(SizeF.Zero, 0, null);
		canvas.StrokeColor = IsSelected ? accent : HoverPart == "card" && (IsSelectable || Command is not null || Clicked is not null) ? ModernTheme.Mix(ModernTones.Border(this, "ActionCard"), accent, 0.4) : ModernTones.Border(this, "ActionCard");
		canvas.StrokeSize = IsSelected ? 2 : 1;
		canvas.DrawRoundedRectangle(card, 10);
		SetPart("card", card);

		var text = ModernTones.Text(this, "ActionCard");
		var muted = ModernTones.Muted(this, "ActionCard");
		if (!string.IsNullOrEmpty(Icon))
		{
			var circle = new RectF(card.X + Pad, card.Y + Pad, IconSize, IconSize);
			canvas.FillColor = ModernTones.Soft(this, "ActionCard", IconTone);
			canvas.FillEllipse(circle);
			var glyph = Icon.Length > 2 && Icon.All(c => char.IsLetter(c) || c == ' ') ? InitialsOf(Icon) : Icon;
			DrawText(canvas, glyph, circle.X, circle.Y, glyph.Length > 2 ? 13 : 16, ModernTones.Strong(this, "ActionCard", IconTone), FontWeights.SemiBold, HorizontalAlignment.Center, circle.Width, circle.Height);
		}

		var x = card.X + TextLeft;
		var right = card.Right - Pad;
		var y = card.Y + Pad;
		var badgeWidth = string.IsNullOrEmpty(Badge) ? 0 : MeasureText(Badge, 11, FontWeights.SemiBold).Width + 14;
		var title = Ellipsize(Title ?? "", 15, FontWeights.SemiBold, right - x - (badgeWidth > 0 ? badgeWidth + 8 : 0));
		DrawText(canvas, title, x, y, 15, text, FontWeights.SemiBold, height: 22);
		if (badgeWidth > 0)
		{
			var badge = new RectF(x + MeasureText(title, 15, FontWeights.SemiBold).Width + 8, y + 2, badgeWidth, 18);
			canvas.FillColor = ModernTones.Soft(this, "ActionCard", BadgeTone);
			canvas.FillRoundedRectangle(badge, 9);
			DrawText(canvas, Badge, badge.X, badge.Y, 11, ModernTones.Strong(this, "ActionCard", BadgeTone), FontWeights.SemiBold, HorizontalAlignment.Center, badge.Width, badge.Height);
		}
		y += 22;
		foreach (var line in DescriptionLines(bounds.Width))
		{
			DrawText(canvas, line, x, y, 13, muted, width: right - x, height: 18);
			y += 18;
		}
		if (!string.IsNullOrEmpty(Meta))
		{
			DrawText(canvas, Meta, x, y + 2, 12, muted, width: right - x, height: 18);
			y += 20;
		}

		if (Actions.Count == 0)
			return;
		y = Math.Max(y, card.Y + Pad + (string.IsNullOrEmpty(Icon) ? 0 : IconSize)) + 12;
		var bx = x;
		for (var i = 0; i < Actions.Count; i++)
		{
			var action = Actions[i];
			var width = MeasureText(action.Text, 13, FontWeights.SemiBold).Width + 28;
			var button = new RectF(bx, y, width, ButtonHeight);
			var part = $"action:{i}";
			_buttons.Add(button);
			if (action.Enabled)
				SetPart(part, button);
			var hot = HoverPart == part && action.Enabled;
			if (action.Primary)
			{
				canvas.FillColor = ModernTheme.WithOpacity(hot ? ModernTheme.Mix(accent, Colors.Black, 0.12) : accent, action.Enabled ? 1 : 0.45);
				canvas.FillRoundedRectangle(button, 6);
				DrawText(canvas, action.Text, button.X, button.Y, 13, ModernTheme.OnColor(accent), FontWeights.SemiBold, HorizontalAlignment.Center, button.Width, button.Height);
			}
			else
			{
				canvas.FillColor = hot ? ModernTones.Track(this, "ActionCard") : Colors.Transparent;
				canvas.FillRoundedRectangle(button, 6);
				canvas.StrokeColor = ModernTones.Border(this, "ActionCard");
				canvas.StrokeSize = 1;
				canvas.DrawRoundedRectangle(button, 6);
				DrawText(canvas, action.Text, button.X, button.Y, 13, ModernTheme.WithOpacity(text, action.Enabled ? 1 : 0.45), FontWeights.SemiBold, HorizontalAlignment.Center, button.Width, button.Height);
			}
			bx += width + 8;
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part is not null && part.StartsWith("action:", StringComparison.Ordinal) && int.TryParse(part.AsSpan(7), out var index) && index < Actions.Count)
		{
			InvokeAction(index);
			return;
		}
		if (part == "card")
			Click();
	}

	/// <summary>Clicks the card: toggles the selection when selectable, raises Clicked, runs Command.</summary>
	public void Click()
	{
		if (IsSelectable)
			IsSelected = !IsSelected;
		Clicked?.Invoke(this, EventArgs.Empty);
		if (Command?.CanExecute(null) == true)
			Command.Execute(null);
	}

	/// <summary>Clicks an action.</summary>
	public void InvokeAction(int index)
	{
		var action = Actions[index];
		if (!action.Enabled)
			return;
		ActionClicked?.Invoke(this, new CardActionEventArgs(action, index));
		if (action.Command?.CanExecute(null) == true)
			action.Command.Execute(null);
	}

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("click", "Clicks the card (Clicked, Command; toggles the selection when selectable).");
		if (Actions.Count > 0)
			yield return Action("invoke_action", "Clicks one of the card's buttons (" + string.Join(", ", Actions.Select(a => a.Key)) + ").", Param("button", typeof(object), "The button's name, text or index."));
		if (IsSelectable)
			yield return Action("set_selected", "Selects or deselects the card.", Param("selected", typeof(bool), "Selected."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "click":
				Click();
				return Report(("clicked", Title), ("selected", IsSelected));
			case "invoke_action":
				var index = IndexOf(Actions, arguments.GetValueOrDefault("button"), a => a.Key);
				if (!Actions[index].Enabled)
					throw new AutomationException($"the action '{Actions[index].Key}' is disabled");
				InvokeAction(index);
				return Report(("invoked", Actions[index].Key));
			case "set_selected" when IsSelectable:
				IsSelected = Arg(arguments, "selected", false);
				return Report(("selected", IsSelected));
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}
}
