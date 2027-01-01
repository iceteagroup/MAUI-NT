// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Globalization;
using MauiNt.Modern;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace MauiNt.Suite;

// Drawing: every cell and header that isn't a view of a template.
public sealed partial class TreeDataGridSurface
{
	readonly record struct TextKey(string Text, double Width, FontAttributes Font, bool Wraps, bool Trims);

	readonly Dictionary<(TreeDataGridRow? Row, TreeDataGridColumn Column), (TextKey Key, TextLayout Whole, TextLayout Shown)> _texts = [];
	readonly MgGraphicsCanvas _graphics = new();
	(int Generation, double Scale, bool Bold, string Family) _fonts;

	/// <summary>The colors of one drawing: of the application, of the theme, or mixed from those that every theme has.</summary>
	sealed class Palette
	{
		readonly TreeDataGrid _grid;
		internal readonly Color Back, Text, Muted, Line, Header, HeaderText, HeaderHover, Alternating, Hover, Selected, SelectedText, Accent, Error, CheckBack, CheckBorder;

		internal Palette(TreeDataGrid grid)
		{
			_grid = grid;
			var dark = ModernTheme.IsDark;
			Back = grid.BackgroundColor is { Alpha: >= 1 } own ? own : grid.OwnBack ?? Get("Back", "#FFFFFF", "#1E222A", "ViewBackground");
			Text = grid.TextColor ?? Get("Text", "#14213A", "#E6EAF2", "ViewForeground");
			Muted = Get("Muted", "#5D6A85", "#A3AEC6", "MutedForeground");
			Accent = Get("Accent", "#4F46E5", "#7C75FF", "Accent");
			Line = Find("Line") ?? Mix(Text, Back, dark ? 0.16 : 0.11);
			Header = Find("Header") ?? Mix(Text, Back, dark ? 0.07 : 0.04);
			HeaderText = Find("HeaderText") ?? Mix(Text, Back, 0.85);
			HeaderHover = Find("HeaderHover") ?? Mix(Text, Back, dark ? 0.14 : 0.1);
			Alternating = grid.AlternatingRowColor ?? Find("Alternating") ?? Mix(Text, Back, dark ? 0.045 : 0.03);
			Hover = Get("Hover", "#F0F1F6", "#2B303A", "HoverBackground");
			Selected = Get("Selected", "#E4E3FF", "#3A3D73", "AccentSoft");
			// The theme's, as long as it can be read on the selection: an accent on its own light shade often can't.
			var selected = Get("SelectedText", "#1D1B5E", "#EDEEFF", "OnAccentSoft");
			SelectedText = Contrast(selected, Mix(Selected, Back, Selected.Alpha)) >= 4.5 ? selected : Text;
			Error = Get("Error", "#C4162C", "#FB7185", "Danger");
			CheckBack = Get("CheckBack", "#FFFFFF", "#1E222A", "CheckBackground");
			CheckBorder = Get("CheckBorder", "#8390A8", "#8D99AE", "CheckBorder");
		}

		Color? Find(string name) => ModernTheme.Find(_grid, "TreeDataGrid." + name);

		internal Color Get(string name, string light, string dark, string? token) => ModernTheme.Get(_grid, "TreeDataGrid." + name, light, dark, token);
	}

	Palette? _palette;

	internal static Color Mix(Color over, Color under, double part)
	{
		var (a, b) = ((float)part, 1 - (float)part);
		return new Color((over.Red * a) + (under.Red * b), (over.Green * a) + (under.Green * b), (over.Blue * a) + (under.Blue * b), 1);
	}

	/// <summary>How well one color shows on another one, from 1 to 21 (WCAG 2).</summary>
	static double Contrast(Color a, Color b)
	{
		static double Linear(float value) => value <= 0.04045f ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
		static double Light(Color color) => (0.2126 * Linear(color.Red)) + (0.7152 * Linear(color.Green)) + (0.0722 * Linear(color.Blue));
		var (x, y) = (Light(a), Light(b));
		return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
	}

	internal static RenderPaint Fill(Color color, double opacity = 1) => new() { IsAntialias = true, Color = color.ToRender().WithOpacity(opacity) };

	/// <summary>For what lies on whole pixels beside others: without soft edges.</summary>
	internal static RenderPaint Flat(Color color) => new() { Color = color.ToRender() };

	internal static RenderPaint Stroke(Color color, double width, double opacity = 1) => new()
	{
		IsAntialias = true,
		Style = RenderPaintStyle.Stroke,
		Color = color.ToRender().WithOpacity(opacity),
		StrokeWidth = (float)width,
		StrokeCap = RenderStrokeCap.Round,
		StrokeJoin = RenderStrokeJoin.Round,
	};

	internal static void Polyline(MgCanvas canvas, RenderPaint paint, params ReadOnlySpan<Point> points)
	{
		var path = new RenderPath();
		path.MoveTo((float)points[0].X, (float)points[0].Y);
		foreach (var point in points[1..])
			path.LineTo((float)point.X, (float)point.Y);
		canvas.DrawPath(path, paint);
	}

	internal static void Chevron(MgCanvas canvas, RenderPaint paint, Point center, double size, bool down)
		=> Polyline(canvas, paint, new Point(center.X - size, center.Y + (down ? -size / 2 : size / 2)), new Point(center.X, center.Y + (down ? size / 2 : -size / 2)), new Point(center.X + size, center.Y + (down ? -size / 2 : size / 2)));

	// ── Texts ─

	TextStyle StyleOf(FontAttributes font) => new()
	{
		FontFamily = string.IsNullOrEmpty(_grid.FontFamily) ? ModernTheme.FontFamily : _grid.FontFamily,
		FontSize = (float)TextSize,
		FontWeight = font.HasFlag(FontAttributes.Bold) ? 600 : 400,
		Italic = font.HasFlag(FontAttributes.Italic),
	};

	/// <summary>A text for a width, kept until it is another one: drawing it again costs little.</summary>
	TextLayout LayoutOf((TreeDataGridRow?, TreeDataGridColumn) place, TextKey key)
	{
		var fonts = (MgFonts.Generation, MgAccessibilitySettings.TextScale, MgAccessibilitySettings.BoldText, ModernTheme.FontFamily);
		if (!fonts.Equals(_fonts))
		{
			_fonts = fonts;
			_texts.Clear();
		}
		var had = _texts.TryGetValue(place, out var known) && known.Key with { Width = key.Width } == key;
		if (had && known.Key.Width == key.Width)
			return known.Shown;
		if (key.Wraps)
		{
			var wrapped = new TextLayout(key.Text, StyleOf(key.Font), new TextLayoutOptions { MaxWidth = (float)key.Width, LineBreakMode = LineBreakMode.WordWrap, IsRightToLeft = IsRightToLeft });
			_texts[place] = (key, wrapped, wrapped);
			return wrapped;
		}
		var whole = had ? known.Whole : new TextLayout(key.Text.ReplaceLineEndings(" "), StyleOf(key.Font), new TextLayoutOptions { MaxLines = 1, LineBreakMode = LineBreakMode.NoWrap, IsRightToLeft = IsRightToLeft });
		var shown = whole.Size.Width <= key.Width + 0.5 || !key.Trims ? whole
			: new TextLayout(key.Text.ReplaceLineEndings(" "), StyleOf(key.Font), new TextLayoutOptions { MaxWidth = (float)key.Width, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation, IsRightToLeft = IsRightToLeft });
		_texts[place] = (key, whole, shown);
		return shown;
	}

	TextLayout TextOf(TreeDataGridRow row, TreeDataGridColumn column, TreeDataGridCellFormattingEventArgs e, double width)
		=> LayoutOf((row, column), new TextKey(e.Text, width, e.FontAttributes ?? column.FontAttributes, column.Definition.WrapsText, column.Definition.TrimsText));

	TextLayout HeaderTextOf(TreeDataGridColumn column, double width) => LayoutOf((null, column), new TextKey(column.Definition.HeaderText, width, FontAttributes.Bold, false, true));

	/// <summary>Where a text begins at its side of a place.</summary>
	double LeftOf(TextLayout layout, Rect place, TreeDataGridTextAlignment alignment)
	{
		var room = place.Width - layout.Size.Width;
		var start = room <= 0 ? 0 : alignment switch { TreeDataGridTextAlignment.Center => room / 2, TreeDataGridTextAlignment.End => room, _ => 0 };
		return IsRightToLeft ? place.Right - start - layout.Size.Width : place.X + start;
	}

	/// <summary>What was searched for, behind its text. Only in texts of one line.</summary>
	void DrawMarks(MgCanvas canvas, TextLayout layout, TreeDataGridColumn column, string text, Rect place)
	{
		if (column.Definition.WrapsText)
			return;
		foreach (var (start, length) in _grid.MarksOf(column, text))
		{
			var (x, y) = (LeftOf(layout, place, column.TextAlignment), place.Y + ((place.Height - 1 - layout.Size.Height) / 2));
			foreach (var mark in layout.SelectionRects(start, start + length, (float)layout.Size.Width))
				canvas.DrawRoundRect(MgPaints.RoundRect(Rect.Intersect(mark.Offset(x, y), place), 2), Fill(_palette!.Accent, 0.28));
		}
	}

	/// <summary>Draws a text at its side of a place.</summary>
	void DrawText(MgCanvas canvas, TextLayout layout, Rect place, TreeDataGridTextAlignment alignment, Color color, double opacity, bool atTop = false)
	{
		var room = place.Width - layout.Size.Width;
		var x = LeftOf(layout, place, alignment);
		var y = atTop ? place.Y : place.Y + ((place.Height - layout.Size.Height) / 2);
		var clips = room < -0.5;
		var save = clips ? canvas.Save() : 0;
		if (clips)
			canvas.ClipRect(place.ToRenderRect());
		layout.Draw(canvas, (float)x, (float)y, (float)layout.Size.Width, color.ToRender(), (float)opacity);
		if (clips)
			canvas.RestoreToCount(save);
	}

	// ── The drawing ─

	protected override bool DrawsDefaultFocusRing => false;

	protected override bool DrawsPointerState => false;

	protected override void OnDraw(MgCanvas canvas)
	{
		if (Width <= 0 || Height <= 0)
			return;
		var colors = _palette = new Palette(_grid);
		var save = canvas.Save();
		canvas.ClipRect(Bounds.ToRenderRect());
		if (Brush.IsNullOrEmpty(_grid.Background) && _grid.BackgroundColor is null)
			canvas.DrawRect(Bounds.ToRenderRect(), Flat(colors.Back));
		_graphics.Canvas = canvas;
		try
		{
			canvas.Save();
			canvas.ClipRect(Body.ToRenderRect());
			for (var i = _firstRow; i <= _lastRow && i < _rows.Count; i++)
				DrawRow(canvas, colors, _rows[i], i);
			if (_rows.Count == 0 && _grid.EmptyText is { Length: > 0 } empty)
			{
				var layout = new TextLayout(empty, StyleOf(FontAttributes.None), new TextLayoutOptions { MaxWidth = (float)Math.Max(1, Width - (CellPadding * 4)), Alignment = TextAlignment.Center, IsRightToLeft = IsRightToLeft });
				layout.Draw(canvas, (float)(CellPadding * 2), (float)(_header + Math.Max(CellPadding, (BodyHeight - layout.Size.Height) / 2)), (float)(Width - (CellPadding * 4)), colors.Muted.ToRender());
			}
			canvas.Restore();
			if (_header > 0)
				DrawHeaders(canvas, colors);
		}
		finally
		{
			_graphics.Canvas = null;
			canvas.RestoreToCount(save);
		}
		if (_texts.Count > ((_lastRow - _firstRow + 2) * Columns.Count * 4) + 100)
		{
			foreach (var key in _texts.Keys.Where(k => k.Row is { } row && (row.Index < _firstRow || row.Index > _lastRow)).ToList())
				_texts.Remove(key);
		}
	}

	void DrawRow(MgCanvas canvas, Palette colors, TreeDataGridRow row, int index)
	{
		var bounds = RowBounds(index);
		// Whole pixels: rows meet without a seam, whatever the scroll offset is.
		bounds = Rect.FromLTRB(bounds.X, Snap(bounds.Y), bounds.Right, Snap(bounds.Bottom));
		var active = IsFocused || _editor is not null || _grid.LeavesFocus;
		var rowSelected = _grid.ShowSelectionHighlight && row.IsSelected && _grid.SelectionUnit == TreeDataGridSelectionUnit.Row;
		var back = _grid.AlternatingRows && index % 2 == 1 ? colors.Alternating : colors.Back;
		if (_hot.Row == row && _grid.IsEnabled && _dragged is null)
			back = Mix(colors.Hover, back, colors.Hover.Alpha);
		var selected = Mix(colors.Selected, back, colors.Selected.Alpha * (active ? 1 : 0.65));
		if (rowSelected || back != colors.Back)
			canvas.DrawRect(bounds.ToRenderRect(), Flat(rowSelected ? selected : back));
		// The frozen ones are drawn last, over what has scrolled below them.
		var part = ScrolledPart(bounds.Y, bounds.Height);
		var save = canvas.Save();
		if (_frozenWidth > 0)
			canvas.ClipRect(part.ToRenderRect());
		foreach (var column in Columns)
		{
			if (!((ITreeDataGridViewColumn)column).IsFrozen && ColumnBounds(column, bounds.Y, bounds.Height) is var cell && cell.IntersectsWith(part))
				DrawCell(canvas, colors, row, column, cell, rowSelected ? selected : back, rowSelected, selected);
		}
		canvas.RestoreToCount(save);
		if (_frozenWidth > 0)
		{
			foreach (var column in Columns)
			{
				if (((ITreeDataGridViewColumn)column).IsFrozen)
					DrawCell(canvas, colors, row, column, ColumnBounds(column, bounds.Y, bounds.Height), rowSelected ? selected : back, rowSelected, selected);
			}
			if (_scrolledX > 0)
				canvas.DrawRect(new Rect(IsRightToLeft ? Width - _frozenWidth : _frozenWidth - 1, bounds.Y, 1, bounds.Height).ToRenderRect(), Flat(Mix(colors.Text, colors.Back, 0.3)));
		}
		if (_grid.GridLines.HasFlag(TreeDataGridLines.Horizontal))
			canvas.DrawRect(new Rect(bounds.X, bounds.Bottom - 1, bounds.Width, 1).ToRenderRect(), Flat(colors.Line));
		if (ShowsFocus && row == Controller.Current && _grid.SelectionUnit == TreeDataGridSelectionUnit.Row)
			canvas.DrawRoundRect(MgPaints.RoundRect(new Rect(bounds.X + 1, bounds.Y + 0.75, bounds.Width - 2, bounds.Height - 2.5), 3), Stroke(colors.Accent, 1.5));
	}

	double Snap(double y)
	{
		var scale = Root?.Host.Scale is > 0 and var s ? s : 1;
		return Math.Round(y * scale) / scale;
	}

	bool ShowsFocus => _byKeyboard && IsFocused;

	void DrawCell(MgCanvas canvas, Palette colors, TreeDataGridRow row, TreeDataGridColumn column, Rect cell, Color back, bool rowSelected, Color selected)
	{
		if (cell.Width <= 0)
			return;
		var definition = column.Definition;
		var e = _grid.Format(row, column);
		var isSelected = rowSelected || (_grid.ShowSelectionHighlight && Rows.IsCellSelected(row, definition));
		var own = e.BackgroundColor ?? column.BackgroundColor;
		var fill = isSelected && !rowSelected ? selected
			: own is not null ? isSelected ? Mix(selected, own, 0.6) : Mix(own, back, own.Alpha)
			: definition.Kind == TreeDataGridColumnKind.RowHeader && !isSelected ? colors.Header
			: back;
		if (fill != back || ((ITreeDataGridViewColumn)column).IsFrozen)
			canvas.DrawRect(cell.ToRenderRect(), Flat(fill));
		var text = e.TextColor ?? column.TextColor ?? (definition.HasCells ? isSelected ? colors.SelectedText : colors.Text : colors.Muted);
		var usable = _grid.IsEnabled && definition.IsEnabledFor(row.Item) && _grid.IsRowUsable(row);
		var opacity = usable ? 1 : 0.45;

		if (Rows.IsHierarchical && definition == Controller.ExpanderColumn && row.HasChildren)
		{
			var center = ExpanderBounds(row, cell).Center;
			if (center.X < cell.Right - 4 && center.X > cell.X + 4)
			{
				var paint = Stroke(_hot is { Area: TreeDataGridHitTestArea.Expander } && _hot.Row == row ? colors.Accent : isSelected ? colors.SelectedText : colors.Muted, 1.6);
				if (row.ShowsChildren)
					Chevron(canvas, paint, center, 4, down: true);
				else
				{
					var side = IsRightToLeft ? -2 : 2;
					Polyline(canvas, paint, new Point(center.X - side, center.Y - 4), new Point(center.X + side, center.Y), new Point(center.X - side, center.Y + 4));
				}
			}
		}

		var content = ContentOf(row, column, cell);
		if (HasRowCheck(column) && content.Width > 0)
		{
			var box = new Rect(Math.Round(IsRightToLeft ? content.Right : content.X - BoxSize), Math.Round(cell.Y + ((Math.Min(cell.Height, DefaultRowHeight) - BoxSize) / 2)), BoxSize, BoxSize);
			DrawBox(canvas, box, _grid.IsRowChecked(row), _hot.Row == row, opacity, (colors.CheckBack, colors.CheckBorder, colors.Accent));
		}
		TreeDataGridCellPaintingEventArgs? painting = null;
		if (_grid.PaintsCells)
		{
			var save = canvas.Save();
			canvas.ClipRect(cell.ToRenderRect());
			_grid.OnCellPainting(painting = new(_graphics, row, column, cell, content, isSelected, text));
			canvas.RestoreToCount(save);
		}
		if (painting?.Handled != true)
		{
			if (column is TreeDataGridCheckBoxColumn)
				DrawCheckBox(canvas, colors, row, column, content, opacity);
			else if (column is not TreeDataGridTemplateColumn && content.Width > CellPadding * 2 && !(_editor is not null && _edited.Row == row && _edited.Column == definition))
				DrawCellText(canvas, row, column, e, content.Inflate(-CellPadding, 0), text, opacity);
		}
		if (_grid.GridLines.HasFlag(TreeDataGridLines.Vertical))
			canvas.DrawRect(new Rect(IsRightToLeft ? cell.X : cell.Right - 1, cell.Y, 1, cell.Height).ToRenderRect(), Flat(colors.Line));
		if (ShowsFocus && _grid.SelectionUnit == TreeDataGridSelectionUnit.Cell && row == Controller.Current && definition == Controller.CurrentColumn)
			canvas.DrawRoundRect(MgPaints.RoundRect(new Rect(cell.X + 1, cell.Y + 0.75, cell.Width - 2.5, cell.Height - 2.5), 3), Stroke(colors.Accent, 1.5));
	}

	void DrawCellText(MgCanvas canvas, TreeDataGridRow row, TreeDataGridColumn column, TreeDataGridCellFormattingEventArgs e, Rect place, Color color, double opacity)
	{
		var icon = IconRoom(e);
		if (icon > 0)
		{
			ModernIcon.Draw(_graphics, e.Icon, new Rect(IsRightToLeft ? place.Right - IconSize : place.X, place.Y + ((Math.Min(place.Height, DefaultRowHeight) - IconSize) / 2), IconSize, IconSize), ModernTheme.WithOpacity(color, opacity), _iconLoaded);
			place = new Rect(IsRightToLeft ? place.X : place.X + icon, place.Y, place.Width - icon, place.Height);
		}
		if (place.Width <= 1 || e.Text.Length == 0)
			return;
		var layout = TextOf(row, column, e, place.Width);
		DrawMarks(canvas, layout, column, e.Text, place);
		if (column.Definition.WrapsText)
			DrawText(canvas, layout, new Rect(place.X, place.Y + ((Math.Min(place.Height, DefaultRowHeight) - LineHeight) / 2), place.Width, place.Height), column.TextAlignment, color, opacity, atTop: true);
		else
			DrawText(canvas, layout, new Rect(place.X, place.Y, place.Width, place.Height - 1), column.TextAlignment, color, opacity);
	}

	void DrawCheckBox(MgCanvas canvas, Palette colors, TreeDataGridRow row, TreeDataGridColumn column, Rect content, double opacity)
	{
		var bounds = CheckBoxBounds(column, content);
		if (bounds.X < content.X - 1 || bounds.Right > content.Right + 1)
			return;
		var value = column.Definition.GetValue(row) as bool?;
		// One that the user can't change is only a mark.
		if (_grid.IsReadOnly || column.Definition.IsReadOnly)
			opacity *= 0.7;
		var hot = _hot is { Area: TreeDataGridHitTestArea.CheckBox } && _hot.Row == row && _hot.Column == column;
		DrawBox(canvas, bounds, value, hot, opacity, (colors.CheckBack, colors.CheckBorder, colors.Accent));
	}

	/// <summary>The colors of check boxes outside the grid that look as those in it.</summary>
	internal static (Color Back, Color Border, Color Accent) CheckColorsOf(TreeDataGrid grid) => new Palette(grid) is var colors ? (colors.CheckBack, colors.CheckBorder, colors.Accent) : default;

	internal static void DrawBox(MgCanvas canvas, Rect bounds, bool? value, bool hot, double opacity, (Color Back, Color Border, Color Accent) colors)
	{
		if (value == false)
		{
			canvas.DrawRoundRect(MgPaints.RoundRect(bounds, 4), Fill(colors.Back, opacity));
			canvas.DrawRoundRect(MgPaints.RoundRect(bounds.Inflate(-0.5, -0.5), 4), Stroke(hot ? colors.Accent : colors.Border, 1, opacity));
			return;
		}
		canvas.DrawRoundRect(MgPaints.RoundRect(bounds, 4), Fill(colors.Accent, opacity));
		var mark = Stroke(ModernTheme.OnColor(colors.Accent), 2, opacity);
		var (x, y) = (bounds.X, bounds.Y);
		if (value is null)
			Polyline(canvas, mark, new Point(x + 5, y + 9), new Point(x + 13, y + 9));
		else
			Polyline(canvas, mark, new Point(x + 4.5, y + 9.5), new Point(x + 7.7, y + 12.6), new Point(x + 13.5, y + 5.8));
	}

	void DrawHeaders(MgCanvas canvas, Palette colors)
	{
		canvas.DrawRect(new Rect(0, 0, Width, _header).ToRenderRect(), Flat(colors.Header));
		var save = canvas.Save();
		canvas.ClipRect(ScrolledPart(0, _header).ToRenderRect());
		foreach (var column in Columns)
		{
			if (!((ITreeDataGridViewColumn)column).IsFrozen)
				DrawHeader(canvas, colors, column);
		}
		canvas.RestoreToCount(save);
		foreach (var column in Columns)
		{
			if (((ITreeDataGridViewColumn)column).IsFrozen)
				DrawHeader(canvas, colors, column);
		}
		canvas.DrawRect(new Rect(0, _header - 1, Width, 1).ToRenderRect(), Flat(colors.Line));
	}

	/// <summary>What the arrow of an ordered column takes, with its number when there are several.</summary>
	double SortRoom(TreeDataGridColumn column) => 18 + (Controller.OrderOf(column.Definition) > 0 ? 9 : 0);

	void DrawHeader(MgCanvas canvas, Palette colors, TreeDataGridColumn column)
	{
		var bounds = ColumnBounds(column, 0, _header);
		if (bounds.Width <= 0 || bounds.Right <= 0 || bounds.X >= Width)
			return;
		if (_grid.IsEnabled && _grid.CanUserSortColumns && column.Definition.CanSort && _hot.Area == TreeDataGridHitTestArea.Header && _hot.Column == column)
			canvas.DrawRect(bounds.ToRenderRect(), Flat(colors.HeaderHover));
		var direction = Controller.DirectionOf(column.Definition);
		TreeDataGridHeaderPaintingEventArgs? painting = null;
		if (_grid.PaintsHeaders)
		{
			var save = canvas.Save();
			canvas.ClipRect(bounds.ToRenderRect());
			_grid.OnHeaderPainting(painting = new(_graphics, column, bounds, direction, colors.HeaderText));
			canvas.RestoreToCount(save);
		}
		if (painting?.Handled != true)
		{
			var text = bounds.Inflate(-CellPadding, 0);
			if (direction is not null)
			{
				var room = SortRoom(column);
				var order = Controller.OrderOf(column.Definition);
				var end = IsRightToLeft ? text.X : text.Right;
				var side = IsRightToLeft ? 1 : -1;
				Chevron(canvas, Stroke(colors.Accent, 1.8), new Point(end + (side * (order > 0 ? 14 : 5)), _header / 2), 4, down: direction == ListSortDirection.Descending);
				if (order > 0)
				{
					var number = new TextLayout(order.ToString(CultureInfo.CurrentCulture), StyleOf(FontAttributes.None) with { FontSize = (float)(TextSize * 0.8) }, new TextLayoutOptions());
					DrawText(canvas, number, new Rect(IsRightToLeft ? text.X : text.Right - 8, 0, 8, _header), TreeDataGridTextAlignment.Center, colors.Muted, 1);
				}
				text = new Rect(IsRightToLeft ? text.X + room : text.X, text.Y, Math.Max(0, text.Width - room), text.Height);
			}
			if (text.Width > 1 && !_headers.ContainsKey(column) && column.Definition.HeaderText.Length > 0)
				DrawText(canvas, HeaderTextOf(column, text.Width), text, column.TextAlignment, colors.HeaderText, _grid.IsEnabled ? 1 : 0.45);
		}
		canvas.DrawRect(new Rect(IsRightToLeft ? bounds.X : bounds.Right - 1, 7, 1, Math.Max(0, _header - 14)).ToRenderRect(), Flat(colors.Line));
		// The column that the keyboard is on.
		if (ShowsFocus && _showsColumn && column.Definition == Controller.CurrentColumn)
			canvas.DrawRect(new Rect(bounds.X, _header - 3, bounds.Width, 3).ToRenderRect(), Flat(colors.Accent));
	}

	protected override void OnDrawOverlay(MgCanvas canvas)
	{
		if ((_palette ??= new Palette(_grid)) is var colors && (_dragged is not null || _error is not null))
		{
			var save = canvas.Save();
			canvas.ClipRect(Bounds.ToRenderRect());
			DrawDrop(canvas, colors);
			DrawDragged(canvas, colors);
			DrawError(canvas, colors);
			canvas.RestoreToCount(save);
		}
		base.OnDrawOverlay(canvas);
	}

	void DrawDrop(MgCanvas canvas, Palette colors)
	{
		if (_drop is not { Position: not TreeDataGridDropPosition.None } drop)
			return;
		if (drop.Position == TreeDataGridDropPosition.Inside && drop.TargetRow is { Index: >= 0 } into)
		{
			var row = new Rect(1, TopOf(into.Index) + 0.5, Width - 2, _heights.HeightOf(into.Index) - 1.5);
			canvas.DrawRoundRect(MgPaints.RoundRect(row, 3), Fill(colors.Accent, 0.15));
			canvas.DrawRoundRect(MgPaints.RoundRect(row, 3), Stroke(colors.Accent, 2));
			return;
		}
		// The line begins at the level at which the rows will be.
		var (level, y) = (0, _header + Math.Min(BodyHeight - 2, _heights.Total - ScrollOffset.Y - 1));
		if (drop.TargetRow is { Index: >= 0 } target)
		{
			var after = target.Index;
			while (drop.Position == TreeDataGridDropPosition.After && after + 1 < _rows.Count && _rows[after + 1].IsDescendantOf(target))
				after++;
			(level, y) = (target.Level, drop.Position == TreeDataGridDropPosition.Before ? TopOf(target.Index) : TopOf(after + 1));
		}
		var column = Rows.IsHierarchical ? Controller.ViewColumn(Controller.ExpanderColumn) : null;
		var cell = column is null ? Body : ColumnBounds(column, 0, 1);
		var start = column is null ? 0 : (level * _grid.Indent) + 6;
		var (from, to) = IsRightToLeft ? (0, cell.Right - start) : (cell.X + start, Width);
		y = Math.Clamp(y, _header + 2, Math.Max(_header + 2, Height - 2));
		canvas.DrawRect(new Rect(from, y - 1, Math.Max(0, to - from), 2).ToRenderRect(), Fill(colors.Accent));
		canvas.DrawCircle((float)(IsRightToLeft ? to : from), (float)y, 4, Fill(colors.Accent));
	}

	/// <summary>What is dragged, beside the pointer.</summary>
	void DrawDragged(MgCanvas canvas, Palette colors)
	{
		if (_dragged is not { Count: > 0 } rows)
			return;
		var allowed = _drop is { Position: not TreeDataGridDropPosition.None };
		var text = rows.Count == 1 ? NameOf(rows[0]) : rows.Count.ToString(CultureInfo.CurrentCulture);
		var layout = new TextLayout(text.ReplaceLineEndings(" "), StyleOf(FontAttributes.None), new TextLayoutOptions { MaxWidth = 220, MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation, IsRightToLeft = IsRightToLeft });
		var width = layout.Size.Width + 20;
		var x = Math.Clamp(IsRightToLeft ? _dragPosition.X - 14 - width : _dragPosition.X + 14, 2, Math.Max(2, Width - width - 2));
		var pill = new Rect(x, _dragPosition.Y + 8, width, layout.Size.Height + 10);
		canvas.DrawRoundRect(MgPaints.RoundRect(pill, 6), Fill(colors.Get("DragBack", "#FFFFFF", "#2B303A", "PopupBackground"), 0.96));
		canvas.DrawRoundRect(MgPaints.RoundRect(pill.Inflate(-0.5, -0.5), 6), Stroke(allowed ? colors.Accent : colors.Muted, 1, allowed ? 1 : 0.5));
		layout.Draw(canvas, (float)pill.X + 10, (float)pill.Y + 5, (float)layout.Size.Width, colors.Text.ToRender(), allowed ? 1 : 0.6f);
	}

	/// <summary>What is wrong with the text in the editor, below it.</summary>
	void DrawError(MgCanvas canvas, Palette colors)
	{
		if (_error is not { Length: > 0 } error || _editorNode is null || _edited.Row.Index < 0)
			return;
		var cell = new Rect(_editorNode.Frame.X - ScrollOffset.X, _editorNode.Frame.Y - ScrollOffset.Y, _editorNode.Frame.Width, _editorNode.Frame.Height);
		canvas.DrawRoundRect(MgPaints.RoundRect(cell.Inflate(-1, -1), 3), Stroke(colors.Error, 2));
		var layout = new TextLayout(error, StyleOf(FontAttributes.None), new TextLayoutOptions { MaxWidth = (float)Math.Max(120, Math.Min(320, Width - 24)), IsRightToLeft = IsRightToLeft });
		var bubble = new Rect(Math.Clamp(IsRightToLeft ? cell.Right - layout.Size.Width - 16 : cell.X, 2, Math.Max(2, Width - layout.Size.Width - 18)), cell.Bottom + 3, layout.Size.Width + 16, layout.Size.Height + 10);
		if (bubble.Bottom > Height)
			bubble = bubble.Offset(0, cell.Y - 3 - bubble.Bottom);
		canvas.DrawRoundRect(MgPaints.RoundRect(bubble, 4), Fill(Mix(colors.Error, colors.Back, 0.12)));
		canvas.DrawRoundRect(MgPaints.RoundRect(bubble.Inflate(-0.5, -0.5), 4), Stroke(colors.Error, 1));
		layout.Draw(canvas, (float)bubble.X + 8, (float)bubble.Y + 5, (float)layout.Size.Width, Mix(colors.Error, colors.Text, 0.8).ToRender());
	}
}
