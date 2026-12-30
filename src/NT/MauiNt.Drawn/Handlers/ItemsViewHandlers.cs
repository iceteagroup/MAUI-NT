using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace Microsoft.Maui.Platform.MauiGraphics.Handlers;

/// <summary>A scrolling viewport whose extent is computed by its owner rather than from its children (a virtualized list).</summary>
public partial class MgItemsView : MgScrollView
{
	Size _extent;

	/// <summary>The full size of the content, realized or not.</summary>
	public Size Extent
	{
		get => _extent;
		set
		{
			if (_extent == value)
				return;
			_extent = value;
			Clamp();
			Invalidate();
		}
	}

	public override Size ContentSize => _extent;

	/// <summary>Called on a drag release; a carousel snaps to a page here.</summary>
	public Func<Vector2, bool>? DragReleased { get; set; }

	protected override bool OnDragReleased(Vector2 velocity) => DragReleased?.Invoke(velocity) ?? false;

	/// <summary>The carousel whose pages this shows; null for a list.</summary>
	internal CarouselEngine? Paging { get; set; }

	internal override double SnapLength => Paging?.PageStride ?? 0;

	// A looping carousel goes on and on for the remote backend's page: from the middle of a long way of whole pages.
	double LoopMiddle => Paging is { Loops: true, PageStride: var stride } ? Math.Ceiling(LoopWay / stride) * stride : 0;

	const double LoopWay = 1 << 18;

	internal override Point PageOffset
	{
		get
		{
			if (LoopMiddle is not (> 0 and var middle))
				return base.PageOffset;
			var way = middle - Paging!.LoopedPages * Paging.PageStride % middle;
			return new Point(base.PageOffset.X + (ScrollsHorizontally ? way : 0), base.PageOffset.Y + (ScrollsVertically ? way : 0));
		}
	}

	internal override Size PageRange
		=> base.PageRange is { IsZero: false } && LoopMiddle is > 0 and var middle
			? new Size(ScrollsHorizontally ? 2 * middle : 0, ScrollsVertically ? 2 * middle : 0) : base.PageRange;

	internal override void BeginPan() => Paging?.BeginPan();

	internal override void EndPan() => Paging?.EndPan();

	/// <summary>The list's size for assistive technology, counted from its items source (set by the handler).</summary>
	public Func<MgSemanticCollection?>? CollectionInfo { get; set; }

	/// <summary>Brings the item at a data index into view (set by the handler).</summary>
	public Func<int, bool>? ScrollToIndex { get; set; }

	protected internal override MgSemanticCollection? SemanticCollection => CollectionInfo?.Invoke();

	protected internal override bool SemanticScrollToIndex(int index) => ScrollToIndex?.Invoke(index) ?? false;

	/// <summary>The user picked an item (also the one that is selected already).</summary>
	internal event Action<object?>? ItemTapped;

	internal void RaiseItemTapped(object? item) => ItemTapped?.Invoke(item);

	/// <summary>The page for assistive technology where the owner knows it better than the offset does (a carousel).</summary>
	internal Func<(int Page, int Pages)>? PageInfo { get; set; }

	public override (int Page, int Pages) PagePosition => PageInfo?.Invoke() ?? base.PagePosition;
}

/// <summary>Wraps one realized item: draws the selection and hover highlight and turns a tap into a selection.</summary>
public class MgItemContainer : MgView
{
	bool _isSelected;

	public MgItemContainer()
	{
		HandlesInput = true;
	}

	public event EventHandler? Tapped;

	public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

	/// <summary>Draw the default highlight (when the item's template has no Selected visual state of its own).</summary>
	public bool DrawsHighlight { get; set; }

	public bool IsSelectable
	{
		get => _isSelectable;
		set
		{
			_isSelectable = value;
			// A selectable item takes keyboard focus (arrow keys move among the items, Space / Enter select).
			IsFocusable = value && ItemIndex >= 0;
			Semantics.Tap = IsFocusable ? Select : null;
		}
	}

	bool _isSelectable;
	int _itemIndex = -1;
	int _row = -1;
	int _column = -1;

	/// <summary>The item's index among all the items (-1 for a header, footer or group header); set by the engine.</summary>
	public int ItemIndex
	{
		get => _itemIndex;
		set
		{
			_itemIndex = value;
			Semantics.Role = value < 0 ? MgSemanticRole.None : (Parent as MgItemsView)?.Semantics.Role == MgSemanticRole.Grid ? MgSemanticRole.Cell : MgSemanticRole.ListItem;
		}
	}

	/// <summary>Row and column of the item in a grid layout (-1 in a linear one).</summary>
	public void SetCell(int row, int column)
	{
		_row = row;
		_column = column;
	}

	internal bool Select()
	{
		Tapped?.Invoke(this, EventArgs.Empty);
		return true;
	}

	protected internal override bool SemanticMergesDescendants => _itemIndex >= 0;

	protected internal override bool? SemanticSelected => _itemIndex >= 0 && IsSelectable ? _isSelected : null;

	protected internal override MgSemanticCollectionItem? SemanticCollectionItem
		=> _itemIndex >= 0 && (Parent as MgItemsView)?.SemanticCollection is { } collection
			? new MgSemanticCollectionItem(_itemIndex, collection.ItemCount, _row, _column)
			: null;

	protected internal override double FocusRingRadius => 2;

	protected override void DrawBackground(MgCanvas canvas)
	{
		base.DrawBackground(canvas);
		if (!DrawsHighlight || !IsSelectable)
			return;
		var theme = MgTheme.Current;
		var alpha = _isSelected ? 1.0 : IsPointerOver ? 0.4 : 0;
		if (alpha <= 0)
			return;
		var paint = new RenderPaint { IsAntialias = true, Color = theme.PrimaryContainer.WithOpacity(alpha) };
		canvas.DrawRect(Bounds.ToRenderRect(), paint);
	}

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		if (IsSelectable && e.Buttons != MgPointerButtons.Secondary)
			e.Handled = true;
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		if (e.Position.X >= 0 && e.Position.Y >= 0 && e.Position.X <= Width && e.Position.Y <= Height)
			Tapped?.Invoke(this, EventArgs.Empty);
	}
}

/// <summary>
/// CollectionView (and the base of CarouselView): a virtualized, recycling items host. Linear and grid layouts in
/// either orientation, grouping with group headers and footers, a header and footer, the empty view, single and
/// multiple selection (with the Selected visual state), RemainingItemsThreshold, ScrollTo and Scrolled.
/// </summary>
public class ItemsViewHandler<TItemsView> : MgViewHandler<TItemsView, MgItemsView>
	where TItemsView : ItemsView
{
	public static IPropertyMapper<TItemsView, ItemsViewHandler<TItemsView>> ItemsMapper =
		new PropertyMapper<TItemsView, ItemsViewHandler<TItemsView>>(MgViewHandler.ViewMapper)
		{
			[nameof(ItemsView.ItemsSource)] = (h, _) => h.Engine.Reset(),
			[nameof(ItemsView.ItemTemplate)] = (h, _) => h.Engine.Reset(recycle: false),
			[nameof(ItemsView.EmptyView)] = (h, _) => h.Engine.Reset(),
			[nameof(ItemsView.EmptyViewTemplate)] = (h, _) => h.Engine.Reset(),
			[nameof(StructuredItemsView.Header)] = (h, _) => h.Engine.ResetHeader(),
			[nameof(StructuredItemsView.HeaderTemplate)] = (h, _) => h.Engine.ResetHeader(),
			[nameof(StructuredItemsView.Footer)] = (h, _) => h.Engine.ResetFooter(),
			[nameof(StructuredItemsView.FooterTemplate)] = (h, _) => h.Engine.ResetFooter(),
			[nameof(StructuredItemsView.ItemsLayout)] = (h, _) => h.Engine.UpdateLayoutSettings(),
			[nameof(StructuredItemsView.ItemSizingStrategy)] = (h, _) => h.Engine.Reset(),
			[nameof(GroupableItemsView.IsGrouped)] = (h, _) => h.Engine.Reset(),
			[nameof(GroupableItemsView.GroupHeaderTemplate)] = (h, _) => h.Engine.Reset(recycle: false),
			[nameof(GroupableItemsView.GroupFooterTemplate)] = (h, _) => h.Engine.Reset(recycle: false),
			[nameof(SelectableItemsView.SelectionMode)] = (h, _) => h.Engine.UpdateSelection(),
			[nameof(SelectableItemsView.SelectedItem)] = (h, _) => h.Engine.UpdateSelection(),
			[nameof(SelectableItemsView.SelectedItems)] = (h, _) => h.Engine.WatchSelectedItems(),
			[nameof(ItemsView.HorizontalScrollBarVisibility)] = MapScrollBars,
			[nameof(ItemsView.VerticalScrollBarVisibility)] = MapScrollBars,
		};

	public ItemsViewHandler() : base(ItemsMapper)
	{
	}

	protected ItemsViewHandler(IPropertyMapper mapper) : base(mapper)
	{
	}

	ItemsEngine? _engine;

	internal ItemsEngine Engine => _engine ??= CreateEngine();

	private protected virtual ItemsEngine CreateEngine() => new(this);

	protected override MgItemsView CreatePlatformView() => new();

	protected override void ConnectHandler(MgItemsView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.Scrolled += OnScrolled;
		VirtualView.ScrollToRequested += OnScrollToRequested;
		VirtualView.BindingContextChanged += Engine.OnOwnerBindingContextChanged;
		Engine.Attach();
	}

	protected override void DisconnectHandler(MgItemsView platformView)
	{
		platformView.Scrolled -= OnScrolled;
		VirtualView.ScrollToRequested -= OnScrollToRequested;
		VirtualView.BindingContextChanged -= Engine.OnOwnerBindingContextChanged;
		Engine.Detach();
		base.DisconnectHandler(platformView);
	}

	void OnScrolled(object? sender, Point offset) => Engine.OnScrolled(offset);

	void OnScrollToRequested(object? sender, ScrollToRequestEventArgs e) => Engine.ScrollTo(e);

	public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
	{
		IView view = VirtualView;
		var (wc, hc) = MgViewHandler.ConstrainToView(view, widthConstraint, heightConstraint);
		var desired = Engine.Measure(wc, hc);
		return new Size(
			Microsoft.Maui.Layouts.LayoutManager.ResolveConstraints(widthConstraint, view.Width, desired.Width, view.MinimumWidth, view.MaximumWidth),
			Microsoft.Maui.Layouts.LayoutManager.ResolveConstraints(heightConstraint, view.Height, desired.Height, view.MinimumHeight, view.MaximumHeight));
	}

	public override void PlatformArrange(Rect frame)
	{
		base.PlatformArrange(frame);
		Engine.Arrange(frame.Size);
	}

	static void MapScrollBars(ItemsViewHandler<TItemsView> handler, TItemsView view)
	{
		handler.PlatformView.HorizontalScrollBarVisibility = view.HorizontalScrollBarVisibility;
		handler.PlatformView.VerticalScrollBarVisibility = view.VerticalScrollBarVisibility;
	}

	internal new IMauiContext? MauiContext => base.MauiContext;
}

public class CollectionViewHandler : ItemsViewHandler<ReorderableItemsView>
{
}

/// <summary>The rows of an items view (header, group headers and footers, lines of items, footer), virtualized.</summary>
internal partial class ItemsEngine
{
	protected enum RowKind
	{
		Header,
		Footer,
		GroupHeader,
		GroupFooter,
		Items,
		Empty,
	}

	protected sealed class Row
	{
		public RowKind Kind;
		/// <summary>The items on this line (one for a linear layout, up to the span for a grid).</summary>
		public List<object?> Items = new();
		public object? Group;
		public int FirstItemIndex;
		public double Offset;
		/// <summary>NaN until it is measured, and when it has to be measured again.</summary>
		public double Size = double.NaN;
		/// <summary>The size when it was measured last, the best guess until it is measured again; NaN before.</summary>
		public double LastSize = double.NaN;
	}

	protected sealed class Realized
	{
		public required IView View;
		public required MgView Node;
		public required MgItemContainer Container;
		public required DataTemplate? Template;
		public object? Item;
		public bool IsItem;
		public (int Row, int Cell) Key;
		public EventHandler? MeasureInvalidated;
	}

	readonly object _handlerObject;
	protected readonly List<Row> Rows = new();
	readonly Dictionary<(int Row, int Cell), Realized> _realized = new();
	readonly Dictionary<DataTemplate, List<Realized>> _pool = new();
	readonly List<INotifyCollectionChanged> _watchedCollections = new();
	INotifyCollectionChanged? _watchedSelection;
	INotifyPropertyChanged? _watchedLayout;
	readonly List<object?> _flatItems = new();
	Size _viewport;
	double _cross;
	double _estimate = 44;
	bool _arranging;
	bool _sizesToContent;
	bool _relayoutQueued;
	Point _lastOffset;
	int _lastRemainingTrigger = -1;

	public ItemsEngine(object handler)
	{
		_handlerObject = handler;
	}

	protected ItemsView Owner => ((IElementHandler)_handlerObject).VirtualView as ItemsView ?? throw new InvalidOperationException("No items view.");
	MgItemsView? _node;

	/// <summary>The node, kept from Attach: MAUI clears the handler's PlatformView before DisconnectHandler runs.</summary>
	protected MgItemsView Node => _node ??= (MgItemsView)((IElementHandler)_handlerObject).PlatformView!;
	protected IMauiContext? Context => ((IElementHandler)_handlerObject).MauiContext;

	// ── Layout settings ─────────────────────────────────────────────────────

	protected virtual IItemsLayout? ItemsLayout => (Owner as StructuredItemsView)?.ItemsLayout;

	protected bool Horizontal => ItemsLayout is ItemsLayout { Orientation: ItemsLayoutOrientation.Horizontal };

	protected int Span => ItemsLayout is GridItemsLayout grid ? Math.Max(1, grid.Span) : 1;

	protected double ItemSpacing => ItemsLayout switch
	{
		LinearItemsLayout linear => linear.ItemSpacing,
		GridItemsLayout grid => Horizontal ? grid.HorizontalItemSpacing : grid.VerticalItemSpacing,
		_ => 0,
	};

	double SpanSpacing => ItemsLayout is GridItemsLayout grid ? (Horizontal ? grid.VerticalItemSpacing : grid.HorizontalItemSpacing) : 0;

	public void UpdateLayoutSettings()
	{
		if (_watchedLayout is not null)
			_watchedLayout.PropertyChanged -= OnLayoutPropertyChanged;
		_watchedLayout = ItemsLayout as INotifyPropertyChanged;
		if (_watchedLayout is not null)
			_watchedLayout.PropertyChanged += OnLayoutPropertyChanged;
		Node.Orientation = Horizontal ? ScrollOrientation.Horizontal : ScrollOrientation.Vertical;
		Node.Semantics.Role = Span > 1 ? MgSemanticRole.Grid : MgSemanticRole.List;
		Node.CollectionInfo = () => CollectionInfo();
		Node.ScrollToIndex = ScrollToIndexForAccessibility;
		Node.Reordering = this;
		Reset();
	}

	/// <summary>The data's size: rows and columns of a grid (span across), the item count of a list, and the selection mode.</summary>
	MgSemanticCollection CollectionInfo()
	{
		var count = _flatItems.Count;
		var span = Span;
		var lines = (count + span - 1) / span;
		var mode = Owner switch
		{
			SelectableItemsView { SelectionMode: SelectionMode.Single } => MgSemanticSelectionMode.Single,
			SelectableItemsView { SelectionMode: SelectionMode.Multiple } => MgSemanticSelectionMode.Multiple,
			_ => MgSemanticSelectionMode.None,
		};
		var grouped = Owner is GroupableItemsView { IsGrouped: true };
		return Horizontal
			? new MgSemanticCollection(count, span > 1 ? span : 1, span > 1 ? lines : count, mode) { IsHierarchical = grouped }
			: new MgSemanticCollection(count, span > 1 ? lines : count, span, mode) { IsHierarchical = grouped };
	}

	bool ScrollToIndexForAccessibility(int index)
	{
		if (_resetPending)
			Rebuild(_cross);
		if (index < 0 || index >= _flatItems.Count)
			return false;
		ScrollToItemIndex(index, ScrollToPosition.MakeVisible, false);
		return true;
	}

	void OnLayoutPropertyChanged(object? sender, PropertyChangedEventArgs e) => Reset();

	// ── Attach / reset ──────────────────────────────────────────────────────

	public void Attach()
	{
		_node = (MgItemsView)((IElementHandler)_handlerObject).PlatformView!;
		UpdateLayoutSettings();
		WatchSelectedItems();
	}

	public virtual void Detach()
	{
		UnwatchCollections();
		if (_watchedSelection is not null)
			_watchedSelection.CollectionChanged -= OnSelectedItemsChanged;
		if (_watchedLayout is not null)
			_watchedLayout.PropertyChanged -= OnLayoutPropertyChanged;
		ReleaseAll(recycle: false);
	}

	void UnwatchCollections()
	{
		foreach (var collection in _watchedCollections)
			collection.CollectionChanged -= OnCollectionChanged;
		_watchedCollections.Clear();
	}

	void Watch(object? source)
	{
		if (source is INotifyCollectionChanged observable)
		{
			observable.CollectionChanged += OnCollectionChanged;
			_watchedCollections.Add(observable);
		}
	}

	void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		if (_committingReorder)
			return;
		if (e.Action == NotifyCollectionChangedAction.Reset)
			_collectionCleared = true;
		// A collection another thread changes (BindingBase.EnableCollectionSynchronization): one reset for all its
		// changes until the UI thread gets to it.
		if (Owner.Dispatcher is not { IsDispatchRequired: true } dispatcher)
			ResetChanged();
		else if (Interlocked.Exchange(ref _resetPosted, 1) == 0)
			dispatcher.Dispatch(ResetPosted);
	}

	int _resetPosted;

	void ResetPosted()
	{
		Interlocked.Exchange(ref _resetPosted, 0);
		// The list may have closed meanwhile
		if (_watchedCollections.Count > 0)
			ResetChanged();
	}

	/// <summary>Resets for a change within the shown collection: ItemsUpdatingScrollMode applies to what it added.</summary>
	void ResetChanged()
	{
		if (!_resetPending)
		{
			_countBeforeChange = _flatItems.Count;
			_anchor = FirstVisibleRow();
		}
		Reset(keepSizes: true);
	}

	/// <summary>The number of items before the collection changed, until the change is arranged; -1 without one.</summary>
	int _countBeforeChange = -1;

	/// <summary>The row at the top of the viewport before the collection changed, until the change is arranged.</summary>
	Anchor? _anchor;

	/// <summary>The collection was cleared or replaced as a whole: what it shows now has no place in the old one.</summary>
	bool _collectionCleared;

	sealed record Anchor(RowKind Kind, object? Item, object? Group, int Index, int Count, double Into);

	Anchor? FirstVisibleRow()
	{
		if (Rows.Count == 0)
			return null;
		var offset = Horizontal ? Node.ScrollOffset.X : Node.ScrollOffset.Y;
		var row = Rows[FirstRowAt(offset)];
		return AnchorOf(row, offset - row.Offset);
	}

	Anchor AnchorOf(Row row, double into) => new(row.Kind, row.Items[0], row.Group, row.FirstItemIndex, _flatItems.Count, into);

	/// <summary>ItemsUpdatingScrollMode.KeepItemsInView, the default: the row at the top stays there when items come or go above it.</summary>
	void KeepItemsInView()
	{
		var (anchor, cleared) = (_anchor, _collectionCleared);
		(_anchor, _collectionCleared) = (null, false);
		if (anchor is null || cleared || Owner is CarouselView || Owner.ItemsUpdatingScrollMode != ItemsUpdatingScrollMode.KeepItemsInView)
			return;
		var index = RowOf(anchor);
		if (index < 0)
			return;
		// The rows above that are realized with it are measured first, so its offset stays.
		var needed = Buffer;
		for (var i = index; i >= 0 && needed > -SizeOf(i); i--)
		{
			if (double.IsNaN(Rows[i].Size))
				MeasureRow(i, keepRealized: false);
			if (i < index)
				needed -= SizeOf(i) + Gap(i);
		}
		UpdateOffsets(0);
		var offset = Horizontal ? Node.ScrollOffset.X : Node.ScrollOffset.Y;
		var by = Math.Clamp(Rows[index].Offset + anchor.Into, 0, Math.Max(0, TotalExtent - MainLength)) - offset;
		if (Math.Abs(by) > 0.01)
			Node.MoveOffset(Horizontal ? by : 0, Horizontal ? 0 : by);
		// (the list hasn't scrolled: what it shows is the same)
		_lastOffset = Node.ScrollOffset;
	}

	int RowOf(Anchor anchor)
	{
		switch (anchor.Kind)
		{
			case RowKind.Items:
				// The same item can be in the list several times: the one at the old place, or as far on as items came.
				var moved = anchor.Index + _flatItems.Count - anchor.Count;
				var index = Is(anchor.Index) ? anchor.Index : Is(moved) ? moved : _flatItems.IndexOf(anchor.Item);
				return index < 0 ? -1 : Rows.FindIndex(r => r.Kind == RowKind.Items && index >= r.FirstItemIndex && index < r.FirstItemIndex + r.Items.Count);
			case RowKind.GroupHeader or RowKind.GroupFooter:
				return Rows.FindIndex(r => r.Kind == anchor.Kind && Equals(r.Group, anchor.Group));
			default:
				return -1;
		}

		bool Is(int at) => at >= 0 && at < _flatItems.Count && Equals(_flatItems[at], anchor.Item);
	}

	/// <summary>ItemsUpdatingScrollMode.KeepLastItemInView: after items were added, the list shows its last one.</summary>
	void KeepLastItemInView()
	{
		var added = _countBeforeChange >= 0 && _flatItems.Count > _countBeforeChange;
		_countBeforeChange = -1;
		if (!added || Owner is CarouselView || Owner.ItemsUpdatingScrollMode != ItemsUpdatingScrollMode.KeepLastItemInView)
			return;

		var last = Rows.FindLastIndex(r => r.Kind == RowKind.Items);
		// The rows above it that will be in view, or are realized around it, are measured first, so its offset stays.
		var needed = MainLength + Buffer;
		for (var i = last; i >= 0 && needed > 0; i--)
		{
			if (double.IsNaN(Rows[i].Size))
				MeasureRow(i, keepRealized: false);
			needed -= SizeOf(i) + Gap(i);
		}
		UpdateOffsets(0);
		var target = Math.Max(0, Rows[last].Offset + SizeOf(last) - MainLength);
		Node.ScrollTo(Horizontal ? target : 0, Horizontal ? 0 : target, false);
	}

	/// <summary>The collection's items, read within the app's lock when it has one (BindingBase.EnableCollectionSynchronization).</summary>
	static IEnumerable Read(IEnumerable collection)
	{
		if (!BindingBase.TryGetSynchronizedCollection(collection, out var synchronization))
			return collection;
		var items = new List<object?>();
		synchronization.Callback(collection, synchronization.Context, () =>
		{
			foreach (var item in collection)
				items.Add(item);
		}, writeAccess: false);
		return items;
	}

	bool _resetPending;

	/// <summary>The rows that stay keep their measured sizes in the pending reset.</summary>
	bool _keepSizes;

	/// <summary>
	/// Rebuilds the rows from the items source. Realized views are kept for items that are still there. With
	/// <paramref name="keepSizes"/>, for a change that leaves the look of the items alone, rows that are still there keep their
	/// measured sizes: guessed ones would move what the list shows, or make its extent too short for its scroll offset.
	/// </summary>
	public void Reset(bool recycle = true, bool keepSizes = false)
	{
		if (Node is null)
			return;
		if (!recycle)
			ReleaseAll(recycle: false);
		_keepSizes = keepSizes && (_keepSizes || !_resetPending);
		_resetPending = true;
		Node.InvalidateLayout();
		((IView)Owner).InvalidateMeasure();
	}

	/// <summary>The header or its template changed.</summary>
	public void ResetHeader() => ResetEdge(RowKind.Header);

	/// <summary>The footer or its template changed.</summary>
	public void ResetFooter() => ResetEdge(RowKind.Footer);

	void ResetEdge(RowKind kind)
	{
		foreach (var row in Rows)
		{
			if (row.Kind == kind)
				row.Size = double.NaN;
		}
		Reset(keepSizes: true);
	}

	/// <summary>Gives the rows the sizes that the same rows had in <paramref name="old"/>, before and after those that changed.</summary>
	void KeepSizes(List<Row> old)
	{
		var start = 0;
		while (start < old.Count && start < Rows.Count && Keep(old[start], Rows[start]))
			start++;
		for (int from = old.Count - 1, to = Rows.Count - 1; from >= start && to >= start && Keep(old[from], Rows[to]); from--, to--)
		{
		}

		bool Keep(Row from, Row to)
		{
			if (from.Kind != to.Kind || !Equals(from.Group, to.Group) || !from.Items.SequenceEqual(to.Items))
				return false;
			// (the empty view's size depends on the other rows)
			if (to.Kind != RowKind.Empty)
				(to.Size, to.LastSize) = (from.Size, from.LastSize);
			return true;
		}
	}

	/// <param name="cross">The size across the scrolling axis that the rows are for: measured sizes are kept only for the same one.</param>
	void Rebuild(double cross)
	{
		var old = _keepSizes && cross == _cross ? Rows.ToList() : null;
		var goal = _goal is { } g ? AnchorOf(Rows[g.Row], 0) : null;
		_keepSizes = false;
		_resetPending = false;
		_rebuilt = true;
		CancelReorder();
		UnwatchCollections();
		ReleaseAll(recycle: true);
		Rows.Clear();
		_flatItems.Clear();

		var view = Owner;
		var structured = view as StructuredItemsView;
		var groupable = view as GroupableItemsView;
		var source = view.ItemsSource;
		Watch(source);

		// (a template alone shows as well, with the list's BindingContext)
		if (structured is { Header: not null } or { HeaderTemplate: not null })
			Rows.Add(new Row { Kind = RowKind.Header, Items = { structured!.Header } });

		var span = Span;
		void AddItems(IEnumerable items, object? group)
		{
			Row? line = null;
			foreach (var item in items)
			{
				if (line is null || line.Items.Count >= span)
				{
					line = new Row { Kind = RowKind.Items, Group = group, FirstItemIndex = _flatItems.Count };
					Rows.Add(line);
				}
				line.Items.Add(item);
				_flatItems.Add(item);
			}
		}

		if (source is not null)
		{
			if (groupable is { IsGrouped: true })
			{
				var ungrouped = new List<object?>();
				void AddUngrouped()
				{
					if (ungrouped.Count > 0)
						AddItems(ungrouped, null);
					ungrouped.Clear();
				}
				foreach (var group in Read(source))
				{
					// Not a group (IsGrouped was set before the grouped source, or a flat list is shown): an item of its own
					if (group is not IEnumerable children || group is string)
					{
						ungrouped.Add(group);
						continue;
					}
					AddUngrouped();
					Rows.Add(new Row { Kind = RowKind.GroupHeader, Group = group, Items = { group } });
					Watch(group);
					AddItems(Read(children), group);
					if (groupable.GroupFooterTemplate is not null)
						Rows.Add(new Row { Kind = RowKind.GroupFooter, Group = group, Items = { group } });
				}
				AddUngrouped();
				// A group header without a template has nothing to show.
				if (groupable.GroupHeaderTemplate is null)
					Rows.RemoveAll(r => r.Kind == RowKind.GroupHeader);
			}
			else
			{
				AddItems(Read(source), null);
				OnItemRowsAdded();
			}
		}

		if (_flatItems.Count == 0 && (view.EmptyView is not null || view.EmptyViewTemplate is not null))
			Rows.Add(new Row { Kind = RowKind.Empty, Items = { view.EmptyView } });

		if (structured is { Footer: not null } or { FooterTemplate: not null })
			Rows.Add(new Row { Kind = RowKind.Footer, Items = { structured!.Footer } });

		if (old is not null)
			KeepSizes(old);
		_goal = goal is not null && RowOf(goal) is >= 0 and var moved ? (moved, _goal!.Value.Position, _goal.Value.Scroll) : null;
		_lastRemainingTrigger = -1;
		UpdateOffsets(0);
	}

	/// <summary>The rows of an ungrouped source are in <see cref="Rows"/>.</summary>
	protected virtual void OnItemRowsAdded()
	{
	}

	// ── Measuring and arranging ─────────────────────────────────────────────

	double Gap(int rowIndex) => rowIndex > 0 && Rows[rowIndex].Kind == RowKind.Items && Rows[rowIndex - 1].Kind == RowKind.Items ? ItemSpacing : 0;

	/// <summary>Space before the first row and after the last (a carousel's peek insets).</summary>
	protected virtual (double Leading, double Trailing) Insets => (0, 0);

	double MainOffset => Horizontal ? Node.ScrollOffset.X : Node.ScrollOffset.Y;

	/// <summary>What stays at its place in the viewport while rows get other sizes: a row, <paramref name="Place"/> from the viewport's start, or the list's end.</summary>
	readonly record struct Hold(int Row, double Place);

	/// <summary>
	/// The first row in view whose size is known. Rows above it that are measured only now, as they come near the viewport, don't
	/// move what the user looks at.
	/// </summary>
	/// <param name="scrolled">The list was scrolled there, so one at its end stays at the end.</param>
	Hold HoldRow(bool scrolled)
	{
		var offset = MainOffset;
		if (scrolled && offset > 0.5 && offset >= TotalExtent - MainLength - 0.5)
			return new Hold(Rows.Count, 0);
		var top = FirstRowAt(Math.Max(0, offset));
		var row = top;
		if (offset > 0)
		{
			while (row < Rows.Count && Rows[row].Offset < offset + MainLength && double.IsNaN(Rows[row].Size) && double.IsNaN(Rows[row].LastSize))
				row++;
			if (row == Rows.Count || Rows[row].Offset >= offset + MainLength)
				row = top;
		}
		return new Hold(row, Rows[row].Offset - offset);
	}

	void UpdateOffsets(int from, Hold? hold = null)
	{
		var offset = from == 0 ? Insets.Leading : Rows[from - 1].Offset + SizeOf(from - 1);
		// (over every row after a change: what is the same for all of them is read once)
		var spacing = ItemSpacing;
		var guess = double.NaN;
		var before = from > 0 ? Rows[from - 1].Kind : RowKind.Header;
		for (var i = from; i < Rows.Count; i++)
		{
			var row = Rows[i];
			if (row.Kind == RowKind.Items && before == RowKind.Items)
				offset += spacing;
			before = row.Kind;
			row.Offset = offset;
			if (!double.IsNaN(row.Size))
				offset += row.Size;
			else if (row.Kind == RowKind.Items && double.IsNaN(row.LastSize))
				offset += double.IsNaN(guess) ? guess = EstimateOf(row) : guess;
			else
				offset += SizeOf(i);
		}
		var extent = offset + Insets.Trailing;
		if (hold is { } held)
		{
			// (before the extent, which clamps the offset)
			var by = (held.Row < Rows.Count ? Rows[held.Row].Offset - held.Place : Math.Max(0, extent - MainLength)) - MainOffset;
			if (Math.Abs(by) > 0.001)
			{
				Node.MoveOffset(Horizontal ? by : 0, Horizontal ? 0 : by);
				_lastOffset = Horizontal ? new Point(_lastOffset.X + by, _lastOffset.Y) : new Point(_lastOffset.X, _lastOffset.Y + by);
			}
		}
		Node.Extent = Horizontal ? new Size(extent, _viewport.Height) : new Size(_viewport.Width, extent);
	}

	double SizeOf(int row) => double.IsNaN(Rows[row].Size) ? (Rows[row].Kind == RowKind.Empty ? MainSize(_viewport) : EstimateOf(Rows[row])) : Rows[row].Size;

	/// <summary>The size of a row that isn't measured yet: exact where the layout gives it (a carousel's page).</summary>
	double EstimateOf(Row row) => ItemMainSize(row) is var size && !double.IsNaN(size) ? size : double.IsNaN(row.LastSize) ? _estimate : row.LastSize;

	double MainSize(Size size) => Horizontal ? size.Height : size.Width;

	double TotalExtent => Rows.Count == 0 ? 0 : Rows[^1].Offset + SizeOf(Rows.Count - 1) + Insets.Trailing;

	/// <summary>The desired size: the constraint along the cross axis; the content's extent (capped) along the scrolling axis.</summary>
	public Size Measure(double width, double height)
	{
		var cross = Horizontal ? height : width;
		if (!double.IsFinite(cross))
			cross = Horizontal ? 200 : 400;
		if (_resetPending || Rows.Count == 0)
			Rebuild(cross);
		_viewport = Horizontal ? new Size(Math.Max(_viewport.Width, 1), cross) : new Size(cross, Math.Max(_viewport.Height, 1));
		_cross = cross;

		var available = Horizontal ? width : height;
		_sizesToContent = !double.IsFinite(available);
		if (!_sizesToContent)
			return Horizontal ? new Size(width, CrossExtent(height)) : new Size(width, height);

		// Unbounded along the scrolling axis (a CollectionView in a StackLayout): measure everything.
		for (var i = 0; i < Rows.Count; i++)
			MeasureRow(i, keepRealized: false);
		UpdateOffsets(0);
		return Horizontal ? new Size(TotalExtent, CrossExtent(height)) : new Size(cross, TotalExtent);
	}

	/// <summary>The height of a vertical list's rows, measured only until they reach <paramref name="maximum"/>.</summary>
	public double ContentHeight(double width, double maximum)
	{
		Measure(width, maximum);
		var height = 0.0;
		for (var i = 0; i < Rows.Count && height < maximum; i++)
		{
			MeasureRow(i, keepRealized: false);
			height += Gap(i) + Rows[i].Size;
		}
		return Math.Min(height, maximum);
	}

	double CrossExtent(double constraint) => double.IsFinite(constraint) ? constraint : 200;

	public void Arrange(Size size)
	{
		if (_resetPending)
			Rebuild(Horizontal ? size.Height : size.Width);
		var resized = size != _viewport;
		_viewport = size;
		_cross = Horizontal ? size.Height : size.Width;
		if (resized)
		{
			foreach (var row in Rows)
				row.Size = double.NaN;
		}
		UpdateOffsets(0);
		var countBeforeChange = _countBeforeChange;
		KeepItemsInView();
		KeepLastItemInView();
		var rebuilt = _rebuilt;
		_rebuilt = false;
		if (rebuilt || resized)
			OnRowsArranged(rebuilt, countBeforeChange);
		RealizeVisible();
	}

	/// <summary>The rows are new, or the viewport has another size: the place to choose another scroll offset.</summary>
	protected virtual void OnRowsArranged(bool rebuilt, int countBeforeChange)
	{
	}

	/// <summary>Whether the rows or the viewport changed and the offset isn't settled for them yet.</summary>
	protected bool IsArrangePending => _resetPending || _rebuilt || Node.Bounds.Size != _viewport;

	bool _rebuilt;

	/// <summary>The scroll offset as the application knows it, and a chance to change it: a looping carousel starts over.</summary>
	protected virtual Point OnOffsetChanged(Point offset) => offset;

	public void OnScrolled(Point offset)
	{
		offset = OnOffsetChanged(offset);
		var before = Node.ScrollOffset;
		RealizeVisible(scrolled: true);
		// (rows that were measured only now moved it)
		offset = new Point(offset.X + Node.ScrollOffset.X - before.X, offset.Y + Node.ScrollOffset.Y - before.Y);
		var view = Owner;
		var (first, center, last) = VisibleItems();
		if (offset != _lastOffset)
		{
			view.SendScrolled(new ItemsViewScrolledEventArgs
			{
				HorizontalOffset = offset.X,
				VerticalOffset = offset.Y,
				HorizontalDelta = offset.X - _lastOffset.X,
				VerticalDelta = offset.Y - _lastOffset.Y,
				FirstVisibleItemIndex = first,
				CenterItemIndex = center,
				LastVisibleItemIndex = last,
			});
		}
		_lastOffset = offset;
		CheckRemainingItems(last);
		OnScrolledCore(offset);
	}

	protected virtual void OnScrolledCore(Point offset)
	{
	}

	void CheckRemainingItems(int last)
	{
		var threshold = Owner.RemainingItemsThreshold;
		if (threshold < 0 || _flatItems.Count == 0 || last < 0)
			return;
		if (last >= _flatItems.Count - 1 - threshold && _lastRemainingTrigger != _flatItems.Count)
		{
			_lastRemainingTrigger = _flatItems.Count;
			Owner.SendRemainingItemsThresholdReached();
		}
	}

	(int First, int Center, int Last) VisibleItems()
	{
		var start = Horizontal ? Node.ScrollOffset.X : Node.ScrollOffset.Y;
		var end = start + MainLength;
		var center = (start + end) / 2;
		int first = -1, last = -1, middle = -1;
		for (var i = Rows.Count == 0 ? 0 : FirstRowAt(start); i < Rows.Count && Rows[i].Offset < end; i++)
		{
			var row = Rows[i];
			if (row.Kind != RowKind.Items || row.Offset + SizeOfRow(row) <= start)
				continue;
			if (first < 0)
				first = row.FirstItemIndex;
			last = row.FirstItemIndex + row.Items.Count - 1;
			if (middle < 0 && row.Offset + SizeOfRow(row) >= center)
				middle = row.FirstItemIndex;
		}
		return (first, middle < 0 ? first : middle, last);
	}

	double SizeOfRow(Row row) => double.IsNaN(row.Size) ? EstimateOf(row) : row.Size;

	protected double MainLength => Horizontal ? _viewport.Width : _viewport.Height;

	protected virtual double Buffer => MainLength * 0.5;

	/// <param name="scrolled">The scroll offset changed; otherwise the rows or the viewport did.</param>
	protected void RealizeVisible(bool scrolled = false)
	{
		if (_arranging || Rows.Count == 0)
		{
			if (Rows.Count == 0)
			{
				ReleaseAll(recycle: true);
				OnRealized();
			}
			return;
		}
		_arranging = true;
		try
		{
			// The sizes that turn out to differ from the guesses bring other rows into view, or take some out.
			var (first, last, changed) = MeasureVisible(scrolled);
			for (var pass = 0; changed && pass < 8; pass++)
				(first, last, changed) = MeasureVisible(scrolled);
			var visible = new HashSet<int>(Enumerable.Range(first, last - first + 1));
			if (ReorderRow is >= 0 and var reordered && visible.Add(reordered) && double.IsNaN(Rows[reordered].Size))
				MeasureRow(reordered, keepRealized: true);

			foreach (var key in _realized.Keys.Where(k => !visible.Contains(k.Row)).ToList())
				Release(key, recycle: true);

			foreach (var row in visible)
				ArrangeRow(row);
		}
		finally
		{
			_arranging = false;
		}
		PlaceReorderedItem();
		OnRealized();
	}

	/// <summary>
	/// Measures the rows in view and around it, and gives the rows their offsets when a size changed. What is in view stays where it is.
	/// </summary>
	(int First, int Last, bool Changed) MeasureVisible(bool scrolled)
	{
		var hold = HoldRow(scrolled);
		var first = FirstRowAt(Math.Max(0, MainOffset - Buffer));
		var end = MainOffset + MainLength + Buffer;
		var at = Rows[first].Offset;
		var last = first;
		var changed = -1;
		for (var i = first; i < Rows.Count; i++)
		{
			if (i > first)
				at += Gap(i);
			if (at > end)
				break;
			last = i;
			// A row that comes back is measured as well: its item may have changed size while it was out of view.
			if (double.IsNaN(Rows[i].Size) || !IsRealized(i))
			{
				var size = SizeOf(i);
				MeasureRow(i, keepRealized: true);
				if (Rows[i].Size != size)
				{
					if (changed < 0)
						changed = i;
					if (i < hold.Row)
						end += Rows[i].Size - size;
				}
			}
			at += SizeOf(i);
		}
		if (changed < 0)
			return (first, last, false);
		UpdateOffsets(changed, hold);
		if (_goal is { } goal)
			_goal = Node.RetargetScroll(goal.Scroll, OffsetFor(goal.Row, goal.Position)) ? goal : null;
		return (first, last, true);
	}

	/// <summary>The views for the current offset are realized and arranged.</summary>
	protected virtual void OnRealized()
	{
	}

	/// <summary>The realized views of the items, with their rows, in order.</summary>
	protected IEnumerable<(int Row, View View)> RealizedItems()
		=> _realized.Values.Where(r => r is { IsItem: true, View: View }).OrderBy(r => r.Key).Select(r => (r.Key.Row, (View)r.View));

	/// <summary>The realized views belong to other rows now, <paramref name="by"/> rows on, that have the same items.</summary>
	protected void MoveRealizedRows(int by)
	{
		var moved = _realized.Values.ToList();
		_realized.Clear();
		foreach (var realized in moved)
		{
			realized.Key = (realized.Key.Row + by, realized.Key.Cell);
			_realized[realized.Key] = realized;
		}
	}

	bool IsRealized(int row) => Enumerable.Range(0, Rows[row].Items.Count).All(cell => _realized.ContainsKey((row, cell)));

	/// <summary>A realized item's content changed size (text, an image that loaded, visibility): its row is measured again soon.</summary>
	void OnItemMeasureInvalidated(Realized realized)
	{
		if (_arranging || _resetPending || !_realized.TryGetValue(realized.Key, out var current) || current != realized)
			return;
		var row = Rows[realized.Key.Row];
		if (!double.IsNaN(ItemMainSize(row)))
			return;
		// The empty view takes what the header and the footer leave.
		if (Rows.FirstOrDefault(r => r.Kind == RowKind.Empty) is { } empty)
			empty.Size = double.NaN;
		if (row.Kind == RowKind.Items && Owner is StructuredItemsView { ItemSizingStrategy: ItemSizingStrategy.MeasureFirstItem })
		{
			// Every item has the first one's size: only that one counts, and then for all of them.
			if (row.FirstItemIndex != 0)
				return;
			_measuredFirst = 0;
			foreach (var items in Rows.Where(r => r.Kind == RowKind.Items))
				items.Size = items.LastSize = double.NaN;
		}
		else
		{
			row.Size = double.NaN;
		}

		if (_relayoutQueued)
			return;
		_relayoutQueued = true;
		// Several items, or several properties of one, usually change together.
		if (Owner.Dispatcher is { } dispatcher)
			dispatcher.Dispatch(Relayout);
		else
			Relayout();
	}

	void Relayout()
	{
		_relayoutQueued = false;
		if (_node is null || Context is null || _resetPending)
			return;
		UpdateOffsets(0);
		RealizeVisible();
		if (_sizesToContent)
			((IView)Owner).InvalidateMeasure();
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

	double CellCross(Row row)
	{
		if (row.Kind != RowKind.Items)
			return _cross;
		var span = Span;
		return Math.Max(0, (_cross - SpanSpacing * (span - 1)) / span);
	}

	protected virtual double ItemMainSize(Row row) => double.NaN;

	void MeasureRow(int index, bool keepRealized)
	{
		MeasureRowCore(index, keepRealized);
		Rows[index].LastSize = Rows[index].Size;
	}

	void MeasureRowCore(int index, bool keepRealized)
	{
		var row = Rows[index];
		if (row.Kind == RowKind.Empty)
		{
			row.Size = EmptySize(index);
			return;
		}
		var fixedSize = ItemMainSize(row);
		if (!double.IsNaN(fixedSize))
		{
			row.Size = fixedSize;
			return;
		}
		if (row.Kind == RowKind.Items && Owner is StructuredItemsView { ItemSizingStrategy: ItemSizingStrategy.MeasureFirstItem } && _measuredFirst > 0)
		{
			row.Size = _measuredFirst;
			return;
		}

		var cross = CellCross(row);
		var size = 0.0;
		for (var cell = 0; cell < row.Items.Count; cell++)
		{
			var realized = Realize(index, cell);
			if (realized is not null)
			{
				var measured = Horizontal ? realized.View.Measure(double.PositiveInfinity, cross) : realized.View.Measure(cross, double.PositiveInfinity);
				size = Math.Max(size, Horizontal ? measured.Width : measured.Height);
				if (!keepRealized)
					Release((index, cell), recycle: true);
			}
		}
		row.Size = size;
		if (row.Kind == RowKind.Items && _measuredFirst <= 0)
		{
			_measuredFirst = size;
			_estimate = Math.Max(1, size);
		}
	}

	/// <summary>The empty view takes the space that the header and the footer leave, or more when its content needs it.</summary>
	double EmptySize(int index)
	{
		var needed = 0.0;
		if (Realize(index, 0) is { } realized)
		{
			var measured = Horizontal ? realized.View.Measure(double.PositiveInfinity, _cross) : realized.View.Measure(_cross, double.PositiveInfinity);
			needed = Horizontal ? measured.Width : measured.Height;
		}
		if (MainLength <= 1)
			return Math.Max(200, needed);
		var others = 0.0;
		for (var i = 0; i < Rows.Count; i++)
		{
			if (i == index)
				continue;
			if (double.IsNaN(Rows[i].Size))
				MeasureRow(i, keepRealized: true);
			others += Rows[i].Size;
		}
		return Math.Max(MainLength - others - Insets.Leading - Insets.Trailing, needed);
	}

	double _measuredFirst;

	void ArrangeRow(int index)
	{
		var row = Rows[index];
		var cross = CellCross(row);
		var size = SizeOf(index);
		var rtl = Node.IsRightToLeft;
		for (var cell = 0; cell < row.Items.Count; cell++)
		{
			var realized = Realize(index, cell);
			if (realized is not null)
			{
				var crossOffset = cell * (cross + SpanSpacing);
				var rect = Horizontal
					? new Rect(row.Offset, crossOffset, size, cross)
					: new Rect(rtl ? _cross - crossOffset - cross : crossOffset, row.Offset, cross, size);
				realized.Container.Frame = rect;
				realized.View.Measure(rect.Width, rect.Height);
				realized.View.Arrange(new Rect(0, 0, rect.Width, rect.Height));
			}
		}
	}

	// ── Realizing and recycling item views ──────────────────────────────────

	DataTemplate? TemplateFor(Row row, object? data)
	{
		var view = Owner;
		var template = row.Kind switch
		{
			RowKind.Header => (view as StructuredItemsView)?.HeaderTemplate,
			RowKind.Footer => (view as StructuredItemsView)?.FooterTemplate,
			RowKind.GroupHeader => (view as GroupableItemsView)?.GroupHeaderTemplate,
			RowKind.GroupFooter => (view as GroupableItemsView)?.GroupFooterTemplate,
			RowKind.Empty => view.EmptyViewTemplate,
			_ => view.ItemTemplate,
		};
		return template is DataTemplateSelector selector ? selector.SelectTemplate(data, view) : template;
	}

	/// <summary>The item is the view's BindingContext, or the source of the binding that the template sets on it.</summary>
	static void SetBindingContext(Realized realized)
	{
		if (realized.Template is null || realized.View is not BindableObject bindable)
			return;
		var item = realized.Item ?? (realized.IsItem ? null : (realized.View as Element)?.Parent?.BindingContext);
		// (a header that had an item, and has the list's BindingContext now)
		var inherits = realized is { Item: null, IsItem: false };
		if (inherits && !BindsItsContext(bindable))
			bindable.ClearValue(BindableObject.BindingContextProperty);
		if (inherits || BindsItsContext(bindable))
			BindableObject.SetInheritedBindingContext(bindable, item);
		else
			bindable.BindingContext = realized.Item;
	}

	static bool BindsItsContext(BindableObject bindable) => bindable.GetIsBound(BindableObject.BindingContextProperty);

	/// <summary>The list's own BindingContext changed, which its children inherit: the ones that bind theirs get their item back.</summary>
	public void OnOwnerBindingContextChanged(object? sender, EventArgs e)
	{
		foreach (var realized in _realized.Values.ToList())
		{
			if (realized.View is BindableObject bindable && BindsItsContext(bindable))
				SetBindingContext(realized);
		}
	}

	Realized? Realize(int rowIndex, int cell)
	{
		if (_realized.TryGetValue((rowIndex, cell), out var existing))
		{
			SetPosition(existing, rowIndex, cell);
			return existing;
		}
		var context = Context;
		if (context is null)
			return null;

		var row = Rows[rowIndex];
		var data = row.Items[cell];
		var template = TemplateFor(row, data);
		var isItem = row.Kind == RowKind.Items;

		Realized? realized = null;
		if (template is not null && _pool.TryGetValue(template, out var pool) && pool.Count > 0)
		{
			// The view the item had, if it is there: the others then belong to the items that went (Motion's exits)
			var index = data is null ? -1 : pool.FindLastIndex(p => ReferenceEquals(p.Item, data));
			index = index < 0 ? pool.Count - 1 : index;
			realized = pool[index];
			pool.RemoveAt(index);
		}

		if (realized is null)
		{
			var view = CreateView(row, data, template);
			if (view is null)
				return null;
			var container = new MgItemContainer();
			container.Tapped += OnItemTapped;
			Owner.AddLogicalChild(view);
			var node = (MgView)Microsoft.Maui.Platform.ElementExtensions.ToPlatform(view, context);
			container.Add(node);
			realized = new Realized { View = view, Node = node, Container = container, Template = template };
			if (view is VisualElement content)
			{
				var created = realized;
				created.MeasureInvalidated = (_, _) => OnItemMeasureInvalidated(created);
				content.MeasureInvalidated += created.MeasureInvalidated;
			}
		}

		realized.Item = data;
		realized.IsItem = isItem;
		SetBindingContext(realized);
		realized.Container.IsSelectable = isItem && Owner is SelectableItemsView { SelectionMode: not SelectionMode.None };
		realized.Container.DrawsHighlight = realized.View is VisualElement element && !HasSelectedState(element);
		ApplySelection(realized);
		Node.Add(realized.Container);
		SetPosition(realized, rowIndex, cell);
		_realized[(rowIndex, cell)] = realized;
		return realized;
	}

	/// <summary>The realized item's place among all the items, for assistive technology and arrow-key navigation.</summary>
	void SetPosition(Realized realized, int rowIndex, int cell)
	{
		realized.Key = (rowIndex, cell);
		var row = Rows[rowIndex];
		var index = realized.IsItem ? row.FirstItemIndex + cell : -1;
		realized.Container.ItemIndex = index;
		var gridRow = index >= 0 ? index / Span : -1;
		if (Span > 1 && index >= 0)
			realized.Container.SetCell(Horizontal ? cell : gridRow, Horizontal ? gridRow : cell);
		else
			realized.Container.SetCell(-1, -1);
		realized.Container.IsSelectable = realized.IsItem && Owner is SelectableItemsView { SelectionMode: not SelectionMode.None };
	}

	static bool HasSelectedState(VisualElement element)
		=> VisualStateManager.HasVisualStateGroups(element)
			&& VisualStateManager.GetVisualStateGroups(element).Any(g => g.States.Any(s => s.Name == VisualStateManager.CommonStates.Selected));

	View? CreateView(Row row, object? data, DataTemplate? template)
	{
		if (template is not null)
			return template.CreateContent() as View;
		// No template: a Owner is shown as is; anything else as its text.
		return data switch
		{
			View view => view,
			null => null,
			_ => new Label
			{
				Text = data.ToString(),
				Padding = row.Kind == RowKind.Empty ? new Thickness(16) : new Thickness(12, 8),
				HorizontalTextAlignment = row.Kind == RowKind.Empty ? TextAlignment.Center : TextAlignment.Start,
				VerticalTextAlignment = TextAlignment.Center,
			},
		};
	}

	void Release((int Row, int Cell) key, bool recycle)
	{
		if (!_realized.Remove(key, out var realized))
			return;
		Node.Remove(realized.Container);
		if (recycle && realized.Template is not null)
		{
			if (!_pool.TryGetValue(realized.Template, out var pool))
				_pool[realized.Template] = pool = new List<Realized>();
			pool.Add(realized);
		}
		else
		{
			Discard(realized);
		}
	}

	void Discard(Realized realized)
	{
		realized.Container.Tapped -= OnItemTapped;
		if (realized.View is VisualElement content)
			content.MeasureInvalidated -= realized.MeasureInvalidated;
		if (realized.View is Element element)
		{
			Owner.RemoveLogicalChild(element);
			element.Handler?.DisconnectHandler();
		}
	}

	void ReleaseAll(bool recycle)
	{
		foreach (var key in _realized.Keys.ToList())
			Release(key, recycle);
		if (!recycle)
		{
			foreach (var realized in _pool.Values.SelectMany(p => p))
				Discard(realized);
			_pool.Clear();
		}
	}

	// ── Selection ───────────────────────────────────────────────────────────

	void OnItemTapped(object? sender, EventArgs e)
	{
		var realized = _realized.Values.FirstOrDefault(r => r.Container == sender);
		if (realized is null || !realized.IsItem || Owner is not SelectableItemsView selectable)
			return;
		var item = realized.Item;
		switch (selectable.SelectionMode)
		{
			case SelectionMode.Single:
				selectable.SelectedItem = item;
				break;
			case SelectionMode.Multiple:
				if (selectable.SelectedItems.Contains(item))
					selectable.SelectedItems.Remove(item);
				else
					selectable.SelectedItems.Add(item);
				break;
		}
		OnItemTappedCore(item);
	}

	protected virtual void OnItemTappedCore(object? item) => Node.RaiseItemTapped(item);

	public void WatchSelectedItems()
	{
		if (_watchedSelection is not null)
			_watchedSelection.CollectionChanged -= OnSelectedItemsChanged;
		_watchedSelection = (Owner as SelectableItemsView)?.SelectedItems as INotifyCollectionChanged;
		if (_watchedSelection is not null)
			_watchedSelection.CollectionChanged += OnSelectedItemsChanged;
		UpdateSelection();
	}

	void OnSelectedItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateSelection();

	public void UpdateSelection()
	{
		foreach (var realized in _realized.Values)
		{
			realized.Container.IsSelectable = realized.IsItem && Owner is SelectableItemsView { SelectionMode: not SelectionMode.None };
			ApplySelection(realized);
		}
	}

	bool IsSelected(object? item) => Owner switch
	{
		SelectableItemsView { SelectionMode: SelectionMode.Single } single => Equals(single.SelectedItem, item),
		SelectableItemsView { SelectionMode: SelectionMode.Multiple } multiple => multiple.SelectedItems.Contains(item),
		_ => false,
	};

	void ApplySelection(Realized realized)
	{
		if (!realized.IsItem)
			return;
		var selected = IsSelected(realized.Item);
		realized.Container.IsSelected = selected;
		if (realized.View is VisualElement element)
			VisualStateManager.GoToState(element, selected ? VisualStateManager.CommonStates.Selected : VisualStateManager.CommonStates.Normal);
	}

	// ── ScrollTo ────────────────────────────────────────────────────────────

	public void ScrollTo(ScrollToRequestEventArgs request)
	{
		if (_resetPending)
			Rebuild(_cross);
		var index = request.Mode == ScrollToMode.Position ? FlatIndex(request.GroupIndex, request.Index) : _flatItems.IndexOf(request.Item);
		ScrollToItemIndex(index, request.ScrollToPosition, request.IsAnimated);
	}

	int FlatIndex(int groupIndex, int index)
	{
		if (groupIndex < 0 || Owner is not GroupableItemsView { IsGrouped: true })
			return index;
		var groups = Rows.Where(r => r.Kind == RowKind.Items).GroupBy(r => r.Group).ToList();
		if (groupIndex >= groups.Count)
			return -1;
		return groups[groupIndex].First().FirstItemIndex + index;
	}

	/// <summary>The row that a scroll to an item goes to; -1 without one.</summary>
	protected virtual int RowOfItem(int index, bool animated)
		=> Rows.FindIndex(r => r.Kind == RowKind.Items && index >= r.FirstItemIndex && index < r.FirstItemIndex + r.Items.Count);

	protected void ScrollToItemIndex(int index, ScrollToPosition position, bool animated)
	{
		var rowIndex = RowOfItem(index, animated);
		if (rowIndex < 0)
			return;
		// The rows that it shows are measured first, so their offsets fit together. The others keep their guesses until they come into
		// view: a view for each row on the way takes seconds in a long list.
		var hold = HoldRow(scrolled: false);
		// (the views change size as they get their items, which is no reason to measure them once more)
		var arranging = _arranging;
		_arranging = true;
		try
		{
			MeasureAround(rowIndex, position, keepRealized: !animated);
		}
		finally
		{
			_arranging = arranging;
		}
		UpdateOffsets(0, hold);
		var row = Rows[rowIndex];
		var size = SizeOf(rowIndex);
		var current = MainOffset;
		if (position == ScrollToPosition.MakeVisible)
		{
			position = row.Offset < current ? ScrollToPosition.Start : ScrollToPosition.End;
			if (row.Offset >= current && row.Offset + size <= current + MainLength && Owner is not CarouselView)
			{
				Node.ScrollTo(Node.ScrollOffset.X, Node.ScrollOffset.Y, animated);
				RealizeVisible();
				return;
			}
		}
		var target = OffsetFor(rowIndex, position);
		var offset = Node.ScrollOffset;
		// (a carousel's pages have their size from the start. Before the scroll: what answers it may start the next one)
		_goal = animated && Owner is not CarouselView ? (rowIndex, position, Node.ScrollCount + 1) : null;
		Node.ScrollTo(target.X, target.Y, animated);
		// (it was there already: the rows that were measured are around it)
		if (Node.ScrollOffset == offset)
			RealizeVisible();
	}

	/// <summary>
	/// The row that an animated scroll goes to, and where it will be. The rows on its way are measured as they come by, so its offset
	/// changes until the scroll gets there.
	/// </summary>
	(int Row, ScrollToPosition Position, int Scroll)? _goal;

	/// <summary>The scroll offset that shows a row at the start, the center or the end of the viewport.</summary>
	Point OffsetFor(int rowIndex, ScrollToPosition position)
	{
		var row = Rows[rowIndex];
		var size = SizeOf(rowIndex);
		// A carousel's pages have one place only, between the peek insets.
		var target = Owner is CarouselView ? row.Offset - Insets.Leading : position switch
		{
			ScrollToPosition.Center => row.Offset - (MainLength - size) / 2,
			ScrollToPosition.End => row.Offset - MainLength + size,
			_ => row.Offset,
		};
		return Horizontal ? new Point(target, 0) : new Point(0, target);
	}

	/// <summary>
	/// Measures a row, and those before and after it that will be in view or realized together with it. With <paramref name="keepRealized"/>
	/// they stay realized, for <see cref="RealizeVisible"/> to follow.
	/// </summary>
	void MeasureAround(int index, ScrollToPosition position, bool keepRealized)
	{
		int before = index - 1, after = index;
		// What one side doesn't have, at an end of the list, the other side shows.
		var missing = Before((position == ScrollToPosition.Start ? 0 : MainLength) + Buffer);
		missing = After((position == ScrollToPosition.End ? 0 : MainLength) + Buffer + SizeOf(index) + Math.Max(0, missing));
		if (missing > 0)
			Before(missing);

		// From the top down, the order that the views have in a list that was scrolled there.
		double Before(double needed)
		{
			while (before >= 0 && needed > 0)
			{
				var first = before;
				for (var guess = needed - SizeOf(first); first > 0 && guess > 0; guess -= SizeOf(first) + Gap(first))
					first--;
				for (var row = first; row <= before; row++)
					needed -= Measured(row);
				before = first - 1;
			}
			return needed;
		}

		double After(double needed)
		{
			for (; after < Rows.Count && needed > 0; after++)
				needed -= Measured(after);
			return needed;
		}

		double Measured(int row)
		{
			if (double.IsNaN(Rows[row].Size))
				MeasureRow(row, keepRealized || IsRealized(row));
			return SizeOf(row) + Gap(row);
		}
	}

	protected IReadOnlyList<object?> FlatItems => _flatItems;
}

/// <summary>
/// CarouselView: one item per page (the viewport less PeekAreaInsets), snapping to pages on swipe, mouse drag and
/// wheel, with Position and CurrentItem kept in step both ways. With Loop (the default) and more than one item it goes on
/// from the last item to the first and back.
/// </summary>
public class CarouselViewHandler : ItemsViewHandler<CarouselView>
{
	public static IPropertyMapper<CarouselView, CarouselViewHandler> Mapper =
		new PropertyMapper<CarouselView, CarouselViewHandler>(ItemsMapper)
		{
			[nameof(CarouselView.ItemsLayout)] = (h, _) => h.Engine.UpdateLayoutSettings(),
			[nameof(CarouselView.PeekAreaInsets)] = (h, _) => h.Engine.Reset(),
			[nameof(CarouselView.Loop)] = (h, _) => h.Engine.Reset(),
			[nameof(CarouselView.Position)] = (h, v) => ((CarouselEngine)h.Engine).ScrollToPosition(v.Position, v.IsScrollAnimated),
			[nameof(CarouselView.CurrentItem)] = (h, v) => ((CarouselEngine)h.Engine).ScrollToItem(v.CurrentItem, v.IsScrollAnimated),
			[nameof(CarouselView.IsSwipeEnabled)] = (h, v) => h.PlatformView.AllowsUserScroll = v.IsSwipeEnabled,
			// Pages snap into view: a carousel shows no scroll bars unless one is asked for explicitly.
			[nameof(ItemsView.HorizontalScrollBarVisibility)] = MapCarouselScrollBars,
			[nameof(ItemsView.VerticalScrollBarVisibility)] = MapCarouselScrollBars,
		};

	static void MapCarouselScrollBars(CarouselViewHandler handler, CarouselView view)
	{
		handler.PlatformView.HorizontalScrollBarVisibility = view.HorizontalScrollBarVisibility == ScrollBarVisibility.Always ? ScrollBarVisibility.Always : ScrollBarVisibility.Never;
		handler.PlatformView.VerticalScrollBarVisibility = view.VerticalScrollBarVisibility == ScrollBarVisibility.Always ? ScrollBarVisibility.Always : ScrollBarVisibility.Never;
	}

	public CarouselViewHandler() : base(Mapper)
	{
	}

	private protected override ItemsEngine CreateEngine() => new CarouselEngine(this);

	protected override MgItemsView CreatePlatformView()
		=> new() { AllowsMouseDrag = true, HorizontalScrollBarVisibility = ScrollBarVisibility.Never, VerticalScrollBarVisibility = ScrollBarVisibility.Never };

	protected override void ConnectHandler(MgItemsView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.DragReleased = velocity => ((CarouselEngine)Engine).OnDragReleased(velocity);
		platformView.PageInfo = () => ((CarouselEngine)Engine).PageInfo;
		platformView.Paging = (CarouselEngine)Engine;
		platformView.ScrollFinished += OnScrollFinished;
	}

	protected override void DisconnectHandler(MgItemsView platformView)
	{
		platformView.ScrollFinished -= OnScrollFinished;
		platformView.Paging = null;
		base.DisconnectHandler(platformView);
	}

	void OnScrollFinished(object? sender, EventArgs e) => ((CarouselEngine)Engine).OnScrollFinished();
}

internal sealed class CarouselEngine(object handler) : ItemsEngine(handler)
{
	CarouselView Carousel => (CarouselView)Owner;

	bool _settingPosition;
	// The shown page and its item, as last given to the view; -1 before there are items.
	int _position = -1;
	object? _item;
	// The page an animated scroll goes to: the pages on its way aren't reported.
	int _scrollTarget = -1;
	IDispatcherTimer? _snapTimer;

	protected override IItemsLayout? ItemsLayout => Carousel.ItemsLayout;

	Thickness Peek => Carousel.PeekAreaInsets;

	protected override (double Leading, double Trailing) Insets => Horizontal ? (Peek.Left, Peek.Right) : (Peek.Top, Peek.Bottom);

	double PageSize => Math.Max(1, MainLength - Insets.Leading - Insets.Trailing);

	protected override double ItemMainSize(Row row) => row.Kind == RowKind.Items ? PageSize : double.NaN;

	protected override double Buffer => PageSize;

	internal double PageStride => PageSize + ItemSpacing;

	double Offset => Horizontal ? Node.ScrollOffset.X : Node.ScrollOffset.Y;

	// ── Looping ─────────────────────────────────────────────────────────────
	// The rows before the first item and after the last repeat the items from the other end. When a scroll gets there, it goes
	// on at the same item's own row, one round away; the realized views move along, so nothing is seen of it.

	/// <summary>How many rows are repeated on each side: more than are ever visible at once.</summary>
	const int LoopRows = 8;

	int _loopRows;

	internal bool Loops => _loopRows > 0;

	/// <summary>The pages it started over by so far (positive: towards the end).</summary>
	internal long LoopedPages { get; private set; }

	/// <summary>The row at the offset. Each row is a page.</summary>
	int CurrentRow => FlatItems.Count == 0 ? -1 : (int)Math.Clamp(Math.Round(Offset / PageStride), 0, Rows.Count - 1);

	/// <summary>The index of the current row's item.</summary>
	int CurrentPage => CurrentRow is >= 0 and var row ? Rows[row].FirstItemIndex : -1;

	public (int Page, int Pages) PageInfo => (Math.Max(0, _position) + 1, Math.Max(1, FlatItems.Count));

	protected override void OnItemRowsAdded()
	{
		var count = Rows.Count;
		_loopRows = Carousel.Loop && count > 1 ? LoopRows : 0;
		if (_loopRows == 0)
			return;
		Row Copy(int index)
		{
			var row = Rows[(index % count + count) % count];
			return new Row { Kind = row.Kind, Items = row.Items, FirstItemIndex = row.FirstItemIndex };
		}
		var before = Enumerable.Range(-LoopRows, LoopRows).Select(Copy).ToList();
		var after = Enumerable.Range(count, LoopRows).Select(Copy).ToList();
		Rows.InsertRange(0, before);
		Rows.AddRange(after);
	}

	protected override Point OnOffsetChanged(Point offset)
	{
		if (_loopRows == 0)
			return offset;
		var count = FlatItems.Count;
		var row = CurrentRow;
		var rounds = row < _loopRows ? 1 : row >= _loopRows + count ? -1 : 0;
		if (rounds != 0 && !IsArrangePending)
		{
			// (a few items are repeated several times over)
			while (row + rounds * count < _loopRows || row + rounds * count >= _loopRows + count)
				rounds += Math.Sign(rounds);
			var by = rounds * count;
			Node.MoveOffset(Horizontal ? by * PageStride : 0, Horizontal ? 0 : by * PageStride);
			MoveRealizedRows(by);
			LoopedPages += by;
		}
		// For the application the first item is at 0.
		var first = _loopRows * PageStride;
		return Horizontal ? new Point(Node.ScrollOffset.X - first, 0) : new Point(0, Node.ScrollOffset.Y - first);
	}

	/// <summary>An animated scroll takes the shorter way, past the last or the first item where that is shorter.</summary>
	protected override int RowOfItem(int index, bool animated)
	{
		if (index < 0 || index >= FlatItems.Count)
			return -1;
		var own = _loopRows + index;
		if (_loopRows == 0 || !animated)
			return own;
		var current = CurrentRow;
		return new[] { own, own - FlatItems.Count, own + FlatItems.Count }
			.Where(row => row >= 0 && row < Rows.Count)
			.MinBy(row => Math.Abs(row - current));
	}

	// ── Visible views and visual states ─────────────────────────────────────

	protected override void OnRealized()
	{
		if (IsArrangePending)
			return;
		var current = CurrentRow;
		var visible = new List<View>();
		foreach (var (row, view) in RealizedItems())
		{
			VisualStateManager.GoToState(view, (row - current) switch
			{
				0 => CarouselView.CurrentItemVisualState,
				-1 => CarouselView.PreviousItemVisualState,
				1 => CarouselView.NextItemVisualState,
				_ => CarouselView.DefaultItemVisualState,
			});
			var start = Rows[row].Offset - Offset;
			if (start < MainLength - 0.5 && start + PageSize > 0.5)
				visible.Add(view);
		}

		var views = Carousel.VisibleViews;
		for (var i = views.Count - 1; i >= 0; i--)
		{
			if (!visible.Contains(views[i]))
				views.RemoveAt(i);
		}
		for (var i = 0; i < visible.Count; i++)
		{
			var at = views.IndexOf(visible[i]);
			if (at < 0)
				views.Insert(Math.Min(i, views.Count), visible[i]);
			else if (at != i && i < views.Count)
				views.Move(at, i);
		}
	}

	public void ScrollToPosition(int position, bool animated)
	{
		// (before the items are arranged, OnRowsArranged takes the view's Position and CurrentItem)
		if (_settingPosition || IsArrangePending || _position < 0 || position < 0 || position >= FlatItems.Count || position == _position)
			return;
		_scrollTarget = position;
		SetPosition(position);
		ScrollToItemIndex(position, Microsoft.Maui.Controls.ScrollToPosition.Start, animated && Node.Root is not null);
	}

	public void OnScrollFinished()
	{
		_scrollTarget = -1;
		UpdatePosition();
	}

	/// <summary>Shows the page the view asks for, or stays on the current item when items come, go or move.</summary>
	protected override void OnRowsArranged(bool rebuilt, int countBeforeChange)
	{
		if (FlatItems.Count == 0)
			return;
		var page = rebuilt ? PageAfterChange(countBeforeChange) : Math.Clamp(_position, 0, FlatItems.Count - 1);
		_scrollTarget = page;
		ScrollToItemIndex(page, Microsoft.Maui.Controls.ScrollToPosition.Start, false);
		SetPosition(page);
	}

	int PageAfterChange(int countBeforeChange)
	{
		var last = FlatItems.Count - 1;
		var item = Carousel.CurrentItem;
		var index = item is null ? -1 : _position >= 0 && _position <= last && Equals(FlatItems[_position], item) ? _position : FlatItems.ToList().IndexOf(item);
		if (_position < 0)
			return index >= 0 ? index : Math.Clamp(Carousel.Position, 0, last);
		if (Carousel.Position != _position)
			return Math.Clamp(Carousel.Position, 0, last);
		if (countBeforeChange >= 0 && FlatItems.Count > countBeforeChange && Equals(item, _item) && Carousel.ItemsUpdatingScrollMode == ItemsUpdatingScrollMode.KeepLastItemInView)
			return last;
		if (index >= 0)
			return index;
		// The current item is gone: the one that took its place. Another ItemsSource starts at its first item.
		return countBeforeChange >= 0 ? Math.Clamp(_position, 0, last) : 0;
	}

	void SetPosition(int page)
	{
		_position = page;
		_item = FlatItems[page];
		_settingPosition = true;
		try
		{
			Carousel.Position = page;
			Carousel.CurrentItem = _item;
		}
		finally
		{
			_settingPosition = false;
		}
	}

	public void ScrollToItem(object? item, bool animated)
	{
		var index = FlatItems.ToList().IndexOf(item);
		if (index >= 0)
			ScrollToPosition(index, animated);
	}

	protected override void OnScrolledCore(Point offset)
	{
		// A wheel or trackpad scroll settles on a page once it stops; drags snap on release.
		if (!_panning && (_settles || Node.IsPointerOver && !Node.IsPressed))
			ScheduleSnap();
		UpdatePosition();
	}

	void UpdatePosition()
	{
		if (Node.IsPressed)
			_scrollTarget = -1;
		if (IsArrangePending || _scrollTarget >= 0)
			return;
		var page = CurrentPage;
		if (page >= 0 && page != _position)
			SetPosition(page);
	}

	/// <summary>After the wheel stops, settle on the nearest page.</summary>
	void ScheduleSnap()
	{
		_snapTimer ??= CreateSnapTimer();
		if (_snapTimer is null)
			return;
		_snapTimer.Stop();
		_snapTimer.Interval = TimeSpan.FromMilliseconds(_settles ? 400 : 160);
		_snapTimer.Start();
	}

	// A finger of the remote backend's page pans it (IMgPageScroll): it settles after the lift, once the page's own snap is
	// over (its steps can come late), on the page that one ended on.
	bool _panning;
	bool _settles;

	internal void BeginPan()
	{
		_panning = true;
		_snapTimer?.Stop();
	}

	internal void EndPan()
	{
		_panning = false;
		if (Math.Abs(Offset - CurrentRow * PageStride) < 0.01)
			return;
		_settles = true;
		ScheduleSnap();
	}

	public override void Detach()
	{
		_snapTimer?.Stop();
		_snapTimer = null;
		base.Detach();
	}

	IDispatcherTimer? CreateSnapTimer()
	{
		var timer = Microsoft.Maui.Dispatching.Dispatcher.GetForCurrentThread()?.CreateTimer();
		if (timer is null)
			return null;
		timer.IsRepeating = false;
		timer.Tick += (_, _) =>
		{
			_scrollTarget = -1;
			_settles = false;
			SnapTo(CurrentRow);
		};
		return timer;
	}

	void SnapTo(int row)
	{
		if (row < 0)
			return;
		var target = row * PageStride;
		if (Horizontal)
			Node.ScrollTo(target, 0, true);
		else
			Node.ScrollTo(0, target, true);
	}

	public bool OnDragReleased(Vector2 velocity)
	{
		var speed = Horizontal ? velocity.X : velocity.Y;
		var exact = Offset / PageStride;
		var row = Math.Abs(speed) > 300 ? (speed > 0 ? Math.Ceiling(exact) : Math.Floor(exact)) : Math.Round(exact);
		SnapTo((int)Math.Clamp(row, 0, Math.Max(0, Rows.Count - 1)));
		return true;
	}
}
