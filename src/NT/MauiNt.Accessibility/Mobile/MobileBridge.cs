// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Drawing;
using MauiNt.Platform;
using MauiNt.Platform.Windowing;
using Microsoft.Maui.Platform.MauiGraphics;
using Point = Microsoft.Maui.Graphics.Point;

namespace MauiNt.Accessibility.Mobile;

/// <summary>
/// The bridge on phones and tablets (docs/ACCESSIBILITY.md): gives the drawn scene's accessibility tree to the Android and
/// iOS backends, which show it to TalkBack and VoiceOver.
/// </summary>
/// <remarks>
/// The systems ask on their main thread, which must not wait for the UI thread (the UI thread waits for it at times):
/// it reads the latest snapshot, and asks for the layout of a text for a moment only.
/// </remarks>
/// <param name="flat">Without scroll views, and with what is scrolled out of view: VoiceOver moves through a list of
/// elements. TalkBack scrolls the containers of a tree.</param>
internal sealed class MobileBridge(MgMauiApplication application, IDispatcher dispatcher, bool flat) : AccessibilityBridge(application, dispatcher), IMobileAccessibility
{
	static readonly TimeSpan s_textTimeout = TimeSpan.FromMilliseconds(250);
	static readonly MgSemanticsOptions s_containers = new(IncludeScrollContainers: true, IncludeOffscreen: false);

	readonly Lock _lock = new();
	readonly Dictionary<string, int> _numbers = [];
	readonly Dictionary<int, string> _names = [];
	IReadOnlyList<object> _shown = [];
	volatile bool _asked;

	// The tree of _treeOf's window _treeWindow.
	AccessibilitySnapshot? _treeOf;
	string? _treeWindow;
	MobileAccessibilityTree _tree = MobileAccessibilityTree.Empty;

	// UI thread: the tree reported last, and what the next report has to say besides.
	MobileAccessibilityTree? _reported;
	string? _reportedWindow;
	MgScreenChange? _screen;
	(AccessibleWindow Window, string Id)? _paged;

	public event Action<MobileAccessibilityChanges>? Changed;

	public void Start() => PlatformAccessibility.Mobile = this;

	/// <summary>An assistive technology has asked for the tree, and is still there.</summary>
	protected override bool EventsWanted => _asked && !IsDisposed;

	protected override MgSemanticsOptions Options => flat ? MgSemanticsOptions.Flat : s_containers;

	// ── Trees ───────────────────────────────────────────────────────────────

	MobileAccessibilityTree IMobileAccessibility.GetTree(IReadOnlyList<IPlatformWindowClient> windows)
	{
		if (IsDisposed)
			return MobileAccessibilityTree.Empty;
		lock (_lock)
			_shown = windows.Select(w => w.Content).ToArray();
		if (_asked)
			return TreeOf(Latest()).Tree;
		_asked = true;
		Trace("the tree was asked for");
		// (nobody followed the scene so far)
		var tree = TreeOf(Current()).Tree;
		OnListenersChanged();
		return tree;
	}

	void IMobileAccessibility.Stop()
	{
		if (!_asked)
			return;
		_asked = false;
		OnListenersChanged();
	}

	/// <summary>The snapshot's tree of the topmost window shown, and that window's id.</summary>
	(MobileAccessibilityTree Tree, string? Window) TreeOf(AccessibilitySnapshot snapshot)
	{
		lock (_lock)
		{
			var windows = snapshot.Windows.Select(id => snapshot.Nodes[id]).ToList();
			var window = _shown.Reverse().Select(content => windows.Find(w => ReferenceEquals(w.Window.Root.Host, content))).FirstOrDefault(w => w is not null);
			if (_treeOf == snapshot && _treeWindow == window?.Id)
				return (_tree, _treeWindow);
			(_treeOf, _treeWindow) = (snapshot, window?.Id);
			_tree = window is null ? MobileAccessibilityTree.Empty : new MobileAccessibilityTree(
				snapshot.Nodes.Values.Where(n => n.Window == window.Window && !n.IsWindow)
					.Select(n => MobileMapping.NodeOf(snapshot, n, flat, NumberOf)).ToDictionary(n => n.Id),
				window.Children.Select(NumberOf).ToArray(),
				snapshot.Get(snapshot.Focused) is { } focused && focused.Window == window.Window ? NumberOf(focused.Id) : 0);
			return (_tree, _treeWindow);
		}
	}

	/// <summary>The number of an item; it keeps it, and no other item gets it.</summary>
	int NumberOf(string id)
	{
		lock (_lock)
		{
			if (_numbers.TryGetValue(id, out var number))
				return number;
			number = _numbers.Count + 1;
			_numbers[id] = number;
			_names[number] = id;
			return number;
		}
	}

	/// <summary>The item with a number, in the latest snapshot.</summary>
	AccessibleNode? NodeOf(int number)
	{
		// (not under the lock: the first snapshot is waited for)
		var snapshot = Latest();
		lock (_lock)
			return _names.TryGetValue(number, out var id) ? snapshot.Get(id) : null;
	}

	// ── Changes (UI thread) ─────────────────────────────────────────────────

	protected override void OnScreenChanged(AccessibleWindow window, MgScreenChange change) => _screen = change;

	protected override void Report(AccessibilitySnapshot before, AccessibilitySnapshot after)
	{
		var (tree, window) = TreeOf(after);
		// The first tree is the answer to the first question: nothing changed yet.
		var (previous, previousWindow) = (_reported ?? tree, _reported is null ? window : _reportedWindow);
		(_reported, _reportedWindow) = (tree, window);
		var screen = Interlocked.Exchange(ref _screen, null);
		var screenChanged = window != previousWindow || screen is not null || IsAnotherPage(previous, tree);
		var kept = tree.Nodes.Values.Where(n => previous.Nodes.ContainsKey(n.Id)).Select(n => (Before: previous.Nodes[n.Id], After: n)).ToList();
		var changes = new MobileAccessibilityChanges
		{
			Tree = tree,
			ScreenChanged = screenChanged,
			ScreenTitle = screenChanged ? TitleOf(screen, tree) : null,
			LayoutChanged = kept.Count != tree.Nodes.Count || kept.Count != previous.Nodes.Count || !tree.Roots.SequenceEqual(previous.Roots)
				|| kept.Any(n => !n.Before.Children.SequenceEqual(n.After.Children)),
			Moved = kept.Any(n => n.Before.Bounds != n.After.Bounds || n.Before.IsOffscreen != n.After.IsOffscreen),
			Focused = tree.Focused != previous.Focused ? tree.Focused : 0,
			Nodes = kept.Where(n => MobileMapping.SaysSomethingElse(n.Before, n.After)).ToList(),
			Scrolled = flat ? [] : ScrolledIn(tree, kept).ToList(),
			ScrollPosition = _paged is { } paged ? MgAccessibility.ScrollPosition(paged.Window.Root, paged.Id) : null,
		};
		var isPaged = _paged is not null && (changes.LayoutChanged || changes.Moved);
		if (isPaged)
			_paged = null;
		if (changes.ScreenChanged || changes.LayoutChanged || changes.Moved || changes.Focused != 0 || changes.Nodes.Count > 0)
			Changed?.Invoke(changes);
	}

	/// <summary>Little of what could be read is left: the application went to another page.</summary>
	static bool IsAnotherPage(MobileAccessibilityTree before, MobileAccessibilityTree after)
	{
		var stops = after.Nodes.Values.Where(n => n.IsStop).ToList();
		return before.Nodes.Count > 0 && stops.Count > 2 && stops.Count(n => before.Nodes.ContainsKey(n.Id)) < stops.Count * 0.3;
	}

	/// <summary>The title of what is shown now: a dialog's or modal page's, else the first heading.</summary>
	static string? TitleOf(MgScreenChange? screen, MobileAccessibilityTree tree)
		=> !string.IsNullOrEmpty(screen?.Title) ? screen.Title : tree.InReadingOrder().FirstOrDefault(n => n.Role == MobileAccessibilityRole.Header)?.Label;

	/// <summary>How far each scroll view's content moved: as far as an item in it that is as large as before.</summary>
	static IEnumerable<(int Id, int X, int Y)> ScrolledIn(MobileAccessibilityTree tree, List<(MobileAccessibilityNode Before, MobileAccessibilityNode After)> kept)
	{
		const MobileAccessibilityActions scroll = MobileAccessibilityActions.ScrollForward | MobileAccessibilityActions.ScrollBackward;
		bool Scrolls(MobileAccessibilityNode node) => node.Role == MobileAccessibilityRole.ScrollView || (node.Actions & scroll) != 0;
		MobileAccessibilityNode? ScrollerOf(MobileAccessibilityNode node)
		{
			var parent = tree.Nodes.GetValueOrDefault(node.ParentId);
			while (parent is not null && !Scrolls(parent))
				parent = tree.Nodes.GetValueOrDefault(parent.ParentId);
			return parent;
		}

		return kept
			.Where(n => n.Before.Bounds.Size == n.After.Bounds.Size && n.Before.Bounds.Location != n.After.Bounds.Location)
			.Select(n => (Scroller: ScrollerOf(n.After), X: n.Before.Bounds.X - n.After.Bounds.X, Y: n.Before.Bounds.Y - n.After.Bounds.Y))
			// What is in a scroll view that itself moved, moved with it.
			.Where(n => n.Scroller is { } scroller && kept.Exists(k => k.After == scroller && k.Before.Bounds == scroller.Bounds))
			.GroupBy(n => n.Scroller!.Id)
			.Select(g => (g.Key, (int)Math.Round(g.First().X), (int)Math.Round(g.First().Y)));
	}

	protected override void Announce(string id, string text, MgLiveSetting politeness) => Announce(text, politeness, 0);

	protected override void ReportLiveRegion(AccessibleNode node, string text, MgLiveSetting politeness)
	{
		// What a dialog covers, or another window, is silent.
		if (_reported?.Nodes.ContainsKey(NumberOf(node.Id)) == true)
			Announce(text, politeness, NumberOf(node.Id));
	}

	void Announce(string text, MgLiveSetting politeness, int region)
		=> Changed?.Invoke(new MobileAccessibilityChanges { Tree = _reported ?? MobileAccessibilityTree.Empty, Announcements = [(text, politeness == MgLiveSetting.Assertive, region)] });

	protected override bool MoveCursor(AccessibleNode node)
	{
		var number = NumberOf(node.Id);
		if (_reported?.Nodes.ContainsKey(number) != true || Changed is not { } changed)
			return false;
		changed(new MobileAccessibilityChanges { Tree = _reported, MoveCursorTo = number });
		return true;
	}

	// ── Actions (any thread) ────────────────────────────────────────────────

	bool IMobileAccessibility.Perform(int id, MobileAccessibilityActions action)
	{
		if (NodeOf(id) is not { } node || !MobileMapping.NodeOf(Latest(), node, flat, NumberOf).Can(action))
			return false;
		var item = node.Item!;
		switch (action)
		{
			case MobileAccessibilityActions.ScrollForward or MobileAccessibilityActions.ScrollBackward when !flat:
				var forward = action == MobileAccessibilityActions.ScrollForward;
				Post(node, () => MgSemanticActions.ScrollPage(item, forward));
				return true;
			case MobileAccessibilityActions.ScrollForward or MobileAccessibilityActions.ScrollBackward or MobileAccessibilityActions.ScrollLeft or MobileAccessibilityActions.ScrollRight:
				Post(node, () =>
				{
					if (MgAccessibility.Perform(node.Window.Root, item.Id, SemanticAction(action)))
						_paged = (node.Window, item.Id);
				});
				return true;
			case MobileAccessibilityActions.ClearFocus:
				Post(node, () => MgSemanticActions.ClearFocus(node.Window.Root, item));
				return true;
			case MobileAccessibilityActions.Activate when item.Role == MgSemanticRole.TextField && item.IsFocusable:
				// The field takes the focus and the soft keyboard; a tap in its middle would move the caret, too.
				return Do(node, MgSemanticAction.Focus);
			default:
				return Do(node, SemanticAction(action));
		}
	}

	static MgSemanticAction SemanticAction(MobileAccessibilityActions action) => action switch
	{
		MobileAccessibilityActions.Activate => MgSemanticAction.Activate,
		MobileAccessibilityActions.Focus => MgSemanticAction.Focus,
		MobileAccessibilityActions.Increment => MgSemanticAction.Increment,
		MobileAccessibilityActions.Decrement => MgSemanticAction.Decrement,
		MobileAccessibilityActions.ShowMenu => MgSemanticAction.ShowMenu,
		MobileAccessibilityActions.ScrollForward => MgSemanticAction.ScrollForward,
		MobileAccessibilityActions.ScrollBackward => MgSemanticAction.ScrollBackward,
		MobileAccessibilityActions.ScrollLeft => MgSemanticAction.ScrollLeft,
		MobileAccessibilityActions.ScrollRight => MgSemanticAction.ScrollRight,
		MobileAccessibilityActions.ShowOnScreen => MgSemanticAction.ShowOnScreen,
		MobileAccessibilityActions.Expand => MgSemanticAction.Expand,
		MobileAccessibilityActions.Collapse => MgSemanticAction.Collapse,
		MobileAccessibilityActions.Dismiss => MgSemanticAction.Dismiss,
		_ => throw new ArgumentOutOfRangeException(nameof(action)),
	};

	bool IMobileAccessibility.PerformCustomAction(int id, int index)
	{
		if (NodeOf(id) is not { Item: { Enabled: true } item } node || index < 0 || index >= item.CustomActions.Count)
			return false;
		var action = item.CustomActions[index].Id;
		Post(node, () => MgAccessibility.PerformCustomAction(node.Window.Root, item.Id, action));
		return true;
	}

	bool IMobileAccessibility.SetValue(int id, double value)
	{
		if (NodeOf(id) is not { Item: { Enabled: true, Range: { } range, Role: MgSemanticRole.Slider or MgSemanticRole.Stepper } item } node || double.IsNaN(value))
			return false;
		Post(node, () => MgSemanticActions.SetValue(item, Math.Clamp(value, range.Minimum, Math.Max(range.Minimum, range.Maximum))));
		return true;
	}

	bool IMobileAccessibility.SetText(int id, string text, int caret)
	{
		if (NodeOf(id) is not { CanSetText: true, Item: { Enabled: true } item } node)
			return false;
		Post(node, () =>
		{
			if (MgAccessibility.SetText(node.Window.Root, item.Id, text) && caret >= 0)
				SetSelection(node, Math.Min(caret, text.Length), Math.Min(caret, text.Length));
		});
		return true;
	}

	bool IMobileAccessibility.SetSelection(int id, int start, int end)
	{
		if (NodeOf(id) is not { Text: { } text, Item.TextSelection: not null } node)
			return false;
		start = Math.Clamp(start, 0, text.Length);
		end = Math.Clamp(end, 0, text.Length);
		Post(node, () => SetSelection(node, Math.Min(start, end), Math.Max(start, end)));
		return true;
	}

	// ── Text ────────────────────────────────────────────────────────────────

	(int Start, int End) IMobileAccessibility.GetTextBoundary(int id, int index, MobileTextUnit unit)
	{
		if (NodeOf(id) is not { Text: { } text } node)
			return (0, 0);
		var granularity = unit switch
		{
			MobileTextUnit.Character => MgTextGranularity.Character,
			MobileTextUnit.Word => MgTextGranularity.Word,
			MobileTextUnit.Line => MgTextGranularity.Line,
			_ => MgTextGranularity.Paragraph,
		};
		var plain = MgTextNavigation.Boundary(text, index, granularity);
		return unit == MobileTextUnit.Line ? OnUiThread(() => Services(node, text)?.GetBoundary(index, granularity) ?? plain, plain, s_textTimeout) : plain;
	}

	IReadOnlyList<RectangleF> IMobileAccessibility.GetTextBounds(int id, int start, int end)
	{
		if (NodeOf(id) is not { Text: { } text } node)
			return [];
		start = Math.Clamp(start, 0, text.Length);
		end = Math.Clamp(end, start, text.Length);
		return OnUiThread<IReadOnlyList<RectangleF>>(() => Services(node, text) is not { } services ? [] : services.GetRangeRects(start, end - start)
			.Select(r => ToScreen(node, r)).Select(r => new RectangleF((float)r.X, (float)r.Y, (float)r.Width, (float)r.Height)).ToArray(), [], s_textTimeout);
	}

	int IMobileAccessibility.GetTextIndexAt(int id, float x, float y)
	{
		if (NodeOf(id) is not { Text: { } text } node)
			return -1;
		return OnUiThread(() =>
		{
			var origin = ToScreen(node, Microsoft.Maui.Graphics.Rect.Zero);
			var scale = node.Window.Root.Host.Scale;
			return Services(node, text)?.GetOffsetAtPoint(new Point((x - origin.X) / scale, (y - origin.Y) / scale)) ?? -1;
		}, -1, s_textTimeout);
	}

	static void Trace(string message) => Trace("mobile accessibility", message);

	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		if (PlatformAccessibility.Mobile == this)
			PlatformAccessibility.Mobile = null;
	}
}
