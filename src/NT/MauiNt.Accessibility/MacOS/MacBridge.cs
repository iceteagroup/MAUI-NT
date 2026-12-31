// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.Versioning;
using MauiNt.Accessibility.MacOS.Native;
using MauiNt.Platform;
using MauiNt.Platform.Windowing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.MacOS;

/// <summary>
/// The NSAccessibility bridge (macOS, docs/ACCESSIBILITY.md): the content views of the application's windows have the
/// items of the drawn scene's accessibility tree as their accessibility children, where VoiceOver, Voice Control and UI
/// tests read them.
/// </summary>
/// <remarks>
/// AppKit asks on the main thread, which is the UI thread. A view's questions take a new snapshot when the scene
/// changed; the elements answer from the latest one, and their frames follow the window by themselves.
/// </remarks>
[SupportedOSPlatform("macos")]
internal sealed partial class MacBridge(MgMauiApplication application, IDispatcher dispatcher) : AccessibilityBridge(application, dispatcher), IMacAccessibility
{
	/// <summary>The elements that AppKit may hold: they answer for a node as long as it is in the tree.</summary>
	static readonly Dictionary<nint, (MacBridge Bridge, string Id)> s_nodes = [];

	readonly Dictionary<string, nint> _elements = [];
	readonly Dictionary<AccessibleWindow, nint> _views = [];
	bool _asked;

	public void Start()
	{
		if (ObjC.EnsureLoaded() is null)
			PlatformAccessibility.MacOS = this;
	}

	/// <summary>AppKit asks for the content of windows only for a client. From then on, changes are followed and posted.</summary>
	protected override bool EventsWanted => _asked && !IsDisposed;

	// ── Content views ───────────────────────────────────────────────────────

	/// <summary>The window of a content view, and a current snapshot with it.</summary>
	(AccessibilitySnapshot Snapshot, AccessibleNode Window)? Read(IPlatformWindowClient client, nint view)
	{
		if (IsDisposed)
			return null;
		if (!_asked)
		{
			_asked = true;
			Trace("a client asked for a window");
			OnListenersChanged();
		}
		var snapshot = Current();
		if (WindowOf(client) is not { } window || snapshot.Get(window.Id) is not { } node)
			return null;
		_views[window] = view;
		return (snapshot, node);
	}

	nint IMacAccessibility.GetChildren(IPlatformWindowClient client, nint view)
		=> Read(client, view) is var (snapshot, window) ? Elements(ChildElements(snapshot, window)) : Elements([]);

	nint IMacAccessibility.HitTest(IPlatformWindowClient client, nint view, double x, double y)
		=> Read(client, view) is var (snapshot, window) ? ElementAt(snapshot, window, new NSPoint(x, y)) : view;

	nint IMacAccessibility.GetFocusedElement(IPlatformWindowClient client, nint view)
		=> Read(client, view) is var (snapshot, window) && snapshot.Get(snapshot.Focused) is { } focused && focused.Window == window.Window
			? ElementOrAncestor(snapshot, focused) : view;

	// ── Elements ────────────────────────────────────────────────────────────

	/// <summary>The node's element: the same object as long as the node is in the tree.</summary>
	nint ElementOf(AccessibleNode node)
	{
		if (!_elements.TryGetValue(node.Id, out var element))
		{
			element = ObjC.Send(ObjC.Send(ElementClass, "alloc"), "init");
			_elements[node.Id] = element;
			s_nodes[element] = (this, node.Id);
		}
		return element;
	}

	nint ViewOf(AccessibleNode node) => _views.GetValueOrDefault(node.Window);

	/// <summary>The element of the node, or of the nearest ancestor that is one: at the top, the content view.</summary>
	nint ElementOrAncestor(AccessibilitySnapshot snapshot, AccessibleNode node)
	{
		for (var n = node; n is not null; n = snapshot.Get(n.ParentId))
		{
			if (MacMapping.IsElement(n))
				return ElementOf(n);
		}
		return ViewOf(node);
	}

	/// <summary>The children, with what a layout without a name holds in its place.</summary>
	static IEnumerable<AccessibleNode> ChildElements(AccessibilitySnapshot snapshot, AccessibleNode node)
		=> node.Children.Select(id => snapshot.Nodes[id]).SelectMany(child => MacMapping.IsElement(child) ? [child] : ChildElements(snapshot, child));

	nint Elements(IEnumerable<AccessibleNode> nodes) => ObjC.NSArray(nodes.Select(ElementOf).ToArray());

	nint ElementAt(AccessibilitySnapshot snapshot, AccessibleNode window, NSPoint screen)
	{
		var point = FromScreen(window, screen);
		var scale = window.Window.Root.Host.Scale;
		var hit = HitTest(snapshot, window, new Point(window.Bounds.X + point.X * scale, window.Bounds.Y + point.Y * scale));
		return ElementOrAncestor(snapshot, hit ?? window);
	}

	void Release(string id)
	{
		if (!_elements.Remove(id, out var element))
			return;
		s_nodes.Remove(element);
		Post(element, "AXUIElementDestroyed");
		// (it may be answering right now)
		ObjC.Autorelease(element);
	}

	// ── Coordinates ─────────────────────────────────────────────────────────

	/// <summary>A rectangle in window units (points from the top left of the content) on the screen, in Cocoa's points from the bottom left.</summary>
	NSRect FrameOf(AccessibleNode node, Rect bounds)
	{
		var view = ViewOf(node);
		if (view == 0)
			return default;
		var height = ObjC.SendRect(view, "bounds").Height;
		var inWindow = ObjC.SendRect(view, "convertRect:toView:", new NSRect(bounds.X, height - bounds.Y - bounds.Height, bounds.Width, bounds.Height), 0);
		return ObjC.Send(view, "window") is var window and not 0 ? ObjC.SendRect(window, "convertRectToScreen:", inWindow) : default;
	}

	/// <summary>A point of the screen in window units.</summary>
	Point FromScreen(AccessibleNode node, NSPoint screen)
	{
		var view = ViewOf(node);
		if (view == 0 || ObjC.Send(view, "window") is not (var window and not 0))
			return new Point(-1, -1);
		var inWindow = ObjC.SendRect(window, "convertRectFromScreen:", new NSRect(screen.X, screen.Y, 0, 0));
		var inView = ObjC.SendPoint(view, "convertPoint:fromView:", inWindow.Origin, 0);
		return new Point(inView.X, ObjC.SendRect(view, "bounds").Height - inView.Y);
	}

	// ── Notifications ───────────────────────────────────────────────────────

	static unsafe void Post(nint element, string notification)
	{
		if (element == 0)
			return;
		var pool = ObjC.PoolPush();
		ObjC.NSAccessibilityPostNotification(element, ObjC.NSString(notification));
		ObjC.PoolPop(pool);
	}

	void Post(AccessibilitySnapshot snapshot, AccessibleNode node, string notification)
	{
		if (ViewOf(node) != 0)
			Post(ElementOrAncestor(snapshot, node), notification);
	}

	protected override unsafe void Announce(string id, string text, MgLiveSetting politeness)
	{
		var pool = ObjC.PoolPush();
		// NSAccessibilityPriorityHigh and Medium.
		var keys = ObjC.NSArray([ObjC.NSString("AXAnnouncementKey"), ObjC.NSString("AXPriorityKey")]);
		var values = ObjC.NSArray([ObjC.NSString(text), ObjC.NSNumber(politeness == MgLiveSetting.Assertive ? 90L : 50L)]);
		var info = ObjC.Send(ObjC.Class("NSDictionary"), "dictionaryWithObjects:forKeys:", values, keys);
		ObjC.NSAccessibilityPostNotificationWithUserInfo(ObjC.Send(ObjC.Class("NSApplication"), "sharedApplication"), ObjC.NSString("AXAnnouncementRequested"), info);
		ObjC.PoolPop(pool);
	}

	protected override void OnWindowClosed(AccessibleWindow window) => _views.Remove(window);

	protected override void Report(AccessibilitySnapshot before, AccessibilitySnapshot after)
	{
		foreach (var menu in before.Nodes.Values.Where(n => n.Item?.Role == MgSemanticRole.Menu && after.Get(n.Id) is null && _elements.ContainsKey(n.Id)))
			Post(_elements[menu.Id], "AXMenuClosed");
		foreach (var id in _elements.Keys.Where(id => after.Get(id) is null).ToList())
			Release(id);

		foreach (var window in after.Windows.Select(id => after.Nodes[id]))
		{
			if (before.Get(window.Id) is null || ViewOf(window) == 0)
				continue;
			var nodes = after.Nodes.Values.Where(n => n.Window == window.Window).ToList();
			// One "layout changed" tells VoiceOver to read the window's elements again.
			if (nodes.Any(n => before.Get(n.Id) is not { } old || !old.Children.SequenceEqual(n.Children)))
				Post(ViewOf(window), "AXLayoutChanged");
			foreach (var node in nodes.Where(n => !n.IsWindow))
			{
				if (before.Get(node.Id) is { } old)
					ReportChanges(before, old, after, node);
				else if (node.Item!.Role == MgSemanticRole.Menu)
					Post(after, node, "AXMenuOpened");
			}
		}

		if (after.Focused != before.Focused && after.Get(after.Focused) is { } focused)
			Post(after, focused, "AXFocusedUIElementChanged");
	}

	void ReportChanges(AccessibilitySnapshot before, AccessibleNode old, AccessibilitySnapshot after, AccessibleNode node)
	{
		if (!MacMapping.IsElement(node) || !MacMapping.IsElement(old))
			return;
		var (item, oldItem) = (node.Item!, old.Item!);
		if (!Equals(MacMapping.ValueOf(node), MacMapping.ValueOf(old)) || MacMapping.ValueDescriptionOf(node) != MacMapping.ValueDescriptionOf(old))
			Post(after, node, "AXValueChanged");
		if (item.Label != oldItem.Label && !MacMapping.IsStaticText(node))
			Post(after, node, "AXTitleChanged");
		if (item.Expanded != oldItem.Expanded)
			Post(after, node, "AXExpandedChanged");
		if (item.TextSelection != oldItem.TextSelection)
			Post(after, node, "AXSelectedTextChanged");
		if (node.HasSelection && !SelectedChildren(before, old).Select(n => n.Id).SequenceEqual(SelectedChildren(after, node).Select(n => n.Id)))
			Post(after, node, "AXSelectedChildrenChanged");
	}

	static void Trace(string message) => Trace("NSAccessibility", message);

	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		if (PlatformAccessibility.MacOS == this)
			PlatformAccessibility.MacOS = null;
		foreach (var id in _elements.Keys.ToList())
			Release(id);
		_views.Clear();
	}
}
