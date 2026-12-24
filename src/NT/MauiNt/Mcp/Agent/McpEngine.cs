// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable
#pragma warning disable CS0618 // ListView is obsolete: it is still automated.

using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using MauiNt.Mcp;
using MauiWindow = Microsoft.Maui.Controls.Window;

namespace MauiNt.Mcp;

/// <summary>
/// A top-level surface an agent addresses (docs/MCP.md, "Windows"): a MAUI window, a modal page on it, or a drawn
/// overlay above its content (an alert, an action sheet, a prompt, a menu, a picker's list).
/// </summary>
internal sealed class McpWindow(NtWindowHost host, object root, string kind)
{
	/// <summary>The platform window it is shown in.</summary>
	public NtWindowHost Host { get; } = host;

	/// <summary>What it shows: a <see cref="MauiWindow"/>, a modal <see cref="Page"/> or an <see cref="MgOverlay"/>.</summary>
	public object Root { get; } = root;

	/// <summary>window, modal (a modal page), dialog (a modal overlay: alert, action sheet, prompt), menu or popup.</summary>
	public string Kind { get; } = kind;

	public bool IsModal => Kind is "dialog" or "modal";

	public string? Title => Root switch
	{
		MauiWindow window => string.IsNullOrEmpty(window.Title) ? (window.Page as Page)?.Title : window.Title,
		Page page => page.Title,
		MgOverlay overlay => overlay.SemanticText ?? overlay.Semantics.Description,
		_ => null,
	};

	/// <summary>Closes it as the user would: a window through the application, a modal page popped, a dialog canceled, a menu dismissed.</summary>
	public void Close()
	{
		switch (Root)
		{
			case MauiWindow window:
				if (window.Parent is Microsoft.Maui.Controls.Application application)
					application.CloseWindow(window);
				else
					Host.Close();
				break;
			case Page page:
				_ = page.Navigation.PopModalAsync();
				break;
			case MgMenu menu:
				menu.Close();
				break;
			case MgOverlay overlay:
				if (!overlay.DismissOnEscape())
					overlay.Root?.HideOverlay(overlay);
				break;
		}
	}
}

/// <summary>
/// A part of a drawn view that is no view of its own (docs/MCP.md, "Elements"): a menu's item, a tab of a tab bar, a
/// row of a picker's list, a toolbar item. It is read from the scene's semantics (what a screen reader reads).
/// </summary>
internal sealed class McpPart(MgView owner, int index)
{
	public MgView Owner { get; } = owner;

	public int Index { get; } = index;

	/// <summary>The part as the scene describes it now (null once it is gone).</summary>
	public MgSemanticNode? Node => Owner.Root is { } root
		? McpEngine.Semantics(root).FirstOrDefault(n => n.Source == Owner && n.VirtualIndex == Index)
		: null;
}

/// <summary>
/// The agent's view of the application (docs/MCP.md): windows, the element tree, selectors, texts, properties and
/// pictures. Elements are MAUI's (<see cref="Element"/>: pages, layouts, views, menu items), the drawn nodes of the
/// overlays (<see cref="MgView"/>) and the parts of drawn views (<see cref="McpPart"/>). On the UI thread.
/// </summary>
internal static class McpEngine
{
	static readonly ConditionalWeakTable<object, string> s_ids = new();
	static readonly Dictionary<string, WeakReference<object>> s_byId = new(StringComparer.Ordinal);
	static readonly ConditionalWeakTable<MgView, Dictionary<int, McpPart>> s_parts = new();
	static readonly ConditionalWeakTable<MgRoot, Tuple<long, IReadOnlyList<MgSemanticNode>>> s_semantics = new();
	static int s_nextId;

	// ---------------------------------------------------------------------------------------------------------
	// Ids
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>The id of an object (#c12), the same for as long as it lives.</summary>
	internal static string IdOf(object target)
	{
		if (target is McpWindow window)
			target = window.Root;
		if (s_ids.TryGetValue(target, out var id))
			return id;
		id = "#c" + Interlocked.Increment(ref s_nextId).ToString(CultureInfo.InvariantCulture);
		s_ids.Add(target, id);
		s_byId[id] = new WeakReference<object>(target);
		if (s_byId.Count > 4096 && s_nextId % 1024 == 0)
		{
			foreach (var dead in s_byId.Where(p => !p.Value.TryGetTarget(out _)).Select(p => p.Key).ToList())
				s_byId.Remove(dead);
		}
		return id;
	}

	internal static object? FromId(string id) => s_byId.TryGetValue(id, out var reference) && reference.TryGetTarget(out var target) ? target : null;

	// ---------------------------------------------------------------------------------------------------------
	// Windows
	// ---------------------------------------------------------------------------------------------------------

	internal static IReadOnlyList<NtWindowHost> Hosts() => McpUi.Application?.WindowHosts.Where(h => !h.IsClosed && h.Root is not null).ToList() ?? [];

	/// <summary>Every shown window, dialog, modal page and menu, the topmost first (the newest window's overlays first).</summary>
	internal static List<McpWindow> ShownWindows()
	{
		var windows = new List<McpWindow>();
		foreach (var host in Hosts().Reverse())
		{
			var root = host.Root!;
			foreach (var overlay in root.Overlays.Reverse().Where(o => o.IsVisible))
				windows.Add(new McpWindow(host, overlay, overlay.IsModal ? "dialog" : overlay is MgMenu ? "menu" : "popup"));
			if (root.VirtualWindow is MauiWindow window)
			{
				foreach (var page in window.Navigation.ModalStack.Reverse())
					windows.Add(new McpWindow(host, page, "modal"));
				windows.Add(new McpWindow(host, window, "window"));
			}
		}
		return windows;
	}

	internal static McpWindow? FirstShownWindow() => ShownWindows().LastOrDefault(w => w.Kind == "window");

	/// <summary>The topmost dialog or modal page, or null.</summary>
	internal static McpWindow? ModalWindow() => ShownWindows().FirstOrDefault(w => w.IsModal);

	/// <summary>The titles of the shown windows, for messages.</summary>
	internal static string Titles()
	{
		var titles = ShownWindows().Select(w => $"{w.Kind} '{w.Title}'").ToList();
		return titles.Count == 0 ? "no window is shown" : "shown: " + string.Join(", ", titles);
	}

	/// <summary>A shown window by its id, name (AutomationId or x:Name), title (exact, then contained) or type.</summary>
	internal static McpWindow? FindWindow(string spec)
	{
		var windows = ShownWindows();
		if (spec.StartsWith('#') && FromId(spec) is { } byId)
			return windows.FirstOrDefault(w => ReferenceEquals(w.Root, byId));
		return windows.FirstOrDefault(w => NameOf(w.Root) == spec)
			?? windows.FirstOrDefault(w => string.Equals(w.Title, spec, StringComparison.Ordinal))
			?? windows.FirstOrDefault(w => string.Equals(w.Title, spec, StringComparison.OrdinalIgnoreCase))
			?? windows.FirstOrDefault(w => w.Root.GetType().Name == spec || w.Kind == spec)
			?? windows.FirstOrDefault(w => w.Title is { Length: > 0 } title && title.Contains(spec, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>The window an element is shown in, or null.</summary>
	internal static McpWindow? WindowOf(object target)
	{
		var view = ViewOf(target);
		if (view?.Root is not { } root)
			return null;
		foreach (var window in ShownWindows().Where(w => w.Host.Root == root))
		{
			switch (window.Root)
			{
				case MgOverlay overlay when overlay == view || overlay.IsAncestorOf(view):
					return window;
				case Page page when target is Element element && (element == page || IsAncestor(page, element)):
					return window;
				case MauiWindow:
					return window;
			}
		}
		return null;
	}

	static bool IsAncestor(Element ancestor, Element element)
	{
		for (var e = element.Parent; e is not null; e = e.Parent)
		{
			if (e == ancestor)
				return true;
		}
		return false;
	}

	/// <summary>Asks the application to end, with an exit code (the last window closes; the loop ends).</summary>
	internal static void Shutdown(int exitCode = 0)
	{
		Environment.ExitCode = exitCode;
		if (McpUi.Application is { } application)
			application.Quit();
	}

	// ---------------------------------------------------------------------------------------------------------
	// The tree
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>The roots of the tree: the windows and the overlays, the topmost last (as they are drawn).</summary>
	internal static List<object> Roots()
	{
		var roots = new List<object>();
		foreach (var host in Hosts())
		{
			if (host.Root!.VirtualWindow is MauiWindow window)
				roots.Add(window);
			roots.AddRange(host.Root.Overlays.Where(o => o.IsVisible));
		}
		return roots;
	}

	/// <summary>
	/// The children of a node: an element's (the logical tree MAUI's visual tree helpers walk; a window's page and modal
	/// pages), or with <paramref name="visual"/> the drawn nodes under it (mapped back to their elements); a drawn
	/// node's drawn children and its parts.
	/// </summary>
	internal static IEnumerable<object> Children(object node, bool visual)
	{
		switch (node)
		{
			case McpPart:
				yield break;
			case MauiWindow window when !visual:
				if (window.TitleBar is Element titleBar && ViewOf(titleBar)?.Root is { ShowsTitleBar: true })
					yield return titleBar;
				if (window.Page is { } page)
					yield return page;
				foreach (var modal in window.Navigation.ModalStack)
					yield return modal;
				yield break;
			case Element element when !visual || ViewOf(element) is null:
				foreach (var child in ((IVisualTreeElement)element).GetVisualChildren().OfType<Element>())
					yield return child;
				if (element is Page { ToolbarItems.Count: > 0 } withItems)
				{
					foreach (var item in withItems.ToolbarItems)
						yield return item;
				}
				if (element is ContentPage { MenuBarItems.Count: > 0 } withMenu)
				{
					foreach (var item in withMenu.MenuBarItems)
						yield return item;
				}
				yield break;
		}

		var view = node as MgView ?? ViewOf(node);
		if (view is null)
			yield break;
		foreach (var child in view.Children)
			yield return child.VirtualView is Element shown ? shown : child; // an overlay's content is found as its elements too
		foreach (var part in PartsOf(view))
			yield return part;
	}

	/// <summary>The parts (virtual semantic nodes) of a drawn view.</summary>
	internal static IEnumerable<McpPart> PartsOf(MgView view)
	{
		if (view.Root is not { } root)
			return [];
		var parts = s_parts.GetOrCreateValue(view);
		return Semantics(root).Where(n => n.Source == view && n.VirtualIndex >= 0).Select(n =>
		{
			if (!parts.TryGetValue(n.VirtualIndex, out var part))
				parts[n.VirtualIndex] = part = new McpPart(view, n.VirtualIndex);
			return part;
		}).ToList();
	}

	/// <summary>What the scene's semantics read now (cached for a moment: a request reads it many times).</summary>
	internal static IReadOnlyList<MgSemanticNode> Semantics(MgRoot root)
	{
		var now = Environment.TickCount64;
		if (s_semantics.TryGetValue(root, out var cached) && now - cached.Item1 < 40)
			return cached.Item2;
		IReadOnlyList<MgSemanticNode> nodes;
		try
		{
			nodes = MgAccessibility.Collect(root, includeScrollContainers: false);
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			nodes = [];
		}
		s_semantics.AddOrUpdate(root, Tuple.Create(now, nodes));
		return nodes;
	}

	internal static IEnumerable<object> DescendantsAndSelf(object root, bool visual = false)
	{
		yield return root;
		foreach (var descendant in Descendants(root, visual))
			yield return descendant;
	}

	internal static IEnumerable<object> Descendants(object root, bool visual = false)
	{
		var stack = new Stack<IEnumerator<object>>();
		stack.Push(Children(root, visual).GetEnumerator());
		var seen = new HashSet<object>(ReferenceEqualityComparer.Instance) { root };
		while (stack.Count > 0)
		{
			var top = stack.Peek();
			if (!top.MoveNext())
			{
				stack.Pop();
				continue;
			}
			var node = top.Current;
			if (!seen.Add(node))
				continue;
			yield return node;
			if (stack.Count < 64)
				stack.Push(Children(node, visual).GetEnumerator());
		}
	}

	// ---------------------------------------------------------------------------------------------------------
	// Selectors
	// ---------------------------------------------------------------------------------------------------------

	internal static object Find(string spec)
		=> FindAll(spec, firstOnly: true).FirstOrDefault() ?? throw new McpToolException(NotFound(spec));

	internal static string NotFound(string spec) => spec.StartsWith("type:", StringComparison.Ordinal)
		? $"no element of type {spec[5..]} ({Titles()})"
		: $"no element '{spec}' (a name, AutomationId, text, type:Class, a path a/b or an id from tree or find; {Titles()})";

	/// <summary>
	/// The elements a selector names: #id; a path a/b/c (each part found inside the previous one); type:ClassName (or a
	/// base class); else a name (x:Name, AutomationId), then a text (exact, then in any case), then a part of a drawn
	/// view (a menu item, a tab) by its text. Shown elements first, the topmost window first.
	/// </summary>
	internal static List<object> FindAll(string spec, bool firstOnly = false)
	{
		spec = spec.Trim();
		if (spec.Length == 0)
			throw new McpToolException("an empty selector");
		if (spec.StartsWith('#') && FromId(spec) is { } byId)
			return [byId];
		if (spec.Contains('/') && !spec.StartsWith("type:", StringComparison.Ordinal))
		{
			IEnumerable<object> scope = ShownWindows().Select(w => w.Root);
			List<object> found = [];
			foreach (var part in spec.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
			{
				found = Match(scope, part, firstOnly: false, includeSelf: true);
				if (found.Count == 0)
					return [];
				scope = found;
			}
			return firstOnly ? found.Take(1).ToList() : found;
		}
		return Match(ShownWindows().Select(w => w.Root), spec, firstOnly, includeSelf: true);
	}

	static List<object> Match(IEnumerable<object> scopes, string spec, bool firstOnly, bool includeSelf)
	{
		var nodes = new List<object>();
		var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
		foreach (var scope in scopes)
		{
			foreach (var node in includeSelf ? DescendantsAndSelf(scope) : Descendants(scope))
			{
				if (seen.Add(node))
					nodes.Add(node);
			}
		}

		List<object> Pick(Func<object, bool> predicate)
		{
			var matches = nodes.Where(predicate).ToList();
			// Shown ones first (a page on the navigation stack under the current one is not shown).
			return matches.OrderBy(m => IsShown(m) ? 0 : 1).ToList();
		}

		List<object> result;
		if (spec.StartsWith("type:", StringComparison.Ordinal))
		{
			var type = spec[5..];
			result = Pick(n => IsOfType(n, type));
		}
		else
		{
			result = Pick(n => NameOf(n) == spec);
			if (result.Count == 0)
				result = Pick(n => !IsTextOnly(n) && TextOf(n) is { } text && string.Equals(text.Trim(), spec, StringComparison.Ordinal));
			if (result.Count == 0)
				result = Pick(n => !IsTextOnly(n) && TextOf(n) is { } text && string.Equals(text.Trim(), spec, StringComparison.OrdinalIgnoreCase));
			if (result.Count == 0)
				result = Pick(n => TextOf(n) is { } text && string.Equals(text.Trim(), spec, StringComparison.OrdinalIgnoreCase));
		}
		return firstOnly ? result.Take(1).ToList() : result;
	}

	/// <summary>A text that is part of another element (a drawn label inside a drawn button): found only when nothing else is.</summary>
	static bool IsTextOnly(object node) => node is MgLabelView { Parent: MgButtonView };

	static bool IsOfType(object node, string type)
	{
		for (var t = node.GetType(); t is not null; t = t.BaseType)
		{
			if (t.Name == type || t.FullName == type)
				return true;
		}
		return node is McpPart part && part.Node?.Role.ToString() == type;
	}

	/// <summary>Whether an element is on screen: attached to a window, every container visible, and of some size.</summary>
	internal static bool IsShown(object target)
	{
		switch (target)
		{
			case McpWindow:
				return true;
			case MauiWindow window:
				return Hosts().Any(h => h.Root!.VirtualWindow == window);
			case McpPart part:
				return part.Node is { } node && !node.IsOffscreen && IsShown(part.Owner);
		}
		if (ViewOf(target) is not { Root: not null } view)
			return false;
		for (var v = view; v is not null; v = v.Parent)
		{
			if (!v.IsVisible)
				return false;
		}
		return view.Width > 0 && view.Height > 0;
	}

	// ---------------------------------------------------------------------------------------------------------
	// Elements
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>The drawn node of an element (its handler's platform view), a drawn node itself, or a part's owner.</summary>
	internal static MgView? ViewOf(object? target) => target switch
	{
		MgView view => view,
		McpPart part => part.Owner,
		McpWindow window => ViewOf(window.Root),
		MauiWindow window => McpUi.Application?.WindowHosts.FirstOrDefault(h => h.Root?.VirtualWindow == window)?.Root,
		Element element => (element as IElement)?.Handler?.PlatformView as MgView,
		_ => null,
	};

	/// <summary>The element a drawn node shows (its MAUI view), else the node.</summary>
	internal static object ElementOf(MgView view)
	{
		for (var v = view; v is not null; v = v.Parent)
		{
			if (v.VirtualView is Element element)
				return element;
		}
		return view;
	}

	/// <summary>The name of an element: x:Name (StyleId), else AutomationId.</summary>
	internal static string? NameOf(object target) => target switch
	{
		Element element => !string.IsNullOrEmpty(element.StyleId) ? element.StyleId : element.AutomationId,
		MgView view => view.AutomationId,
		McpWindow window => NameOf(window.Root),
		_ => null,
	};

	/// <summary>The text an element shows: a label's, a button's, an entry's, a page's title, a part's label.</summary>
	internal static string? TextOf(object? target)
	{
		switch (target)
		{
			case null:
				return null;
			case McpWindow window:
				return window.Title;
			case McpPart part:
				return part.Node?.Label;
			case MauiWindow window:
				return string.IsNullOrEmpty(window.Title) ? (window.Page as Page)?.Title : window.Title;
			case Label label:
				return label.FormattedText is { Spans.Count: > 0 } formatted ? string.Concat(formatted.Spans.Select(s => s.Text)) : label.Text;
			case Button button:
				return button.Text;
			case InputView input:
				return input.Text;
			case Picker picker:
				return picker.SelectedIndex >= 0 && picker.SelectedIndex < picker.Items.Count ? picker.Items[picker.SelectedIndex] : picker.Title;
			case DatePicker date:
				return date.Date?.ToString(string.IsNullOrEmpty(date.Format) ? "d" : date.Format, CultureInfo.CurrentCulture);
			case TimePicker time:
				return time.Time is { } t ? DateTime.Today.Add(t).ToString(string.IsNullOrEmpty(time.Format) ? "t" : time.Format, CultureInfo.CurrentCulture) : null;
			case RadioButton radio:
				return radio.Content as string ?? radio.Content?.ToString();
			case Page page:
				return page.Title;
			case MenuItem item:
				return item.Text;
			case BaseShellItem shellItem:
				return shellItem.Title;
			case Span span:
				return span.Text;
			case MgButtonView button:
				return button.Text;
			case MgLabelView label:
				return label.Text;
			case MgTextBoxView box:
				return box.Text;
			case MgOverlay overlay:
				return overlay.SemanticText ?? overlay.Semantics.Description;
			case MgView view:
				return view.Semantics.Description;
		}

		// Any other element: its Text, Title or a text Content (a modern control, an application's own).
		foreach (var name in new[] { "Text", "Title", "Header", "Content" })
		{
			if (target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public) is { CanRead: true } property
				&& property.GetIndexParameters().Length == 0
				&& (property.PropertyType == typeof(string) || name == "Content"))
			{
				try
				{
					if (property.GetValue(target) is string text)
						return text;
				}
				catch (Exception ex) when (ex is not OutOfMemoryException)
				{
				}
			}
		}
		return null;
	}

	/// <summary>A short description of an object: its id, type, name and text.</summary>
	internal static JsonObject Describe(object target)
	{
		if (target is McpWindow window)
			target = window.Root;
		var node = new JsonObject { ["id"] = IdOf(target), ["type"] = target is McpPart part ? part.Node?.Role.ToString() ?? "Part" : target.GetType().Name };
		var name = NameOf(target);
		if (!string.IsNullOrEmpty(name))
			node["name"] = name;
		if (target is Element element && !string.IsNullOrEmpty(element.AutomationId) && element.AutomationId != name)
			node["automation_id"] = element.AutomationId;
		if (TextOf(target) is { Length: > 0 } text)
			node["text"] = Shorten(text);
		if (target is McpPart owned)
			node["owner"] = IdOf(ElementOf(owned.Owner));
		return node;
	}

	internal static string Shorten(string? text, int length = 200) => text is null ? "" : text.Length > length ? text[..length] + "..." : text;

	/// <summary>The focused element (the element of the focused drawn node), or null.</summary>
	internal static object? Focused()
	{
		foreach (var host in Hosts().Reverse())
		{
			if (host.Root!.FocusedView is { } focused)
				return ElementOf(focused);
		}
		return null;
	}

	// ---------------------------------------------------------------------------------------------------------
	// What an action changed on screen, and dialogs as an agent needs them
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>
	/// What is on screen, to tell what an action changed: the shown windows, dialogs and menus (true), and the pages shown
	/// in them (false): the current page of each navigation page, tabbed page, flyout page and shell.
	/// </summary>
	internal static Dictionary<object, bool> Snapshot()
	{
		var shown = new Dictionary<object, bool>(ReferenceEqualityComparer.Instance);
		foreach (var window in ShownWindows())
		{
			shown[window.Root] = true;
			if (window.Root is MauiWindow { Page: Page page })
			{
				foreach (var current in ShownPages(page))
					shown.TryAdd(current, false);
			}
			else if (window.Root is Page modal)
			{
				foreach (var current in ShownPages(modal))
					shown.TryAdd(current, false);
			}
		}
		return shown;
	}

	/// <summary>The pages a page shows: itself and, down the containers, their current pages.</summary>
	internal static IEnumerable<Page> ShownPages(Page page)
	{
		yield return page;
		IEnumerable<Page> inner = page switch
		{
			NavigationPage navigation when navigation.CurrentPage is { } current => [current],
			TabbedPage tabbed when tabbed.CurrentPage is { } current => [current],
			FlyoutPage flyout => flyout.IsPresented && flyout.Flyout is { } menu ? [menu, flyout.Detail] : flyout.Detail is { } detail ? [detail] : [],
			Shell shell when shell.CurrentPage is { } current => [current],
			_ => [],
		};
		foreach (var child in inner)
		{
			foreach (var shown in ShownPages(child))
				yield return shown;
		}
	}

	/// <summary>What appeared and disappeared between two snapshots: "opened"/"closed" windows and dialogs, "shown"/"hidden" pages.</summary>
	internal static void DescribeChanges(Dictionary<object, bool> before, Dictionary<object, bool> after, JsonObject result)
	{
		var windows = ShownWindows();
		foreach (var (key, items, isWindow) in new (string, IEnumerable<KeyValuePair<object, bool>>, bool)[]
		{
			("opened", after.Where(p => !before.ContainsKey(p.Key)), true),
			("closed", before.Where(p => !after.ContainsKey(p.Key)), true),
			("shown", after.Where(p => !before.ContainsKey(p.Key)), false),
			("hidden", before.Where(p => !after.ContainsKey(p.Key)), false),
		})
		{
			var list = new JsonArray();
			foreach (var item in items.Where(p => p.Value == isWindow).Select(p => p.Key))
			{
				// A modal page that opened is reported once, as a window.
				if (!isWindow && (before.TryGetValue(item, out var wasWindow) && wasWindow || after.TryGetValue(item, out var isNowWindow) && isNowWindow))
					continue;
				list.Add(isWindow && key == "opened" && windows.FirstOrDefault(w => ReferenceEquals(w.Root, item)) is { } opened ? DescribeWindow(opened) : Describe(item));
			}
			if (list.Count > 0)
				result[key] = list;
		}
	}

	/// <summary>
	/// A window as an agent needs it to act on it: its description, kind, title and whether it is modal; for a dialog its
	/// message, its field and its buttons (which one cancels); for a menu its items.
	/// </summary>
	internal static JsonObject DescribeWindow(McpWindow window)
	{
		var node = Describe(window.Root);
		node["kind"] = window.Kind;
		if (window.Title is { Length: > 0 } title)
			node["title"] = title;
		if (window.IsModal)
			node["modal"] = true;
		switch (window.Root)
		{
			case MgDialog dialog:
			{
				var labels = dialog.Children.OfType<MgLabelView>().Select(l => l.Text).Where(t => t.Length > 0).ToList();
				if (labels.Count > 1 || (labels.Count == 1 && labels[0] != window.Title))
					node["message"] = labels.Count > 1 ? labels[1] : labels[0];
				if (dialog.Children.OfType<MgTextBoxView>().FirstOrDefault() is { } field)
					node["field"] = Describe(field);
				var buttons = new JsonArray();
				foreach (var button in dialog.Children.OfType<MgButtonView>())
					buttons.Add(Describe(button));
				if (buttons.Count > 0)
					node["buttons"] = buttons;
				break;
			}
			case MgOverlay overlay:
			{
				var items = new JsonArray();
				foreach (var part in Descendants(overlay).OfType<McpPart>().Take(40))
				{
					var item = Describe(part);
					if (part.Node is { Enabled: false })
						item["enabled"] = false;
					items.Add(item);
				}
				if (items.Count > 0)
					node["items"] = items;
				break;
			}
			case Page page:
			{
				var buttons = Descendants(page).OfType<Button>().Where(b => IsShown(b)).Take(12).Select(b => (JsonNode)Describe(b)).ToArray();
				if (buttons.Length > 0)
					node["buttons"] = new JsonArray(buttons);
				break;
			}
		}
		return node;
	}

	// ---------------------------------------------------------------------------------------------------------
	// Geometry: device-independent units
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>The bounds of an element in its window (device-independent units), and the window's host; null when not shown.</summary>
	internal static Rect? ClientBounds(object target, out NtWindowHost? host)
	{
		host = null;
		var view = ViewOf(target);
		if (view?.Root is not { } root || root.Host is not NtWindowHost owner)
			return null;
		host = owner;
		if (target is McpPart part)
			return part.Node?.Bounds;
		if (view == root)
			return new Rect(0, 0, root.Width, root.Height);
		return view.BoundsInRoot();
	}

	/// <summary>The bounds of an element on the screen (device-independent units), or null.</summary>
	internal static Rect? ScreenBounds(object target)
	{
		if (ClientBounds(target, out var host) is not { } client || host is null)
			return null;
		var frame = host.WindowFrame;
		return new Rect(frame.X + client.X, frame.Y + client.Y, client.Width, client.Height);
	}

	internal static JsonObject? Bounds(Rect? rect) => rect is { } r && r.Width >= 0 && r.Height >= 0
		? new JsonObject { ["x"] = Round(r.X), ["y"] = Round(r.Y), ["width"] = Round(r.Width), ["height"] = Round(r.Height) }
		: null;

	internal static JsonObject PixelBounds(global::MauiNt.Platform.PixelRect r)
		=> new() { ["x"] = r.X, ["y"] = r.Y, ["width"] = r.Width, ["height"] = r.Height };

	internal static JsonNode Round(double value)
		=> Math.Abs(value - Math.Round(value)) < 0.005 ? JsonValue.Create((long)Math.Round(value)) : JsonValue.Create(Math.Round(value, 2));

	// ---------------------------------------------------------------------------------------------------------
	// Properties
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>Splits a path at '.', keeping "(Grid.Row)" whole.</summary>
	internal static List<string> PathParts(string path)
	{
		var parts = new List<string>();
		int depth = 0, start = 0;
		for (var i = 0; i < path.Length; i++)
		{
			if (path[i] == '(')
				depth++;
			else if (path[i] == ')')
				depth--;
			else if (path[i] == '.' && depth == 0)
			{
				parts.Add(path[start..i]);
				start = i + 1;
			}
		}
		parts.Add(path[start..]);
		return [.. parts.Select(p => p.Trim()).Where(p => p.Length > 0)];
	}

	/// <summary>"Children.0.Text", "SelectedItem.Name", "(Grid.Row)": properties, and numbers that index a list.</summary>
	internal static object? GetProperty(object target, string path)
	{
		object? value = target is McpWindow window ? window.Root : target;
		foreach (var part in PathParts(path))
		{
			if (value is null)
				return null;
			value = Step(value, part);
		}
		return value;
	}

	static IList? ListOf(object value) => value switch
	{
		IList list => list,
		Layout layout => layout.Children.ToList(),
		ItemsView items => items.ItemsSource as IList ?? (items.ItemsSource as IEnumerable)?.Cast<object?>().ToList(),
		ListView list => list.ItemsSource as IList ?? list.ItemsSource?.Cast<object?>().ToList(),
		Picker picker => picker.ItemsSource ?? picker.Items.ToList(),
		IEnumerable enumerable and not string => enumerable.Cast<object?>().ToList(),
		_ => null,
	};

	static object? Step(object value, string part)
	{
		if (int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && ListOf(value) is { } list)
			return index < list.Count ? list[index] : throw new McpToolException($"index {index} is out of range ({list.Count} items)");

		if (part.StartsWith('(') && part.EndsWith(')'))
		{
			var attached = AttachedProperty(part[1..^1]);
			return value is BindableObject owner ? owner.GetValue(attached) : throw new McpToolException($"{value.GetType().Name} has no bindable properties");
		}

		if (value is McpPart mcpPart)
		{
			var node = mcpPart.Node ?? throw new McpToolException("the part is no longer shown");
			return part.ToLowerInvariant() switch
			{
				"text" or "label" => node.Label,
				"value" => node.Value,
				"checked" or "ischecked" => node.Checked,
				"selected" or "isselected" => node.Selected,
				"enabled" or "isenabled" => node.Enabled,
				"expanded" or "isexpanded" => node.Expanded,
				"role" => node.Role.ToString(),
				"bounds" => node.Bounds,
				"index" => mcpPart.Index,
				_ => throw new McpToolException($"a part has Text, Value, Checked, Selected, Enabled, Expanded, Role, Bounds and Index, not '{part}'"),
			};
		}

		if (FindProperty(value.GetType(), part) is { } property)
		{
			try
			{
				return property.GetValue(value);
			}
			catch (TargetInvocationException ex) when (ex.InnerException is { } inner)
			{
				throw new McpToolException($"{value.GetType().Name}.{part}: {inner.GetType().Name}: {inner.Message}");
			}
		}

		if (value is BindableObject bindable && BindablePropertyOf(bindable.GetType(), part) is { } bp)
			return bindable.GetValue(bp);

		throw new McpToolException($"{value.GetType().Name} has no property '{part}'");
	}

	internal static PropertyInfo? FindProperty(Type type, string name)
	{
		// The most derived property of that name (a "new" property hides the base one), any case.
		for (var current = type; current is not null; current = current.BaseType)
		{
			var properties = current.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
			var property = properties.FirstOrDefault(p => p.GetIndexParameters().Length == 0 && p.Name == name)
				?? properties.FirstOrDefault(p => p.GetIndexParameters().Length == 0 && p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
			if (property is not null)
				return property;
		}
		return null;
	}

	/// <summary>A bindable property declared by <paramref name="type"/> (or a base) by name, any case.</summary>
	internal static BindableProperty? BindablePropertyOf(Type type, string name)
	{
		for (var current = type; current is not null; current = current.BaseType)
		{
			var field = current.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
				.FirstOrDefault(f => f.FieldType == typeof(BindableProperty) && f.Name.Equals(name + "Property", StringComparison.OrdinalIgnoreCase));
			if (field?.GetValue(null) is BindableProperty bp)
				return bp;
		}
		return null;
	}

	static readonly Dictionary<string, Type?> s_ownerTypes = new(StringComparer.Ordinal);

	/// <summary>"Grid.Row", "SemanticProperties.Description", "local:Docking.Side": an attached bindable property.</summary>
	static BindableProperty AttachedProperty(string name)
	{
		var dot = name.LastIndexOf('.');
		if (dot <= 0)
			throw new McpToolException($"'({name})' is not an attached property: (Owner.Property), such as (Grid.Row)");
		var ownerName = name[..dot];
		var colon = ownerName.IndexOf(':');
		if (colon >= 0)
			ownerName = ownerName[(colon + 1)..];
		var propertyName = name[(dot + 1)..];
		if (!s_ownerTypes.TryGetValue(ownerName, out var owner))
		{
			owner = AppDomain.CurrentDomain.GetAssemblies()
				.SelectMany(a =>
				{
					try
					{
						return a.GetExportedTypes();
					}
					catch (Exception ex) when (ex is NotSupportedException or ReflectionTypeLoadException or FileNotFoundException)
					{
						return Type.EmptyTypes;
					}
				})
				.FirstOrDefault(t => (t.Name == ownerName || t.FullName == ownerName) && t.GetField(propertyName + "Property", BindingFlags.Public | BindingFlags.Static) is not null);
			s_ownerTypes[ownerName] = owner;
		}
		return owner?.GetField(propertyName + "Property", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as BindableProperty
			?? throw new McpToolException($"no attached property {ownerName}.{propertyName}");
	}

	/// <summary>Sets a property by path; a structure on the way (Margin.Left) is written back to its owner.</summary>
	internal static void SetProperty(object target, string path, JsonNode? value)
	{
		var parts = PathParts(path);
		if (parts.Count == 0)
			throw new McpToolException("no property was named");
		SetPath(target is McpWindow window ? window.Root : target, parts, 0, value);
	}

	static object SetPath(object owner, List<string> parts, int index, JsonNode? value)
	{
		var part = parts[index];
		var last = index == parts.Count - 1;
		if (int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var position) && owner is IList list)
		{
			if (position >= list.Count)
				throw new McpToolException($"index {position} is out of range ({list.Count} items)");
			if (last)
			{
				var itemType = list.GetType().GetProperty("Item", [typeof(int)])?.PropertyType ?? typeof(object);
				list[position] = ConvertTo(value, itemType);
			}
			else if (list[position] is { } item)
			{
				var updated = SetPath(item, parts, index + 1, value);
				if (item.GetType().IsValueType)
					list[position] = updated;
			}
			return owner;
		}

		if (part.StartsWith('(') && part.EndsWith(')'))
		{
			var attached = AttachedProperty(part[1..^1]);
			if (owner is not BindableObject element)
				throw new McpToolException($"{owner.GetType().Name} has no bindable properties");
			if (!last)
				throw new McpToolException("an attached property is the last part of a path");
			SetBindableProperty(element, attached, value);
			return owner;
		}

		var property = FindProperty(owner.GetType(), part);
		if (property is null && owner is BindableObject bindable && BindablePropertyOf(bindable.GetType(), part) is { } bp)
		{
			if (!last)
				throw new McpToolException($"{part} is a bindable property without a CLR property: it is the last part of a path");
			SetBindableProperty(bindable, bp, value);
			return owner;
		}

		if (property is null)
			throw new McpToolException($"{owner.GetType().Name} has no property '{part}'");

		try
		{
			if (last)
			{
				if (!property.CanWrite || property.SetMethod?.IsPublic != true)
					throw new McpToolException($"{owner.GetType().Name}.{property.Name} cannot be set");
				property.SetValue(owner, ConvertTo(value, property.PropertyType));
				return owner;
			}

			var child = property.GetValue(owner) ?? throw new McpToolException($"{owner.GetType().Name}.{property.Name} is null");
			var changed = SetPath(child, parts, index + 1, value);
			if (child.GetType().IsValueType)
			{
				if (!property.CanWrite)
					throw new McpToolException($"{owner.GetType().Name}.{property.Name} cannot be set");
				property.SetValue(owner, changed);
			}
			return owner;
		}
		catch (TargetInvocationException ex) when (ex.InnerException is { } inner)
		{
			throw new McpToolException($"{owner.GetType().Name}.{property.Name}: {inner.GetType().Name}: {inner.Message}");
		}
	}

	static void SetBindableProperty(BindableObject owner, BindableProperty property, JsonNode? value)
	{
		if (property.IsReadOnly)
			throw new McpToolException($"{property.DeclaringType.Name}.{property.PropertyName} is read-only");
		owner.SetValue(property, ConvertTo(value, property.ReturnType));
	}

	/// <summary>
	/// Converts a JSON value to <paramref name="type"/>: text through the type's TypeConverter with the invariant culture
	/// ("Red", "10,20", "Bold"), numbers and booleans directly, an object to a structure by its properties.
	/// </summary>
	internal static object? ConvertTo(JsonNode? value, Type type)
	{
		var target = Nullable.GetUnderlyingType(type) ?? type;
		if (value is null)
			return type.IsValueType && Nullable.GetUnderlyingType(type) is null ? throw new McpToolException($"{type.Name} cannot be null") : null;

		try
		{
			switch (value)
			{
				case JsonValue scalar when scalar.GetValueKind() == JsonValueKind.String:
					return ConvertText(scalar.GetValue<string>(), target);
				case JsonValue scalar when scalar.GetValueKind() is JsonValueKind.True or JsonValueKind.False:
				{
					var flag = scalar.GetValueKind() == JsonValueKind.True;
					return target == typeof(string) ? flag.ToString(CultureInfo.InvariantCulture)
						: target == typeof(object) ? flag
						: Convert.ChangeType(flag, target, CultureInfo.InvariantCulture);
				}
				case JsonValue scalar when scalar.GetValueKind() == JsonValueKind.Number:
				{
					var number = McpWire.Number(scalar);
					if (target.IsEnum)
						return Enum.ToObject(target, (long)number);
					if (target == typeof(object))
						return number == Math.Floor(number) && Math.Abs(number) < int.MaxValue ? (object)(int)number : number;
					if (target == typeof(TimeSpan))
						return TimeSpan.FromSeconds(number);
					return target == typeof(string)
						? scalar.ToJsonString()
						: target == typeof(Thickness) ? new Thickness(number)
						: Convert.ChangeType(number, target, CultureInfo.InvariantCulture);
				}
				case JsonObject structure when !target.IsPrimitive && target != typeof(string):
				{
					var instance = Activator.CreateInstance(target) ?? throw new McpToolException($"{target.Name} cannot be created");
					foreach (var (key, member) in structure)
					{
						var property = FindProperty(target, key) ?? throw new McpToolException($"{target.Name} has no property '{key}'");
						property.SetValue(instance, ConvertTo(member, property.PropertyType));
					}
					return instance;
				}
				case JsonArray array when target.IsArray:
				{
					var element = target.GetElementType()!;
					var result = Array.CreateInstance(element, array.Count);
					for (var i = 0; i < array.Count; i++)
						result.SetValue(ConvertTo(array[i], element), i);
					return result;
				}
				default:
					return ConvertText(value.ToJsonString(), target);
			}
		}
		catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException or ArgumentException or NotSupportedException or MissingMethodException or InvalidOperationException)
		{
			throw new McpToolException($"'{Shorten(value.ToJsonString(), 80)}' is not a {target.Name}: {ex.Message}");
		}
	}

	static object? ConvertText(string text, Type type)
	{
		if (type == typeof(string) || type == typeof(object))
			return text;
		if (type.IsEnum)
			return Enum.Parse(type, text.Replace('|', ','), ignoreCase: true);
		if (type == typeof(bool))
			return text.Trim().ToLowerInvariant() is "true" or "1" or "yes";
		if (type == typeof(Color))
			return Color.Parse(text);
		if (type == typeof(DateTime))
			return DateTime.Parse(text, CultureInfo.InvariantCulture);
		if (type == typeof(TimeSpan))
			return TimeSpan.Parse(text, CultureInfo.InvariantCulture);
		var converter = TypeDescriptor.GetConverter(type);
		if (converter.CanConvertFrom(typeof(string)))
			return converter.ConvertFromInvariantString(text);
		return Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
	}

	/// <summary>A value as text, as scripts compare it: Convert.ToString with the invariant culture (a color: #RRGGBBAA).</summary>
	internal static string Text(object? value) => value switch
	{
		null => "",
		string text => text,
		bool flag => flag ? "True" : "False",
		Color color => color.ToArgbHex(includeAlpha: true),
		IFormattable formattable when value is not Enum => formattable.ToString(null, CultureInfo.InvariantCulture),
		_ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
	};

	/// <summary>
	/// A value as JSON: null, booleans, numbers and strings as they are, an enum by name, a list by its count (and its
	/// first items), an element by its description, anything else as its text.
	/// </summary>
	internal static JsonNode? ToJson(object? value, int depth = 0)
	{
		switch (value)
		{
			case null:
				return null;
			case string text:
				return Shorten(text, 4000);
			case bool flag:
				return flag;
			case Enum:
				return value.ToString();
			case byte or sbyte or short or ushort or int or uint or long or ulong:
				return JsonValue.Create(Convert.ToInt64(value, CultureInfo.InvariantCulture));
			case float or double or decimal:
			{
				var number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
				return double.IsFinite(number) ? JsonValue.Create(number) : number.ToString(CultureInfo.InvariantCulture);
			}
			case SolidColorBrush brush:
				return brush.Color?.ToArgbHex(includeAlpha: true);
			case Element or MgView or McpPart:
				return Describe(value);
			case McpWindow window:
				return Describe(window.Root);
			case Point point:
				return new JsonObject { ["x"] = Round(point.X), ["y"] = Round(point.Y) };
			case Size size:
				return new JsonObject { ["width"] = Round(size.Width), ["height"] = Round(size.Height) };
			case Rect rect:
				return Bounds(rect);
			case Thickness thickness:
				return new JsonObject { ["left"] = Round(thickness.Left), ["top"] = Round(thickness.Top), ["right"] = Round(thickness.Right), ["bottom"] = Round(thickness.Bottom) };
			case Color color:
				return color.ToArgbHex(includeAlpha: true);
			case DateTime date:
				return date.ToString("o", CultureInfo.InvariantCulture);
			case TimeSpan span:
				return span.ToString("c", CultureInfo.InvariantCulture);
			case IList list when depth == 0:
			{
				var items = new JsonArray();
				for (var i = 0; i < Math.Min(list.Count, 20); i++)
					items.Add(ToJson(list[i], depth + 1));
				return new JsonObject { ["count"] = list.Count, ["items"] = items };
			}
		}

		try
		{
			var converter = TypeDescriptor.GetConverter(value.GetType());
			if (converter.CanConvertTo(typeof(string)) && converter.GetType() != typeof(TypeConverter))
				return converter.ConvertToInvariantString(value);
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
		}
		return Text(value);
	}

	/// <summary>The public properties of an object, with their values (getters that fail are reported, not thrown).</summary>
	internal static JsonArray ListProperties(object target)
	{
		if (target is McpWindow window)
			target = window.Root;
		var properties = new JsonArray();
		if (target is McpPart part)
		{
			foreach (var name in new[] { "Text", "Value", "Checked", "Selected", "Enabled", "Expanded", "Role", "Bounds", "Index" })
				properties.Add(new JsonObject { ["name"] = name, ["value"] = ToJson(GetProperty(part, name)), ["writable"] = false });
			return properties;
		}
		foreach (var property in target.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public)
			.Where(p => p.GetIndexParameters().Length == 0 && p.GetMethod?.IsPublic == true)
			.GroupBy(p => p.Name).Select(g => g.First())
			.OrderBy(p => p.Name, StringComparer.Ordinal))
		{
			var entry = new JsonObject
			{
				["name"] = property.Name,
				["type"] = property.PropertyType.Name,
				["writable"] = property.CanWrite && property.SetMethod?.IsPublic == true,
			};
			if (target is BindableObject bindable && BindablePropertyOf(bindable.GetType(), property.Name) is { } bp)
			{
				entry["bindable"] = true;
				if (bindable.IsSet(bp))
					entry["set"] = true;
			}
			if (property.GetCustomAttribute<ObsoleteAttribute>() is not null)
				entry["obsolete"] = true;
			try
			{
				entry["value"] = ToJson(property.GetValue(target));
			}
			catch (Exception ex) when (ex is not OutOfMemoryException)
			{
				entry["error"] = (ex is TargetInvocationException { InnerException: { } inner } ? inner : ex).GetType().Name;
			}
			properties.Add(entry);
		}
		return properties;
	}

	// ---------------------------------------------------------------------------------------------------------
	// Menus
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>
	/// Runs a menu path, "File > Export > PDF": the menu bar of the shown page (MenuBarItems), its toolbar items, or the
	/// items of an open drawn menu. The last item is activated as a click would (its Clicked and Command).
	/// </summary>
	internal static void Menu(string path)
	{
		var parts = path.Split(['>', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (parts.Length == 0)
			throw new McpToolException("an empty menu path");

		// An open drawn menu (a context menu, a menu bar's drop-down): its items by text.
		if (ShownWindows().FirstOrDefault(w => w.Kind == "menu") is { Root: MgMenu menu } && parts.Length == 1
			&& PartsOf(menu).FirstOrDefault(p => string.Equals(p.Node?.Label, parts[0], StringComparison.OrdinalIgnoreCase)) is { } open)
		{
			McpInput.Click(McpInput.At(open));
			return;
		}

		var pages = ShownWindows().Where(w => w.Kind is "window" or "modal").SelectMany(w => w.Root switch
		{
			MauiWindow { Page: Page page } => ShownPages(page),
			Page page => ShownPages(page),
			_ => [],
		}).Reverse().ToList();

		IEnumerable<Element> level = pages.OfType<ContentPage>().SelectMany(p => p.MenuBarItems).Cast<Element>()
			.Concat(pages.SelectMany(p => p.ToolbarItems));
		Element? item = null;
		foreach (var part in parts)
		{
			item = level.FirstOrDefault(e => string.Equals(TextOf(e)?.Replace("_", "", StringComparison.Ordinal), part.Replace("_", "", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase))
				?? throw new McpToolException($"no menu item '{part}' in {path} (items: {string.Join(", ", level.Select(TextOf))})");
			level = item switch
			{
				MenuBarItem bar => bar.Cast<Element>(),
				MenuFlyoutSubItem sub => sub.Cast<Element>(),
				_ => [],
			};
		}

		switch (item)
		{
			case MenuItem { IsEnabled: false }:
				throw new McpToolException($"the menu item '{parts[^1]}' is disabled");
			case MenuItem menuItem:
				((IMenuItemController)menuItem).Activate();
				break;
			default:
				throw new McpToolException($"'{parts[^1]}' is a menu, not an item: name one of its items");
		}
	}

	// ---------------------------------------------------------------------------------------------------------
	// Pictures
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>A picture: straight BGRA pixels, top-down.</summary>
	internal sealed record Picture(byte[] Pixels, int Width, int Height);

	/// <summary>Draws a window now and returns its frame as a picture.</summary>
	internal static Picture? Frame(NtWindowHost host)
	{
		((global::MauiNt.Platform.Windowing.IPlatformWindowClient)host).RenderNow();
		if (host.LastFrame is not { } bitmap)
			return null;
		var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
		try
		{
			var pixels = new byte[bitmap.Width * bitmap.Height * 4];
			for (var y = 0; y < bitmap.Height; y++)
				System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * bitmap.Width * 4, bitmap.Width * 4);
			// Premultiplied to straight alpha.
			for (var i = 0; i < pixels.Length; i += 4)
			{
				var a = pixels[i + 3];
				if (a is 0 or 255)
					continue;
				pixels[i] = (byte)Math.Min(255, pixels[i] * 255 / a);
				pixels[i + 1] = (byte)Math.Min(255, pixels[i + 1] * 255 / a);
				pixels[i + 2] = (byte)Math.Min(255, pixels[i + 2] * 255 / a);
			}
			return new Picture(pixels, bitmap.Width, bitmap.Height);
		}
		finally
		{
			bitmap.UnlockBits(data);
		}
	}

	/// <summary>Every shown window in one picture, placed as on the screen (device pixels of the first window's scale).</summary>
	internal static Picture CaptureWindows(out int count)
	{
		var frames = new List<(Picture Picture, int X, int Y)>();
		foreach (var host in Hosts())
		{
			if (Frame(host) is not { } picture)
				continue;
			var frame = host.WindowFrame;
			frames.Add((picture, (int)Math.Round(frame.X * host.Scale), (int)Math.Round(frame.Y * host.Scale)));
		}
		count = frames.Count;
		if (frames.Count == 0)
			throw new McpToolException("no window is shown");
		if (frames.Count == 1)
			return frames[0].Picture;
		var left = frames.Min(f => f.X);
		var top = frames.Min(f => f.Y);
		var width = frames.Max(f => f.X - left + f.Picture.Width);
		var height = frames.Max(f => f.Y - top + f.Picture.Height);
		var pixels = new byte[width * height * 4];
		foreach (var (picture, x, y) in frames)
		{
			for (var row = 0; row < picture.Height; row++)
				Buffer.BlockCopy(picture.Pixels, row * picture.Width * 4, pixels, ((y - top + row) * width + (x - left)) * 4, picture.Width * 4);
		}
		return new Picture(pixels, width, height);
	}

	/// <summary>A window or an element, cropped from its window's frame.</summary>
	internal static Picture CaptureTarget(object target)
	{
		if (target is McpWindow window)
			target = window.Root;
		if (ClientBounds(target, out var host) is not { } bounds || host is null)
			throw new McpToolException($"{target.GetType().Name} is not shown");
		var frame = Frame(host) ?? throw new McpToolException("the window has not drawn yet");
		if (target is MauiWindow)
			return frame;
		var scale = host.Scale;
		var x = Math.Clamp((int)Math.Floor(bounds.X * scale), 0, frame.Width);
		var y = Math.Clamp((int)Math.Floor(bounds.Y * scale), 0, frame.Height);
		var right = Math.Clamp((int)Math.Ceiling(bounds.Right * scale), x, frame.Width);
		var bottom = Math.Clamp((int)Math.Ceiling(bounds.Bottom * scale), y, frame.Height);
		if (right - x <= 0 || bottom - y <= 0)
			throw new McpToolException($"{target.GetType().Name} has no visible area");
		var pixels = new byte[(right - x) * (bottom - y) * 4];
		for (var row = y; row < bottom; row++)
			Buffer.BlockCopy(frame.Pixels, (row * frame.Width + x) * 4, pixels, (row - y) * (right - x) * 4, (right - x) * 4);
		return new Picture(pixels, right - x, bottom - y);
	}

	/// <summary>The screen read back from the display, where the platform can (X11); null elsewhere.</summary>
	internal static Picture? CaptureScreen() => null;

	/// <summary>A picture scaled down (box filter) to at most <paramref name="maxSize"/> pixels wide or high.</summary>
	internal static Picture Fit(Picture picture, int maxSize)
	{
		if (maxSize <= 0 || (picture.Width <= maxSize && picture.Height <= maxSize))
			return picture;
		var ratio = (double)maxSize / Math.Max(picture.Width, picture.Height);
		var width = Math.Max(1, (int)Math.Round(picture.Width * ratio));
		var height = Math.Max(1, (int)Math.Round(picture.Height * ratio));
		var pixels = new byte[width * height * 4];
		for (var y = 0; y < height; y++)
		{
			var sy0 = (int)(y / ratio);
			var sy1 = Math.Max(sy0 + 1, Math.Min(picture.Height, (int)((y + 1) / ratio)));
			for (var x = 0; x < width; x++)
			{
				var sx0 = (int)(x / ratio);
				var sx1 = Math.Max(sx0 + 1, Math.Min(picture.Width, (int)((x + 1) / ratio)));
				int b = 0, g = 0, r = 0, a = 0, n = 0;
				for (var sy = sy0; sy < sy1; sy++)
				{
					for (var sx = sx0; sx < sx1; sx++)
					{
						var i = (sy * picture.Width + sx) * 4;
						b += picture.Pixels[i];
						g += picture.Pixels[i + 1];
						r += picture.Pixels[i + 2];
						a += picture.Pixels[i + 3];
						n++;
					}
				}
				var o = (y * width + x) * 4;
				pixels[o] = (byte)(b / n);
				pixels[o + 1] = (byte)(g / n);
				pixels[o + 2] = (byte)(r / n);
				pixels[o + 3] = (byte)(a / n);
			}
		}
		return new Picture(pixels, width, height);
	}

	/// <summary>A picture as a PNG file's bytes.</summary>
	internal static byte[] Png(Picture picture)
	{
		using var bitmap = new System.Drawing.Bitmap(picture.Width, picture.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
		var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, picture.Width, picture.Height), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
		try
		{
			for (var y = 0; y < picture.Height; y++)
				System.Runtime.InteropServices.Marshal.Copy(picture.Pixels, y * picture.Width * 4, data.Scan0 + y * data.Stride, picture.Width * 4);
		}
		finally
		{
			bitmap.UnlockBits(data);
		}
		using var stream = new MemoryStream();
		bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
		return stream.ToArray();
	}
}
