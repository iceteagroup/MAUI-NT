// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace Microsoft.Maui.Platform.MauiGraphics.Handlers;

// Reordering a CollectionView's items (CanReorderItems): the mouse drags an item right away, a finger after holding it.

public partial class MgItemsView
{
	const double ReorderSlop = 8;
	const double ScrollEdge = 40;

	/// <summary>Moves the items (set by the handler).</summary>
	internal ItemsEngine? Reordering { get; set; }

	Point _reorderPress;
	Point _reorderPosition;
	bool _reorderPossible;
	bool _held;
	bool _reorders;
	IDispatcherTimer? _holdTimer;

	protected internal override void OnPreviewPointerPressed(MgPointerEventArgs e)
	{
		base.OnPreviewPointerPressed(e);
		StopHold();
		_reorderPress = e.WindowPosition;
		_reorderPossible = Reordering?.CanReorderAt(e.Position) == true && (e.Device == MgPointerDevice.Mouse ? e.Buttons == MgPointerButtons.Primary && !PressDrags(e.Position) : true);
		if (!_reorderPossible || e.Device == MgPointerDevice.Mouse || Dispatcher.GetForCurrentThread()?.CreateTimer() is not { } timer)
			return;
		_holdTimer = timer;
		timer.Interval = MgContextFlyouts.LongPressDelay;
		timer.IsRepeating = false;
		timer.Tick += (_, _) => _held = _holdTimer == timer;
		timer.Start();
	}

	/// <summary>The view under the mouse has its own use for a drag: text, a slider.</summary>
	bool PressDrags(Point position)
	{
		for (var v = HitTest(position); v is not null && v != this; v = v.Parent)
		{
			if (v.AcceptsTextInput || v.Semantics.Role == MgSemanticRole.Slider || v is MgLabelView { IsSelectable: true })
				return true;
		}
		return false;
	}

	void StopHold()
	{
		_holdTimer?.Stop();
		_holdTimer = null;
		_held = false;
	}

	/// <summary>Whether this move starts to drag the pressed item.</summary>
	bool StartsReorder(MgPointerEventArgs e)
	{
		if (!_reorderPossible || _reorders)
			return false;
		var dx = Math.Abs(e.WindowPosition.X - _reorderPress.X);
		var dy = Math.Abs(e.WindowPosition.Y - _reorderPress.Y);
		if (Math.Max(dx, dy) <= ReorderSlop)
			return false;
		var mouse = e.Device == MgPointerDevice.Mouse;
		if (!mouse && !_held)
		{
			// It moves before it is held: a scroll, or a swipe.
			_reorderPossible = false;
			StopHold();
			return false;
		}
		// A sideways drag of the mouse on a list is for the item (a SwipeView).
		if (mouse && Reordering!.IsLinear && (Orientation == ScrollOrientation.Horizontal ? dy > dx : dx > dy))
			return false;
		_reorderPossible = false;
		_reorders = Reordering!.BeginReorder(FromRoot(_reorderPress));
		if (_reorders)
			StopDrag();
		return _reorders;
	}

	protected internal override bool OnInterceptPointerMoved(MgPointerEventArgs e) => StartsReorder(e) || base.OnInterceptPointerMoved(e);

	protected override void OnPointerMoved(MgPointerEventArgs e)
	{
		// (a press that nothing in the item took is the list's own)
		if (!_reorders && !(IsPressed && StartsReorder(e)))
		{
			if (!_held)
				base.OnPointerMoved(e);
			return;
		}
		_reorderPosition = e.Position;
		Reordering!.MoveReorder(e.Position);
		if (EdgeSpeed(e.Position) != 0 && !_scrollsAtEdge)
		{
			_scrollsAtEdge = true;
			RequestAnimationFrame(ScrollAtEdge);
		}
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		StopHold();
		_reorderPossible = false;
		if (!_reorders)
		{
			base.OnPointerReleased(e);
			return;
		}
		_reorders = false;
		Reordering!.EndReorder();
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e)
	{
		StopHold();
		_reorderPossible = false;
		base.OnPointerCanceled(e);
		if (!_reorders)
			return;
		_reorders = false;
		// The items go back to where they were.
		Reordering!.Reset();
	}

	/// <summary>The items changed under the drag.</summary>
	internal void ReorderCanceled() => _reorders = false;

	// ── Scrolling while an item is held at the edge ─────────────────────────

	bool _scrollsAtEdge;

	double EdgeSpeed(Point position)
	{
		var (at, length) = Orientation == ScrollOrientation.Horizontal ? (position.X, Width) : (position.Y, Height);
		var edge = Math.Min(ScrollEdge, length / 4);
		return at < edge ? -Math.Min(1, (edge - at) / edge) : at > length - edge ? Math.Min(1, (at - length + edge) / edge) : 0;
	}

	void ScrollAtEdge(TimeSpan now)
	{
		var speed = _reorders ? EdgeSpeed(_reorderPosition) : 0;
		_scrollsAtEdge = false;
		if (speed == 0)
			return;
		var before = ScrollOffset;
		var by = speed * 10;
		ScrollTo(before.X + (Orientation == ScrollOrientation.Horizontal ? by : 0), before.Y + (Orientation == ScrollOrientation.Horizontal ? 0 : by), false);
		Reordering!.MoveReorder(_reorderPosition);
		if (ScrollOffset == before)
			return;
		_scrollsAtEdge = true;
		RequestAnimationFrame(ScrollAtEdge);
	}
}

internal partial class ItemsEngine
{
	/// <summary>The item that is dragged. The rows show the order it would leave; the application's collection changes on the drop.</summary>
	sealed class Reorder
	{
		public required MgItemContainer Container;
		public required object? Group;
		public required int IndexInGroup;
		/// <summary>The item's place among all the items, as shown.</summary>
		public required int Index;
		/// <summary>From the item's corner to the pointer.</summary>
		public required Point Grab;
		/// <summary>The item's corner, in the content.</summary>
		public Point Corner;
	}

	/// <summary>A place in the shown order: an item, or a row that stays (a header or footer).</summary>
	sealed class Slot
	{
		public Row? Fixed;
		public object? Item;
		public object? Group;
		public Realized? Realized;
	}

	Reorder? _reorder;
	bool _committingReorder;

	bool Grouped => Owner is GroupableItemsView { IsGrouped: true };

	public bool IsLinear => Span == 1;

	/// <summary>The row of the dragged item, which stays realized; -1 without one.</summary>
	int ReorderRow => _reorder is { } reorder ? RowOfIndex(reorder.Index) : -1;

	int RowOfIndex(int index) => Rows.FindIndex(r => r.Kind == RowKind.Items && index >= r.FirstItemIndex && index < r.FirstItemIndex + r.Items.Count);

	/// <summary>The application's collection that holds a group's items, when it can change.</summary>
	IList? ListOf(object? group) => (Grouped ? group : Owner.ItemsSource) is IList { IsReadOnly: false, IsFixedSize: false } list ? list : null;

	/// <summary>The item at a point of the viewport.</summary>
	Realized? ItemAt(Point position)
	{
		var at = new Point(position.X + Node.ScrollOffset.X, position.Y + Node.ScrollOffset.Y);
		return _realized.Values.FirstOrDefault(r => r.IsItem && r.Container.Frame.Contains(at));
	}

	public bool CanReorderAt(Point position)
		=> Owner is ReorderableItemsView { CanReorderItems: true } && !_resetPending && ItemAt(position) is { } item && ListOf(Rows[item.Key.Row].Group) is not null;

	public bool BeginReorder(Point position)
	{
		if (!CanReorderAt(position) || ItemAt(position) is not { } item)
			return false;
		var row = Rows[item.Key.Row];
		var index = row.FirstItemIndex + item.Key.Cell;
		var frame = item.Container.Frame;
		_reorder = new Reorder
		{
			Container = item.Container,
			Group = row.Group,
			Index = index,
			IndexInGroup = index - Rows.First(r => r.Kind == RowKind.Items && r.Group == row.Group).FirstItemIndex,
			Grab = new Point(position.X + Node.ScrollOffset.X - frame.X, position.Y + Node.ScrollOffset.Y - frame.Y),
			Corner = frame.Location,
		};
		item.Container.ZIndex = 1;
		item.Container.Opacity = 0.85;
		return true;
	}

	/// <summary>The pointer is at a point of the viewport: the dragged item goes there, and the others make room.</summary>
	public void MoveReorder(Point position)
	{
		if (_reorder is not { } reorder)
			return;
		var x = position.X + Node.ScrollOffset.X - reorder.Grab.X;
		var y = position.Y + Node.ScrollOffset.Y - reorder.Grab.Y;
		// A list's items only move along it.
		reorder.Corner = !IsLinear ? new Point(x, y) : Horizontal ? new Point(x, 0) : new Point(0, y);

		var slots = Slots();
		var from = slots.FindIndex(s => s.Realized?.Container == reorder.Container);
		if (from >= 0 && (IsLinear ? LinearTarget(slots, from) : GridTarget(slots, from)) is var (to, group))
			MoveSlot(slots, from, to, group);
		else
			PlaceReorderedItem();
	}

	List<Slot> Slots()
	{
		var slots = new List<Slot>();
		for (var i = 0; i < Rows.Count; i++)
		{
			var row = Rows[i];
			for (var cell = 0; cell < row.Items.Count; cell++)
			{
				slots.Add(new Slot
				{
					Fixed = row.Kind == RowKind.Items ? null : row,
					Item = row.Items[cell],
					Group = row.Group,
					Realized = _realized.GetValueOrDefault((i, cell)),
				});
			}
		}
		return slots;
	}

	bool MixesGroups => Owner is ReorderableItemsView { CanMixGroups: true };

	/// <summary>Whether the dragged item can go into a group.</summary>
	bool Accepts(object? group) => Equals(group, Rows[ReorderRow].Group) || (Grouped && MixesGroups && ListOf(group) is not null);

	/// <summary>
	/// Where the dragged item goes in a list, where each slot is a row: past each neighbor whose middle its edge has passed.
	/// The place is the index it is inserted at, before it is removed from its old one.
	/// </summary>
	(int To, object? Group)? LinearTarget(List<Slot> slots, int from)
	{
		double Middle(int i) => Rows[i].Offset + SizeOf(i) / 2;
		var start = Horizontal ? _reorder!.Corner.X : _reorder!.Corner.Y;
		var end = start + SizeOf(from);
		(int, object?)? target = null;

		for (var i = from + 1; i < slots.Count && end > Middle(i); i++)
		{
			var kind = slots[i].Fixed?.Kind ?? RowKind.Items;
			if (kind is not (RowKind.Items or RowKind.GroupHeader or RowKind.GroupFooter))
				break;
			if (kind != RowKind.GroupFooter && Accepts(slots[i].Group))
				target = (i + 1, slots[i].Group);
			else if (!MixesGroups)
				break;
		}
		for (var i = from - 1; i >= 0 && start < Middle(i); i--)
		{
			var kind = slots[i].Fixed?.Kind ?? RowKind.Items;
			if (kind == RowKind.Items && Accepts(slots[i].Group))
				target = (i, slots[i].Group);
			else if (kind == RowKind.GroupHeader && MixesGroups)
				target = EndOfGroupBefore(slots, i) ?? target;
			else if (kind is not (RowKind.Items or RowKind.GroupHeader or RowKind.GroupFooter) || !MixesGroups)
				break;
		}
		return target;
	}

	/// <summary>The end of the group before the one whose header is at an index.</summary>
	(int To, object? Group)? EndOfGroupBefore(List<Slot> slots, int header)
	{
		if (header == 0 || slots[header - 1] is not { } before || before.Fixed is { Kind: not (RowKind.GroupHeader or RowKind.GroupFooter) } || !Accepts(before.Group))
			return null;
		return (before.Fixed?.Kind == RowKind.GroupFooter ? header - 1 : header, before.Group);
	}

	/// <summary>Where the dragged item goes in a grid: the cell that its middle is over.</summary>
	(int To, object? Group)? GridTarget(List<Slot> slots, int from)
	{
		var frame = _reorder!.Container.Frame;
		var center = new Point(_reorder.Corner.X + frame.Width / 2, _reorder.Corner.Y + frame.Height / 2);
		var (main, across) = Horizontal ? (center.X, center.Y) : (center.Y, Node.IsRightToLeft ? _cross - center.X : center.X);
		var rowIndex = FirstRowAt(Math.Max(0, main));
		var row = Rows[rowIndex];
		var slot = Rows.Take(rowIndex).Sum(r => r.Items.Count);
		if (row.Kind == RowKind.GroupHeader && MixesGroups && slot != from)
			return slot < from ? EndOfGroupBefore(slots, slot) : Accepts(row.Group) ? (slot + 1, row.Group) : null;
		if (row.Kind != RowKind.Items || !Accepts(row.Group))
			return null;
		var cell = (int)Math.Clamp(across / (CellCross(row) + SpanSpacing), 0, Span - 1);
		slot += Math.Min(cell, row.Items.Count - 1);
		return slot == from ? null : (slot > from ? slot + 1 : slot, row.Group);
	}

	/// <summary>Shows the items in another order. The views, and the sizes of the lines that stay the same, are kept.</summary>
	void MoveSlot(List<Slot> slots, int from, int to, object? group)
	{
		var moved = slots[from];
		moved.Group = group;
		slots.Insert(to, moved);
		slots.RemoveAt(to <= from ? from + 1 : from);

		var before = Rows.ToList();
		var sizes = new Dictionary<object, double>(ReferenceEqualityComparer.Instance);
		if (IsLinear)
		{
			foreach (var (key, realized) in _realized)
				sizes[realized] = before[key.Row].Size;
		}
		var span = Span;
		Rows.Clear();
		_flatItems.Clear();
		_realized.Clear();
		Row? line = null;
		foreach (var slot in slots)
		{
			if (slot.Fixed is { } row)
			{
				Rows.Add(row);
				line = null;
			}
			else
			{
				if (line is null || line.Items.Count >= span || !Equals(line.Group, slot.Group))
				{
					line = new Row { Kind = RowKind.Items, Group = slot.Group, FirstItemIndex = _flatItems.Count };
					Rows.Add(line);
				}
				if (slot == moved)
					_reorder!.Index = _flatItems.Count;
				line.Items.Add(slot.Item);
				_flatItems.Add(slot.Item);
				if (slot.Realized is { } realized && sizes.TryGetValue(realized, out var size))
					line.Size = size;
			}
			if (slot.Realized is { } view)
			{
				view.Key = (Rows.Count - 1, Rows[^1].Items.Count - 1);
				if (slot.Fixed is not null)
					view.Key = (Rows.Count - 1, 0);
				_realized[view.Key] = view;
			}
		}
		for (var i = 0; i < Rows.Count && i < before.Count; i++)
		{
			if (double.IsNaN(Rows[i].Size) && Rows[i].Items.SequenceEqual(before[i].Items))
				Rows[i].Size = before[i].Size;
		}
		UpdateOffsets(0);
		RealizeVisible();
	}

	/// <summary>Shows the dragged item at the pointer, wherever its row is.</summary>
	void PlaceReorderedItem()
	{
		if (_reorder is not { } reorder)
			return;
		reorder.Container.TranslationX = reorder.Corner.X - reorder.Container.Frame.X;
		reorder.Container.TranslationY = reorder.Corner.Y - reorder.Container.Frame.Y;
	}

	/// <summary>The dragged item is dropped: the application's collection gets the order that is shown.</summary>
	public void EndReorder()
	{
		if (_reorder is not { } reorder)
			return;
		var row = Rows[ReorderRow];
		var index = reorder.Index - Rows.First(r => r.Kind == RowKind.Items && Equals(r.Group, row.Group)).FirstItemIndex;
		var item = _flatItems[reorder.Index];
		Drop();
		if (index == reorder.IndexInGroup && Equals(row.Group, reorder.Group))
			return;
		if (ListOf(reorder.Group) is not { } source || ListOf(row.Group) is not { } target)
		{
			Reset();
			return;
		}
		_committingReorder = true;
		try
		{
			if (source == target)
			{
				Change(source, () =>
				{
					source.RemoveAt(reorder.IndexInGroup);
					source.Insert(index, item);
				});
			}
			else
			{
				// (added first: a group that can't take the item leaves it where it was)
				Change(target, () => target.Insert(index, item));
				Change(source, () => source.RemoveAt(reorder.IndexInGroup));
			}
		}
		catch
		{
			Reset();
			throw;
		}
		finally
		{
			_committingReorder = false;
		}
		// The application may have changed its collections as well (a sorted one).
		if (!SourceItems().SequenceEqual(_flatItems))
			Reset();
		(Owner as ReorderableItemsView)?.SendReorderCompleted();
	}

	/// <summary>Changes a collection within the application's lock when it has one (BindingBase.EnableCollectionSynchronization).</summary>
	static void Change(IList list, Action change)
	{
		if (BindingBase.TryGetSynchronizedCollection(list, out var synchronization))
			synchronization.Callback(list, synchronization.Context, change, writeAccess: true);
		else
			change();
	}

	IEnumerable<object?> SourceItems()
	{
		var source = Read(Owner.ItemsSource).Cast<object?>();
		return Grouped ? source.SelectMany(g => g is IEnumerable items and not string ? Read(items).Cast<object?>() : [g]) : source;
	}

	void Drop()
	{
		if (_reorder is not { } reorder)
			return;
		_reorder = null;
		reorder.Container.TranslationX = 0;
		reorder.Container.TranslationY = 0;
		reorder.Container.ZIndex = 0;
		reorder.Container.Opacity = 1;
	}

	/// <summary>The rows are read from the collection again: a drag ends without an effect.</summary>
	void CancelReorder()
	{
		if (_reorder is null)
			return;
		Drop();
		Node.ReorderCanceled();
	}
}
