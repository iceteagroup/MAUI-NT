// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Modern;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace MauiNt.Suite;

/// <summary>What a <see cref="LookupPart"/> is: the first ones are in the field, the others below the list.</summary>
enum LookupPartKind
{
	/// <summary>Opens the list.</summary>
	Button,

	/// <summary>Selects nothing.</summary>
	Clear,

	/// <summary>A selected item in a box of its own, with a cross that takes it away.</summary>
	Token,

	/// <summary>How many have no place.</summary>
	More,

	/// <summary>The texts or the number of all.</summary>
	Summary,

	/// <summary>Takes all that was found.</summary>
	All,

	/// <summary>Shows only what is selected.</summary>
	Selected,

	/// <summary>Makes an item of what was written.</summary>
	New,

	/// <summary>Changes the size of the list.</summary>
	Grip,
}

/// <summary>A small thing in a <see cref="LookupBox"/> or below its list that can be clicked.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Bounds">Where it is, as it is seen.</param>
/// <param name="Text">What is written on it.</param>
/// <param name="Index">The place among the selected items, for a token.</param>
readonly record struct LookupPart(LookupPartKind Kind, Rect Bounds, string Text = "", int Index = -1)
{
	internal const double CloseWidth = 20;

	/// <summary>Whether its text is cut off.</summary>
	internal bool IsCut { get; init; }

	/// <summary>Whether it has a cross that takes the item away.</summary>
	internal bool HasClose { get; init; }

	/// <summary>The check mark of <see cref="LookupPartKind.All"/>.</summary>
	internal bool? State { get; init; }

	internal bool IsInField => Kind <= LookupPartKind.Summary;

	internal Rect CloseBounds(bool rightToLeft) => new(rightToLeft ? Bounds.X : Bounds.Right - CloseWidth, Bounds.Y, CloseWidth, Bounds.Height);

	/// <summary>What a screen reader calls it.</summary>
	internal string SpokenName(LookupBox owner) => Kind switch
	{
		LookupPartKind.Button => SuiteText.Get(owner.IsDropDownOpen ? "Lookup_Close" : "Lookup_Open"),
		LookupPartKind.Clear => SuiteText.Get("Lookup_Clear"),
		LookupPartKind.More => SuiteText.Format("Lookup_Selected", owner.SelectedCount),
		_ => Text,
	};
}

/// <summary>Measures and draws the parts of a <see cref="LookupBox"/>.</summary>
sealed class LookupPainter(LookupBox owner)
{
	const double Pad = 7;

	readonly Dictionary<string, TextLayout> _texts = [];
	TextStyle? _style;

	/// <summary>The style of the texts. Another one forgets what was measured.</summary>
	internal TextStyle Style
	{
		get
		{
			var style = new TextStyle
			{
				FontFamily = string.IsNullOrEmpty(owner.FontFamily) ? null : owner.FontFamily,
				FontSize = owner.FontSize > 0 && double.IsFinite(owner.FontSize) ? (float)owner.FontSize : MgTheme.Current.FontSize,
			};
			if (style == _style)
				return style;
			_texts.Clear();
			return _style = style;
		}
	}

	internal void Forget() => _texts.Clear();

	internal double LineHeight => Math.Ceiling(LayoutOf("Xg").Size.Height);

	TextLayout LayoutOf(string text)
	{
		var style = Style;
		if (_texts.Count > 500)
			_texts.Clear();
		// (nobody reads more on a line, and measuring has its price)
		var cut = text.Length > 300 ? text[..300] : text;
		return _texts.TryGetValue(cut, out var known) ? known
			: _texts[cut] = new TextLayout(Isolated(cut.ReplaceLineEndings(" ")), style, new TextLayoutOptions { MaxLines = 1, LineBreakMode = LineBreakMode.NoWrap, IsRightToLeft = IsRightToLeft });
	}

	/// <summary>A text has the direction of its first letter: from right to left, the quotes of "Add 'Max'" would be at the wrong ends.</summary>
	string Isolated(string text) => IsRightToLeft ? "\u2068" + text + "\u2069" : text;

	bool _rightToLeft;

	internal bool IsRightToLeft
	{
		get => _rightToLeft;
		set
		{
			if (_rightToLeft == value)
				return;
			_rightToLeft = value;
			_texts.Clear();
		}
	}

	static double Lead(LookupPartKind kind) => kind == LookupPartKind.All ? TreeDataGridSurface.BoxSize + 6 : 0;

	/// <summary>The width that shows all of a text.</summary>
	internal double WidthOf(LookupPartKind kind, string text, bool closes = false)
		=> Math.Ceiling(LayoutOf(text).Size.Width) + (kind == LookupPartKind.Summary ? 4 : Pad * 2) + Lead(kind) + (closes ? LookupPart.CloseWidth - Pad + 2 : 0);

	internal Color Accent => ModernTheme.Get(owner, "LookupBox.Accent", "#4F46E5", "#7C75FF", "Accent");

	internal Color Popup => ModernTheme.Get(owner, "LookupBox.Popup", "#FFFFFF", "#1E222A", "PopupBackground");

	internal static Color Ink(LookupBox owner) => owner.TextColor ?? MgTheme.Current.OnSurface.ToMauiColor();

	/// <param name="canvas">Where it is drawn.</param>
	/// <param name="part">What is drawn.</param>
	/// <param name="hot">Whether the mouse is over it.</param>
	/// <param name="hotClose">Whether the mouse is over its cross.</param>
	/// <param name="opacity">Less for a field that is off.</param>
	internal void Draw(MgCanvas canvas, LookupPart part, bool hot, bool hotClose, double opacity)
	{
		var all = part.Bounds;
		if (all.Width < 1 || all.Height < 1)
			return;
		var (ink, accent) = (Ink(owner), Accent);
		Color? fill = null;
		var current = part.Kind == LookupPartKind.Token && part.Index == owner.CurrentToken && owner.Field?.IsFocused == true;
		switch (part.Kind)
		{
			case LookupPartKind.Token:
				fill = ModernTheme.Find(owner, "LookupBox.Token") ?? ModernTheme.WithOpacity(accent, current ? 0.4 : hot ? 0.28 : 0.18);
				break;
			case LookupPartKind.More:
				fill = ModernTheme.WithOpacity(ink, hot ? 0.18 : 0.09);
				break;
			case LookupPartKind.Selected when owner.ShowsSelectedOnly:
				fill = ModernTheme.WithOpacity(accent, 0.28);
				break;
			case LookupPartKind.Summary or LookupPartKind.Grip:
				break;
			default:
				fill = hot ? ModernTheme.WithOpacity(ink, 0.09) : null;
				break;
		}
		if (fill is not null)
			canvas.DrawRoundRect(MgPaints.RoundRect(all, 5), TreeDataGridSurface.Fill(fill, opacity));
		if (current)
			canvas.DrawRoundRect(MgPaints.RoundRect(all.Inflate(-0.75, -0.75), 4.5), TreeDataGridSurface.Stroke(accent, 1.5, opacity));
		var middle = all.Center;
		switch (part.Kind)
		{
			case LookupPartKind.Button:
				TreeDataGridSurface.Chevron(canvas, TreeDataGridSurface.Stroke(ink, 1.6, 0.75 * opacity), middle, 4.5, down: !owner.IsDropDownOpen);
				return;
			case LookupPartKind.Clear:
				Cross(canvas, middle, ink, (hot ? 1 : 0.7) * opacity);
				return;
			case LookupPartKind.Grip:
				for (var i = 1; i <= 3; i++)
				{
					var from = (i * 3.5) + 1;
					var (x, side) = IsRightToLeft ? (all.X, 1) : (all.Right, -1);
					TreeDataGridSurface.Polyline(canvas, TreeDataGridSurface.Stroke(ink, 1.2, 0.5), new Point(x + (side * from), all.Bottom - 3), new Point(x + (side * 3), all.Bottom - from));
				}
				return;
		}
		if (part.HasClose)
		{
			var cross = part.CloseBounds(IsRightToLeft).Center;
			if (hotClose)
				canvas.DrawRoundRect(MgPaints.RoundRect(new Rect(cross.X - 8, cross.Y - 8, 16, 16), 4), TreeDataGridSurface.Fill(ink, 0.18));
			Cross(canvas, cross, ink, (hotClose ? 1 : 0.7) * opacity);
		}
		var (before, after) = ((part.Kind == LookupPartKind.Summary ? 2 : Pad) + Lead(part.Kind), part.HasClose ? LookupPart.CloseWidth : part.Kind == LookupPartKind.Summary ? 0 : Pad);
		if (part.Kind == LookupPartKind.All)
			TreeDataGridSurface.DrawBox(canvas, new Rect(IsRightToLeft ? all.Right - Pad - TreeDataGridSurface.BoxSize : all.X + Pad, Math.Round(middle.Y - (TreeDataGridSurface.BoxSize / 2)), TreeDataGridSurface.BoxSize, TreeDataGridSurface.BoxSize),
				part.State, hot, opacity, owner.List.CheckColors);
		var room = all.Width - before - after;
		if (room <= 1 || part.Text.Length == 0)
			return;
		var layout = LayoutOf(part.Text);
		if (layout.Size.Width > room + 1)
			layout = new TextLayout(layout.Text, Style, new TextLayoutOptions { MaxWidth = (float)room, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation, IsRightToLeft = IsRightToLeft });
		var left = IsRightToLeft ? all.Right - before - layout.Size.Width : all.X + before;
		layout.Draw(canvas, (float)left, (float)(middle.Y - (layout.Size.Height / 2)), (float)layout.Size.Width, ink.ToRender(), (float)opacity);
	}

	static void Cross(MgCanvas canvas, Point middle, Color color, double opacity)
	{
		var paint = TreeDataGridSurface.Stroke(color, 1.3, opacity);
		TreeDataGridSurface.Polyline(canvas, paint, new Point(middle.X - 3.2, middle.Y - 3.2), new Point(middle.X + 3.2, middle.Y + 3.2));
		TreeDataGridSurface.Polyline(canvas, paint, new Point(middle.X - 3.2, middle.Y + 3.2), new Point(middle.X + 3.2, middle.Y - 3.2));
	}
}
