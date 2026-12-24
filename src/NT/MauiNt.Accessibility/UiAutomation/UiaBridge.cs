// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.Concurrent;
using System.Runtime.Versioning;
using MauiNt.Platform;
using MauiNt.Platform.Windowing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.UiAutomation;

/// <summary>
/// The UI Automation bridge (Windows, docs/ACCESSIBILITY.md): answers <c>WM_GETOBJECT</c> of the application's windows with
/// providers of the drawn scene's accessibility tree, where Narrator, NVDA, JAWS and UI test tools read it.
/// </summary>
/// <remarks>
/// UI Automation calls the providers on its own threads. Events are raised on a thread of the bridge's: raising one can
/// call back into the providers and wait for the client, which must not hold up the UI thread.
/// </remarks>
[SupportedOSPlatform("windows")]
internal sealed class UiaBridge(MgMauiApplication application, IDispatcher dispatcher) : AccessibilityBridge(application, dispatcher)
{
	/// <summary>Events waiting for a client that doesn't answer; more are dropped.</summary>
	const int MaxPendingEvents = 2000;

	/// <summary>The properties whose changes are events. The text of a field is, too (<see cref="UiaEvent.TextChanged"/>).</summary>
	static readonly int[] s_eventProperties =
	[
		UiaProperty.Name, UiaProperty.HelpText, UiaProperty.IsEnabled, UiaProperty.IsOffscreen, UiaProperty.IsDataValidForForm,
		UiaProperty.IsRequiredForForm, UiaProperty.ValueValue, UiaProperty.ValueIsReadOnly, UiaProperty.RangeValueValue,
		UiaProperty.ToggleState, UiaProperty.ExpandCollapseState, UiaProperty.SelectionItemIsSelected,
	];

	readonly ConcurrentDictionary<string, UiaNode> _providers = [];
	readonly BlockingCollection<Action> _events = new(MaxPendingEvents);
	volatile bool _asked;

	public void Start() => PlatformAccessibility.Win32GetObject = GetObject;

	/// <summary>
	/// A client has asked for a window. Nobody reads the tree before; after it, changes are followed, and sent while
	/// <see cref="UiaNative.UiaClientsAreListening"/>.
	/// </summary>
	protected override bool EventsWanted => _asked && !IsDisposed;

	// ── Providers ───────────────────────────────────────────────────────────

	/// <summary>Answers WM_GETOBJECT (UI thread).</summary>
	nint GetObject(IPlatformWindowClient client, nint hwnd, nint wParam, nint lParam)
	{
		if (IsDisposed)
			return 0;
		if (!_asked)
		{
			_asked = true;
			new Thread(RaiseEvents) { IsBackground = true, Name = "MAUI NT accessibility events" }.Start();
			Trace("a client asked for window " + hwnd);
			OnListenersChanged();
		}

		var snapshot = Current();
		if (OpenWindows.FirstOrDefault(w => ReferenceEquals(w.Root.Host, client)) is not { } window || snapshot.Get(window.Id) is null)
			return 0;
		return UiaNative.UiaReturnRawElementProvider(hwnd, wParam, lParam, _providers.GetOrAdd(window.Id, id => new UiaWindow(this, id, hwnd)));
	}

	/// <summary>The node's provider: the same object as long as the node is in the tree.</summary>
	public UiaNode ProviderOf(AccessibleNode node) => _providers.GetOrAdd(node.Id, id => new UiaNode(this, id));

	protected override void OnWindowClosed(AccessibleWindow window)
	{
		if (!_providers.TryRemove(window.Id, out var provider) || provider is not UiaWindow { Hwnd: var hwnd })
			return;
		Raise("window closed", () =>
		{
			// UI Automation lets go of what it holds for the window, and of the provider.
			_ = UiaNative.UiaReturnRawElementProvider(hwnd, 0, 0, null);
			// The handle is usually gone by now; then the provider can't be disconnected (E_INVALIDARG), and needn't be.
			const int invalidArgument = unchecked((int)0x80070057);
			return UiaNative.UiaDisconnectProvider(provider) is var result && result == invalidArgument ? 0 : result;
		});
	}

	// ── Events ──────────────────────────────────────────────────────────────

	void RaiseEvents()
	{
		foreach (var raise in _events.GetConsumingEnumerable())
			raise();
	}

	void Raise(string what, Func<int> raise)
	{
		if (IsDisposed)
			return;
		_events.TryAdd(() =>
		{
			try
			{
				if (raise() is < 0 and var result)
					Trace($"{what}: 0x{result:X8}");
			}
			catch (Exception ex)
			{
				// An accessibility client must not take the application down.
				Trace($"{what}: {ex.Message}");
			}
		});
	}

	void RaiseEvent(AccessibleNode node, int eventId)
	{
		var provider = ProviderOf(node);
		Raise($"event {eventId} of {node.Id}", () => UiaNative.UiaRaiseAutomationEvent(provider, eventId));
	}

	/// <summary>An event of a node that is no longer in the tree.</summary>
	void RaiseClosed(AccessibilitySnapshot before, AccessibleNode node, int eventId)
	{
		var provider = ProviderOf(node);
		Raise($"event {eventId} of {node.Id}", () =>
		{
			provider.Closing = Tuple.Create(before, node);
			try
			{
				return UiaNative.UiaRaiseAutomationEvent(provider, eventId);
			}
			finally
			{
				provider.Closing = null;
			}
		});
	}

	unsafe void RaiseChildrenChanged(AccessibleNode node)
	{
		var provider = ProviderOf(node);
		Raise("children of " + node.Id, () => UiaNative.UiaRaiseStructureChangedEvent(provider, UiaNative.ChildrenInvalidated, null, 0));
	}

	void RaisePropertyChanged(AccessibleNode node, int property, object? before, object? after)
	{
		var provider = ProviderOf(node);
		Raise($"property {property} of {node.Id}", () =>
		{
			using var old = UiaNative.VariantOf(before);
			using var now = UiaNative.VariantOf(after);
			return UiaNative.UiaRaiseAutomationPropertyChangedEvent(provider, property, old, now);
		});
	}

	protected override void Announce(string id, string text, MgLiveSetting politeness)
	{
		if (Current().Get(id) is not { } node)
			return;
		// NotificationKind_Other; NotificationProcessing_ImportantMostRecent, or _All after what is being said.
		const int other = 4;
		var processing = politeness == MgLiveSetting.Assertive ? 1 : 2;
		var provider = ProviderOf(node);
		Raise("announcement", () => UiaNative.UiaRaiseNotificationEvent(provider, other, processing, text, "MauiNt.Announce"));
	}

	protected override void ReportLiveRegion(AccessibleNode node, string text, MgLiveSetting politeness) => RaiseEvent(node, UiaEvent.LiveRegionChanged);

	protected override void Report(AccessibilitySnapshot before, AccessibilitySnapshot after)
	{
		var removed = before.Nodes.Values.Where(node => after.Get(node.Id) is null).ToList();
		var listening = UiaNative.UiaClientsAreListening();
		if (listening)
		{
			foreach (var menu in removed.Where(n => n.Item?.Role == MgSemanticRole.Menu))
				RaiseClosed(before, menu, UiaEvent.MenuClosed);
			foreach (var dialog in removed.Where(UiaMapping.IsDialog))
				RaiseClosed(before, dialog, UiaEvent.WindowClosed);
			foreach (var node in after.Nodes.Values)
			{
				if (before.Get(node.Id) is { } old)
					ReportChanges(before, old, after, node);
				else if (before.Get(node.Window.Id) is not null)
					ReportNew(node);
			}
			if (after.Focused != before.Focused && after.Get(after.Focused) is { } focused)
				RaiseEvent(focused, UiaEvent.FocusChanged);
		}

		foreach (var node in removed.Where(n => !n.IsWindow))
			_providers.TryRemove(node.Id, out _);
	}

	void ReportNew(AccessibleNode node)
	{
		if (UiaMapping.IsDialog(node))
			RaiseEvent(node, UiaEvent.WindowOpened);
		else if (node.Item?.Role == MgSemanticRole.Menu)
			RaiseEvent(node, UiaEvent.MenuOpened);
	}

	void ReportChanges(AccessibilitySnapshot before, AccessibleNode old, AccessibilitySnapshot after, AccessibleNode node)
	{
		if (!old.Children.SequenceEqual(node.Children))
			RaiseChildrenChanged(node);

		foreach (var property in s_eventProperties)
		{
			var previous = UiaMapping.PropertyOf(before, old, property);
			var current = UiaMapping.PropertyOf(after, node, property);
			if (!Equals(previous, current))
				RaisePropertyChanged(node, property, previous, current);
		}

		if (UiaMapping.IsSelected(node) is { } selected && selected != UiaMapping.IsSelected(old))
			ReportSelection(after, node, selected);

		if (node.Item is { Role: MgSemanticRole.TextField } field && old.Item is { } oldField)
		{
			if (node.Text != old.Text)
				RaiseEvent(node, UiaEvent.TextChanged);
			if (field.TextSelection != oldField.TextSelection)
				RaiseEvent(node, UiaEvent.TextSelectionChanged);
		}
	}

	void ReportSelection(AccessibilitySnapshot snapshot, AccessibleNode node, bool selected)
	{
		if (snapshot.Get(node.ParentId) is { IsMultipleSelection: true } container)
		{
			var alone = selected && SelectedChildren(snapshot, container).Count == 1;
			RaiseEvent(node, alone ? UiaEvent.ElementSelected : selected ? UiaEvent.ElementAddedToSelection : UiaEvent.ElementRemovedFromSelection);
		}
		else if (selected)
			RaiseEvent(node, UiaEvent.ElementSelected);
	}

	static void Trace(string message) => Trace("UI Automation", message);

	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		PlatformAccessibility.Win32GetObject = null;
		_events.CompleteAdding();
		_providers.Clear();
	}
}
