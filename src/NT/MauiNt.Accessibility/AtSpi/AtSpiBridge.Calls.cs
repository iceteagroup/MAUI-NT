// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using System.Text;
using MauiNt.Platform.DBus;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.AtSpi;

/// <summary>The bridge's D-Bus objects: the application, the nodes and the cache (D-Bus thread).</summary>
internal sealed partial class AtSpiBridge
{
	const string AccessibleInterface = "org.a11y.atspi.Accessible";
	const string ComponentInterface = "org.a11y.atspi.Component";
	const string ActionInterface = "org.a11y.atspi.Action";
	const string TextInterface = "org.a11y.atspi.Text";
	const string EditableTextInterface = "org.a11y.atspi.EditableText";
	const string ValueInterface = "org.a11y.atspi.Value";
	const string SelectionInterface = "org.a11y.atspi.Selection";
	const string TableInterface = "org.a11y.atspi.Table";
	const string TableCellInterface = "org.a11y.atspi.TableCell";
	const string ApplicationInterface = "org.a11y.atspi.Application";
	const string PropertiesInterface = "org.freedesktop.DBus.Properties";
	const string ToolkitName = "MAUI NT";

	// AtspiCoordType (0 is the screen).
	const uint CoordWindow = 1;
	const uint CoordParent = 2;

	static string PathOf(string id) => NodePrefix + id;

	/// <summary>A reference to a node; null is the application, the windows' parent.</summary>
	object?[] Ref(string? id) => id is null ? RootRef : [_bus!.UniqueName, new ObjectPath(PathOf(id))];

	object?[] RootRef => [_bus!.UniqueName, new ObjectPath(RootPath)];

	static object?[] NullRef => ["", new ObjectPath(NullPath)];

	static DBusException UnknownMethod(DBusMessage call)
		=> new("org.freedesktop.DBus.Error.UnknownMethod", $"Unknown method {call.Interface}.{call.Member}({call.Signature}) on {call.Path}.");

	static DBusException UnknownProperty(DBusMessage call)
		=> new("org.freedesktop.DBus.Error.UnknownProperty", $"Unknown property {call.Values[0]}.{call.Values[1]}.");

	static T Arg<T>(DBusMessage call, int index) => (T)call.Values[index]!;

	static string Invariant(int value) => value.ToString(CultureInfo.InvariantCulture);

	static int Round(double value) => (int)Math.Round(value);

	DBusMessage? HandleCall(DBusMessage call)
	{
		var path = call.Path ?? "";
		if (call.Interface == "org.freedesktop.DBus.Peer")
			return call.Member == "Ping" ? DBusMessage.Return(call) : throw UnknownMethod(call);
		if (call.Interface == "org.freedesktop.DBus.Introspectable")
			return DBusMessage.Return(call, "s", Introspect(path));
		if (path == CachePath)
			return call.Member == "GetItems" ? DBusMessage.Return(call, "a((so)(so)(so)iiassusau)", CacheItems()) : throw UnknownMethod(call);

		var snapshot = Current();
		if (path == RootPath)
			return HandleApplication(call, snapshot);
		if (!path.StartsWith(NodePrefix, StringComparison.Ordinal) || snapshot.Get(path[NodePrefix.Length..]) is not { } node)
		{
			// A node that is gone: defunct, as GTK's.
			if (call.Interface == AccessibleInterface && call.Member == "GetState")
				return DBusMessage.Return(call, "au", StateWords(1UL << (int)AtSpiState.Defunct));
			throw new DBusException("org.freedesktop.DBus.Error.UnknownObject", $"There is no object {path}.");
		}

		return call.Interface switch
		{
			PropertiesInterface => HandleProperties(call, snapshot, node),
			AccessibleInterface => HandleAccessible(call, snapshot, node),
			ComponentInterface => HandleComponent(call, snapshot, node),
			ActionInterface => HandleAction(call, node),
			TextInterface when node.Text is { } text => HandleText(call, snapshot, node, text),
			EditableTextInterface when node.CanSetText => HandleEditableText(call, node),
			SelectionInterface when node.HasSelection => HandleSelection(call, snapshot, node),
			TableInterface when node.Table is { } table => HandleTable(call, snapshot, node, table.Columns),
			TableCellInterface when node.Cell is { } cell => HandleTableCell(call, cell),
			_ => throw UnknownMethod(call),
		};
	}

	// ── The application ─────────────────────────────────────────────────────

	DBusMessage HandleApplication(DBusMessage call, AccessibilitySnapshot snapshot)
	{
		switch (call.Interface, call.Member)
		{
			case (PropertiesInterface, "Get"):
				return DBusMessage.Return(call, "v", ApplicationProperty(Arg<string>(call, 0), Arg<string>(call, 1), snapshot) ?? throw UnknownProperty(call));
			case (PropertiesInterface, "GetAll"):
				return DBusMessage.Return(call, "a{sv}", AllProperties(Arg<string>(call, 0), (iface, name) => ApplicationProperty(iface, name, snapshot)));
			case (PropertiesInterface, "Set") when Arg<string>(call, 1) == "Id" && Arg<Variant>(call, 2).Value is int id:
				// The registry numbers its applications.
				_applicationId = id;
				return DBusMessage.Return(call);
			case (ApplicationInterface, "GetLocale"):
				return DBusMessage.Return(call, "s", Locale(null));
			case (ApplicationInterface, "GetApplicationBusAddress"):
				return DBusMessage.Return(call, "s", "");
			case (AccessibleInterface, "GetChildAtIndex"):
				return DBusMessage.Return(call, "(so)", snapshot.Windows.ElementAtOrDefault(Arg<int>(call, 0)) is { } window ? Ref(window) : NullRef);
			case (AccessibleInterface, "GetChildren"):
				return DBusMessage.Return(call, "a(so)", snapshot.Windows.Select(Ref).ToList());
			case (AccessibleInterface, "GetIndexInParent"):
				return DBusMessage.Return(call, "i", -1);
			case (AccessibleInterface, "GetRelationSet"):
				return DBusMessage.Return(call, "a(ua(so))", Array.Empty<object>());
			case (AccessibleInterface, "GetRole"):
				return DBusMessage.Return(call, "u", (uint)AtSpiRole.Application);
			case (AccessibleInterface, "GetRoleName" or "GetLocalizedRoleName"):
				return DBusMessage.Return(call, "s", AtSpiMapping.RoleName(AtSpiRole.Application));
			case (AccessibleInterface, "GetState"):
				return DBusMessage.Return(call, "au", StateWords(0));
			case (AccessibleInterface, "GetAttributes"):
				return DBusMessage.Return(call, "a{ss}", new Dictionary<string, string> { ["toolkit"] = ToolkitName });
			case (AccessibleInterface, "GetApplication"):
				return DBusMessage.Return(call, "(so)", RootRef);
			case (AccessibleInterface, "GetInterfaces"):
				return DBusMessage.Return(call, "as", new[] { AccessibleInterface, ApplicationInterface });
			default:
				throw UnknownMethod(call);
		}
	}

	object? ApplicationProperty(string iface, string name, AccessibilitySnapshot snapshot) => (iface, name) switch
	{
		(AccessibleInterface, "Name") => _applicationName,
		(AccessibleInterface, "Description" or "AccessibleId" or "HelpText") => "",
		(AccessibleInterface, "Parent") => new Variant("(so)", _desktop),
		(AccessibleInterface, "ChildCount") => snapshot.Windows.Count,
		(AccessibleInterface, "Locale") => Locale(null),
		(ApplicationInterface, "ToolkitName") => ToolkitName,
		(ApplicationInterface, "Version") => typeof(AtSpiBridge).Assembly.GetName().Version?.ToString() ?? "",
		(ApplicationInterface, "AtspiVersion") => "2.1",
		(ApplicationInterface, "Id") => _applicationId,
		_ => null,
	};

	static string Locale(string? language)
	{
		var name = language ?? CultureInfo.CurrentUICulture.Name;
		return name.Length == 0 ? "C" : name.Replace('-', '_') + ".UTF-8";
	}

	static Dictionary<string, object> AllProperties(string iface, Func<string, string, object?> get)
	{
		string[] names = iface switch
		{
			AccessibleInterface => ["Name", "Description", "Parent", "ChildCount", "Locale", "AccessibleId", "HelpText"],
			ApplicationInterface => ["ToolkitName", "Version", "AtspiVersion", "Id"],
			ActionInterface => ["NActions"],
			TextInterface => ["CharacterCount", "CaretOffset"],
			ValueInterface => ["MinimumValue", "MaximumValue", "MinimumIncrement", "CurrentValue", "Text"],
			SelectionInterface => ["NSelectedChildren"],
			TableInterface => ["NRows", "NColumns", "Caption", "Summary", "NSelectedRows", "NSelectedColumns"],
			TableCellInterface => ["ColumnSpan", "Position", "RowSpan", "Table"],
			_ => [],
		};
		var result = new Dictionary<string, object>();
		foreach (var name in names)
		{
			if (get(iface, name) is { } value)
				result[name] = value;
		}
		return result;
	}

	// ── Properties of nodes ─────────────────────────────────────────────────

	DBusMessage HandleProperties(DBusMessage call, AccessibilitySnapshot snapshot, AccessibleNode node)
	{
		var iface = Arg<string>(call, 0);
		switch (call.Member)
		{
			case "Get":
				return DBusMessage.Return(call, "v", NodeProperty(iface, Arg<string>(call, 1), snapshot, node) ?? throw UnknownProperty(call));
			case "GetAll":
				return DBusMessage.Return(call, "a{sv}", AllProperties(iface, (i, name) => NodeProperty(i, name, snapshot, node)));
			case "Set" when iface == ValueInterface && Arg<string>(call, 1) == "CurrentValue" && node.Item is { Range: { } range } item:
				var value = Convert.ToDouble(Arg<Variant>(call, 2).Value, CultureInfo.InvariantCulture);
				if (!double.IsNaN(value))
					Post(node, () => MgSemanticActions.SetValue(item, Math.Clamp(value, range.Minimum, Math.Max(range.Minimum, range.Maximum))));
				return DBusMessage.Return(call);
			case "Set":
				throw new DBusException("org.freedesktop.DBus.Error.PropertyReadOnly", "Read-only property.");
			default:
				throw UnknownMethod(call);
		}
	}

	object? NodeProperty(string iface, string name, AccessibilitySnapshot snapshot, AccessibleNode node) => (iface, name) switch
	{
		(AccessibleInterface, "Name") => node.Name,
		(AccessibleInterface, "Description" or "HelpText") => node.Description,
		(AccessibleInterface, "Parent") => new Variant("(so)", Ref(node.ParentId)),
		(AccessibleInterface, "ChildCount") => node.Children.Count,
		(AccessibleInterface, "Locale") => Locale(node.Item?.Language),
		(AccessibleInterface, "AccessibleId") => node.Item?.AutomationId ?? "",
		(ActionInterface, "NActions") => ActionsOf(node).Count,
		(TextInterface, "CharacterCount") when node.Text is { } text => AtSpiText.ToOffset(text, text.Length),
		(TextInterface, "CaretOffset") when node.Text is not null => CaretOf(node),
		(ValueInterface, _) when node.Item is { Range: { } range } item => name switch
		{
			"MinimumValue" => range.Minimum,
			"MaximumValue" => range.Maximum,
			"MinimumIncrement" => range.Step,
			"CurrentValue" => range.Current,
			"Text" => item.Value ?? range.Current.ToString(CultureInfo.CurrentCulture),
			_ => null,
		},
		(SelectionInterface, "NSelectedChildren") when node.HasSelection => SelectedChildren(snapshot, node).Count,
		(TableInterface, _) when node.Table is { } table => name switch
		{
			"NRows" => table.Rows,
			"NColumns" => table.Columns,
			"Caption" or "Summary" => new Variant("(so)", NullRef),
			"NSelectedRows" or "NSelectedColumns" => 0,
			_ => null,
		},
		(TableCellInterface, _) when node.Cell is { } cell => name switch
		{
			"ColumnSpan" => cell.ColumnSpan,
			"RowSpan" => cell.RowSpan,
			"Position" => new Variant("(ii)", new object[] { cell.Row, cell.Column }),
			"Table" => new Variant("(so)", Ref(node.ParentId)),
			_ => null,
		},
		_ => null,
	};

	// ── Accessible ──────────────────────────────────────────────────────────

	DBusMessage HandleAccessible(DBusMessage call, AccessibilitySnapshot snapshot, AccessibleNode node) => call.Member switch
	{
		"GetChildAtIndex" => DBusMessage.Return(call, "(so)", node.Children.ElementAtOrDefault(Arg<int>(call, 0)) is { } child ? Ref(child) : NullRef),
		"GetChildren" => DBusMessage.Return(call, "a(so)", node.Children.Select(Ref).ToList()),
		"GetIndexInParent" => DBusMessage.Return(call, "i", IndexInParent(snapshot, node)),
		"GetRelationSet" => DBusMessage.Return(call, "a(ua(so))", Relations(snapshot, node)),
		"GetRole" => DBusMessage.Return(call, "u", (uint)AtSpiMapping.RoleOf(node)),
		"GetRoleName" or "GetLocalizedRoleName" => DBusMessage.Return(call, "s", AtSpiMapping.RoleName(AtSpiMapping.RoleOf(node))),
		"GetState" => DBusMessage.Return(call, "au", StateWords(AtSpiMapping.StatesOf(node, snapshot))),
		"GetAttributes" => DBusMessage.Return(call, "a{ss}", Attributes(node)),
		"GetApplication" => DBusMessage.Return(call, "(so)", RootRef),
		"GetInterfaces" => DBusMessage.Return(call, "as", InterfacesOf(node)),
		_ => throw UnknownMethod(call),
	};

	static uint[] StateWords(ulong states) => [(uint)states, (uint)(states >> 32)];

	static int IndexInParent(AccessibilitySnapshot snapshot, AccessibleNode node)
		=> (node.ParentId is null ? snapshot.Windows : snapshot.Nodes[node.ParentId].Children).IndexOf(node.Id);

	List<object> Relations(AccessibilitySnapshot snapshot, AccessibleNode node)
	{
		// AtspiRelationType.
		const uint labelFor = 1, labelledBy = 2;
		var relations = new List<object>();
		if (node.Item?.LabeledById is { } label && snapshot.Get(SnapshotBuilder.NodeId(label)) is { } labelNode)
			relations.Add(new object[] { labelledBy, new List<object> { Ref(labelNode.Id) } });
		var labelled = snapshot.Nodes.Values
			.Where(n => n.Item?.LabeledById is { } id && SnapshotBuilder.NodeId(id) == node.Id)
			.Select(n => (object)Ref(n.Id))
			.ToList();
		if (labelled.Count > 0)
			relations.Add(new object[] { labelFor, labelled });
		return relations;
	}

	/// <summary>Object attributes, by the names browsers and Orca use.</summary>
	static Dictionary<string, string> Attributes(AccessibleNode node)
	{
		var attributes = new Dictionary<string, string> { ["toolkit"] = ToolkitName };
		if (node.Item is not { } item)
			return attributes;
		if (item.AutomationId is { Length: > 0 } automationId)
			attributes["id"] = automationId;
		if (item.HeadingLevel > 0)
			attributes["level"] = Invariant(item.HeadingLevel);
		if (item.Placeholder is { Length: > 0 } placeholder)
			attributes["placeholder-text"] = placeholder;
		if (item.Range is not null && item.Value is { Length: > 0 } value)
			attributes["valuetext"] = value;
		if (item.Landmark != MgLandmark.None)
			attributes["xml-roles"] = AtSpiMapping.LandmarkName(item.Landmark);
		if (item.LiveSetting != MgLiveSetting.Off)
			attributes["live"] = item.LiveSetting == MgLiveSetting.Assertive ? "assertive" : "polite";
		if (item.CollectionItem is { } place)
		{
			attributes["posinset"] = Invariant(place.PositionInSet);
			attributes["setsize"] = Invariant(place.SetSize);
		}
		if (node.Cell is { } cell)
		{
			attributes["rowindex"] = Invariant(cell.Row + 1);
			attributes["colindex"] = Invariant(cell.Column + 1);
		}
		return attributes;
	}

	static List<string> InterfacesOf(AccessibleNode node)
	{
		var interfaces = new List<string> { AccessibleInterface, ComponentInterface };
		void Add(string name, bool supported)
		{
			if (supported)
				interfaces.Add(name);
		}

		Add(ActionInterface, ActionsOf(node).Count > 0);
		Add(TextInterface, node.Text is not null);
		Add(EditableTextInterface, node.CanSetText);
		Add(ValueInterface, node.Item?.Range is not null);
		Add(SelectionInterface, node.HasSelection);
		Add(TableInterface, node.Table is not null);
		Add(TableCellInterface, node.Cell is not null);
		return interfaces;
	}

	// ── Component ───────────────────────────────────────────────────────────

	/// <summary>Where the coordinates of a call start, on the screen.</summary>
	static Point Origin(AccessibilitySnapshot snapshot, AccessibleNode node, uint coordinates) => coordinates switch
	{
		CoordWindow => snapshot.Nodes[node.Window.Id].Bounds.Location,
		CoordParent when snapshot.Get(node.ParentId) is { } parent => parent.Bounds.Location,
		_ => Point.Zero,
	};

	/// <summary>The screen point of a call's x and y.</summary>
	static Point PointOf(DBusMessage call, AccessibilitySnapshot snapshot, AccessibleNode node)
		=> Origin(snapshot, node, Arg<uint>(call, 2)).Offset(Arg<int>(call, 0), Arg<int>(call, 1));

	static object[] Extents(AccessibilitySnapshot snapshot, AccessibleNode node, Rect bounds, uint coordinates)
	{
		var origin = Origin(snapshot, node, coordinates);
		return [Round(bounds.X - origin.X), Round(bounds.Y - origin.Y), Round(bounds.Width), Round(bounds.Height)];
	}

	DBusMessage HandleComponent(DBusMessage call, AccessibilitySnapshot snapshot, AccessibleNode node)
	{
		switch (call.Member)
		{
			case "Contains":
				return DBusMessage.Return(call, "b", node.Bounds.Contains(PointOf(call, snapshot, node)));
			case "GetAccessibleAtPoint":
				return DBusMessage.Return(call, "(so)", HitTest(snapshot, node, PointOf(call, snapshot, node)) is { } hit ? Ref(hit.Id) : NullRef);
			case "GetExtents":
				return DBusMessage.Return(call, "(iiii)", Extents(snapshot, node, node.Bounds, Arg<uint>(call, 0)));
			case "GetPosition":
				var extents = Extents(snapshot, node, node.Bounds, Arg<uint>(call, 0));
				return DBusMessage.Return(call, "ii", extents[0], extents[1]);
			case "GetSize":
				return DBusMessage.Return(call, "ii", Round(node.Bounds.Width), Round(node.Bounds.Height));
			case "GetLayer":
				// ATSPI_LAYER_WINDOW, ATSPI_LAYER_WIDGET.
				return DBusMessage.Return(call, "u", node.IsWindow ? 7u : 3u);
			case "GetMDIZOrder":
				return DBusMessage.Return(call, "n", (short)0);
			case "GetAlpha":
				return DBusMessage.Return(call, "d", 1.0);
			case "GrabFocus":
				if (node.IsWindow)
				{
					Post(node, () => _application.ActivateWindow(node.Window.Window));
					return DBusMessage.Return(call, "b", true);
				}
				return DBusMessage.Return(call, "b", node.Item!.IsFocusable && Do(node, MgSemanticAction.Focus));
			case "ScrollTo" or "ScrollToPoint":
				return DBusMessage.Return(call, "b", !node.IsWindow && Do(node, MgSemanticAction.ShowOnScreen));
			case "SetExtents" or "SetPosition" or "SetSize":
				return DBusMessage.Return(call, "b", false);
			default:
				throw UnknownMethod(call);
		}
	}

	/// <summary>The deepest node at a point below (or at) <paramref name="node"/>, the last drawn one first.</summary>
	static AccessibleNode? HitTest(AccessibilitySnapshot snapshot, AccessibleNode node, Point point)
	{
		if (!node.IsShown || !node.Bounds.Contains(point))
			return null;
		return node.Children.AsEnumerable().Reverse().Select(id => HitTest(snapshot, snapshot.Nodes[id], point)).FirstOrDefault(n => n is not null) ?? node;
	}

	// ── Action ──────────────────────────────────────────────────────────────

	readonly record struct NodeAction(string Name, string Description, Action<AccessibleNode> Run);

	static void Perform(AccessibleNode node, MgSemanticAction action) => MgAccessibility.Perform(node.Window.Root, node.Item!.Id, action);

	/// <summary>Queues an action (not for windows).</summary>
	bool Do(AccessibleNode node, MgSemanticAction action)
	{
		Post(node, () => Perform(node, action));
		return true;
	}

	static List<NodeAction> ActionsOf(AccessibleNode node)
	{
		var actions = new List<NodeAction>();
		if (node.Item is not { } item)
			return actions;
		void Add(MgSemanticCapabilities needs, string name, string description, MgSemanticAction action)
		{
			if (item.Capabilities.HasFlag(needs))
				actions.Add(new NodeAction(name, description, n => Perform(n, action)));
		}

		// A field is focused, not clicked (Component.GrabFocus).
		if (item.Role != MgSemanticRole.TextField)
		{
			var (name, description) = item.Checked is not null ? ("toggle", "Toggles the state")
				: item.Selected is not null ? ("select", "Selects the item")
				: ("click", "Activates the control");
			Add(MgSemanticCapabilities.Activate, name, description, MgSemanticAction.Activate);
		}
		if (item.Expanded == true)
			Add(MgSemanticCapabilities.ExpandCollapse, "collapse", "Collapses the control", MgSemanticAction.Collapse);
		else
			Add(MgSemanticCapabilities.ExpandCollapse, "expand", "Expands the control", MgSemanticAction.Expand);
		Add(MgSemanticCapabilities.ShowMenu, "showContextMenu", "Shows the context menu", MgSemanticAction.ShowMenu);
		Add(MgSemanticCapabilities.Dismiss, "dismiss", "Closes the dialog", MgSemanticAction.Dismiss);
		actions.AddRange(item.CustomActions.Select(a => new NodeAction(a.Label, "", n => MgAccessibility.PerformCustomAction(n.Window.Root, item.Id, a.Id))));
		return actions;
	}

	DBusMessage HandleAction(DBusMessage call, AccessibleNode node)
	{
		var actions = ActionsOf(node);
		if (call.Member == "GetActions")
			return DBusMessage.Return(call, "a(sss)", actions.Select(a => new object[] { a.Name, a.Description, "" }).ToList());
		var action = actions.ElementAtOrDefault(Arg<int>(call, 0));
		switch (call.Member)
		{
			case "GetName" or "GetLocalizedName":
				return DBusMessage.Return(call, "s", action.Name ?? "");
			case "GetDescription":
				return DBusMessage.Return(call, "s", action.Description ?? "");
			case "GetKeyBinding":
				return DBusMessage.Return(call, "s", "");
			case "DoAction":
				if (action.Run is not { } run || !node.Item!.Enabled)
					return DBusMessage.Return(call, "b", false);
				Post(node, () => run(node));
				return DBusMessage.Return(call, "b", true);
			default:
				throw UnknownMethod(call);
		}
	}

	// ── Text ────────────────────────────────────────────────────────────────

	/// <summary>The caret (the end of the selection) in characters, or -1.</summary>
	static int CaretOf(AccessibleNode node)
		=> node is { Text: { } text, Item.TextSelection: { } selection } ? AtSpiText.ToOffset(text, selection.Start + selection.Length) : -1;

	DBusMessage HandleText(DBusMessage call, AccessibilitySnapshot snapshot, AccessibleNode node, string text)
	{
		int Offset(int index) => AtSpiText.ToOffset(text, index);
		int Index(int argument) => AtSpiText.ToIndex(text, Arg<int>(call, argument));
		DBusMessage Range((int Start, int End) range) => DBusMessage.Return(call, "sii", text[range.Start..range.End], Offset(range.Start), Offset(range.End));
		DBusMessage Select(int start, int end)
		{
			if (node.Item!.TextSelection is null)
				return DBusMessage.Return(call, "b", false);
			Post(node, () => SetSelection(node, Math.Min(start, end), Math.Max(start, end)));
			return DBusMessage.Return(call, "b", true);
		}

		var selected = node.Item!.TextSelection is { Length: > 0 } s ? s : (MgTextSelection?)null;
		switch (call.Member)
		{
			case "GetText":
				var from = Index(0);
				return DBusMessage.Return(call, "s", text[from..Math.Max(from, AtSpiText.ToEndIndex(text, Arg<int>(call, 1)))]);
			case "GetCharacterAtOffset":
				var at = Index(0);
				return DBusMessage.Return(call, "i", Arg<int>(call, 0) >= 0 && at < text.Length && Rune.TryGetRuneAt(text, at, out var rune) ? rune.Value : 0);
			case "GetStringAtOffset":
				return Range(Boundary(node, text, Index(0), AtSpiText.FromGranularity(Arg<uint>(call, 1))));
			case "GetTextAtOffset":
				return Range(Boundary(node, text, Index(0), AtSpiText.FromBoundary(Arg<uint>(call, 1))));
			case "GetTextBeforeOffset":
			{
				var unit = AtSpiText.FromBoundary(Arg<uint>(call, 1));
				var (start, _) = Boundary(node, text, Index(0), unit);
				return Range(start == 0 ? (0, 0) : Boundary(node, text, start - 1, unit));
			}
			case "GetTextAfterOffset":
			{
				var unit = AtSpiText.FromBoundary(Arg<uint>(call, 1));
				var (_, end) = Boundary(node, text, Index(0), unit);
				return Range(end >= text.Length ? (text.Length, text.Length) : Boundary(node, text, end, unit));
			}
			case "GetNSelections":
				return DBusMessage.Return(call, "i", selected is null ? 0 : 1);
			case "GetSelection":
				var (first, length) = selected ?? default;
				return DBusMessage.Return(call, "ii", Offset(first), Offset(first + length));
			case "SetCaretOffset":
				return Select(Index(0), Index(0));
			case "AddSelection":
				return Select(Index(0), Index(1));
			case "SetSelection":
				return Select(Index(1), Index(2));
			case "RemoveSelection":
				var caret = AtSpiText.ToIndex(text, CaretOf(node));
				return Select(caret, caret);
			case "GetAttributes" or "GetAttributeRun":
				return DBusMessage.Return(call, "a{ss}ii", new Dictionary<string, string>(), 0, Offset(text.Length));
			case "GetAttributeValue":
				return DBusMessage.Return(call, "s", "");
			case "GetDefaultAttributes" or "GetDefaultAttributeSet":
				return DBusMessage.Return(call, "a{ss}", new Dictionary<string, string>());
			case "GetCharacterExtents":
				return DBusMessage.Return(call, "iiii", Extents(snapshot, node, RangeBounds(node, text, Index(0), AtSpiText.ToIndex(text, Arg<int>(call, 0) + 1)), Arg<uint>(call, 1)));
			case "GetRangeExtents":
				return DBusMessage.Return(call, "iiii", Extents(snapshot, node, RangeBounds(node, text, Index(0), AtSpiText.ToEndIndex(text, Arg<int>(call, 1))), Arg<uint>(call, 2)));
			case "GetOffsetAtPoint":
				var index = OffsetAtPoint(snapshot, node, text, PointOf(call, snapshot, node));
				return DBusMessage.Return(call, "i", index < 0 ? -1 : Offset(index));
			case "GetBoundedRanges":
				return DBusMessage.Return(call, "a(iisv)", Array.Empty<object>());
			case "ScrollSubstringTo" or "ScrollSubstringToPoint":
				return DBusMessage.Return(call, "b", Do(node, MgSemanticAction.ShowOnScreen));
			default:
				throw UnknownMethod(call);
		}
	}

	/// <summary>The view's text services (UI thread), when it shows the text the snapshot has.</summary>
	static IMgSemanticText? Services(AccessibleNode node, string text)
		=> MgAccessibility.Text(node.Window.Root, node.Item!.Id) is { } services && services.SemanticTextValue == text ? services : null;

	/// <summary>The unit of text around an index. Lines are the ones laid out, which the UI thread knows.</summary>
	(int Start, int End) Boundary(AccessibleNode node, string text, int index, MgTextGranularity unit)
	{
		var plain = MgTextNavigation.Boundary(text, index, unit);
		return unit == MgTextGranularity.Line ? OnUiThread(() => Services(node, text)?.GetBoundary(index, unit) ?? plain, plain) : plain;
	}

	/// <summary>The screen bounds of a range of text; the node's when its text isn't laid out as one.</summary>
	Rect RangeBounds(AccessibleNode node, string text, int start, int end) => OnUiThread(() =>
	{
		if (Services(node, text)?.GetSemanticRangeBounds(start, Math.Max(0, end - start)) is not { } bounds)
			return node.Bounds;
		var host = node.Window.Root.Host;
		var origin = host is IMgPositionedWindowHost positioned ? positioned.WindowFrame.Location : Point.Zero;
		return new Rect((bounds.X + origin.X) * host.Scale, (bounds.Y + origin.Y) * host.Scale, bounds.Width * host.Scale, bounds.Height * host.Scale);
	}, node.Bounds);

	int OffsetAtPoint(AccessibilitySnapshot snapshot, AccessibleNode node, string text, Point screen)
	{
		if (!node.Bounds.Contains(screen))
			return -1;
		var window = snapshot.Nodes[node.Window.Id].Bounds;
		return OnUiThread(() =>
		{
			var scale = node.Window.Root.Host.Scale;
			return Services(node, text)?.GetOffsetAtPoint(new Point((screen.X - window.X) / scale, (screen.Y - window.Y) / scale)) ?? -1;
		}, -1);
	}

	static void SetSelection(AccessibleNode node, int start, int end) => MgAccessibility.SetSelection(node.Window.Root, node.Item!.Id, start, end - start);

	// ── EditableText ────────────────────────────────────────────────────────

	DBusMessage HandleEditableText(DBusMessage call, AccessibleNode node)
	{
		var item = node.Item!;
		if (call.Member == "SetTextContents")
		{
			var contents = Arg<string>(call, 0);
			Post(node, () => MgAccessibility.SetText(node.Window.Root, item.Id, contents));
			return DBusMessage.Return(call, "b", true);
		}

		// The rest edits a part of the text, or gives it away: not a password's, which the tree doesn't have.
		var allowed = !item.IsPassword;
		var clipboard = node.Window.Root.Host.Clipboard;
		switch (call.Member)
		{
			case "InsertText":
			{
				var position = Arg<int>(call, 0);
				var inserted = Arg<string>(call, 1);
				// The length counts bytes of UTF-8 in some clients and characters in others: the text itself is what was meant.
				if (allowed)
					Post(node, () => Replace(node, position, position, inserted));
				return DBusMessage.Return(call, "b", allowed);
			}
			case "DeleteText":
			{
				var (start, end) = (Arg<int>(call, 0), Arg<int>(call, 1));
				if (allowed)
					Post(node, () => Replace(node, start, end, ""));
				return DBusMessage.Return(call, "b", allowed);
			}
			case "CopyText":
			case "CutText":
			{
				var (start, end) = (Arg<int>(call, 0), Arg<int>(call, 1));
				var cut = call.Member == "CutText";
				if (allowed)
				{
					Post(node, () =>
					{
						var text = CurrentText(node);
						var from = AtSpiText.ToIndex(text, start);
						_ = clipboard.SetTextAsync(text[from..Math.Max(from, AtSpiText.ToEndIndex(text, end))]);
						if (cut)
							Replace(node, start, end, "");
					});
				}
				return cut ? DBusMessage.Return(call, "b", allowed) : DBusMessage.Return(call);
			}
			case "PasteText":
			{
				var position = Arg<int>(call, 0);
				if (allowed)
				{
					Post(node, async () =>
					{
						try
						{
							if (await clipboard.GetTextAsync() is { Length: > 0 } pasted)
								Replace(node, position, position, pasted);
						}
						catch (Exception ex)
						{
							MgDiagnostics.ReportUnhandled("accessibility", ex);
						}
					});
				}
				return DBusMessage.Return(call, "b", allowed);
			}
			default:
				throw UnknownMethod(call);
		}
	}

	/// <summary>The field's text now (UI thread): edits queued before this one may have changed it since the snapshot.</summary>
	static string CurrentText(AccessibleNode node) => MgAccessibility.Text(node.Window.Root, node.Item!.Id)?.SemanticTextValue ?? "";

	/// <summary>Replaces characters <paramref name="start"/> to <paramref name="end"/> and puts the caret after the new text (UI thread).</summary>
	static void Replace(AccessibleNode node, int start, int end, string value)
	{
		var text = CurrentText(node);
		var from = AtSpiText.ToIndex(text, start);
		var to = Math.Max(from, AtSpiText.ToEndIndex(text, end));
		if (MgAccessibility.SetText(node.Window.Root, node.Item!.Id, string.Concat(text.AsSpan(0, from), value, text.AsSpan(to))))
			SetSelection(node, from + value.Length, from + value.Length);
	}

	// ── Selection ───────────────────────────────────────────────────────────

	static List<AccessibleNode> SelectedChildren(AccessibilitySnapshot snapshot, AccessibleNode node)
		=> node.Children.Select(id => snapshot.Nodes[id]).Where(n => n.Item!.Selected == true).ToList();

	DBusMessage HandleSelection(DBusMessage call, AccessibilitySnapshot snapshot, AccessibleNode node)
	{
		var selected = SelectedChildren(snapshot, node);
		AccessibleNode? Child() => snapshot.Get(node.Children.ElementAtOrDefault(Arg<int>(call, 0)));
		// Activating an item selects it; where several can be selected, activating it again takes it out.
		bool Toggle(AccessibleNode? child, bool select)
		{
			if (child?.Item is not { Selected: { } isSelected, Enabled: true })
				return false;
			return isSelected == select || ((select || node.IsMultipleSelection) && Do(child, MgSemanticAction.Activate));
		}

		return call.Member switch
		{
			"GetSelectedChild" => DBusMessage.Return(call, "(so)", selected.ElementAtOrDefault(Arg<int>(call, 0)) is { } child ? Ref(child.Id) : NullRef),
			"SelectChild" => DBusMessage.Return(call, "b", Toggle(Child(), true)),
			"DeselectSelectedChild" => DBusMessage.Return(call, "b", Toggle(selected.ElementAtOrDefault(Arg<int>(call, 0)), false)),
			"DeselectChild" => DBusMessage.Return(call, "b", Toggle(Child(), false)),
			"IsChildSelected" => DBusMessage.Return(call, "b", Child()?.Item?.Selected == true),
			"SelectAll" => DBusMessage.Return(call, "b", node.IsMultipleSelection && node.Children.Select(id => Toggle(snapshot.Nodes[id], true)).ToList().TrueForAll(done => done)),
			"ClearSelection" => DBusMessage.Return(call, "b", selected.Select(child => Toggle(child, false)).ToList().TrueForAll(done => done)),
			_ => throw UnknownMethod(call),
		};
	}

	// ── Table and TableCell ─────────────────────────────────────────────────

	DBusMessage HandleTable(DBusMessage call, AccessibilitySnapshot snapshot, AccessibleNode node, int columns)
	{
		columns = Math.Max(1, columns);
		// Only the cells that are realized are in the tree.
		AccessibleNode? CellAt(int row, int column) => node.Children.Select(id => snapshot.Nodes[id]).FirstOrDefault(n => n.Cell is { } c && c.Row == row && c.Column == column);
		return call.Member switch
		{
			"GetAccessibleAt" => DBusMessage.Return(call, "(so)", CellAt(Arg<int>(call, 0), Arg<int>(call, 1)) is { } cell ? Ref(cell.Id) : NullRef),
			"GetIndexAt" => DBusMessage.Return(call, "i", CellAt(Arg<int>(call, 0), Arg<int>(call, 1)) is { } cell ? node.Children.IndexOf(cell.Id) : -1),
			"GetRowAtIndex" => DBusMessage.Return(call, "i", snapshot.Get(node.Children.ElementAtOrDefault(Arg<int>(call, 0)))?.Cell?.Row ?? -1),
			"GetColumnAtIndex" => DBusMessage.Return(call, "i", snapshot.Get(node.Children.ElementAtOrDefault(Arg<int>(call, 0)))?.Cell?.Column ?? -1),
			"GetRowExtentAt" => DBusMessage.Return(call, "i", CellAt(Arg<int>(call, 0), Arg<int>(call, 1))?.Cell?.RowSpan ?? 1),
			"GetColumnExtentAt" => DBusMessage.Return(call, "i", CellAt(Arg<int>(call, 0), Arg<int>(call, 1))?.Cell?.ColumnSpan ?? 1),
			"GetRowHeader" or "GetColumnHeader" => DBusMessage.Return(call, "(so)", NullRef),
			"GetRowDescription" or "GetColumnDescription" => DBusMessage.Return(call, "s", ""),
			"GetSelectedRows" or "GetSelectedColumns" => DBusMessage.Return(call, "ai", Array.Empty<int>()),
			"IsRowSelected" or "IsColumnSelected" => DBusMessage.Return(call, "b", false),
			"IsSelected" => DBusMessage.Return(call, "b", CellAt(Arg<int>(call, 0), Arg<int>(call, 1))?.Item?.Selected == true),
			_ => throw UnknownMethod(call),
		};
	}

	static DBusMessage HandleTableCell(DBusMessage call, MgSemanticCollectionItem cell) => call.Member switch
	{
		"GetRowColumnSpan" => DBusMessage.Return(call, "iiii", cell.Row, cell.Column, cell.RowSpan, cell.ColumnSpan),
		"GetColumnHeaderCells" or "GetRowHeaderCells" => DBusMessage.Return(call, "a(so)", Array.Empty<object>()),
		_ => throw UnknownMethod(call),
	};

	// ── Cache ───────────────────────────────────────────────────────────────

	/// <summary>The whole tree at once, for clients that prefetch it.</summary>
	List<object> CacheItems()
	{
		var snapshot = Current();
		var items = new List<object>
		{
			new object[]
			{
				RootRef, RootRef, _desktop, -1, snapshot.Windows.Count, new[] { AccessibleInterface, ApplicationInterface },
				_applicationName, (uint)AtSpiRole.Application, "", StateWords(0),
			},
		};
		items.AddRange(snapshot.Nodes.Values.Select(node => new object[]
		{
			Ref(node.Id), RootRef, Ref(node.ParentId), IndexInParent(snapshot, node), node.Children.Count, InterfacesOf(node),
			node.Name, (uint)AtSpiMapping.RoleOf(node), node.Description, StateWords(AtSpiMapping.StatesOf(node, snapshot)),
		}));
		return items;
	}

	static string Introspect(string path)
	{
		string[] interfaces = path == RootPath ? [AccessibleInterface, ApplicationInterface]
			: path == CachePath ? ["org.a11y.atspi.Cache"]
			: [AccessibleInterface, ComponentInterface];
		return "<!DOCTYPE node PUBLIC \"-//freedesktop//DTD D-BUS Object Introspection 1.0//EN\" \"http://www.freedesktop.org/standards/dbus/1.0/introspect.dtd\">\n<node>\n"
			+ string.Concat(interfaces.Select(name => $"  <interface name=\"{name}\"/>\n")) + "</node>\n";
	}
}
