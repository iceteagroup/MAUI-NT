// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform;
using MauiNt.Platform.Windowing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.Browser;

/// <summary>
/// The bridge of the browser backend (docs/ACCESSIBILITY.md, "Browser"): the drawn scenes' nodes as elements with ARIA roles
/// over the canvases of the page (maui-nt.js, "Accessibility"), where screen readers, the browser's own accessibility tree
/// and test tools find them. It sends the elements that changed (<see cref="AriaDocument"/>), then the focus; what an
/// assistive technology does with an element comes back as an event of the page.
/// </summary>
internal sealed class AriaBridge : AccessibilityBridge
{
	sealed class PageWindow
	{
		public AriaDocument Document { get; } = new();

		public bool Blocked { get; set; }
	}

	readonly IPageAccessibility _page;
	readonly Dictionary<int, PageWindow> _pageWindows = [];
	readonly AriaIds _ids = new();
	AccessibilitySnapshot _shown = AccessibilitySnapshot.Empty;
	(int Window, int Node) _focus;

	public AriaBridge(MgMauiApplication application, IDispatcher dispatcher, IPageAccessibility page) : base(application, dispatcher)
	{
		_page = page;
		page.EnabledChanged += OnEnabledChanged;
		page.Performed += OnPerformed;
	}

	protected override bool EventsWanted => _page.IsEnabled && !IsDisposed;

	void OnEnabledChanged()
	{
		_pageWindows.Clear();
		_focus = default;
		OnListenersChanged();
	}

	void OnPerformed(int window, int element, bool activated)
	{
		if (_shown.Get(_ids.NameOf(element)) is not { Item: { Enabled: true } item } node)
			return;
		// The page has moved its focus already: it is told where the focus is whatever the action does.
		_focus = default;
		// As a press of the mouse does, and at once: the keys that follow are for this node.
		if (item.Capabilities.HasFlag(MgSemanticCapabilities.Focus))
			Perform(node, MgSemanticAction.Focus);
		if (activated && item.Role != MgSemanticRole.TextField)
			Do(node, MgSemanticAction.Activate);
		ScheduleRebuild();
	}

	protected override void Report(AccessibilitySnapshot before, AccessibilitySnapshot after)
	{
		_shown = after;
		(int Window, int Node) focus = default;
		foreach (var node in after.Windows.Select(id => after.Nodes[id]))
		{
			if (node.Window.Root.Host is not IPlatformWindowClient client || !_page.TryGetWindow(client, out var id, out var css, out var blocked))
				continue;
			if (!_pageWindows.TryGetValue(id, out var window))
				_pageWindows[id] = window = new PageWindow();
			if (window.Document.Update(AriaMapping.Build(after, node, css, _ids)) is { } changes)
				_page.Update(id, changes);
			if (window.Blocked != blocked)
			{
				window.Blocked = blocked;
				_page.SetBlocked(id, blocked);
			}
			if (node.IsActive)
				focus = (id, FocusedElement(after, window.Document));
		}
		if (focus.Window == 0 || focus == _focus)
			return;
		_focus = focus;
		_page.SetFocus(focus.Window, focus.Node);
	}

	/// <summary>The element of the focused node, or of the nearest node around it that has one.</summary>
	int FocusedElement(AccessibilitySnapshot snapshot, AriaDocument document)
	{
		for (var node = snapshot.Get(snapshot.Focused); node is { IsWindow: false }; node = snapshot.Get(node.ParentId))
		{
			if (document.Contains(_ids.IdOf(node.Id)))
				return _ids.IdOf(node.Id);
		}
		return 0;
	}

	protected override void OnWindowClosed(AccessibleWindow window)
	{
		// The page removes the elements of a window with the window.
		foreach (var id in _pageWindows.Keys.Where(id => !OpenWindows.Any(w => w.Root.Host is IPlatformWindowClient client
			&& _page.TryGetWindow(client, out var open, out _, out _) && open == id)).ToList())
			_pageWindows.Remove(id);
	}

	protected override void Announce(string id, string text, MgLiveSetting politeness) => _page.Announce(text, politeness == MgLiveSetting.Assertive);

	protected override void Dispose(bool disposing)
	{
		_page.EnabledChanged -= OnEnabledChanged;
		_page.Performed -= OnPerformed;
		base.Dispose(disposing);
	}
}

/// <summary>The page's elements have numbers, the snapshots' nodes have names: each name gets a number that stays its own.</summary>
internal sealed class AriaIds
{
	readonly Dictionary<string, int> _ids = [];
	readonly List<string> _names = [""];

	public int IdOf(string name)
	{
		if (!_ids.TryGetValue(name, out var id))
		{
			_ids[name] = id = _names.Count;
			_names.Add(name);
		}
		return id;
	}

	public string? NameOf(int id) => id > 0 && id < _names.Count ? _names[id] : null;
}
