// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Suite;

/// <summary>A cell is about to be drawn, measured or read to someone.</summary>
public class TreeDataGridCellFormattingEventArgs : TreeDataGridRowEventArgs
{
	internal TreeDataGridCellFormattingEventArgs(TreeDataGridRow row, TreeDataGridColumn column, string text) : base(row) => (Column, Text) = (column, text);

	/// <summary>The column.</summary>
	public TreeDataGridColumn Column { get; }

	/// <summary>The value in the item.</summary>
	public object? Value => Column.Definition.GetValue(Row);

	/// <summary>The text.</summary>
	public string Text { get; set; }

	/// <summary>The color of the text, null for the usual one.</summary>
	public Color? TextColor { get; set; }

	/// <summary>The background, null for the usual one. On a selected cell the color of the selection is mixed into it.</summary>
	public Color? BackgroundColor { get; set; }

	/// <summary>Bold and italic, null for what the column has.</summary>
	public FontAttributes? FontAttributes { get; set; }

	/// <summary>An icon before the text: an SVG document, an image file or a data URI. Null for none.</summary>
	public string? Icon { get; set; }
}

/// <summary>A cell is drawn.</summary>
public class TreeDataGridCellPaintingEventArgs : HandledEventArgs
{
	internal TreeDataGridCellPaintingEventArgs(ICanvas canvas, TreeDataGridRow row, TreeDataGridColumn column, Rect bounds, Rect content, bool isSelected, Color textColor)
		=> (Canvas, Row, Column, Bounds, ContentBounds, IsSelected, TextColor) = (canvas, row, column, bounds, content, isSelected, textColor);

	/// <summary>What to draw on. The background is drawn already.</summary>
	public ICanvas Canvas { get; }

	/// <summary>The row.</summary>
	public TreeDataGridRow Row { get; }

	/// <summary>The item that the row shows.</summary>
	public object Item => Row.Item;

	/// <summary>The column.</summary>
	public TreeDataGridColumn Column { get; }

	/// <summary>The value in the item.</summary>
	public object? Value => Column.Definition.GetValue(Row);

	/// <summary>The place of the cell.</summary>
	public Rect Bounds { get; }

	/// <summary>Where the text would be: without the arrow of the hierarchy, which is drawn already.</summary>
	public Rect ContentBounds { get; }

	/// <summary>Whether the cell or its row is selected.</summary>
	public bool IsSelected { get; }

	/// <summary>The color that the text would have.</summary>
	public Color TextColor { get; }
}

/// <summary>The header of a column is drawn.</summary>
public class TreeDataGridHeaderPaintingEventArgs : HandledEventArgs
{
	internal TreeDataGridHeaderPaintingEventArgs(ICanvas canvas, TreeDataGridColumn column, Rect bounds, ListSortDirection? sortDirection, Color textColor)
		=> (Canvas, Column, Bounds, SortDirection, TextColor) = (canvas, column, bounds, sortDirection, textColor);

	/// <summary>What to draw on. The background is drawn already.</summary>
	public ICanvas Canvas { get; }

	/// <summary>The column.</summary>
	public TreeDataGridColumn Column { get; }

	/// <summary>The place of the header.</summary>
	public Rect Bounds { get; }

	/// <summary>How the rows are ordered by the column, null when they aren't.</summary>
	public ListSortDirection? SortDirection { get; }

	/// <summary>The color that the text would have.</summary>
	public Color TextColor { get; }
}

/// <summary>A view of a template column begins or ends to show an item.</summary>
public class TreeDataGridCellViewEventArgs : TreeDataGridRowEventArgs
{
	internal TreeDataGridCellViewEventArgs(TreeDataGridRow row, TreeDataGridColumn column, View view) : base(row) => (Column, View) = (column, view);

	/// <summary>The column.</summary>
	public TreeDataGridColumn Column { get; }

	/// <summary>The view. It is used again for other rows: what is set for one has to be taken back in <see cref="TreeDataGrid.CellClearing"/>.</summary>
	public View View { get; }
}

/// <summary>What is at a point of a <see cref="TreeDataGrid"/>.</summary>
public enum TreeDataGridHitTestArea
{
	/// <summary>Nothing.</summary>
	None,

	/// <summary>The header of a column.</summary>
	Header,

	/// <summary>The edge of a header, with which the width of the column is changed.</summary>
	ColumnResizeGrip,

	/// <summary>A row, beside its cells.</summary>
	Row,

	/// <summary>A cell.</summary>
	Cell,

	/// <summary>The arrow that opens and closes a row.</summary>
	Expander,

	/// <summary>The box of a check box column.</summary>
	CheckBox,
}

/// <summary>What is at a point of a <see cref="TreeDataGrid"/>.</summary>
/// <param name="Area">The part.</param>
/// <param name="Row">The row, null for a header or nothing.</param>
/// <param name="Column">The column, null beside all.</param>
public readonly record struct TreeDataGridHitTestInfo(TreeDataGridHitTestArea Area, TreeDataGridRow? Row, TreeDataGridColumn? Column);
