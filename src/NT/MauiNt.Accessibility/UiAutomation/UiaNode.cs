// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.UiAutomation;

/// <summary>
/// The UI Automation provider of a node: it holds the node's id and answers from the bridge's latest snapshot, on any
/// thread. The object has every pattern's interface; <see cref="IRawElementProviderSimple.GetPatternProvider"/> says which
/// ones the node supports.
/// </summary>
[GeneratedComClass]
[SupportedOSPlatform("windows")]
internal partial class UiaNode(UiaBridge bridge, string id) : IRawElementProviderSimple2, IRawElementProviderFragment, IInvokeProvider,
	IToggleProvider, IValueProvider, IRangeValueProvider, IExpandCollapseProvider, ISelectionProvider, ISelectionItemProvider,
	IGridProvider, IGridItemProvider, IScrollItemProvider, IWindowProvider, ITextProvider2
{
	public UiaBridge Bridge { get; } = bridge;

	public string Id { get; } = id;

	static COMException NotAvailable() => new("The element is gone.", UiaNative.ElementNotAvailable);

	/// <summary>
	/// What a removed node was, while the event that says so is raised: UI Automation asks its provider then, and drops the
	/// event without an error when the element is gone.
	/// </summary>
	public Tuple<AccessibilitySnapshot, AccessibleNode>? Closing { get; set; }

	public (AccessibilitySnapshot Snapshot, AccessibleNode Node) Read()
	{
		var snapshot = Bridge.Current();
		if (snapshot.Get(Id) is { } node)
			return (snapshot, node);
		return Closing is var (before, removed) ? (before, removed) : throw NotAvailable();
	}

	public AccessibleNode Node => Read().Node;

	/// <summary>The item, when it can be acted on.</summary>
	MgSemanticNode Item => Node.Item ?? throw new InvalidOperationException();

	AccessibleNode Enabled()
	{
		var node = Node;
		if (node.Item is not { } item)
			throw new InvalidOperationException();
		return item.Enabled ? node : throw new COMException("The element is disabled.", UiaNative.ElementNotEnabled);
	}

	void Do(MgSemanticAction action) => Bridge.Do(Enabled(), action);

	// ── IRawElementProviderSimple ───────────────────────────────────────────

	int IRawElementProviderSimple.GetProviderOptions() => UiaNative.ServerSideProvider;

	nint IRawElementProviderSimple.GetPatternProvider(int patternId) => UiaMapping.HasPattern(Node, patternId) ? UiaNative.UnknownOf(this) : 0;

	ComVariant IRawElementProviderSimple.GetPropertyValue(int propertyId)
	{
		var (snapshot, node) = Read();
		if (propertyId == UiaProperty.LabeledBy)
			return UiaNative.VariantOf(node.Item?.LabeledById is { } label && snapshot.Get(SnapshotBuilder.NodeId(label)) is { } labelNode ? Bridge.ProviderOf(labelNode) : null);
		return UiaNative.VariantOf(UiaMapping.PropertyOf(snapshot, node, propertyId));
	}

	nint IRawElementProviderSimple.GetHostRawElementProvider() => HostProvider;

	/// <summary>The provider of the window handle, for a window.</summary>
	protected virtual nint HostProvider => 0;

	void IRawElementProviderSimple2.ShowContextMenu()
	{
		if (!Item.Capabilities.HasFlag(MgSemanticCapabilities.ShowMenu))
			throw new InvalidOperationException();
		Do(MgSemanticAction.ShowMenu);
	}

	// ── IRawElementProviderFragment ─────────────────────────────────────────

	IRawElementProviderFragment? IRawElementProviderFragment.Navigate(int direction)
	{
		const int parent = 0, nextSibling = 1, previousSibling = 2, firstChild = 3, lastChild = 4;
		var (snapshot, node) = Read();
		string? Sibling(int offset)
		{
			// The windows' parent and siblings are the window handles'.
			if (snapshot.Get(node.ParentId) is not { } container)
				return null;
			return container.Children.ElementAtOrDefault(container.Children.IndexOf(Id) + offset);
		}

		var target = direction switch
		{
			parent => node.ParentId,
			nextSibling => Sibling(1),
			previousSibling => Sibling(-1),
			firstChild => node.Children.FirstOrDefault(),
			lastChild => node.Children.LastOrDefault(),
			_ => null,
		};
		// From an element that is closing only the way to what is still there: a new provider of a removed node would never go.
		return snapshot.Get(target) is { } found && (Closing is null || Bridge.Current().Get(target) is not null) ? Bridge.ProviderOf(found) : null;
	}

	/// <summary>Numbers that stay the node's: its id's, after the marker UI Automation replaces with the window's id. None for a window.</summary>
	public virtual int[]? RuntimeId => [UiaNative.AppendRuntimeId, .. Id.Split('_').Select(part => int.Parse(part, CultureInfo.InvariantCulture))];

	nint IRawElementProviderFragment.GetRuntimeId() => RuntimeId is { } numbers ? UiaNative.ArrayOf(numbers) : 0;

	UiaRect IRawElementProviderFragment.GetBoundingRectangle() => Bounds;

	/// <summary>Where the node is on the screen; nothing for a window, whose handle knows.</summary>
	protected virtual UiaRect Bounds
	{
		get
		{
			var bounds = Node.Bounds;
			return new UiaRect { Left = bounds.X, Top = bounds.Y, Width = bounds.Width, Height = bounds.Height };
		}
	}

	nint IRawElementProviderFragment.GetEmbeddedFragmentRoots() => 0;

	void IRawElementProviderFragment.SetFocus()
	{
		if (Node is { IsWindow: true } window)
			Bridge.Post(window, () => Bridge.Application.ActivateWindow(window.Window.Window));
		else if (Item.IsFocusable)
			Do(MgSemanticAction.Focus);
		else
			throw new InvalidOperationException();
	}

	IRawElementProviderFragmentRoot? IRawElementProviderFragment.GetFragmentRoot()
	{
		var (snapshot, node) = Read();
		return Bridge.ProviderOf(snapshot.Nodes[node.Window.Id]) as UiaWindow;
	}

	// ── Invoke, Toggle, ExpandCollapse, ScrollItem ──────────────────────────

	void IInvokeProvider.Invoke() => Do(MgSemanticAction.Activate);

	void IToggleProvider.Toggle() => Do(MgSemanticAction.Activate);

	// On, Off, Indeterminate are 1, 0, 2.
	int IToggleProvider.GetToggleState() => UiaMapping.IsOn(Node) switch { true => 1, false => 0, null => 2 };

	void IExpandCollapseProvider.Expand() => Do(MgSemanticAction.Expand);

	void IExpandCollapseProvider.Collapse() => Do(MgSemanticAction.Collapse);

	// Collapsed, Expanded, LeafNode are 0, 1, 3.
	int IExpandCollapseProvider.GetExpandCollapseState() => Item.Expanded switch { true => 1, false => 0, null => 3 };

	void IScrollItemProvider.ScrollIntoView() => Bridge.Do(Node, MgSemanticAction.ShowOnScreen);

	// ── Value, RangeValue ───────────────────────────────────────────────────

	void IValueProvider.SetValue(string? value)
	{
		var node = Enabled();
		if (!node.CanSetText)
			throw new InvalidOperationException();
		Bridge.Post(node, () => MgAccessibility.SetText(node.Window.Root, node.Item!.Id, value ?? ""));
	}

	string IValueProvider.GetValue() => UiaMapping.ValueOf(Node) ?? "";

	bool IValueProvider.GetIsReadOnly() => !Node.CanSetText;

	MgSemanticRange Range => Item.Range ?? throw new InvalidOperationException();

	void IRangeValueProvider.SetValue(double value)
	{
		var node = Enabled();
		var item = node.Item!;
		if (IsFixedRange(item))
			throw new InvalidOperationException();
		if (double.IsNaN(value) || value < Range.Minimum || value > Range.Maximum)
			throw new ArgumentException("The value is out of range.");
		Bridge.Post(node, () => MgSemanticActions.SetValue(item, value));
	}

	/// <summary>A progress bar shows a value that nobody can set.</summary>
	static bool IsFixedRange(MgSemanticNode item) => !item.Enabled || item.Role is not (MgSemanticRole.Slider or MgSemanticRole.Stepper);

	double IRangeValueProvider.GetValue() => Range.Current;

	bool IRangeValueProvider.GetIsReadOnly() => IsFixedRange(Item);

	double IRangeValueProvider.GetMaximum() => Range.Maximum;

	double IRangeValueProvider.GetMinimum() => Range.Minimum;

	double IRangeValueProvider.GetLargeChange() => Math.Max(Range.Step, (Range.Maximum - Range.Minimum) / 10);

	// As MgSemanticActions.Adjust steps.
	double IRangeValueProvider.GetSmallChange() => Range.Step > 0 ? Range.Step : (Range.Maximum - Range.Minimum) / 20;

	// ── Selection, SelectionItem ────────────────────────────────────────────

	nint ISelectionProvider.GetSelection()
	{
		var (snapshot, node) = Read();
		return UiaNative.ArrayOf(AccessibilityBridge.SelectedChildren(snapshot, node).Select(Bridge.ProviderOf));
	}

	bool ISelectionProvider.GetCanSelectMultiple() => Node.IsMultipleSelection;

	bool ISelectionProvider.GetIsSelectionRequired() => Item.Role == MgSemanticRole.TabList;

	AccessibleNode? Container(AccessibilitySnapshot snapshot, AccessibleNode node) => snapshot.Get(node.ParentId) is { HasSelection: true } parent ? parent : null;

	/// <summary>Selects or deselects the item. With <paramref name="alone"/>, the others are deselected.</summary>
	void SelectItem(bool select, bool alone)
	{
		var node = Enabled();
		var snapshot = Bridge.Current();
		if (Container(snapshot, node) is not { } container)
		{
			// A radio button, or an item that stands by itself.
			if (UiaMapping.IsSelected(node) != select && !(select && Bridge.Do(node, MgSemanticAction.Activate)))
				throw new InvalidOperationException();
			return;
		}

		if (alone && container.IsMultipleSelection)
		{
			foreach (var other in AccessibilityBridge.SelectedChildren(snapshot, container).Where(other => other.Id != Id))
				Bridge.Select(container, other, false);
		}
		if (!Bridge.Select(container, node, select))
			throw new InvalidOperationException();
	}

	void ISelectionItemProvider.Select() => SelectItem(true, alone: true);

	void ISelectionItemProvider.AddToSelection() => SelectItem(true, alone: false);

	void ISelectionItemProvider.RemoveFromSelection() => SelectItem(false, alone: false);

	bool ISelectionItemProvider.GetIsSelected() => UiaMapping.IsSelected(Node) == true;

	IRawElementProviderSimple? ISelectionItemProvider.GetSelectionContainer()
	{
		var (snapshot, node) = Read();
		return Container(snapshot, node) is { } container ? Bridge.ProviderOf(container) : null;
	}

	// ── Grid, GridItem ──────────────────────────────────────────────────────

	(int Rows, int Columns) Table => Node.Table ?? throw new InvalidOperationException();

	MgSemanticCollectionItem Cell => Node.Cell ?? throw new InvalidOperationException();

	IRawElementProviderSimple? IGridProvider.GetItem(int row, int column)
	{
		var (snapshot, node) = Read();
		var (rows, columns) = Table;
		if (row < 0 || column < 0 || row >= rows || column >= columns)
			throw new ArgumentException("There is no such row or column.");
		// Only the cells that are realized are in the tree.
		return AccessibilityBridge.CellAt(snapshot, node, row, column) is { } cell ? Bridge.ProviderOf(cell) : null;
	}

	int IGridProvider.GetRowCount() => Table.Rows;

	int IGridProvider.GetColumnCount() => Table.Columns;

	int IGridItemProvider.GetRow() => Cell.Row;

	int IGridItemProvider.GetColumn() => Cell.Column;

	int IGridItemProvider.GetRowSpan() => Cell.RowSpan;

	int IGridItemProvider.GetColumnSpan() => Cell.ColumnSpan;

	IRawElementProviderSimple? IGridItemProvider.GetContainingGrid()
	{
		var (snapshot, node) = Read();
		return snapshot.Get(node.ParentId) is { } grid ? Bridge.ProviderOf(grid) : null;
	}

	// ── Window (a drawn dialog) ─────────────────────────────────────────────

	void IWindowProvider.SetVisualState(int state) => throw new InvalidOperationException();

	void IWindowProvider.Close()
	{
		if (!Item.Capabilities.HasFlag(MgSemanticCapabilities.Dismiss))
			throw new InvalidOperationException();
		Do(MgSemanticAction.Dismiss);
	}

	bool IWindowProvider.WaitForInputIdle(int milliseconds) => true;

	bool IWindowProvider.GetCanMaximize() => false;

	bool IWindowProvider.GetCanMinimize() => false;

	bool IWindowProvider.GetIsModal() => Item.IsModal;

	int IWindowProvider.GetWindowVisualState() => 0;

	// ReadyForUserInteraction.
	int IWindowProvider.GetWindowInteractionState() => 2;

	bool IWindowProvider.GetIsTopmost() => false;

	// ── Text ────────────────────────────────────────────────────────────────

	UiaTextRange RangeOf(int start, int end) => new(this, start, end);

	/// <summary>The selection, or the caret as an empty range; null when the field has none.</summary>
	UiaTextRange? SelectedRange => Item.TextSelection is { } selection ? RangeOf(selection.Start, selection.Start + selection.Length) : null;

	nint ITextProvider.GetSelection() => UiaNative.ArrayOf(SelectedRange is { } range ? [range] : []);

	nint ITextProvider.GetVisibleRanges()
	{
		var node = Node;
		var text = node.Text ?? "";
		var (start, length) = Bridge.OnUiThread(() => AccessibilityBridge.Services(node, text)?.VisibleRange ?? (0, text.Length), (0, text.Length));
		return UiaNative.ArrayOf([RangeOf(start, start + length)]);
	}

	// A field holds text only.
	ITextRangeProvider? ITextProvider.RangeFromChild(nint childElement) => throw new ArgumentException("The element is not in the text.");

	ITextRangeProvider? ITextProvider.RangeFromPoint(UiaPoint point)
	{
		var (snapshot, node) = Read();
		var bounds = node.Bounds;
		// The nearest place in the text, for a point beside it.
		var inside = new Point(Math.Clamp(point.X, bounds.Left, Math.Max(bounds.Left, bounds.Right - 1)), Math.Clamp(point.Y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - 1)));
		var index = Math.Max(0, Bridge.OffsetAtPoint(snapshot, node, node.Text ?? "", inside));
		return RangeOf(index, index);
	}

	ITextRangeProvider ITextProvider.GetDocumentRange() => RangeOf(0, (Node.Text ?? "").Length);

	// SupportedTextSelection_Single.
	int ITextProvider.GetSupportedTextSelection() => Item.TextSelection is null ? 0 : 1;

	ITextRangeProvider? ITextProvider2.RangeFromAnnotation(nint annotationElement) => throw new ArgumentException("The element is not in the text.");

	ITextRangeProvider? ITextProvider2.GetCaretRange(out bool isActive)
	{
		var (snapshot, node) = Read();
		isActive = snapshot.Focused == Id;
		return node.Item?.TextSelection is { } selection ? RangeOf(selection.Start + selection.Length, selection.Start + selection.Length) : null;
	}
}

/// <summary>The provider of a window's content: the root that UI Automation gets for the window's handle.</summary>
[GeneratedComClass]
[SupportedOSPlatform("windows")]
internal sealed partial class UiaWindow(UiaBridge bridge, string id, nint hwnd) : UiaNode(bridge, id), IRawElementProviderFragmentRoot
{
	public nint Hwnd { get; } = hwnd;

	public override int[]? RuntimeId => null;

	protected override UiaRect Bounds => default;

	protected override nint HostProvider => UiaNative.UiaHostProviderFromHwnd(Hwnd, out var provider) >= 0 ? provider : 0;

	IRawElementProviderFragment? IRawElementProviderFragmentRoot.ElementProviderFromPoint(double x, double y)
	{
		var (snapshot, node) = Read();
		return AccessibilityBridge.HitTest(snapshot, node, new Point(x, y)) is { } hit ? Bridge.ProviderOf(hit) : null;
	}

	IRawElementProviderFragment? IRawElementProviderFragmentRoot.GetFocus()
	{
		var (snapshot, node) = Read();
		return snapshot.Get(snapshot.Focused) is { } focused && focused.Window == node.Window ? Bridge.ProviderOf(focused) : null;
	}
}
