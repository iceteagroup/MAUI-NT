// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Text;
using MauiNt.Platform.DBus;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.AtSpi;

/// <summary>AT-SPI2 events: the differences between two snapshots, and announcements (UI thread).</summary>
internal sealed partial class AtSpiBridge
{
	const string ObjectEvents = "org.a11y.atspi.Event.Object";
	const string WindowEvents = "org.a11y.atspi.Event.Window";

	/// <summary>The states whose changes are events. Focus is last, after the changes it may depend on.</summary>
	static readonly AtSpiState[] s_eventStates =
	[
		AtSpiState.Active, AtSpiState.Busy, AtSpiState.Checked, AtSpiState.Pressed, AtSpiState.Selected, AtSpiState.Expanded,
		AtSpiState.Collapsed, AtSpiState.Enabled, AtSpiState.Sensitive, AtSpiState.Showing, AtSpiState.Editable,
		AtSpiState.ReadOnly, AtSpiState.Required, AtSpiState.InvalidEntry,
	];

	static readonly Dictionary<string, object> s_noProperties = [];

	static Variant NoData => new("i", 0);

	/// <summary>Sends an event (signature <c>siiva{sv}</c>).</summary>
	void Emit(string path, string iface, string member, string detail, int detail1, int detail2, Variant data)
	{
		if (_bus is { IsConnected: true } bus)
			bus.TrySend(DBusMessage.Signal(path, iface, member, "siiva{sv}", detail, detail1, detail2, data, s_noProperties));
	}

	void EmitObject(string path, string member, string detail, int detail1 = 0, int detail2 = 0, Variant? data = null)
		=> Emit(path, ObjectEvents, member, detail, detail1, detail2, data ?? NoData);

	void EmitWindow(string id, string member) => Emit(PathOf(id), WindowEvents, member, "", 0, 0, NoData);

	protected override void Announce(string id, string text, MgLiveSetting politeness)
		=> EmitObject(PathOf(id), "Announcement", "", politeness == MgLiveSetting.Assertive ? 2 : 1, 0, new Variant("s", text));

	protected override void Report(AccessibilitySnapshot before, AccessibilitySnapshot after)
	{
		EmitChildren(RootPath, before.Windows, after.Windows);
		foreach (var id in before.Windows.Except(after.Windows))
			EmitWindow(id, "Destroy");
		foreach (var id in after.Windows.Except(before.Windows))
			EmitWindow(id, "Create");
		// The window that lost the activation, before the one that got it.
		foreach (var id in after.Windows.Where(id => before.Get(id) is { IsActive: true } && !after.Nodes[id].IsActive))
			EmitWindow(id, "Deactivate");
		foreach (var id in after.Windows.Where(id => after.Nodes[id].IsActive && before.Get(id) is not { IsActive: true }))
			EmitWindow(id, "Activate");

		foreach (var node in after.Nodes.Values)
		{
			if (before.Get(node.Id) is { } old)
				EmitChanges(before, old, after, node);
		}

		if (after.Focused != before.Focused)
		{
			if (before.Focused is { } unfocused && after.Get(unfocused) is not null)
				EmitObject(PathOf(unfocused), "StateChanged", "focused", 0);
			if (after.Focused is { } focused)
				EmitObject(PathOf(focused), "StateChanged", "focused", 1);
		}
	}

	void EmitChildren(string path, List<string> before, List<string> after)
	{
		if (before.SequenceEqual(after))
			return;
		for (var i = before.Count - 1; i >= 0; i--)
		{
			if (!after.Contains(before[i]))
				EmitObject(path, "ChildrenChanged", "remove", i, 0, new Variant("(so)", Ref(before[i])));
		}
		for (var i = 0; i < after.Count; i++)
		{
			if (!before.Contains(after[i]))
				EmitObject(path, "ChildrenChanged", "add", i, 0, new Variant("(so)", Ref(after[i])));
		}
	}

	void EmitChanges(AccessibilitySnapshot before, AccessibleNode old, AccessibilitySnapshot after, AccessibleNode node)
	{
		var path = PathOf(node.Id);
		EmitChildren(path, old.Children, node.Children);
		if (old.Name != node.Name)
			EmitObject(path, "PropertyChange", "accessible-name", data: new Variant("s", node.Name));
		if (old.Description != node.Description)
			EmitObject(path, "PropertyChange", "accessible-description", data: new Variant("s", node.Description));
		if (node.Item?.Range is { } range && old.Item?.Range is { } oldRange && range.Current != oldRange.Current)
			EmitObject(path, "PropertyChange", "accessible-value", data: new Variant("d", range.Current));

		if (node.Text is { } text && old.Text is { } oldText)
		{
			if (text != oldText)
				EmitTextChange(path, oldText, text, whole: node.Item is { Role: MgSemanticRole.ComboBox, TextSelection: null });
			if (CaretOf(node) is >= 0 and var caret && caret != CaretOf(old))
				EmitObject(path, "TextCaretMoved", "", caret);
			// A caret that only moves is no selection change.
			if (node.Item?.TextSelection is { } selection && old.Item?.TextSelection is { } oldSelection && selection != oldSelection
				&& (selection.Length > 0 || oldSelection.Length > 0))
				EmitObject(path, "TextSelectionChanged", "");
		}

		var states = AtSpiMapping.StatesOf(node, after);
		var changed = states ^ AtSpiMapping.StatesOf(old, before);
		foreach (var state in s_eventStates)
		{
			var bit = 1UL << (int)state;
			if ((changed & bit) != 0)
				EmitObject(path, "StateChanged", AtSpiMapping.StateName(state), (states & bit) != 0 ? 1 : 0);
		}

		if (node.HasSelection && !SelectedChildren(after, node).Select(n => n.Id).SequenceEqual(SelectedChildren(before, old).Select(n => n.Id)))
			EmitObject(path, "SelectionChanged", "");
	}

	/// <summary>
	/// A text change as a deletion and an insertion between the common prefix and suffix, in characters, or of the
	/// <paramref name="whole"/> text: a picker's other item, which Orca is to read whole. That one is inserted before the
	/// old item is deleted, as Orca would say "Selection deleted" first the other way around.
	/// </summary>
	void EmitTextChange(string path, string before, string after, bool whole)
	{
		var old = before.EnumerateRunes().ToArray();
		var now = after.EnumerateRunes().ToArray();
		if (whole)
		{
			Send("insert", now, 0, 0);
			Send("delete", old, now.Length, 0);
			return;
		}

		var shorter = Math.Min(old.Length, now.Length);
		var prefix = 0;
		while (prefix < shorter && old[prefix] == now[prefix])
			prefix++;
		var suffix = 0;
		while (suffix < shorter - prefix && old[^(suffix + 1)] == now[^(suffix + 1)])
			suffix++;
		Send("delete", old, prefix, prefix, suffix);
		Send("insert", now, prefix, prefix, suffix);

		void Send(string kind, Rune[] text, int position, int start, int end = 0)
		{
			var count = text.Length - start - end;
			if (count > 0)
				EmitObject(path, "TextChanged", kind, position, count, new Variant("s", string.Concat(text.Skip(start).Take(count))));
		}
	}
}
