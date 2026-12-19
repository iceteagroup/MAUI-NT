// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>A row of a <see cref="SuggestionList"/>: the text, an optional detail under it and a hint on the right (a shortcut).</summary>
/// <param name="Text">The text.</param>
/// <param name="Detail">The detail, or null.</param>
/// <param name="Hint">The text on the right, or null.</param>
/// <param name="Item">The item behind the row.</param>
public sealed record SuggestionRow(string Text, string? Detail = null, string? Hint = null, object? Item = null);

/// <summary>
/// The drawn list of the <see cref="AutoSuggestBox"/> and the <see cref="CommandPalette"/>: rows with the matching text in
/// bold, a highlighted row (hover or keys), a click picks a row. Palette names <c>Suggestions.Background</c>,
/// <c>Suggestions.Highlight</c>, <c>Suggestions.Text</c>, <c>Suggestions.Muted</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(false)]
public partial class SuggestionList : ModernView, IAutomationData
{
	IReadOnlyList<SuggestionRow> _rows = [];
	int _highlighted = -1;

	/// <summary>Gets or sets the rows.</summary>
	public IReadOnlyList<SuggestionRow> Rows
	{
		get => _rows;
		set
		{
			_rows = value;
			_highlighted = value.Count > 0 ? 0 : -1;
			InvalidateMeasure();
			Refresh();
		}
	}

	/// <summary>Gets or sets the text shown in bold where a row contains it.</summary>
	public string? Match { get; set; }

	/// <summary>Gets or sets the text shown when there are no rows.</summary>
	public string? EmptyText { get; set; }

	/// <summary>Gets or sets the most rows shown.</summary>
	public int MaxRows { get; set; } = 8;

	/// <summary>Gets or sets the highlighted row, -1 for none.</summary>
	public int Highlighted
	{
		get => _highlighted;
		set
		{
			_highlighted = _rows.Count == 0 ? -1 : Math.Clamp(value, 0, Math.Min(_rows.Count, MaxRows) - 1);
			Refresh();
		}
	}

	/// <summary>Raised when a row is picked.</summary>
	public event EventHandler<SuggestionRow>? RowPicked;

	float RowHeight => _rows.Any(r => r.Detail is not null) ? 48 : 34;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var shown = Math.Min(_rows.Count, MaxRows);
		return new Size(double.IsFinite(widthConstraint) ? widthConstraint : 320, shown == 0 ? (EmptyText is null ? 0 : 40) : shown * RowHeight + 8);
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var text = ModernTones.Text(this, "Suggestions");
		var muted = ModernTones.Muted(this, "Suggestions");
		if (_rows.Count == 0)
		{
			if (EmptyText is not null)
				DrawText(canvas, EmptyText, bounds.X + 14, bounds.Y, 13, muted, height: bounds.Height);
			return;
		}
		var height = RowHeight;
		var highlight = Palette("Suggestions.Highlight", "#EAF0FD", "#2A3448");
		for (var i = 0; i < Math.Min(_rows.Count, MaxRows); i++)
		{
			var row = _rows[i];
			var r = new RectF(bounds.X + 4, bounds.Y + 4 + i * height, bounds.Width - 8, height);
			SetPart($"row:{i}", r);
			if (i == _highlighted)
			{
				canvas.FillColor = highlight;
				canvas.FillRoundedRectangle(r, 6);
			}
			var hintWidth = row.Hint is null ? 0 : MeasureText(row.Hint, 12).Width + 12;
			var textTop = row.Detail is null ? r.Y : r.Y + 6;
			var textHeight = row.Detail is null ? r.Height : 20;
			DrawMatched(canvas, row.Text, r.X + 10, textTop, r.Width - 20 - hintWidth, textHeight, text);
			if (row.Detail is not null)
				DrawText(canvas, Ellipsize(row.Detail, 12, FontWeights.Regular, r.Width - 20 - hintWidth), r.X + 10, r.Y + 25, 12, muted, height: 18);
			if (row.Hint is not null)
			{
				var hint = new RectF(r.Right - hintWidth - 6, r.Center.Y - 10, hintWidth, 20);
				canvas.StrokeColor = ModernTones.Border(this, "Suggestions");
				canvas.DrawRoundedRectangle(hint, 4);
				DrawText(canvas, row.Hint, hint.X + 6, hint.Y, 12, muted, height: hint.Height);
			}
		}
	}

	void DrawMatched(ICanvas canvas, string value, float x, float y, float width, float height, Color color)
	{
		value = Ellipsize(value, 14, FontWeights.Regular, width);
		var at = string.IsNullOrEmpty(Match) ? -1 : value.IndexOf(Match, StringComparison.OrdinalIgnoreCase);
		if (at < 0)
		{
			DrawText(canvas, value, x, y, 14, color, height: height);
			return;
		}
		var before = value[..at];
		var match = value.Substring(at, Match!.Length);
		var after = value[(at + match.Length)..];
		DrawText(canvas, before, x, y, 14, color, height: height);
		x += MeasureText(before, 14).Width;
		DrawText(canvas, match, x, y, 14, color, FontWeights.Bold, height: height);
		x += MeasureText(match, 14, FontWeights.Bold).Width;
		DrawText(canvas, after, x, y, 14, color, height: height);
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part is not null && part.StartsWith("row:", StringComparison.Ordinal) && int.TryParse(part.AsSpan(4), out var index) && index < _rows.Count)
			Pick(index);
	}

	/// <summary>Picks a row (as a click).</summary>
	public void Pick(int index)
	{
		_highlighted = index;
		RowPicked?.Invoke(this, _rows[index]);
	}

	/// <summary>Picks the highlighted row; false when there is none.</summary>
	public bool PickHighlighted()
	{
		if (_highlighted < 0 || _highlighted >= _rows.Count)
			return false;
		Pick(_highlighted);
		return true;
	}

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("pick", "Picks a row by its text or index.", Param("value", typeof(object), "The row's text or index."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (action != "pick")
			return base.InvokeAutomation(action, arguments);
		var index = IndexOf(_rows, arguments.GetValueOrDefault("value"), r => r.Text);
		var row = _rows[index];
		Pick(index);
		return Report(("picked", row.Text));
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit) => new(
		["text", "detail", "hint"],
		_rows.Skip(offset).Take(limit).Select(r => (IReadOnlyList<object?>)[r.Text, r.Detail, r.Hint]).ToList(),
		_rows.Count)
	{
		Details = new Dictionary<string, object?> { ["kind"] = "suggestions", ["highlighted"] = _highlighted >= 0 && _highlighted < _rows.Count ? _rows[_highlighted].Text : null },
	};
}
