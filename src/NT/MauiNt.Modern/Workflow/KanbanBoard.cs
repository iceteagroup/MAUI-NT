// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections.ObjectModel;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>A card of a <see cref="KanbanBoard"/>.</summary>
public class KanbanCard
{
	/// <summary>Gets or sets the title.</summary>
	public string Title { get; set; } = "";

	/// <summary>Gets or sets the text under the title.</summary>
	public string? Text { get; set; }

	/// <summary>Gets or sets the key of the column the card is in (<see cref="KanbanColumn.Key"/>).</summary>
	public string Column { get; set; } = "";

	/// <summary>Gets or sets a tag shown as a chip.</summary>
	public string? Tag { get; set; }

	/// <summary>Gets or sets the tone of the tag and of the card's edge.</summary>
	public ModernTone Tone { get; set; } = ModernTone.Neutral;

	/// <summary>Gets or sets who works on it (an avatar shows their initials).</summary>
	public string? Assignee { get; set; }

	/// <summary>Gets or sets an application value.</summary>
	public object? Data { get; set; }

	public override string ToString() => Title;
}

/// <summary>A column of a <see cref="KanbanBoard"/>.</summary>
public class KanbanColumn
{
	/// <summary>Gets or sets the key the cards refer to (<see cref="KanbanCard.Column"/>); the title when empty.</summary>
	public string Key { get; set; } = "";

	/// <summary>Gets or sets the header.</summary>
	public string Title { get; set; } = "";

	/// <summary>Gets or sets the work-in-progress limit; 0: none. Over the limit the count shows in the danger tone.</summary>
	public int Limit { get; set; }

	/// <summary>Gets or sets the tone of the header's marker.</summary>
	public ModernTone Tone { get; set; } = ModernTone.Primary;

	internal string Id => string.IsNullOrEmpty(Key) ? Title : Key;

	public override string ToString() => Title;
}

/// <summary>
/// A board of columns of cards: headers with counts and work-in-progress limits, cards
/// with a title, text, a tag chip and the assignee's avatar. Cards are dragged between columns with the mouse or the
/// finger (<see cref="CardMoved"/>; <see cref="AllowDrag"/>), clicked (<see cref="CardClicked"/>), and moved by
/// automation (<c>move_card</c>). Columns share the width, each at least <see cref="MinColumnWidth"/>. Palette names
/// <c>Kanban.Column</c>, <c>Kanban.Card</c>, <c>Kanban.Text</c>, <c>Kanban.Muted</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class KanbanBoard : ModernView
{
	public static readonly BindableProperty AllowDragProperty = Prop<KanbanBoard, bool>(nameof(AllowDrag), true);
	public static readonly BindableProperty MinColumnWidthProperty = Prop<KanbanBoard, double>(nameof(MinColumnWidth), 200.0, measure: true);

	public KanbanBoard()
	{
		Columns.CollectionChanged += (_, _) => Refresh();
		Cards.CollectionChanged += (_, _) => Refresh();
	}

	/// <summary>Gets the columns.</summary>
	public ObservableCollection<KanbanColumn> Columns { get; } = new();

	/// <summary>Gets the cards.</summary>
	public ObservableCollection<KanbanCard> Cards { get; } = new();

	/// <summary>Gets or sets whether cards can be dragged to other columns.</summary>
	public bool AllowDrag { get => (bool)GetValue(AllowDragProperty); set => SetValue(AllowDragProperty, value); }

	/// <summary>Gets or sets the narrowest a column gets.</summary>
	public double MinColumnWidth { get => (double)GetValue(MinColumnWidthProperty); set => SetValue(MinColumnWidthProperty, value); }

	/// <summary>Raised after a card moved to another column (by a drag or automation).</summary>
	public event EventHandler<KanbanCardMovedEventArgs>? CardMoved;

	/// <summary>Raised on a click on a card.</summary>
	public event EventHandler<KanbanCardEventArgs>? CardClicked;

	const float HeaderHeight = 40;
	const float CardHeight = 92;
	const float Gap = 12;

	KanbanCard? _dragged;
	PointF _dragPoint;
	int _dropColumn = -1;
	readonly List<RectF> _columnRects = new();

	IEnumerable<KanbanCard> CardsIn(KanbanColumn column) => Cards.Where(c => c.Column == column.Id);

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var count = Math.Max(1, Columns.Count);
		var most = Columns.Count == 0 ? 0 : Columns.Max(c => CardsIn(c).Count());
		var width = Math.Max(count * MinColumnWidth + (count - 1) * Gap, double.IsInfinity(widthConstraint) ? 0 : widthConstraint);
		return new Size(width, HeaderHeight + Math.Max(1, most) * (CardHeight + 8) + 16);
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		_columnRects.Clear();
		var count = Math.Max(1, Columns.Count);
		var columnWidth = Math.Max((float)MinColumnWidth, (bounds.Width - (count - 1) * Gap) / count);
		var text = ModernTones.Text(this, "Kanban");
		var muted = ModernTones.Muted(this, "Kanban");
		var columnFill = Palette("Kanban.Column", "#F1F3F8", "#22262E", "ViewAlternate");
		var cardFill = Palette("Kanban.Card", "#FFFFFF", "#2A2F39", "ViewBackground");
		var border = ModernTones.Border(this, "Kanban");
		for (var i = 0; i < Columns.Count; i++)
		{
			var column = Columns[i];
			var rect = new RectF(bounds.X + i * (columnWidth + Gap), bounds.Y, columnWidth, bounds.Height);
			_columnRects.Add(rect);
			canvas.FillColor = _dragged is not null && _dropColumn == i && column.Id != _dragged.Column
				? ModernTones.Soft(this, "Kanban", ModernTone.Primary)
				: columnFill;
			canvas.FillRoundedRectangle(rect, 10);
			SetPart($"column:{i}", rect);

			// Header: marker, title, count (over the limit in the danger tone).
			var cards = CardsIn(column).ToList();
			canvas.FillColor = ModernTones.Strong(this, "Kanban", column.Tone);
			canvas.FillCircle(rect.X + 16, rect.Y + HeaderHeight / 2, 4);
			DrawText(canvas, column.Title, rect.X + 26, rect.Y + 10, 13.5f, text, FontWeights.SemiBold, width: rect.Width - 80, height: 20);
			var over = column.Limit > 0 && cards.Count > column.Limit;
			var countText = column.Limit > 0 ? $"{cards.Count}/{column.Limit}" : cards.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
			var countWidth = MeasureText(countText, 11.5f, FontWeights.SemiBold, true).Width + 14;
			var badge = new RectF(rect.Right - 12 - countWidth, rect.Y + 11, countWidth, 18);
			canvas.FillColor = over ? ModernTones.Soft(this, "Kanban", ModernTone.Danger) : ModernTheme.WithOpacity(text, 0.07);
			canvas.FillRoundedRectangle(badge, 9);
			DrawText(canvas, countText, badge.X, badge.Y, 11.5f, over ? ModernTones.Strong(this, "Kanban", ModernTone.Danger) : muted, FontWeights.SemiBold, HorizontalAlignment.Center, badge.Width, badge.Height, true);

			var y = rect.Y + HeaderHeight;
			foreach (var card in cards)
			{
				var cardRect = new RectF(rect.X + 8, y, rect.Width - 16, CardHeight);
				var part = $"card:{Cards.IndexOf(card)}";
				SetPart(part, cardRect);
				if (card == _dragged)
				{
					canvas.StrokeColor = border;
					canvas.StrokeSize = 1.5f;
					canvas.StrokeDashPattern = [4, 3];
					canvas.DrawRoundedRectangle(cardRect, 8);
					canvas.StrokeDashPattern = null;
				}
				else
				{
					DrawCard(canvas, card, cardRect, cardFill, border, text, muted, HoverPart == part);
				}
				y += CardHeight + 8;
			}
		}

		// The dragged card follows the pointer, above everything.
		if (_dragged is not null)
		{
			var ghost = new RectF(_dragPoint.X - (columnWidth - 16) / 2, _dragPoint.Y - CardHeight / 2, columnWidth - 16, CardHeight);
			canvas.SetShadow(new SizeF(0, 6), 16, Color.FromRgba(0, 0, 0, 60));
			DrawCard(canvas, _dragged, ghost, cardFill, border, text, muted, false);
			canvas.SetShadow(SizeF.Zero, 0, null);
		}
	}

	void DrawCard(ICanvas canvas, KanbanCard card, RectF rect, Color fill, Color border, Color text, Color muted, bool hover)
	{
		canvas.FillColor = fill;
		canvas.FillRoundedRectangle(rect, 8);
		canvas.StrokeColor = hover ? ModernTones.Strong(this, "Kanban", ModernTone.Primary) : border;
		canvas.StrokeSize = 1;
		canvas.DrawRoundedRectangle(rect.Inflate(-0.5f, -0.5f), 8);
		if (card.Tone != ModernTone.Neutral)
		{
			canvas.FillColor = ModernTones.Strong(this, "Kanban", card.Tone);
			canvas.FillRoundedRectangle(new RectF(rect.X, rect.Y + 10, 3, rect.Height - 20), 1.5f);
		}
		DrawText(canvas, card.Title, rect.X + 12, rect.Y + 10, 13.5f, text, FontWeights.Medium, width: rect.Width - 24, height: 20);
		DrawText(canvas, card.Text, rect.X + 12, rect.Y + 32, 12.5f, muted, width: rect.Width - 24, height: 18);
		var bottom = rect.Bottom - 30;
		if (!string.IsNullOrEmpty(card.Tag))
		{
			var tw = MeasureText(card.Tag, 11, FontWeights.Medium).Width + 14;
			var chip = new RectF(rect.X + 12, bottom + 2, Math.Min(tw, rect.Width - 60), 20);
			canvas.FillColor = ModernTones.Soft(this, "Kanban", card.Tone);
			canvas.FillRoundedRectangle(chip, 10);
			DrawText(canvas, card.Tag, chip.X, chip.Y, 11, ModernTones.Strong(this, "Kanban", card.Tone), FontWeights.Medium, HorizontalAlignment.Center, chip.Width, chip.Height);
		}
		if (!string.IsNullOrEmpty(card.Assignee))
			Avatar.DrawDisc(canvas, this, new RectF(rect.Right - 36, bottom, 24, 24), card.Assignee, null, -1, AvatarShape.Circle, AvatarPresence.None, fill);
	}

	int ColumnAt(PointF point)
	{
		for (var i = 0; i < _columnRects.Count; i++)
		{
			if (point.X >= _columnRects[i].X - Gap / 2 && point.X <= _columnRects[i].Right + Gap / 2)
				return i;
		}
		return -1;
	}

	static int CardIndex(string? part) => part is not null && part.StartsWith("card:", StringComparison.Ordinal) && int.TryParse(part.AsSpan(5), out var index) ? index : -1;

	protected override void OnDragged(PointF point, string? pressedPart)
	{
		if (!AllowDrag)
			return;
		var index = CardIndex(pressedPart);
		if (_dragged is null && index >= 0 && index < Cards.Count)
			_dragged = Cards[index];
		if (_dragged is null)
			return;
		_dragPoint = point;
		_dropColumn = ColumnAt(point);
		Invalidate();
	}

	protected override bool OnReleased(PointF point, string? pressedPart, string? part)
	{
		if (_dragged is not { } card)
			return false;
		var target = ColumnAt(point);
		_dragged = null;
		_dropColumn = -1;
		if (target >= 0 && target < Columns.Count)
			Move(card, Columns[target]);
		Invalidate();
		return true;
	}

	/// <summary>Moves a card to a column (to the end of it), raising <see cref="CardMoved"/>.</summary>
	public void Move(KanbanCard card, KanbanColumn column)
	{
		if (card.Column == column.Id)
			return;
		var from = card.Column;
		card.Column = column.Id;
		// The card goes to the end of its new column.
		Cards.Remove(card);
		Cards.Add(card);
		CardMoved?.Invoke(this, new KanbanCardMovedEventArgs(card, from, column.Id));
		Refresh();
	}

	protected override void OnClicked(PointF point, string? part)
	{
		var index = CardIndex(part);
		if (index >= 0 && index < Cards.Count)
			CardClicked?.Invoke(this, new KanbanCardEventArgs(Cards[index]));
	}
}

public partial class KanbanBoard : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("move_card", "Moves a card to another column (CardMoved).",
			Param("card", typeof(object), "The card's title or index."), Param("column", typeof(object), "The column's title, key or index."));
		yield return Action("click_card", "Clicks a card (CardClicked).", Param("card", typeof(object), "The card's title or index."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "move_card":
			{
				var card = Cards[IndexOf(Cards, arguments.GetValueOrDefault("card"), c => c.Title)];
				var column = Columns[IndexOf(Columns, arguments.GetValueOrDefault("column"), c => c.Title)];
				var from = card.Column;
				Move(card, column);
				return Report(("card", card.Title), ("from", from), ("to", column.Id));
			}
			case "click_card":
			{
				var card = Cards[IndexOf(Cards, arguments.GetValueOrDefault("card"), c => c.Title)];
				CardClicked?.Invoke(this, new KanbanCardEventArgs(card));
				return Report(("clicked", card.Title));
			}
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var rows = Cards.Select(c => (IReadOnlyList<object?>)[c.Title, c.Column, c.Tag, c.Assignee, c.Text]).ToList();
		var columns = Columns.ToDictionary(c => c.Id, c => (object?)new { count = CardsIn(c).Count(), limit = c.Limit });
		return Page("kanban", ["Title", "Column", "Tag", "Assignee", "Text"], rows, offset, limit, new() { ["columns"] = columns });
	}
}

/// <summary>A card of a <see cref="KanbanBoard"/>.</summary>
public class KanbanCardEventArgs(KanbanCard card) : EventArgs
{
	public KanbanCard Card { get; } = card;
}

/// <summary>A card moved to another column.</summary>
public sealed class KanbanCardMovedEventArgs(KanbanCard card, string from, string to) : KanbanCardEventArgs(card)
{
	public string From { get; } = from;

	public string To { get; } = to;
}
