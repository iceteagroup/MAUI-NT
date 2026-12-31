// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using System.Runtime.InteropServices;
using MauiNt.Accessibility.MacOS.Native;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.MacOS;

// The class of the elements: a subclass of NSAccessibilityElement, defined at run time, whose methods AppKit calls for a
// client's questions and actions. An exception must not leave them; a node that is gone answers with nothing.
internal sealed unsafe partial class MacBridge
{
	const string Rectangle = "{CGRect={CGPoint=dd}{CGSize=dd}}";
	const string Position = "{CGPoint=dd}";
	const string Range = "{_NSRange=QQ}";

	/// <summary>The custom actions' selectors: an action calls the one with its index.</summary>
	const string CustomActionSelector = "mauiNtCustomAction";
	const int MaxCustomActions = 32;

	static nint s_elementClass;

	static nint ElementClass => s_elementClass != 0 ? s_elementClass : s_elementClass = ObjC.DefineClass("MauiNtAccessibilityElement", "NSAccessibilityElement", AddMethods);

	static void AddMethods(nint cls)
	{
		void Object(string selector, delegate* unmanaged<nint, nint, nint> method) => ObjC.AddMethod(cls, selector, method, "@@:");
		void Integer(string selector, delegate* unmanaged<nint, nint, nint> method) => ObjC.AddMethod(cls, selector, method, "q@:");
		void Bool(string selector, delegate* unmanaged<nint, nint, byte> method) => ObjC.AddMethod(cls, selector, method, "B@:");
		void SetBool(string selector, delegate* unmanaged<nint, nint, byte, void> method) => ObjC.AddMethod(cls, selector, method, "v@:B");
		void RangeOf(string selector, delegate* unmanaged<nint, nint, NSRange> method) => ObjC.AddMethod(cls, selector, method, Range + "@:");
		void RangeAt(string selector, delegate* unmanaged<nint, nint, nint, NSRange> method) => ObjC.AddMethod(cls, selector, method, Range + "@:q");

		Object("accessibilityParent", &GetParent);
		Object("accessibilityChildren", &GetChildren);
		Object("accessibilityChildrenInNavigationOrder", &GetChildren);
		Object("accessibilitySelectedChildren", &GetSelectedChildren);
		Object("accessibilityTabs", &GetChildren);
		Object("accessibilityWindow", &GetWindow);
		Object("accessibilityTopLevelUIElement", &GetWindow);
		Object("accessibilityTitleUIElement", &GetTitleElement);
		Object("accessibilityRole", &GetRole);
		Object("accessibilitySubrole", &GetSubrole);
		Object("accessibilityRoleDescription", &GetRoleDescription);
		Object("accessibilityLabel", &GetLabel);
		Object("accessibilityHelp", &GetHelp);
		Object("accessibilityIdentifier", &GetIdentifier);
		Object("accessibilityPlaceholderValue", &GetPlaceholder);
		Object("accessibilityValue", &GetValue);
		Object("accessibilityValueDescription", &GetValueDescription);
		Object("accessibilityMinValue", &GetMinimum);
		Object("accessibilityMaxValue", &GetMaximum);
		Object("accessibilityCustomActions", &GetCustomActions);
		Integer("accessibilityIndex", &GetIndex);
		ObjC.AddMethod(cls, "accessibilityFrame", (delegate* unmanaged<nint, nint, NSRect>)&GetFrame, Rectangle + "@:");
		ObjC.AddMethod(cls, "accessibilityHitTest:", (delegate* unmanaged<nint, nint, NSPoint, nint>)&GetElementAt, "@@:" + Position);

		Bool("isAccessibilityElement", &IsElement);
		Bool("isAccessibilityEnabled", &IsEnabled);
		Bool("isAccessibilityFocused", &IsFocused);
		Bool("isAccessibilitySelected", &IsSelected);
		Bool("isAccessibilityExpanded", &IsExpanded);
		Bool("isAccessibilityRequired", &IsRequired);
		Bool("isAccessibilityModal", &IsModal);
		Bool("isAccessibilityProtectedContent", &IsProtected);
		ObjC.AddMethod(cls, "isAccessibilitySelectorAllowed:", (delegate* unmanaged<nint, nint, nint, byte>)&IsSelectorAllowed, "B@::");

		SetBool("setAccessibilityFocused:", &SetFocused);
		SetBool("setAccessibilitySelected:", &SetSelected);
		SetBool("setAccessibilityExpanded:", &SetExpanded);
		ObjC.AddMethod(cls, "setAccessibilityValue:", (delegate* unmanaged<nint, nint, nint, void>)&SetValue, "v@:@");
		Bool("accessibilityPerformPress", &Press);
		Bool("accessibilityPerformIncrement", &Increment);
		Bool("accessibilityPerformDecrement", &Decrement);
		Bool("accessibilityPerformShowMenu", &ShowMenu);
		Bool("accessibilityPerformCancel", &Cancel);
		Bool("accessibilityPerformScrollToVisible", &ScrollToVisible);
		for (var i = 0; i < MaxCustomActions; i++)
			Bool(CustomActionSelector + i.ToString(CultureInfo.InvariantCulture), &PerformCustomAction);

		Integer("accessibilityNumberOfCharacters", &GetNumberOfCharacters);
		Integer("accessibilityInsertionPointLineNumber", &GetInsertionPointLine);
		Object("accessibilitySelectedText", &GetSelectedText);
		RangeOf("accessibilitySelectedTextRange", &GetSelectedTextRange);
		ObjC.AddMethod(cls, "setAccessibilitySelectedTextRange:", (delegate* unmanaged<nint, nint, NSRange, void>)&SetSelectedTextRange, "v@:" + Range);
		RangeOf("accessibilityVisibleCharacterRange", &GetVisibleRange);
		ObjC.AddMethod(cls, "accessibilityStringForRange:", (delegate* unmanaged<nint, nint, NSRange, nint>)&GetString, "@@:" + Range);
		ObjC.AddMethod(cls, "accessibilityAttributedStringForRange:", (delegate* unmanaged<nint, nint, NSRange, nint>)&GetAttributedString, "@@:" + Range);
		ObjC.AddMethod(cls, "accessibilityLineForIndex:", (delegate* unmanaged<nint, nint, nint, nint>)&GetLine, "q@:q");
		RangeAt("accessibilityRangeForLine:", &GetRangeOfLine);
		RangeAt("accessibilityRangeForIndex:", &GetRangeOfCharacter);
		RangeAt("accessibilityStyleRangeForIndex:", &GetRangeOfStyle);
		ObjC.AddMethod(cls, "accessibilityRangeForPosition:", (delegate* unmanaged<nint, nint, NSPoint, NSRange>)&GetRangeAt, Range + "@:" + Position);
		ObjC.AddMethod(cls, "accessibilityFrameForRange:", (delegate* unmanaged<nint, nint, NSRange, NSRect>)&GetFrameOfRange, Rectangle + "@:" + Range);

		Integer("accessibilityRowCount", &GetRowCount);
		Integer("accessibilityColumnCount", &GetColumnCount);
		ObjC.AddMethod(cls, "accessibilityCellForColumn:row:", (delegate* unmanaged<nint, nint, nint, nint, nint>)&GetCell, "@@:qq");
		RangeOf("accessibilityRowIndexRange", &GetRows);
		RangeOf("accessibilityColumnIndexRange", &GetColumns);
	}

	/// <summary>Answers for the element's node in the latest snapshot; <paramref name="fallback"/> when it is gone.</summary>
	static T With<T>(nint self, T fallback, Func<MacBridge, AccessibilitySnapshot, AccessibleNode, T> answer)
	{
		try
		{
			if (s_nodes.TryGetValue(self, out var entry) && entry.Bridge.Latest() is var snapshot && snapshot.Get(entry.Id) is { } node)
				return answer(entry.Bridge, snapshot, node);
		}
		catch (Exception ex)
		{
			// An accessibility client must not take the application down.
			Trace(ex.Message);
		}
		return fallback;
	}

	static byte When(nint self, Func<MacBridge, AccessibilitySnapshot, AccessibleNode, bool> answer) => With(self, false, answer) ? (byte)1 : (byte)0;

	static nint StringOf(string? text) => string.IsNullOrEmpty(text) ? 0 : ObjC.NSString(text);

	// ── Tree ────────────────────────────────────────────────────────────────

	[UnmanagedCallersOnly]
	static nint GetParent(nint self, nint sel) => With(self, (nint)0, (b, s, n) => b.ElementOrAncestor(s, s.Nodes[n.ParentId!]));

	[UnmanagedCallersOnly]
	static nint GetChildren(nint self, nint sel) => With(self, (nint)0, (b, s, n) => b.Elements(ChildElements(s, n)));

	[UnmanagedCallersOnly]
	static nint GetSelectedChildren(nint self, nint sel) => With(self, (nint)0, (b, s, n) => b.Elements(SelectedChildren(s, n).Where(MacMapping.IsElement)));

	[UnmanagedCallersOnly]
	static nint GetWindow(nint self, nint sel) => With(self, (nint)0, (b, s, n) => b.ViewOf(n) is var view and not 0 ? ObjC.Send(view, "window") : 0);

	/// <summary>The label next to a control that names it.</summary>
	[UnmanagedCallersOnly]
	static nint GetTitleElement(nint self, nint sel) => With(self, (nint)0, (b, s, n)
		=> n.Item!.LabeledById is { } label && s.Get(SnapshotBuilder.NodeId(label)) is { } found && MacMapping.IsElement(found) ? b.ElementOf(found) : 0);

	[UnmanagedCallersOnly]
	static nint GetIndex(nint self, nint sel) => With(self, (nint)0, (b, s, n)
		=> n.Item!.CollectionItem is { } item ? item.Index : Math.Max(0, s.Nodes[n.ParentId!].Children.IndexOf(n.Id)));

	[UnmanagedCallersOnly]
	static NSRect GetFrame(nint self, nint sel) => With(self, default(NSRect), (b, s, n) => b.FrameOf(n, n.Item!.Bounds));

	[UnmanagedCallersOnly]
	static nint GetElementAt(nint self, nint sel, NSPoint point) => With(self, self, (b, s, n) => b.ElementAt(s, s.Nodes[n.Window.Id], point));

	// ── What it is ──────────────────────────────────────────────────────────

	[UnmanagedCallersOnly]
	static nint GetRole(nint self, nint sel) => With(self, (nint)0, (b, s, n) => ObjC.NSString(MacMapping.RoleOf(n).Role));

	[UnmanagedCallersOnly]
	static nint GetSubrole(nint self, nint sel) => With(self, (nint)0, (b, s, n) => StringOf(MacMapping.RoleOf(n).Subrole));

	// (not a DllImport: this assembly is in iOS applications too, whose build links every framework that one names)
	static readonly delegate* unmanaged<nint, nint, nint> s_roleDescription = (delegate* unmanaged<nint, nint, nint>)
		NativeLibrary.GetExport(NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit"), "NSAccessibilityRoleDescription");

	/// <summary>The role in the user's language, as AppKit says it.</summary>
	[UnmanagedCallersOnly]
	static nint GetRoleDescription(nint self, nint sel) => With(self, (nint)0, (b, s, n) =>
	{
		var (role, subrole) = MacMapping.RoleOf(n);
		return s_roleDescription(ObjC.NSString(role), StringOf(subrole));
	});

	[UnmanagedCallersOnly]
	static nint GetLabel(nint self, nint sel) => With(self, (nint)0, (b, s, n) => MacMapping.IsStaticText(n) ? 0 : StringOf(n.Name));

	[UnmanagedCallersOnly]
	static nint GetHelp(nint self, nint sel) => With(self, (nint)0, (b, s, n) => StringOf(n.Description));

	[UnmanagedCallersOnly]
	static nint GetIdentifier(nint self, nint sel) => With(self, (nint)0, (b, s, n) => StringOf(n.Item!.AutomationId));

	[UnmanagedCallersOnly]
	static nint GetPlaceholder(nint self, nint sel) => With(self, (nint)0, (b, s, n) => n.Item!.Placeholder == n.Name ? 0 : StringOf(n.Item.Placeholder));

	[UnmanagedCallersOnly]
	static nint GetValue(nint self, nint sel) => With(self, (nint)0, (b, s, n) => MacMapping.ValueOf(n) switch
	{
		bool on => ObjC.NSNumber(on ? 1L : 0L),
		int level => ObjC.NSNumber((long)level),
		double number => ObjC.NSNumber(number),
		string text => ObjC.NSString(text),
		_ => 0,
	});

	[UnmanagedCallersOnly]
	static nint GetValueDescription(nint self, nint sel) => With(self, (nint)0, (b, s, n) => StringOf(MacMapping.ValueDescriptionOf(n)));

	[UnmanagedCallersOnly]
	static nint GetMinimum(nint self, nint sel) => With(self, (nint)0, (b, s, n) => n.Item!.Range is { } range ? ObjC.NSNumber(range.Minimum) : 0);

	[UnmanagedCallersOnly]
	static nint GetMaximum(nint self, nint sel) => With(self, (nint)0, (b, s, n) => n.Item!.Range is { } range ? ObjC.NSNumber(range.Maximum) : 0);

	[UnmanagedCallersOnly]
	static byte IsElement(nint self, nint sel) => When(self, (b, s, n) => MacMapping.IsElement(n));

	[UnmanagedCallersOnly]
	static byte IsEnabled(nint self, nint sel) => When(self, (b, s, n) => n.Item!.Enabled);

	[UnmanagedCallersOnly]
	static byte IsFocused(nint self, nint sel) => When(self, (b, s, n) => s.Focused == n.Id);

	[UnmanagedCallersOnly]
	static byte IsSelected(nint self, nint sel) => When(self, (b, s, n) => n.Item!.Selected == true);

	[UnmanagedCallersOnly]
	static byte IsExpanded(nint self, nint sel) => When(self, (b, s, n) => n.Item!.Expanded == true);

	[UnmanagedCallersOnly]
	static byte IsRequired(nint self, nint sel) => When(self, (b, s, n) => n.Item!.IsRequired);

	[UnmanagedCallersOnly]
	static byte IsModal(nint self, nint sel) => When(self, (b, s, n) => n.Item!.IsModal);

	[UnmanagedCallersOnly]
	static byte IsProtected(nint self, nint sel) => When(self, (b, s, n) => n.Item!.IsPassword);

	[UnmanagedCallersOnly]
	static byte IsSelectorAllowed(nint self, nint sel, nint selector) => When(self, (b, s, n) => MacMapping.IsAllowed(n, ObjC.SelectorName(selector)));

	// ── Actions ─────────────────────────────────────────────────────────────

	static byte Do(nint self, MgSemanticAction action, Func<AccessibleNode, bool> can) => When(self, (b, s, n) => can(n) && b.Do(n, action));

	[UnmanagedCallersOnly]
	static byte Press(nint self, nint sel) => Do(self, MgSemanticAction.Activate, MacMapping.CanPress);

	[UnmanagedCallersOnly]
	static byte Increment(nint self, nint sel) => Do(self, MgSemanticAction.Increment, n => MacMapping.Can(n, MgSemanticCapabilities.Increment));

	[UnmanagedCallersOnly]
	static byte Decrement(nint self, nint sel) => Do(self, MgSemanticAction.Decrement, n => MacMapping.Can(n, MgSemanticCapabilities.Decrement));

	[UnmanagedCallersOnly]
	static byte ShowMenu(nint self, nint sel) => Do(self, MgSemanticAction.ShowMenu, n => MacMapping.Can(n, MgSemanticCapabilities.ShowMenu));

	[UnmanagedCallersOnly]
	static byte Cancel(nint self, nint sel) => Do(self, MgSemanticAction.Dismiss, n => MacMapping.Can(n, MgSemanticCapabilities.Dismiss));

	[UnmanagedCallersOnly]
	static byte ScrollToVisible(nint self, nint sel) => Do(self, MgSemanticAction.ShowOnScreen, n => n.Item!.IsOffscreen || n.Item.Capabilities.HasFlag(MgSemanticCapabilities.Scroll));

	[UnmanagedCallersOnly]
	static void SetFocused(nint self, nint sel, byte value) => When(self, (b, s, n) => value != 0 && n.Item!.IsFocusable && b.Do(n, MgSemanticAction.Focus));

	[UnmanagedCallersOnly]
	static void SetSelected(nint self, nint sel, byte value) => When(self, (b, s, n) => b.Select(s.Nodes[n.ParentId!], n, value != 0));

	[UnmanagedCallersOnly]
	static void SetExpanded(nint self, nint sel, byte value) => When(self, (b, s, n)
		=> n.Item is { Enabled: true, Expanded: not null } && b.Do(n, value != 0 ? MgSemanticAction.Expand : MgSemanticAction.Collapse));

	[UnmanagedCallersOnly]
	static void SetValue(nint self, nint sel, nint value) => When(self, (b, s, n) =>
	{
		if (value == 0)
			return false;
		var isNumber = ObjC.SendBool(value, "isKindOfClass:", ObjC.Class("NSNumber"));
		if (MacMapping.CanSetRange(n))
		{
			if (!isNumber)
				return false;
			var (item, number) = (n.Item!, ObjC.SendDouble(value, "doubleValue"));
			var range = item.Range!.Value;
			b.Post(n, () => MgSemanticActions.SetValue(item, Math.Clamp(number, range.Minimum, Math.Max(range.Minimum, range.Maximum))));
			return true;
		}
		if (!n.CanSetText || !n.Item!.Enabled)
			return false;
		var isText = ObjC.SendBool(value, "isKindOfClass:", ObjC.Class("NSString")) || ObjC.SendBool(value, "isKindOfClass:", ObjC.Class("NSAttributedString"));
		var text = ObjC.ToManagedString(isText ? value : ObjC.Send(value, "description")) ?? "";
		b.Post(n, () => MgAccessibility.SetText(n.Window.Root, n.Item!.Id, text));
		return true;
	});

	[UnmanagedCallersOnly]
	static nint GetCustomActions(nint self, nint sel) => With(self, (nint)0, (b, s, n) =>
	{
		var actions = n.Item!.CustomActions;
		if (actions.Count == 0)
			return 0;
		return ObjC.NSArray(actions.Take(MaxCustomActions).Select((action, i) => ObjC.Autorelease(ObjC.Send(
			ObjC.Send(ObjC.Class("NSAccessibilityCustomAction"), "alloc"), "initWithName:target:selector:",
			ObjC.NSString(action.Label), self, ObjC.Sel(CustomActionSelector + i.ToString(CultureInfo.InvariantCulture))))).ToArray());
	});

	[UnmanagedCallersOnly]
	static byte PerformCustomAction(nint self, nint sel) => When(self, (b, s, n) =>
	{
		var index = int.Parse(ObjC.SelectorName(sel).AsSpan(CustomActionSelector.Length), CultureInfo.InvariantCulture);
		if (index >= n.Item!.CustomActions.Count)
			return false;
		var id = n.Item.CustomActions[index].Id;
		b.Post(n, () => MgAccessibility.PerformCustomAction(n.Window.Root, n.Item.Id, id));
		return true;
	});

	// ── Text ────────────────────────────────────────────────────────────────

	static string Text(AccessibleNode node) => MacMapping.TextOf(node) ?? "";

	/// <summary>The part of a range that is in the text.</summary>
	static (int Start, int Length) Clamp(string text, NSRange range)
	{
		var start = (int)Math.Clamp(range.Location, 0, text.Length);
		return (start, (int)Math.Clamp(range.Length, 0, text.Length - start));
	}

	static int Clamp(string text, nint index) => (int)Math.Clamp(index, 0, text.Length);

	[UnmanagedCallersOnly]
	static nint GetNumberOfCharacters(nint self, nint sel) => With(self, (nint)0, (b, s, n) => Text(n).Length);

	[UnmanagedCallersOnly]
	static nint GetInsertionPointLine(nint self, nint sel) => With(self, (nint)0, (b, s, n)
		=> n.Item!.TextSelection is { } selection ? Services(n, Text(n))?.GetSemanticLine(selection.Start + selection.Length) ?? 0 : 0);

	[UnmanagedCallersOnly]
	static nint GetSelectedText(nint self, nint sel) => With(self, (nint)0, (b, s, n) =>
	{
		var (start, length) = Clamp(Text(n), n.Item!.TextSelection is { } selection ? new NSRange(selection.Start, selection.Length) : default);
		return ObjC.NSString(Text(n).Substring(start, length));
	});

	[UnmanagedCallersOnly]
	static NSRange GetSelectedTextRange(nint self, nint sel) => With(self, default(NSRange), (b, s, n)
		=> n.Item!.TextSelection is { } selection ? new NSRange(selection.Start, selection.Length) : default);

	[UnmanagedCallersOnly]
	static void SetSelectedTextRange(nint self, nint sel, NSRange range) => When(self, (b, s, n) =>
	{
		if (n.Item!.TextSelection is null)
			return false;
		var (start, length) = Clamp(Text(n), range);
		b.Post(n, () => SetSelection(n, start, start + length));
		return true;
	});

	[UnmanagedCallersOnly]
	static NSRange GetVisibleRange(nint self, nint sel) => With(self, default(NSRange), (b, s, n)
		=> Services(n, Text(n))?.VisibleRange is var (start, length) ? new NSRange(start, length) : new NSRange(0, Text(n).Length));

	[UnmanagedCallersOnly]
	static nint GetString(nint self, nint sel, NSRange range) => With(self, (nint)0, (b, s, n) =>
	{
		var (start, length) = Clamp(Text(n), range);
		return ObjC.NSString(Text(n).Substring(start, length));
	});

	[UnmanagedCallersOnly]
	static nint GetAttributedString(nint self, nint sel, NSRange range) => With(self, (nint)0, (b, s, n) =>
	{
		var (start, length) = Clamp(Text(n), range);
		return ObjC.Autorelease(ObjC.Send(ObjC.Send(ObjC.Class("NSAttributedString"), "alloc"), "initWithString:", ObjC.NSString(Text(n).Substring(start, length))));
	});

	[UnmanagedCallersOnly]
	static nint GetLine(nint self, nint sel, nint index) => With(self, (nint)0, (b, s, n) => Services(n, Text(n))?.GetSemanticLine(Clamp(Text(n), index)) ?? 0);

	[UnmanagedCallersOnly]
	static NSRange GetRangeOfLine(nint self, nint sel, nint line) => With(self, default(NSRange), (b, s, n) =>
	{
		if (Services(n, Text(n)) is not { } services)
			return line == 0 ? new NSRange(0, Text(n).Length) : default;
		return line >= 0 && line < services.SemanticLineCount && services.GetSemanticLineRange((int)line) is var (start, length) ? new NSRange(start, length) : default;
	});

	[UnmanagedCallersOnly]
	static NSRange GetRangeOfCharacter(nint self, nint sel, nint index) => With(self, default(NSRange), (b, s, n) => CharacterAt(Text(n), Clamp(Text(n), index)));

	static NSRange CharacterAt(string text, int index)
	{
		var (start, end) = MgTextNavigation.Boundary(text, index, MgTextGranularity.Character);
		return new NSRange(start, end - start);
	}

	/// <summary>Fields and labels are drawn in one style.</summary>
	[UnmanagedCallersOnly]
	static NSRange GetRangeOfStyle(nint self, nint sel, nint index) => With(self, default(NSRange), (b, s, n) => new NSRange(0, Text(n).Length));

	[UnmanagedCallersOnly]
	static NSRange GetRangeAt(nint self, nint sel, NSPoint point) => With(self, default(NSRange), (b, s, n)
		=> Services(n, Text(n))?.GetOffsetAtPoint(b.FromScreen(n, point)) is >= 0 and var index ? CharacterAt(Text(n), index) : default);

	[UnmanagedCallersOnly]
	static NSRect GetFrameOfRange(nint self, nint sel, NSRange range) => With(self, default(NSRect), (b, s, n) =>
	{
		var (start, length) = Clamp(Text(n), range);
		var bounds = Services(n, Text(n))?.GetSemanticRangeBounds(start, length);
		return bounds is { } found ? b.FrameOf(n, found) : default;
	});

	// ── Grids ───────────────────────────────────────────────────────────────

	[UnmanagedCallersOnly]
	static nint GetRowCount(nint self, nint sel) => With(self, (nint)0, (b, s, n) => n.Table?.Rows ?? 0);

	[UnmanagedCallersOnly]
	static nint GetColumnCount(nint self, nint sel) => With(self, (nint)0, (b, s, n) => n.Table?.Columns ?? 0);

	[UnmanagedCallersOnly]
	static nint GetCell(nint self, nint sel, nint column, nint row) => With(self, (nint)0, (b, s, n) => CellAt(s, n, (int)row, (int)column) is { } cell ? b.ElementOf(cell) : 0);

	[UnmanagedCallersOnly]
	static NSRange GetRows(nint self, nint sel) => With(self, default(NSRange), (b, s, n) => n.Cell is { } cell ? new NSRange(cell.Row, cell.RowSpan) : default);

	[UnmanagedCallersOnly]
	static NSRange GetColumns(nint self, nint sel) => With(self, default(NSRange), (b, s, n) => n.Cell is { } cell ? new NSRange(cell.Column, cell.ColumnSpan) : default);
}
