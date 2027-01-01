// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using MauiNt.Modern;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using ScrollOrientation = Microsoft.Maui.ScrollOrientation;

namespace MauiNt.Suite;

/// <summary>What a <see cref="TreeDataGrid"/> shows: it scrolls below its headers, and draws only the cells in view.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed partial class TreeDataGridSurface : MgScrollView
{
	const double MaximumNaturalHeight = 800;
	const double CellPadding = 8;
	const double ExpanderWidth = 22;
	internal const double BoxSize = 18;
	const double IconSize = 18;

	readonly TreeDataGrid _grid;
	readonly TreeDataGridRowHeights _heights = new();
	readonly HashSet<TreeDataGridRow> _measured = [];
	readonly HashSet<TreeDataGridRow> _stale = [];
	readonly Dictionary<TreeDataGridRow, TreeDataGridItemWatch> _inView = [];
	readonly Action _iconLoaded;
	IReadOnlyList<TreeDataGridRow> _rows = [];
	double _contentWidth;
	double _scrolledX;
	double _frozenWidth;
	double _wrapWidths;
	double _header;
	int _firstRow;
	int _lastRow = -1;
	int _measuredCount = -1;
	bool _dirty = true;
	bool _layingOut;
	bool _queued;
	bool _connected;

	internal TreeDataGridSurface(TreeDataGrid grid)
	{
		_grid = grid;
		_iconLoaded = Invalidate;
		IsFocusable = true;
		HandlesInput = true;
		Orientation = ScrollOrientation.Both;
		ClipsToContentInset = true;
		Semantics.Role = MgSemanticRole.Grid;
		Scrolled += (_, _) => OnScrolled();
	}

	TreeDataGridController Controller => _grid.Controller;

	TreeDataGridSource Rows => _grid.ActualSource;

	List<TreeDataGridColumn> Columns => _grid.VisibleColumns;

	internal void Connect()
	{
		_connected = true;
		Relayout();
	}

	internal void Disconnect()
	{
		_grid.CancelEdit();
		_connected = false;
		HideToolTip();
		EndDrag();
		EndWatches();
		DropAllViews();
	}

	// (only while it is in a window: a grid that was taken out isn't told that it is gone)
	protected override void OnAttached()
	{
		base.OnAttached();
		MgAccessibilitySettings.Changed += SettingsChanged;
		ForgetSizes(null);
	}

	protected override void OnDetached()
	{
		MgAccessibilitySettings.Changed -= SettingsChanged;
		HideToolTip();
		CancelDrag();
		base.OnDetached();
	}

	void SettingsChanged(object? sender, EventArgs e) => ForgetSizes(null);

	// ── Sizes ─

	internal double TextSize => _grid.FontSize > 0 ? _grid.FontSize : ModernTheme.FontSize;

	static bool IsTouch => DeviceInfo.Idiom == DeviceIdiom.Phone || DeviceInfo.Idiom == DeviceIdiom.Tablet;

	double LineHeight => Math.Ceiling(MgAccessibilitySettings.ScaleFontSize(TextSize) * 1.4);

	double DefaultRowHeight => _grid.RowHeight > 0 ? _grid.RowHeight : Math.Max(IsTouch ? 44 : 30, LineHeight + 8);

	double ActualHeaderHeight => !_grid.HeadersVisible ? 0 : _grid.HeaderHeight > 0 ? _grid.HeaderHeight : Math.Max(IsTouch ? 44 : 34, LineHeight + 12);

	/// <summary>The room for the rows, below the headers.</summary>
	double BodyHeight => Math.Max(0, Height - _header);

	double MaximumX => Math.Max(0, _contentWidth - Width);

	/// <summary>All columns and rows, as they were laid out.</summary>
	public override Size ContentSize => new(_contentWidth, _header + _heights.Total);

	/// <summary>All rows, up to a height at which scrolling here is better than in what is around it.</summary>
	public override Size Measure(double widthConstraint, double heightConstraint)
	{
		var width = double.IsInfinity(widthConstraint) ? 320 : Math.Min(widthConstraint, 320);
		var count = _grid.Rows.Count;
		var rows = count == _heights.Count && !_dirty ? _heights.Total : count * DefaultRowHeight;
		var height = ActualHeaderHeight + Math.Max(DefaultRowHeight * (count == 0 && !string.IsNullOrEmpty(_grid.EmptyText) ? 3 : 1), rows);
		return new Size(width, Math.Min(Math.Min(height, MaximumNaturalHeight), heightConstraint));
	}

	/// <summary>The sizes of all cells, or those of a column, have to be measured again.</summary>
	internal void ForgetSizes(TreeDataGridColumn? only)
	{
		foreach (var column in Columns)
		{
			if (only is null || only == column)
				((ITreeDataGridViewColumn)column).NaturalWidth = 0;
		}
		_measured.Clear();
		_texts.Clear();
		Relayout();
	}

	/// <summary>Something has another place. It is found once, before the next drawing.</summary>
	internal void Relayout()
	{
		_dirty = true;
		Invalidate();
		if (_queued || !_connected)
			return;
		_queued = true;
		_grid.Dispatcher.Dispatch(() =>
		{
			_queued = false;
			EnsureLayout();
		});
	}

	internal void Redraw() => Invalidate();

	internal void OnRowsChanged() => Relayout();

	internal void OnRowChanged(TreeDataGridRow row)
	{
		_measured.Remove(row);
		_stale.Add(row);
		Relayout();
	}

	internal void OnColumnsChanged()
	{
		EndWatches();
		DropHeaders();
	}

	protected override void OnThemeChanged()
	{
		base.OnThemeChanged();
		ForgetSizes(null);
	}

	protected override void OnSizeChanged()
	{
		// (the offset is found from where the text was, not from the edge)
		var was = _layingOut;
		_layingOut = true;
		base.OnSizeChanged();
		_layingOut = was;
		_dirty = true;
		if (_connected)
			EnsureLayout();
	}

	internal void EnsureLayout()
	{
		if (!_dirty || _layingOut || !_connected || Width <= 0 || Height <= 0)
			return;
		_layingOut = true;
		_dirty = false;
		try
		{
			ArrangeRows();
			Realize();
			PlaceEditor();
		}
		finally
		{
			_layingOut = false;
		}
		if (_rows.Count != _measuredCount)
		{
			// The grid may be as high as its rows.
			_measuredCount = _rows.Count;
			if (Height < MaximumNaturalHeight || _header + _heights.Total < Height)
				((IView)_grid).InvalidateMeasure();
		}
		Invalidate();
	}

	void ArrangeRows()
	{
		var rows = _grid.Rows;
		var columns = Columns;
		var uniform = _grid.RowHeight > 0 || !columns.Exists(c => c.Definition.WrapsText || c is TreeDataGridTemplateColumn { SizesRow: true, Template: not null });
		var sameRows = rows.Count == _heights.Count;
		_rows = rows;
		_heights.Update(rows, DefaultRowHeight, uniform);
		_header = Math.Min(Height, ActualHeaderHeight);
		ContentInset = new Thickness(0, _header, 0, 0);
		foreach (ITreeDataGridViewColumn column in columns)
		{
			if (column.NaturalWidth == 0 && column.Definition.Width.IsAuto)
				column.NaturalWidth = MeasureHeader((TreeDataGridColumn)column);
		}
		double moved = 0;
		for (var pass = 0; pass < 6; pass++)
		{
			_contentWidth = TreeDataGridColumnLayout.Arrange(columns, Width, _grid.ColumnFitting, Math.Min(_grid.FrozenColumnCount, Math.Max(0, columns.Count - 1)));
			_frozenWidth = columns.Sum(c => ((ITreeDataGridViewColumn)c).IsFrozen ? ((ITreeDataGridViewColumn)c).ActualWidth : 0);
			// (less than a pixel isn't worth a scroll bar)
			if (_contentWidth - Width < 0.5)
				_contentWidth = Math.Min(_contentWidth, Width);
			_scrolledX = Math.Clamp(_scrolledX, 0, MaximumX);
			SetOffset(IsRightToLeft ? MaximumX - _scrolledX : _scrolledX, ScrollOffset.Y + moved);
			moved = 0;
			var wraps = uniform ? 0 : columns.Aggregate(0.0, (sum, c) => (sum * 31) + (c.Definition.WrapsText || c is TreeDataGridTemplateColumn ? ((ITreeDataGridViewColumn)c).ActualWidth : 0));
			if (wraps != _wrapWidths)
			{
				_wrapWidths = wraps;
				_measured.Clear();
			}
			if (!MeasureRows(rows, columns, uniform, sameRows, ref moved))
				break;
		}
	}

	/// <summary>Measures the rows in view that weren't yet. True when a size is another one now.</summary>
	bool MeasureRows(IReadOnlyList<TreeDataGridRow> rows, List<TreeDataGridColumn> columns, bool uniform, bool sameRows, ref double moved)
	{
		var before = _firstRow;
		(_firstRow, _lastRow) = (Math.Max(0, _heights.RowAt(ScrollOffset.Y)), -1);
		var changed = false;
		if (rows.Count == 0 || columns.Count == 0)
			return false;
		var y = _heights.TopOf(_firstRow) - ScrollOffset.Y;
		for (var i = _firstRow; i < rows.Count && y < BodyHeight; i++)
		{
			_lastRow = i;
			if (_measured.Add(rows[i]))
			{
				foreach (var column in columns)
				{
					if (column.Width.IsAuto && MeasureCell(rows[i], column) is var width && width > ((ITreeDataGridViewColumn)column).NaturalWidth)
					{
						((ITreeDataGridViewColumn)column).NaturalWidth = width;
						changed = true;
					}
				}
				if (!uniform)
				{
					var more = _heights.Set(i, MeasureHeight(rows[i], columns));
					changed |= more != 0;
					// Scrolling up: what is in view stays where it is.
					if (sameRows && i < before)
						moved += more;
				}
			}
			y += _heights.HeightOf(i);
		}
		return changed;
	}

	/// <summary>What a cell needs beside its content: the levels and the arrow.</summary>
	double IndentOf(TreeDataGridRow row, TreeDataGridColumn column)
		=> (HasExpander(column) ? (row.Level * _grid.Indent) + ExpanderWidth + 2 : 0) + (HasRowCheck(column) ? BoxSize + (Rows.IsHierarchical ? 2 : CellPadding) : 0);

	bool HasExpander(TreeDataGridColumn column) => Rows.IsHierarchical && column.Definition == Controller.ExpanderColumn;

	/// <summary>Whether the check boxes of the rows are in a column.</summary>
	bool HasRowCheck(TreeDataGridColumn column) => _grid.HasRowChecks && (Rows.IsHierarchical ? HasExpander(column) : column == Columns[0]);

	/// <summary>The size at which some rows, from the first on, and all columns are in view without scrolling.</summary>
	internal Size SizeFor(int rows)
	{
		var all = _grid.Rows;
		double sum = 0;
		foreach (var column in Columns)
		{
			var definition = column.Definition;
			var wanted = definition.MinWidth;
			if (column.Width is { IsAuto: false, IsStar: false })
				wanted = Math.Max(wanted, column.Width.Value);
			else
			{
				if (_grid.HeadersVisible)
					wanted = Math.Max(wanted, MeasureHeader(column));
				// (texts of some more, as the user will scroll)
				for (var i = 0; i < all.Count && i < (column is TreeDataGridTextColumn ? 60 : rows); i++)
					wanted = Math.Max(wanted, MeasureCell(all[i], column));
			}
			sum += Math.Ceiling(Math.Min(wanted, definition.MaxWidth));
		}
		return new Size(sum + (rows < all.Count ? 12 : 0), ActualHeaderHeight + (Math.Max(1, rows) * DefaultRowHeight));
	}

	double MeasureCell(TreeDataGridRow row, TreeDataGridColumn column)
	{
		var indent = IndentOf(row, column);
		switch (column)
		{
			case TreeDataGridCheckBoxColumn:
				return indent + BoxSize + (CellPadding * 2);
			case TreeDataGridTemplateColumn template:
				return HostOf(row, template) is { } hosted ? indent + ((IView)hosted.View).Measure(double.PositiveInfinity, double.PositiveInfinity).Width : 0;
			default:
				var e = _grid.Format(row, column);
				return indent + Math.Ceiling(TextOf(row, column, e, double.PositiveInfinity).Size.Width) + (CellPadding * 2) + 1 + IconRoom(e);
		}
	}

	double IconRoom(TreeDataGridCellFormattingEventArgs e) => ModernIcon.Has(e.Icon, _iconLoaded) ? IconSize + 6 : 0;

	double MeasureHeight(TreeDataGridRow row, List<TreeDataGridColumn> columns)
	{
		var height = DefaultRowHeight;
		foreach (var column in columns)
		{
			var width = Math.Max(1, ((ITreeDataGridViewColumn)column).ActualWidth - IndentOf(row, column));
			if (column is TreeDataGridTemplateColumn { SizesRow: true } template && HostOf(row, template) is { } hosted)
				height = Math.Max(height, Math.Ceiling(((IView)hosted.View).Measure(width, double.PositiveInfinity).Height) + 1);
			else if (column.Definition.WrapsText)
			{
				var e = _grid.Format(row, column);
				height = Math.Max(height, Math.Ceiling(TextOf(row, column, e, Math.Max(1, width - (CellPadding * 2) - IconRoom(e))).Size.Height) + 10);
			}
		}
		return height;
	}

	double MeasureHeader(TreeDataGridColumn column)
	{
		var sort = column.Definition.CanSort ? 18 : 0;
		if (HeaderOf(column) is { } hosted)
			return Math.Ceiling(((IView)hosted.View).Measure(double.PositiveInfinity, double.PositiveInfinity).Width) + sort;
		return Math.Ceiling(HeaderTextOf(column, double.PositiveInfinity).Size.Width) + (CellPadding * 2) + 1 + sort;
	}

	// ── Places, as they are seen: scrolled ─

	Rect ColumnBounds(ITreeDataGridViewColumn column, double y, double height)
	{
		var start = column.IsFrozen ? column.Offset : column.Offset - _scrolledX;
		var (from, to) = (Math.Round(start), Math.Round(start + column.ActualWidth));
		return new Rect(IsRightToLeft ? Width - to : from, y, to - from, height);
	}

	/// <summary>What of the scrolled columns can be seen: not what is below frozen ones.</summary>
	Rect ScrolledPart(double y, double height) => new(IsRightToLeft ? 0 : _frozenWidth, y, Math.Max(0, Width - _frozenWidth), height);

	double TopOf(int row) => _header + _heights.TopOf(row) - ScrollOffset.Y;

	Rect RowBounds(int row)
	{
		var top = TopOf(row);
		return new Rect(0, top, Width, _heights.HeightOf(row));
	}

	Rect Body => new(0, _header, Width, BodyHeight);

	static Rect Intersect(Rect a, Rect b)
	{
		var both = Rect.Intersect(a, b);
		return both.Width > 0 && both.Height > 0 ? both : Rect.Zero;
	}

	internal Rect GetRowBounds(TreeDataGridRow row)
	{
		EnsureLayout();
		return row.Source == Rows && row.Index is >= 0 and var index && index < _heights.Count ? Intersect(RowBounds(index), Body) : Rect.Zero;
	}

	internal Rect GetCellBounds(TreeDataGridRow row, TreeDataGridColumn column)
	{
		var line = GetRowBounds(row);
		return line.IsEmpty || !Columns.Contains(column) ? Rect.Zero
			: Intersect(ColumnBounds(column, line.Y, line.Height), ((ITreeDataGridViewColumn)column).IsFrozen ? line : ScrolledPart(line.Y, line.Height));
	}

	internal Rect GetHeaderBounds(TreeDataGridColumn column)
	{
		EnsureLayout();
		return _header <= 0 || !Columns.Contains(column) ? Rect.Zero
			: Intersect(ColumnBounds(column, 0, _header), ((ITreeDataGridViewColumn)column).IsFrozen ? new Rect(0, 0, Width, _header) : ScrolledPart(0, _header));
	}

	/// <summary>What is at a point. A finger needs more room.</summary>
	internal TreeDataGridHitTestInfo PartAt(Point point, bool finger)
	{
		EnsureLayout();
		if (point.X < 0 || point.X >= Width || point.Y < 0 || point.Y >= Height)
			return default;
		var column = ColumnAt(point.X);
		if (point.Y < _header)
			return GripAt(point.X, finger ? 10 : 4) is { } grip ? new(TreeDataGridHitTestArea.ColumnResizeGrip, null, grip) : new(TreeDataGridHitTestArea.Header, null, column);
		var y = point.Y - _header + ScrollOffset.Y;
		if (_heights.Count == 0 || y >= _heights.Total)
			return default;
		var index = _heights.RowAt(y);
		var row = _rows[index];
		if (column is null)
			return new(TreeDataGridHitTestArea.Row, row, null);
		var area = TreeDataGridHitTestArea.Cell;
		var cell = ColumnBounds(column, TopOf(index), _heights.HeightOf(index));
		var more = finger ? 10 : 0;
		if (column.Definition == Controller.ExpanderColumn && row.HasChildren && ExpanderBounds(row, cell).Inflate(more, more).Contains(point))
			area = TreeDataGridHitTestArea.Expander;
		else if (column is TreeDataGridCheckBoxColumn && CheckBoxBounds(column, ContentOf(row, column, cell)).Inflate(3 + more, 3 + more).Contains(point))
			area = TreeDataGridHitTestArea.CheckBox;
		return new(area, row, column);
	}

	TreeDataGridColumn? ColumnAt(double x)
	{
		TreeDataGridColumn? under = null;
		foreach (var column in Columns)
		{
			var bounds = ColumnBounds(column, 0, 1);
			if (x < bounds.X || x >= bounds.Right)
				continue;
			if (((ITreeDataGridViewColumn)column).IsFrozen)
				return column;
			under ??= column;
		}
		return under;
	}

	/// <summary>The column whose edge is at a place of the headers.</summary>
	TreeDataGridColumn? GripAt(double x, double slack)
	{
		if (!_grid.CanUserResizeColumns || !_grid.IsEnabled)
			return null;
		TreeDataGridColumn? found = null;
		var part = ScrolledPart(0, 1);
		foreach (var column in Columns)
		{
			var bounds = ColumnBounds(column, 0, 1);
			var edge = IsRightToLeft ? bounds.X : bounds.Right;
			// (the last one, so that a narrow one can be widened again)
			if (column.CanUserResize && Math.Abs(x - edge) <= slack && (((ITreeDataGridViewColumn)column).IsFrozen || (edge >= part.X - 1 && edge <= part.Right + 1)))
				found = column;
		}
		return found;
	}

	Rect ExpanderBounds(TreeDataGridRow row, Rect cell)
	{
		var start = (row.Level * _grid.Indent) + 4;
		return new Rect(IsRightToLeft ? cell.Right - start - ExpanderWidth : cell.X + start, cell.Y, ExpanderWidth, Math.Min(cell.Height, DefaultRowHeight));
	}

	/// <summary>A cell without the levels and the arrow.</summary>
	Rect ContentOf(TreeDataGridRow row, TreeDataGridColumn column, Rect cell)
	{
		var indent = Math.Min(cell.Width, IndentOf(row, column));
		return new Rect(IsRightToLeft ? cell.X : cell.X + indent, cell.Y, cell.Width - indent, cell.Height);
	}

	Rect CheckBoxBounds(TreeDataGridColumn column, Rect content)
	{
		var room = content.Width - BoxSize - (CellPadding * 2);
		var start = CellPadding + (column.TextAlignment switch { TreeDataGridTextAlignment.Center => room / 2, TreeDataGridTextAlignment.End => room, _ => 0 });
		return new Rect(Math.Round(IsRightToLeft ? content.Right - start - BoxSize : content.X + start), Math.Round(content.Y + ((Math.Min(content.Height, DefaultRowHeight) - BoxSize) / 2)), BoxSize, BoxSize);
	}

	// ── Scrolling ─

	void SetOffset(double x, double y)
	{
		if (x != ScrollOffset.X || y != ScrollOffset.Y || y > _heights.Total)
			ScrollTo(x, y, false);
	}

	internal int PageRows
	{
		get
		{
			EnsureLayout();
			return Math.Max(1, (int)(BodyHeight / Math.Max(1, _heights.IsUniform ? _heights.Default : _heights.Total / Math.Max(1, _heights.Count))) - 1);
		}
	}

	internal void ScrollToTop()
	{
		_scrolledX = 0;
		ScrollTo(IsRightToLeft ? MaximumX : 0, 0, false);
	}

	internal void ScrollTo(TreeDataGridRow? row, ITreeDataGridViewColumn? column)
	{
		// A row that was never in view gets its height only there: it can take another step or two.
		for (var i = 0; i < 8; i++)
		{
			EnsureLayout();
			if (row is not { Index: >= 0 and var index } || index >= _heights.Count || BodyHeight <= 0)
				break;
			var (top, bottom, now) = (_heights.TopOf(index), _heights.TopOf(index + 1), ScrollOffset.Y);
			if (top < now)
				ScrollTo(ScrollOffset.X, top, false);
			else if (bottom > now + BodyHeight + 0.01)
				ScrollTo(ScrollOffset.X, Math.Min(top, bottom - BodyHeight), false);
			if (ScrollOffset.Y == now)
				break;
		}
		if (column is { IsFrozen: false })
		{
			var (start, room) = (column.Offset - _frozenWidth, Width - _frozenWidth);
			var to = start < _scrolledX ? start : column.Offset + column.ActualWidth > _scrolledX + Width ? Math.Min(start, start + column.ActualWidth - room) : _scrolledX;
			to = Math.Clamp(to, 0, MaximumX);
			ScrollTo(IsRightToLeft ? MaximumX - to : to, ScrollOffset.Y, false);
			EnsureLayout();
		}
	}

	void OnScrolled()
	{
		if (_layingOut || !_connected)
			return;
		_scrolledX = IsRightToLeft ? MaximumX - ScrollOffset.X : ScrollOffset.X;
		HideToolTip();
		_dirty = true;
		EnsureLayout();
		if (_dragged is not null)
			DragTo(_dragPosition);
	}

	// Headers with a view scroll with their columns and stay at the top: they are placed again for each offset.
	protected override void ClipChildren(MgCanvas canvas) => canvas.ClipRect(Bounds.ToRenderRect());

	protected override Rect? ChildClipBounds => Bounds;
}
