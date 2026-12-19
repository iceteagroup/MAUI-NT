using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace Microsoft.Maui.Platform.MauiGraphics.Handlers;

#pragma warning disable CS0618 // ListView, TableView and the cells are obsolete, but apps still use them

/// <summary>A row of a ListView or TableView: the item highlight of <see cref="MgItemContainer"/> and a separator line under it.</summary>
public class MgCellContainer : MgItemContainer
{
	RenderColor? _separator;

	/// <summary>The line drawn along the bottom edge, or null for none.</summary>
	public RenderColor? SeparatorColor
	{
		get => _separator;
		set
		{
			if (_separator == value)
				return;
			_separator = value;
			Invalidate();
		}
	}

	protected override void OnDrawOverlay(MgCanvas canvas)
	{
		base.OnDrawOverlay(canvas);
		if (_separator is not { } color || Width <= 0 || Height <= 1)
			return;
		var paint = new RenderPaint { Color = color };
		canvas.DrawRect(new RenderRect(0, (float)Height - 1, (float)Width, (float)Height), paint);
	}
}

/// <summary>
/// ListView: the rows of its TemplatedItems (the cells MAUI creates from ItemTemplate, or a TextCell of each item's
/// text), with the header and footer, group headers (GroupHeaderTemplate, or GroupDisplayBinding's text), RowHeight
/// and HasUnevenRows, separators, the selected item's highlight, ItemTapped and ItemSelected, and ScrollTo. Rows are
/// realized as drawn views while they are in view. Pull to refresh and context actions are not drawn.
/// </summary>
public class ListViewHandler : MgViewHandler<ListView, MgItemsView>
{
	public static IPropertyMapper<ListView, ListViewHandler> Mapper =
		new PropertyMapper<ListView, ListViewHandler>(MgViewHandler.ViewMapper)
		{
			[nameof(ListView.ItemsSource)] = (h, _) => h.Engine.Reset(),
			[nameof(ListView.ItemTemplate)] = (h, _) => h.Engine.Reset(),
			[nameof(ListView.HeaderElement)] = (h, _) => h.Engine.Reset(),
			[nameof(ListView.FooterElement)] = (h, _) => h.Engine.Reset(),
			[nameof(ListView.IsGroupingEnabled)] = (h, _) => h.Engine.Reset(),
			[nameof(ListView.GroupHeaderTemplate)] = (h, _) => h.Engine.Reset(),
			[nameof(ListView.GroupDisplayBinding)] = (h, _) => h.Engine.Reset(),
			[nameof(ListView.RowHeight)] = (h, _) => h.Engine.InvalidateRowSizes(),
			[nameof(ListView.HasUnevenRows)] = (h, _) => h.Engine.InvalidateRowSizes(),
			[nameof(ListView.SeparatorVisibility)] = (h, _) => h.Engine.UpdateSeparators(),
			[nameof(ListView.SeparatorColor)] = (h, _) => h.Engine.UpdateSeparators(),
			[nameof(ListView.SelectedItem)] = (h, _) => h.Engine.UpdateSelection(),
			[nameof(ListView.SelectionMode)] = (h, _) => h.Engine.UpdateSelection(),
			[nameof(ListView.HorizontalScrollBarVisibility)] = MapScrollBars,
			[nameof(ListView.VerticalScrollBarVisibility)] = MapScrollBars,
		};

	public ListViewHandler() : base(Mapper)
	{
	}

	ListViewEngine? _engine;

	internal ListViewEngine Engine => _engine ??= new ListViewEngine(this);

	protected override MgItemsView CreatePlatformView() => new();

	protected override void ConnectHandler(MgItemsView platformView)
	{
		base.ConnectHandler(platformView);
		VirtualView.ScrollToRequested += OnScrollToRequested;
		Engine.Attach(platformView);
	}

	protected override void DisconnectHandler(MgItemsView platformView)
	{
		VirtualView.ScrollToRequested -= OnScrollToRequested;
		Engine.Detach();
		base.DisconnectHandler(platformView);
	}

	void OnScrollToRequested(object? sender, ScrollToRequestedEventArgs e) => Engine.ScrollTo(e);

	public override Size GetDesiredSize(double widthConstraint, double heightConstraint) => Engine.GetDesiredSize(VirtualView, widthConstraint, heightConstraint);

	public override void PlatformArrange(Rect frame)
	{
		base.PlatformArrange(frame);
		Engine.Arrange(frame.Size);
	}

	static void MapScrollBars(ListViewHandler handler, ListView view)
	{
		handler.PlatformView.HorizontalScrollBarVisibility = view.HorizontalScrollBarVisibility;
		handler.PlatformView.VerticalScrollBarVisibility = view.VerticalScrollBarVisibility;
	}
}

/// <summary>
/// TableView: its TableRoot's sections, each a title row and the section's cells (the same cells ListView draws),
/// with RowHeight and HasUnevenRows. Every Intent looks the same.
/// </summary>
public class TableViewHandler : MgViewHandler<TableView, MgItemsView>
{
	public static IPropertyMapper<TableView, TableViewHandler> Mapper =
		new PropertyMapper<TableView, TableViewHandler>(MgViewHandler.ViewMapper)
		{
			[nameof(TableView.Root)] = (h, _) => h.Engine.Reset(),
			[nameof(TableView.Intent)] = (h, _) => h.Engine.Reset(),
			[nameof(TableView.RowHeight)] = (h, _) => h.Engine.InvalidateRowSizes(),
			[nameof(TableView.HasUnevenRows)] = (h, _) => h.Engine.InvalidateRowSizes(),
		};

	public TableViewHandler() : base(Mapper)
	{
	}

	TableViewEngine? _engine;

	internal TableViewEngine Engine => _engine ??= new TableViewEngine(this);

	protected override MgItemsView CreatePlatformView() => new();

	protected override void ConnectHandler(MgItemsView platformView)
	{
		base.ConnectHandler(platformView);
		VirtualView.ModelChanged += OnModelChanged;
		Engine.Attach(platformView);
	}

	protected override void DisconnectHandler(MgItemsView platformView)
	{
		VirtualView.ModelChanged -= OnModelChanged;
		Engine.Detach();
		base.DisconnectHandler(platformView);
	}

	void OnModelChanged(object? sender, EventArgs e) => Engine.Reset();

	public override Size GetDesiredSize(double widthConstraint, double heightConstraint) => Engine.GetDesiredSize(VirtualView, widthConstraint, heightConstraint);

	public override void PlatformArrange(Rect frame)
	{
		base.PlatformArrange(frame);
		Engine.Arrange(frame.Size);
	}
}

/// <summary>
/// The rows of a ListView or TableView in a vertical, virtualized list: rows are measured and realized (their views
/// created and drawn) as they come into view, and released when they leave it. A row whose cell fails to build or
/// measure shows the error instead of taking the page down.
/// </summary>
internal abstract class CellListEngine
{
	protected enum RowKind
	{
		Header,
		Footer,
		GroupHeader,
		Cell,
	}

	protected sealed class Row
	{
		public RowKind Kind;
		/// <summary>The group (ListView) or section (TableView) index.</summary>
		public int Group;
		/// <summary>The index in the group (cells; -1 otherwise).</summary>
		public int Index = -1;
		/// <summary>The index among all the cells (-1 for headers and footers).</summary>
		public int ItemIndex = -1;
		public double Offset;
		public double Size = double.NaN;
	}

	sealed class Realized
	{
		public required int RowIndex;
		public required View View;
		public required MgCellContainer Container;
		public Cell? Cell;
		public CellPresenter? Presenter;

		EventHandler? _measureInvalidated;
		EventHandler? _forceUpdateSize;
		PropertyChangedEventHandler? _cellChanged;

		/// <summary>Follows the row's size (the cell's Height, ForceUpdateSize, its view's measure) and IsEnabled.</summary>
		public void Hook(CellListEngine engine)
		{
			_measureInvalidated = (_, _) => engine.RowChanged(this);
			View.MeasureInvalidated += _measureInvalidated;
			if (Cell is not { } cell)
				return;
			_forceUpdateSize = (_, _) => engine.RowChanged(this);
			cell.ForceUpdateSizeRequested += _forceUpdateSize;
			_cellChanged = (_, e) =>
			{
				if (e.PropertyName is nameof(Cell.Height) or nameof(Cell.RenderHeight))
					engine.RowChanged(this);
				else if (e.PropertyName == nameof(Cell.IsEnabled))
					Container.IsSelectable = engine.Rows[RowIndex].Kind == RowKind.Cell && cell.IsEnabled;
				else if (e.PropertyName == nameof(ViewCell.View))
					engine.Reset();
			};
			cell.PropertyChanged += _cellChanged;
		}

		public void Unhook()
		{
			View.MeasureInvalidated -= _measureInvalidated;
			if (Cell is not { } cell)
				return;
			cell.ForceUpdateSizeRequested -= _forceUpdateSize;
			cell.PropertyChanged -= _cellChanged;
		}
	}

	protected readonly List<Row> Rows = new();
	readonly Dictionary<int, Realized> _realized = new();
	MgItemsView? _node;
	Size _viewport;
	bool _busy;
	bool _resetPending = true;
	bool _relayoutQueued;
	int _itemCount;
	const double EstimatedRowHeight = 44;

	protected CellListEngine(IElementHandler handler)
	{
		Handler = handler;
	}

	protected IElementHandler Handler { get; }

	protected MgItemsView Node => _node ?? throw new InvalidOperationException("The list is not attached.");

	IMauiContext? Context => Handler.MauiContext;

	protected abstract VisualElement Owner { get; }

	// ── What the subclass supplies ──────────────────────────────────────────

	/// <summary>Fills <see cref="Rows"/> from the data (only the indexes: cells are fetched when realized).</summary>
	protected abstract void BuildRows();

	protected abstract Cell? CellAt(Row row);

	/// <summary>A header, footer or section title that is not a cell.</summary>
	protected abstract View? ViewAt(Row row);

	protected abstract bool HasUnevenRows { get; }

	protected abstract int RowHeight { get; }

	/// <summary>The separator under cell rows, or null for none.</summary>
	protected virtual RenderColor? SeparatorColor => null;

	protected virtual bool ShowsSelection => false;

	protected virtual bool IsSelected(Cell cell) => false;

	protected abstract void OnTapped(Row row, Cell cell);

	protected virtual void OnRealized(Cell cell)
	{
	}

	protected virtual void Watch()
	{
	}

	protected virtual void Unwatch()
	{
	}

	// ── Attach / reset ──────────────────────────────────────────────────────

	public void Attach(MgItemsView node)
	{
		_node = node;
		node.Orientation = ScrollOrientation.Vertical;
		node.Semantics.Role = MgSemanticRole.List;
		node.CollectionInfo = () => new MgSemanticCollection(_itemCount, _itemCount, 1, ShowsSelection ? MgSemanticSelectionMode.Single : MgSemanticSelectionMode.None);
		node.ScrollToIndex = index =>
		{
			var row = Rows.FindIndex(r => r.ItemIndex == index);
			if (row < 0)
				return false;
			ScrollToRow(row, ScrollToPosition.MakeVisible, false);
			return true;
		};
		node.Scrolled += OnScrolled;
		node.ThemeChanged += OnThemeChanged;
		Watch();
		Reset();
	}

	public void Detach()
	{
		if (_node is { } node)
		{
			node.Scrolled -= OnScrolled;
			node.ThemeChanged -= OnThemeChanged;
		}
		Unwatch();
		ReleaseAll();
	}

	void OnScrolled(object? sender, Point offset) => RealizeVisible();

	// The cells' colors and sizes that default to the theme's: built again.
	void OnThemeChanged(object? sender, EventArgs e) => Reset();

	/// <summary>Rebuilds the rows from the data on the next measure or arrange.</summary>
	public void Reset()
	{
		if (_node is null)
			return;
		ReleaseAll();
		_resetPending = true;
		Node.InvalidateLayout();
		((IView)Owner).InvalidateMeasure();
	}

	void Rebuild()
	{
		_resetPending = false;
		ReleaseAll();
		Rows.Clear();
		try
		{
			BuildRows();
		}
		catch (Exception ex)
		{
			// Data the list can't read (a broken ItemsSource, a group that is no collection): an empty list.
			Console.Error.WriteLine($"[maui-graphics] {Owner.GetType().Name} could not read its items: {ex.Message}");
			Rows.Clear();
		}
		_itemCount = 0;
		foreach (var row in Rows)
		{
			if (row.Kind == RowKind.Cell)
				row.ItemIndex = _itemCount++;
		}
		UpdateOffsets(0);
	}

	/// <summary>RowHeight or HasUnevenRows changed: every row is measured again.</summary>
	public void InvalidateRowSizes()
	{
		foreach (var row in Rows)
			row.Size = double.NaN;
		if (_node is null)
			return;
		Node.InvalidateLayout();
		((IView)Owner).InvalidateMeasure();
	}

	public void UpdateSeparators()
	{
		foreach (var realized in _realized.Values)
			realized.Container.SeparatorColor = SeparatorFor(Rows[realized.RowIndex]);
	}

	RenderColor? SeparatorFor(Row row) => row.Kind == RowKind.Cell ? SeparatorColor : null;

	public void UpdateSelection()
	{
		foreach (var realized in _realized.Values)
			ApplySelection(realized);
	}

	void ApplySelection(Realized realized)
	{
		var isCell = realized.Cell is not null && Rows[realized.RowIndex].Kind == RowKind.Cell;
		realized.Container.DrawsHighlight = isCell && ShowsSelection;
		realized.Container.IsSelected = isCell && IsSelected(realized.Cell!);
	}

	// ── Measuring and arranging ─────────────────────────────────────────────

	public Size GetDesiredSize(IView view, double widthConstraint, double heightConstraint)
	{
		var (wc, hc) = MgViewHandler.ConstrainToView(view, widthConstraint, heightConstraint);
		var desired = Measure(wc, hc);
		return new Size(
			Microsoft.Maui.Layouts.LayoutManager.ResolveConstraints(widthConstraint, view.Width, desired.Width, view.MinimumWidth, view.MaximumWidth),
			Microsoft.Maui.Layouts.LayoutManager.ResolveConstraints(heightConstraint, view.Height, desired.Height, view.MinimumHeight, view.MaximumHeight));
	}

	/// <summary>The constraint across; along the list the constraint, or (unbounded, in a stack) all the rows.</summary>
	Size Measure(double width, double height)
	{
		if (_resetPending)
			Rebuild();
		var cross = double.IsFinite(width) ? width : 400;
		if (cross != _viewport.Width)
		{
			foreach (var row in Rows)
				row.Size = double.NaN;
		}
		_viewport = new Size(cross, Math.Max(_viewport.Height, 1));
		if (double.IsFinite(height))
			return new Size(cross, height);

		_busy = true;
		try
		{
			for (var i = 0; i < Rows.Count; i++)
			{
				if (double.IsNaN(Rows[i].Size))
					MeasureRow(i);
			}
		}
		finally
		{
			_busy = false;
		}
		UpdateOffsets(0);
		return new Size(cross, TotalExtent);
	}

	public void Arrange(Size size)
	{
		if (_resetPending)
			Rebuild();
		if (size.Width != _viewport.Width)
		{
			foreach (var row in Rows)
				row.Size = double.NaN;
		}
		_viewport = size;
		UpdateOffsets(0);
		RealizeVisible();
	}

	double SizeOf(int row) => double.IsNaN(Rows[row].Size) ? EstimatedRowHeight : Rows[row].Size;

	double TotalExtent => Rows.Count == 0 ? 0 : Rows[^1].Offset + SizeOf(Rows.Count - 1);

	void UpdateOffsets(int from)
	{
		var offset = from == 0 ? 0 : Rows[from - 1].Offset + SizeOf(from - 1);
		for (var i = from; i < Rows.Count; i++)
		{
			Rows[i].Offset = offset;
			offset += SizeOf(i);
		}
		if (_node is not null)
			Node.Extent = new Size(_viewport.Width, offset);
	}

	/// <summary>The height the list gives a row whatever its content (RowHeight, or the cell's Height with uneven rows), or NaN.</summary>
	double FixedHeight(Row row, Cell? cell)
	{
		if (row.Kind is RowKind.Header or RowKind.Footer)
			return double.NaN;
		if (HasUnevenRows)
			return cell is { Height: > 0 } ? cell.Height : double.NaN;
		// As Cell.RenderHeight: RowHeight sizes every cell, group header cells too (not a TableSection's title).
		return cell is not null && RowHeight > 0 ? RowHeight : double.NaN;
	}

	/// <summary>Measures a row, realizing it if it isn't (it stays realized: the caller releases what is out of view).</summary>
	void MeasureRow(int index)
	{
		var row = Rows[index];
		var realized = Realize(index);
		if (realized is null)
		{
			row.Size = 0;
			return;
		}
		var fixedHeight = FixedHeight(row, realized.Cell);
		if (!double.IsNaN(fixedHeight))
		{
			row.Size = fixedHeight;
			return;
		}
		try
		{
			row.Size = Math.Max(0, realized.View.Measure(_viewport.Width, double.PositiveInfinity).Height);
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine($"[maui-graphics] A {Owner.GetType().Name} row failed to measure: {ex.Message}");
			row.Size = EstimatedRowHeight;
		}
		if (!double.IsFinite(row.Size))
			row.Size = EstimatedRowHeight;
	}

	void RealizeVisible()
	{
		if (_busy || _node is null)
			return;
		_busy = true;
		try
		{
			var buffer = _viewport.Height * 0.5;
			var start = Node.ScrollOffset.Y - buffer;
			var end = Node.ScrollOffset.Y + _viewport.Height + buffer;

			// Measure rows from the first visible one; the offsets after a measured row move with it.
			var visible = new HashSet<int>();
			for (var i = FirstRowAt(Math.Max(0, start)); i < Rows.Count && Rows[i].Offset <= end; i++)
			{
				if (double.IsNaN(Rows[i].Size))
				{
					MeasureRow(i);
					UpdateOffsets(i);
				}
				visible.Add(i);
			}

			foreach (var key in _realized.Keys.Where(k => !visible.Contains(k)).ToList())
				Release(key);

			foreach (var row in visible)
				ArrangeRow(row);
		}
		finally
		{
			_busy = false;
		}
	}

	int FirstRowAt(double offset)
	{
		int lo = 0, hi = Rows.Count - 1, result = 0;
		while (lo <= hi)
		{
			var mid = (lo + hi) / 2;
			if (Rows[mid].Offset <= offset)
			{
				result = mid;
				lo = mid + 1;
			}
			else
			{
				hi = mid - 1;
			}
		}
		return result;
	}

	void ArrangeRow(int index)
	{
		if (Realize(index) is not { } realized)
			return;
		var row = Rows[index];
		var rect = new Rect(0, row.Offset, _viewport.Width, SizeOf(index));
		realized.Container.Frame = rect;
		try
		{
			realized.View.Measure(rect.Width, rect.Height);
			realized.View.Arrange(new Rect(0, 0, rect.Width, rect.Height));
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine($"[maui-graphics] A {Owner.GetType().Name} row failed to lay out: {ex.Message}");
		}
	}

	/// <summary>A row's content changed size (a cell's Height, ForceUpdateSize, its view's measure): measured again soon.</summary>
	void RowChanged(Realized realized)
	{
		if (_busy || !_realized.TryGetValue(realized.RowIndex, out var current) || current != realized)
			return;
		Rows[realized.RowIndex].Size = double.NaN;
		if (_relayoutQueued)
			return;
		_relayoutQueued = true;
		void Relayout()
		{
			_relayoutQueued = false;
			if (_node is null || _resetPending)
				return;
			UpdateOffsets(0);
			RealizeVisible();
		}
		if (Owner.Dispatcher is { } dispatcher)
			dispatcher.Dispatch(Relayout);
		else
			Relayout();
	}

	// ── Realizing rows ──────────────────────────────────────────────────────

	Realized? Realize(int rowIndex)
	{
		if (_realized.TryGetValue(rowIndex, out var existing))
			return existing;
		if (Context is not { } context || rowIndex < 0 || rowIndex >= Rows.Count)
			return null;

		var row = Rows[rowIndex];
		Cell? cell = null;
		CellPresenter? presenter = null;
		View? view;
		MgView node;
		try
		{
			if (row.Kind is RowKind.Header or RowKind.Footer || (row.Kind == RowKind.GroupHeader && ViewAt(row) is not null))
			{
				view = ViewAt(row);
			}
			else
			{
				cell = CellAt(row);
				if (cell is not null)
				{
					presenter = CellPresenter.Create(cell, row.Kind == RowKind.GroupHeader);
					view = presenter.View;
				}
				else
				{
					view = null;
				}
			}
			if (view is null)
				return null;
			node = (MgView)Microsoft.Maui.Platform.ElementExtensions.ToPlatform(view, context);
		}
		catch (Exception ex)
		{
			// A cell that fails (a template that throws, a broken binding) shows why, in its row.
			Console.Error.WriteLine($"[maui-graphics] A {Owner.GetType().Name} cell failed: {ex}");
			presenter?.Dispose();
			presenter = null;
			view = new Label
			{
				Text = $"{ex.GetType().Name}: {ex.Message}",
				TextColor = MgTheme.Current.Error.ToMauiColor(),
				FontSize = 12,
				Padding = new Thickness(16, 8),
				LineBreakMode = LineBreakMode.TailTruncation,
			};
			try
			{
				node = (MgView)Microsoft.Maui.Platform.ElementExtensions.ToPlatform(view, context);
			}
			catch
			{
				return null;
			}
		}

		var container = new MgCellContainer();
		container.Add(node);
		var realized = new Realized { RowIndex = rowIndex, View = view, Container = container, Cell = cell, Presenter = presenter };
		container.ItemIndex = row.ItemIndex;
		container.IsSelectable = row.Kind == RowKind.Cell && cell is { IsEnabled: true };
		container.SeparatorColor = SeparatorFor(row);
		container.Tapped += (_, _) =>
		{
			if (realized.Cell is { } tapped && Rows.Count > realized.RowIndex && Rows[realized.RowIndex].Kind == RowKind.Cell)
				SafeTap(Rows[realized.RowIndex], tapped);
		};
		ApplySelection(realized);
		realized.Hook(this);
		_realized[rowIndex] = realized;
		Node.Add(container);
		if (cell is not null && row.Kind == RowKind.Cell)
		{
			try
			{
				cell.SendAppearing();
				OnRealized(cell);
			}
			catch (Exception ex)
			{
				Console.Error.WriteLine($"[maui-graphics] A {Owner.GetType().Name} cell's Appearing failed: {ex.Message}");
			}
		}
		return realized;
	}

	void SafeTap(Row row, Cell cell)
	{
		try
		{
			OnTapped(row, cell);
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine($"[maui-graphics] A {Owner.GetType().Name} tap handler failed: {ex}");
		}
	}

	void Release(int rowIndex)
	{
		if (!_realized.Remove(rowIndex, out var realized))
			return;
		Node.Remove(realized.Container);
		realized.Unhook();
		if (realized.Cell is { } cell && Rows.Count > rowIndex && Rows[rowIndex].Kind == RowKind.Cell)
		{
			try
			{
				cell.SendDisappearing();
			}
			catch (Exception ex)
			{
				Console.Error.WriteLine($"[maui-graphics] A {Owner.GetType().Name} cell's Disappearing failed: {ex.Message}");
			}
		}
		realized.Presenter?.Dispose();
		try
		{
			realized.View.Handler?.DisconnectHandler();
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine($"[maui-graphics] A {Owner.GetType().Name} row failed to disconnect: {ex.Message}");
		}
	}

	void ReleaseAll()
	{
		if (_node is null)
			return;
		foreach (var key in _realized.Keys.ToList())
			Release(key);
	}

	// ── ScrollTo ────────────────────────────────────────────────────────────

	protected void ScrollToRow(int rowIndex, ScrollToPosition position, bool animated)
	{
		if (_resetPending)
			Rebuild();
		if (rowIndex < 0 || rowIndex >= Rows.Count)
			return;
		// Measure up to the target so its offset is exact.
		_busy = true;
		try
		{
			for (var i = 0; i <= rowIndex; i++)
			{
				if (double.IsNaN(Rows[i].Size))
					MeasureRow(i);
			}
		}
		finally
		{
			_busy = false;
		}
		UpdateOffsets(0);
		var row = Rows[rowIndex];
		var size = SizeOf(rowIndex);
		var current = Node.ScrollOffset.Y;
		var length = _viewport.Height;
		var target = position switch
		{
			ScrollToPosition.Start => row.Offset,
			ScrollToPosition.Center => row.Offset - (length - size) / 2,
			ScrollToPosition.End => row.Offset - length + size,
			_ => row.Offset < current ? row.Offset : row.Offset + size > current + length ? row.Offset - length + size : current,
		};
		Node.ScrollTo(0, target, animated);
		RealizeVisible();
	}

	protected void ScrollToOffset(double y, bool animated)
	{
		Node.ScrollTo(0, y, animated);
		RealizeVisible();
	}

}

internal sealed class ListViewEngine : CellListEngine
{
	ITemplatedItemsList<Cell>? _watched;

	public ListViewEngine(ListViewHandler handler) : base(handler)
	{
	}

	ListView List => (ListView)Handler.VirtualView!;

	protected override VisualElement Owner => List;

	ITemplatedItemsList<Cell> Items => ((ITemplatedItemsView<Cell>)List).TemplatedItems;

	protected override void Watch()
	{
		_watched = Items;
		_watched.CollectionChanged += OnItemsChanged;
		_watched.GroupedCollectionChanged += OnItemsChanged;
	}

	protected override void Unwatch()
	{
		if (_watched is null)
			return;
		_watched.CollectionChanged -= OnItemsChanged;
		_watched.GroupedCollectionChanged -= OnItemsChanged;
		_watched = null;
	}

	void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Reset();

	protected override void BuildRows()
	{
		var list = List;
		if (list.HeaderElement is View)
			Rows.Add(new Row { Kind = RowKind.Header });
		var items = Items;
		if (list.IsGroupingEnabled)
		{
			for (var g = 0; g < items.Count; g++)
			{
				var group = items.GetGroup(g);
				Rows.Add(new Row { Kind = RowKind.GroupHeader, Group = g });
				for (var i = 0; i < group.Count; i++)
					Rows.Add(new Row { Kind = RowKind.Cell, Group = g, Index = i });
			}
		}
		else
		{
			for (var i = 0; i < items.Count; i++)
				Rows.Add(new Row { Kind = RowKind.Cell, Index = i });
		}
		if (list.FooterElement is View)
			Rows.Add(new Row { Kind = RowKind.Footer });
	}

	protected override Cell? CellAt(Row row)
	{
		var items = Items;
		return row.Kind switch
		{
			RowKind.GroupHeader => items.GetGroup(row.Group).HeaderContent,
			RowKind.Cell => List.IsGroupingEnabled ? items.GetGroup(row.Group)[row.Index] : items[row.Index],
			_ => null,
		};
	}

	protected override View? ViewAt(Row row) => row.Kind switch
	{
		RowKind.Header => List.HeaderElement as View,
		RowKind.Footer => List.FooterElement as View,
		_ => null,
	};

	protected override bool HasUnevenRows => List.HasUnevenRows;

	protected override int RowHeight => List.RowHeight;

	protected override RenderColor? SeparatorColor => List.SeparatorVisibility == SeparatorVisibility.None
		? null
		: List.SeparatorColor?.ToRender() ?? MgTheme.Current.Outline.WithOpacity(0.35);

	protected override bool ShowsSelection => List.SelectionMode != ListViewSelectionMode.None;

	protected override bool IsSelected(Cell cell) => List.SelectedItem is { } selected && Equals(cell.BindingContext, selected);

	protected override void OnTapped(Row row, Cell cell) => List.NotifyRowTapped(row.Group, row.Index, cell, isContextMenuRequested: false);

	protected override void OnRealized(Cell cell) => List.SendCellAppearing(cell);

	public void ScrollTo(ScrollToRequestedEventArgs e)
	{
		if (e.Mode == ScrollToMode.Position)
		{
			ScrollToOffset(e.ScrollY, e.ShouldAnimate);
			return;
		}
		var request = (ITemplatedItemsListScrollToRequestedEventArgs)e;
		var (group, index) = List.IsGroupingEnabled
			? Items.GetGroupAndIndexOfItem(request.Group, request.Item) is { } found ? (found.Item1, found.Item2) : (-1, -1)
			: (0, Items.ListProxy.IndexOf(request.Item));
		if (group < 0)
			return;
		// An item of -1 in a group scrolls to the group's header.
		var row = Rows.FindIndex(r => index < 0
			? r.Kind == RowKind.GroupHeader && r.Group == group
			: r.Kind == RowKind.Cell && r.Group == group && r.Index == index);
		ScrollToRow(row, e.Position, e.ShouldAnimate);
	}
}

internal sealed class TableViewEngine : CellListEngine
{
	public TableViewEngine(TableViewHandler handler) : base(handler)
	{
	}

	TableView Table => (TableView)Handler.VirtualView!;

	protected override VisualElement Owner => Table;

	protected override void BuildRows()
	{
		var model = Table.Model;
		if (model is null)
			return;
		for (var s = 0; s < model.GetSectionCount(); s++)
		{
			if (model.GetHeaderCell(s) is not null || !string.IsNullOrEmpty(model.GetSectionTitle(s)))
				Rows.Add(new Row { Kind = RowKind.GroupHeader, Group = s });
			for (var i = 0; i < model.GetRowCount(s); i++)
				Rows.Add(new Row { Kind = RowKind.Cell, Group = s, Index = i });
		}
	}

	protected override Cell? CellAt(Row row) => row.Kind switch
	{
		RowKind.GroupHeader => Table.Model.GetHeaderCell(row.Group),
		RowKind.Cell => Table.Model.GetCell(row.Group, row.Index),
		_ => null,
	};

	// A section's title, when it has no header cell.
	protected override View? ViewAt(Row row)
	{
		if (row.Kind != RowKind.GroupHeader || Table.Model.GetHeaderCell(row.Group) is not null)
			return null;
		return CellPresenter.SectionTitle(Table.Model.GetSectionTitle(row.Group), Table.Model.GetSectionTextColor(row.Group));
	}

	protected override bool HasUnevenRows => Table.HasUnevenRows;

	protected override int RowHeight => Table.RowHeight;

	protected override RenderColor? SeparatorColor => MgTheme.Current.Outline.WithOpacity(0.35);

	protected override void OnTapped(Row row, Cell cell) => Table.Model.RowSelected(cell);
}

/// <summary>
/// The view a cell is drawn with: a ViewCell's View, or drawn controls laid out as the platforms lay out TextCell,
/// ImageCell, SwitchCell and EntryCell, in the theme's colors and kept in step with the cell both ways.
/// </summary>
internal sealed class CellPresenter : IDisposable
{
	readonly Cell _cell;
	Action? _apply;
	Action? _unhook;

	CellPresenter(Cell cell, View view)
	{
		_cell = cell;
		View = view;
	}

	public View View { get; }

	/// <summary>The view for <paramref name="cell"/>; a group header's default TextCell is drawn as a header.</summary>
	public static CellPresenter Create(Cell cell, bool groupHeader)
	{
		var theme = MgTheme.Current;
		CellPresenter presenter;
		switch (cell)
		{
			case ViewCell viewCell:
				return new CellPresenter(cell, viewCell.View ?? new ContentView());

			case ImageCell imageCell:
			{
				var (texts, apply) = TextBlock(imageCell, groupHeader);
				var image = new Image { WidthRequest = 40, HeightRequest = 40, Aspect = Aspect.AspectFit, VerticalOptions = LayoutOptions.Center };
				var grid = Row(groupHeader);
				grid.ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)];
				grid.ColumnSpacing = 12;
				grid.Add(image, 0);
				grid.Add(texts, 1);
				presenter = new CellPresenter(cell, grid);
				presenter._apply = () =>
				{
					apply();
					image.Source = imageCell.ImageSource;
					image.IsVisible = imageCell.ImageSource is not null;
				};
				break;
			}

			case TextCell textCell:
			{
				var (texts, apply) = TextBlock(textCell, groupHeader);
				var grid = Row(groupHeader);
				grid.Add(texts);
				if (groupHeader)
					grid.BackgroundColor = theme.SurfaceVariant.ToMauiColor(0.5f);
				presenter = new CellPresenter(cell, grid) { _apply = apply };
				break;
			}

			case SwitchCell switchCell:
			{
				var label = new Label { FontSize = theme.FontSize + 1, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation };
				var toggle = new Switch { VerticalOptions = LayoutOptions.Center };
				var grid = Row(groupHeader);
				grid.ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)];
				grid.ColumnSpacing = 12;
				grid.Add(label, 0);
				grid.Add(toggle, 1);
				presenter = new CellPresenter(cell, grid);
				presenter._apply = () =>
				{
					label.Text = switchCell.Text;
					if (toggle.IsToggled != switchCell.On)
						toggle.IsToggled = switchCell.On;
					toggle.OnColor = switchCell.OnColor;
					grid.IsEnabled = switchCell.IsEnabled;
				};
				EventHandler<ToggledEventArgs> toggled = (_, e) =>
				{
					if (switchCell.On != e.Value)
						switchCell.On = e.Value;
				};
				toggle.Toggled += toggled;
				presenter._unhook = () => toggle.Toggled -= toggled;
				break;
			}

			case EntryCell entryCell:
			{
				var label = new Label { FontSize = theme.FontSize + 1, VerticalOptions = LayoutOptions.Center };
				var entry = new Entry { VerticalOptions = LayoutOptions.Center };
				var grid = Row(groupHeader);
				grid.ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)];
				grid.ColumnSpacing = 12;
				grid.Add(label, 0);
				grid.Add(entry, 1);
				presenter = new CellPresenter(cell, grid);
				presenter._apply = () =>
				{
					label.Text = entryCell.Label;
					label.TextColor = entryCell.LabelColor;
					label.IsVisible = !string.IsNullOrEmpty(entryCell.Label);
					if (entry.Text != entryCell.Text)
						entry.Text = entryCell.Text;
					entry.Placeholder = entryCell.Placeholder;
					entry.Keyboard = entryCell.Keyboard;
					entry.HorizontalTextAlignment = entryCell.HorizontalTextAlignment;
					entry.VerticalTextAlignment = entryCell.VerticalTextAlignment;
					grid.IsEnabled = entryCell.IsEnabled;
				};
				EventHandler<TextChangedEventArgs> changed = (_, e) =>
				{
					if (entryCell.Text != e.NewTextValue)
						entryCell.Text = e.NewTextValue;
				};
				EventHandler completed = (_, _) => entryCell.SendCompleted();
				entry.TextChanged += changed;
				entry.Completed += completed;
				presenter._unhook = () =>
				{
					entry.TextChanged -= changed;
					entry.Completed -= completed;
				};
				break;
			}

			default:
				// A cell type this backend has no view for: an empty row.
				return new CellPresenter(cell, Row(groupHeader));
		}

		presenter.Apply();
		cell.PropertyChanged += presenter.OnCellPropertyChanged;
		return presenter;
	}

	/// <summary>A TableSection's title: the section's TextColor, else the theme's primary color.</summary>
	public static View SectionTitle(string? title, Color? color)
	{
		var theme = MgTheme.Current;
		return new Label
		{
			Text = title,
			TextColor = color ?? theme.Primary.ToMauiColor(),
			FontSize = theme.FontSize,
			FontAttributes = FontAttributes.Bold,
			Padding = new Thickness(16, 12, 16, 6),
			LineBreakMode = LineBreakMode.TailTruncation,
		};
	}

	static Grid Row(bool groupHeader) => new()
	{
		Padding = new Thickness(16, groupHeader ? 4 : 6),
		MinimumHeightRequest = groupHeader ? 32 : 44,
	};

	/// <summary>A TextCell's text and detail, one line each, centered in the row.</summary>
	static (View View, Action Apply) TextBlock(TextCell cell, bool groupHeader)
	{
		var theme = MgTheme.Current;
		var text = new Label
		{
			FontSize = theme.FontSize + (groupHeader ? 0 : 1),
			FontAttributes = groupHeader ? FontAttributes.Bold : FontAttributes.None,
			LineBreakMode = LineBreakMode.TailTruncation,
		};
		var detail = new Label { FontSize = Math.Max(1, theme.FontSize - 2), LineBreakMode = LineBreakMode.TailTruncation };
		var stack = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center, Children = { text, detail } };
		return (stack, () =>
		{
			text.Text = cell.Text;
			text.TextColor = cell.TextColor;
			detail.Text = cell.Detail;
			detail.TextColor = cell.DetailColor ?? theme.OnSurfaceMuted.ToMauiColor();
			detail.IsVisible = !string.IsNullOrEmpty(cell.Detail);
			stack.Opacity = cell.IsEnabled ? 1 : theme.DisabledOpacity;
		});
	}

	void OnCellPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		try
		{
			Apply();
		}
		catch (Exception ex)
		{
			Console.Error.WriteLine($"[maui-graphics] A {_cell.GetType().Name} failed to update: {ex.Message}");
		}
	}

	public void Apply() => _apply?.Invoke();

	public void Dispose()
	{
		_cell.PropertyChanged -= OnCellPropertyChanged;
		_unhook?.Invoke();
	}
}
