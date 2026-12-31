// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Modern;
using Microsoft.Maui;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace MauiNt.Suite;

public sealed partial class TreeSurface
{
	const double RowPadding = 4;
	const double ExpanderSize = 24;
	const double BoxSize = 18;
	const double IconSize = 18;
	const double Gap = 8;

	/// <summary>Where the parts of a row begin, from the side where text begins.</summary>
	internal readonly record struct RowParts(double Expander, double Box, double Content, double Icon, double Text, double End);

	readonly Dictionary<TreeNode, (object Key, TextLayout Layout)> _texts = new(ReferenceEqualityComparer.Instance);
	readonly MgGraphicsCanvas _graphics = new();
	bool _spinning;
	double _spin;

	internal RowParts PartsOf(TreeNode node)
	{
		// Deep down on a narrow screen the text keeps some room.
		var indent = Math.Max(0, Math.Min(node.RowLevel * _tree.Indent, Width - 140));
		var expander = RowPadding + indent;
		var box = expander + ExpanderSize;
		var content = _tree.CheckBoxes ? box + BoxSize + Gap : box;
		var hasIcon = _tree.ItemTemplate is null && ModernIcon.Has(node.Icon, _iconLoaded);
		return new RowParts(expander, box, content, content, hasIcon ? content + IconSize + Gap : content + 2, Width - RowPadding - 6);
	}

	/// <summary>A rectangle on the other side when the tree runs from right to left.</summary>
	Rect Place(double x, double y, double width, double height) => new(IsRightToLeft ? Width - x - width : x, y, width, height);

	Rect RowRect(TreeNode node) => new(RowPadding, TopOf(node) + 1, Math.Max(0, Width - (2 * RowPadding)), RowHeight - 2);

	Rect ExpanderRect(TreeNode node, RowParts parts) => Place(parts.Expander, TopOf(node) + ((RowHeight - ExpanderSize) / 2), ExpanderSize, ExpanderSize);

	Rect BoxRect(TreeNode node, RowParts parts) => Place(parts.Box, TopOf(node) + ((RowHeight - BoxSize) / 2), BoxSize, BoxSize);

	Color Palette(string name, string light, string dark, string? token) => ModernTheme.Get(_tree, "TreeView." + name, light, dark, token);

	Color TextColor => _tree.TextColor ?? Palette("Text", "#14213A", "#E6EAF2", "ViewForeground");

	Color Muted => Palette("Muted", "#5D6A85", "#A3AEC6", "MutedForeground");

	Color Accent => Palette("Accent", "#4F46E5", "#7C75FF", "Accent");

	Color SelectedBack => Palette("Selected", "#E4E3FF", "#3A3D73", "AccentSoft");

	/// <summary>The theme's, as long as it can be read on the selection: an accent on its own light shade often can't.</summary>
	Color SelectedText
	{
		get
		{
			var color = Palette("SelectedText", "#1D1B5E", "#EDEEFF", "OnAccentSoft");
			return Contrast(color, SelectedBack) >= 4.5 ? color : TextColor;
		}
	}

	/// <summary>How well one color shows on another one, from 1 to 21 (WCAG 2).</summary>
	static double Contrast(Color a, Color b)
	{
		static double Linear(float value) => value <= 0.04045f ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
		static double Light(Color color) => (0.2126 * Linear(color.Red)) + (0.7152 * Linear(color.Green)) + (0.0722 * Linear(color.Blue));
		var (x, y) = (Light(a), Light(b));
		return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
	}

	Color HoverBack => Palette("Hover", "#F0F1F6", "#2B303A", "HoverBackground");

	Color LineColor => Palette("Line", "#5D6A85", "#A3AEC6", "MutedForeground");

	Color MatchBack => Palette("Match", "#FFE08A", "#6B5510", null);

	static RenderPaint Fill(Color color, double opacity = 1) => new() { IsAntialias = true, Color = color.ToRender().WithOpacity(opacity) };

	static RenderPaint Stroke(Color color, double width, double opacity = 1) => new()
	{
		IsAntialias = true,
		Style = RenderPaintStyle.Stroke,
		Color = color.ToRender().WithOpacity(opacity),
		StrokeWidth = (float)width,
		StrokeCap = RenderStrokeCap.Round,
		StrokeJoin = RenderStrokeJoin.Round,
	};

	static void Polyline(MgCanvas canvas, RenderPaint paint, params ReadOnlySpan<Point> points)
	{
		var path = new RenderPath();
		path.MoveTo((float)points[0].X, (float)points[0].Y);
		foreach (var point in points[1..])
			path.LineTo((float)point.X, (float)point.Y);
		canvas.DrawPath(path, paint);
	}

	protected override bool DrawsDefaultFocusRing => false;

	protected override bool DrawsPointerState => false;

	protected override void OnDraw(MgCanvas canvas)
	{
		var rows = _tree.Rows;
		var (first, end) = InView;
		if (Width <= 0 || Height <= 0 || first == end)
			return;
		var save = canvas.Save();
		canvas.ClipRect(Bounds.ToRenderRect());
		_graphics.Canvas = canvas;
		var loading = false;
		try
		{
			if (_tree.ShowLines)
				DrawLines(canvas, first, end);
			for (var i = first; i < end; i++)
			{
				DrawRow(canvas, rows[i]);
				loading |= rows[i].IsLoading;
			}
		}
		finally
		{
			_graphics.Canvas = null;
			canvas.RestoreToCount(save);
		}
		if (_texts.Count > (end - first) * 4)
		{
			foreach (var node in _texts.Keys.Where(n => !_tree.IsRow(n) || n.Row < first || n.Row >= end).ToList())
				_texts.Remove(node);
		}
		if (loading && !_spinning && !MgAccessibilitySettings.ReduceMotion)
		{
			_spinning = true;
			RequestAnimationFrame(Spin);
		}
	}

	void Spin(TimeSpan now)
	{
		_spinning = false;
		_spin = now.TotalMilliseconds * 0.36 % 360;
		// The next frame asks for the one after it while a row is loading.
		Invalidate();
	}

	void DrawRow(MgCanvas canvas, TreeNode node)
	{
		var enabled = _tree.IsEnabled && node.IsEnabled;
		var opacity = enabled ? 1 : 0.45;
		var parts = PartsOf(node);
		var row = RowRect(node);
		var radius = Math.Min(6, MgTheme.Current.CornerRadius);
		if (node.Selected)
			canvas.DrawRoundRect(MgPaints.RoundRect(row, radius), Fill(SelectedBack, IsFocused || IsEditing ? 1 : 0.75));
		else if (_hover == node && enabled && !_dragging)
			canvas.DrawRoundRect(MgPaints.RoundRect(row, radius), Fill(HoverBack));
		if (_byKeyboard && IsFocused && _tree.Current == node)
			canvas.DrawRoundRect(MgPaints.RoundRect(row.Inflate(-0.75, -0.75), radius), Stroke(Accent, 1.5));

		if (node.IsLoading)
		{
			var spinner = ExpanderRect(node, parts).Inflate(-6, -6);
			canvas.DrawOval(spinner.ToRenderRect(), Stroke(Muted, 2, 0.25));
			var arc = new RenderPath();
			arc.AddArc(spinner.ToRenderRect(), (float)_spin, 100);
			canvas.DrawPath(arc, Stroke(Accent, 2));
		}
		else if (node.HasChildren)
			DrawExpander(canvas, node, ExpanderRect(node, parts), opacity);

		if (_tree.CheckBoxes)
			DrawBox(canvas, node, BoxRect(node, parts), opacity);
		if (_tree.ItemTemplate is not null || _edited == node)
			return;

		var color = node.Selected ? SelectedText : TextColor;
		if (parts.Text > parts.Icon + IconSize)
		{
			var icon = Place(parts.Icon, TopOf(node) + ((RowHeight - IconSize) / 2), IconSize, IconSize);
			ModernIcon.Draw(_graphics, node.Icon, icon, ModernTheme.WithOpacity(node.Selected ? SelectedText : Muted, opacity), _iconLoaded);
		}
		var width = Math.Max(0, parts.End - parts.Text);
		if (width <= 0 || node.Text.Length == 0)
			return;
		var layout = LayoutOf(node, color, width);
		var place = Place(parts.Text, TopOf(node) + ((RowHeight - layout.Size.Height) / 2), width, layout.Size.Height);
		layout.Draw(canvas, (float)place.X, (float)place.Y, (float)width, (float)opacity);
	}

	TextLayout LayoutOf(TreeNode node, Color color, double width)
	{
		var (text, filter) = (node.Text, _tree.FilterText);
		var match = !string.IsNullOrEmpty(filter) && node.Filtered == TreeNode.FilterState.Match;
		var key = (text, color, width, TextSize, _tree.FontFamily, match ? filter : null, IsRightToLeft, (MgFonts.Generation, MgAccessibilitySettings.TextScale, MgAccessibilitySettings.BoldText), match ? MatchBack : null);
		if (_texts.TryGetValue(node, out var known) && key.Equals(known.Key))
			return known.Layout;
		// One line, whatever the text has in it.
		var line = text.ReplaceLineEndings(" ");
		var style = new TextStyle { FontFamily = string.IsNullOrEmpty(_tree.FontFamily) ? ModernTheme.FontFamily : _tree.FontFamily, FontSize = (float)TextSize, Color = color.ToRender() };
		var spans = new List<TextSpan>();
		if (match && TreeView.Find(line, filter!) is { Index: >= 0, Length: > 0 } found)
		{
			var marked = style with { BackgroundColor = MatchBack.ToRender(), Color = ModernTheme.OnColor(MatchBack).ToRender() };
			spans.Add(new TextSpan(line[..found.Index], style));
			spans.Add(new TextSpan(line.Substring(found.Index, found.Length), marked));
			spans.Add(new TextSpan(line[(found.Index + found.Length)..], style));
			spans.RemoveAll(s => s.Text.Length == 0);
		}
		else
			spans.Add(new TextSpan(line, style));
		var layout = new TextLayout(spans, new TextLayoutOptions { MaxWidth = (float)width, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation, IsRightToLeft = IsRightToLeft }, style);
		_texts[node] = (key, layout);
		return layout;
	}

	void DrawExpander(MgCanvas canvas, TreeNode node, Rect bounds, double opacity)
	{
		var (x, y) = (bounds.Center.X, bounds.Center.Y);
		if (node.LoadError is not null)
		{
			// It couldn't be loaded: an exclamation mark, and a click tries again.
			var danger = Palette("Error", "#C4162C", "#FB7185", "Danger");
			canvas.DrawCircle((float)x, (float)y, 7.5f, Stroke(danger, 1.4, opacity));
			Polyline(canvas, Stroke(danger, 1.6, opacity), new Point(x, y - 3.4), new Point(x, y + 0.6));
			canvas.DrawCircle((float)x, (float)y + 3.3f, 1, Fill(danger, opacity));
			return;
		}
		var paint = Stroke(_hover == node && _hoverExpander ? Accent : Muted, 1.6, opacity);
		var side = IsRightToLeft ? -1 : 1;
		if (_tree.ShowsChildren(node))
			Polyline(canvas, paint, new Point(x - 4, y - 2), new Point(x, y + 2), new Point(x + 4, y - 2));
		else
			Polyline(canvas, paint, new Point(x - (2 * side), y - 4), new Point(x + (2 * side), y), new Point(x - (2 * side), y + 4));
	}

	void DrawBox(MgCanvas canvas, TreeNode node, Rect bounds, double opacity)
	{
		var radius = 4;
		if (node.IsChecked == false)
		{
			canvas.DrawRoundRect(MgPaints.RoundRect(bounds, radius), Fill(Palette("CheckBack", "#FFFFFF", "#1E222A", "CheckBackground"), opacity));
			canvas.DrawRoundRect(MgPaints.RoundRect(bounds.Inflate(-0.5, -0.5), radius), Stroke(Palette("CheckBorder", "#8390A8", "#8D99AE", "CheckBorder"), 1, opacity));
			return;
		}
		canvas.DrawRoundRect(MgPaints.RoundRect(bounds, radius), Fill(Accent, opacity));
		var mark = Stroke(ModernTheme.OnColor(Accent), 2, opacity);
		var (x, y) = (bounds.X, bounds.Y);
		if (node.IsChecked is null)
			Polyline(canvas, mark, new Point(x + 5, y + 9), new Point(x + 13, y + 9));
		else
			Polyline(canvas, mark, new Point(x + 4.5, y + 9.5), new Point(x + 7.7, y + 12.6), new Point(x + 13.5, y + 5.8));
	}

	void DrawLines(MgCanvas canvas, int first, int end)
	{
		var paint = Stroke(LineColor, 1, 0.5);
		// (rows meet without a dot)
		paint.StrokeCap = RenderStrokeCap.Butt;
		var (rows, height) = (_tree.Rows, RowHeight);
		// How far down each level's line goes: found from the last row up. Below the view only the levels that are open matter.
		var open = new HashSet<int>();
		var level = int.MaxValue;
		for (var i = end; i < rows.Count && level > 0 && i < end + 2000; i++)
		{
			if (rows[i].RowLevel < level || i == end)
			{
				level = rows[i].RowLevel;
				open.Add(level);
			}
			else if (rows[i].RowLevel == level)
				open.Add(level);
		}
		double X(int l) => Math.Max(0, Math.Min(l * _tree.Indent, Width - 140)) + RowPadding + (ExpanderSize / 2);
		void Line(double x1, double y1, double x2, double y2)
		{
			if (IsRightToLeft)
				(x1, x2) = (Width - x1, Width - x2);
			canvas.DrawLine((float)x1, (float)y1, (float)x2, (float)y2, paint);
		}
		for (var i = end - 1; i >= first; i--)
		{
			var node = rows[i];
			var top = Math.Round(TopOf(node));
			var middle = Math.Round(top + (height / 2)) + 0.5;
			open.RemoveWhere(l => l > node.RowLevel);
			if (node.RowLevel > 0)
			{
				for (var l = 1; l <= node.RowLevel; l++)
				{
					var x = Math.Round(X(l - 1)) + 0.5;
					if (l < node.RowLevel ? open.Contains(l) : true)
						Line(x, top, x, l < node.RowLevel || open.Contains(l) ? top + height : middle);
				}
				var from = Math.Round(X(node.RowLevel - 1)) + 0.5;
				Line(from, middle, X(node.RowLevel) - (node.HasChildren ? 8 : 0), middle);
			}
			open.Add(node.RowLevel);
		}
	}

	protected override void OnDrawOverlay(MgCanvas canvas)
	{
		if (_dragging)
			DrawDrag(canvas);
		base.OnDrawOverlay(canvas);
	}

	void DrawDrag(MgCanvas canvas)
	{
		if (_drop is { } drop)
		{
			var y = TopOf(drop.Target);
			if (drop.Position == TreeDropPosition.Into)
				canvas.DrawRoundRect(MgPaints.RoundRect(RowRect(drop.Target), Math.Min(6, MgTheme.Current.CornerRadius)), Stroke(Accent, 2));
			else
			{
				if (drop.Position == TreeDropPosition.After)
					y += RowHeight;
				y = Math.Clamp(y, 2, Height - 2);
				var from = PartsOf(drop.Target).Expander + 8;
				var line = Place(from, y - 1, Math.Max(0, Width - from - RowPadding), 2);
				canvas.DrawRect(line.ToRenderRect(), Fill(Accent));
				canvas.DrawCircle((float)(IsRightToLeft ? line.Right : line.X), (float)y, 4, Fill(Accent));
			}
		}
		if (_dragged.Count == 0)
			return;
		var text = _dragged.Count == 1 ? _dragged[0].Text : SuiteText.Format("Nodes", _dragged.Count);
		var back = Palette("DragBack", "#FFFFFF", "#2B303A", "PopupBackground");
		var layout = new TextLayout(text.ReplaceLineEndings(" "), new TextStyle { FontFamily = ModernTheme.FontFamily, FontSize = (float)TextSize, Color = TextColor.ToRender() },
			new TextLayoutOptions { MaxWidth = 220, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation });
		var width = layout.Size.Width + 20;
		var x = Math.Clamp(IsRightToLeft ? _dragPosition.X - 14 - width : _dragPosition.X + 14, 2, Math.Max(2, Width - width - 2));
		var pill = new Rect(x, _dragPosition.Y + 8, width, layout.Size.Height + 10);
		canvas.DrawRoundRect(MgPaints.RoundRect(pill, 6), Fill(back, 0.96));
		canvas.DrawRoundRect(MgPaints.RoundRect(pill.Inflate(-0.5, -0.5), 6), Stroke(_drop is null ? LineColor : Accent, 1, _drop is null ? 0.5 : 1));
		layout.Draw(canvas, (float)pill.X + 10, (float)pill.Y + 5, (float)layout.Size.Width + 1, _drop is null ? 0.6f : 1);
	}
}
