// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.MacOS;

/// <summary>Maps the drawn scene's semantics to NSAccessibility roles, values and actions.</summary>
internal static class MacMapping
{
	/// <summary>
	/// The node is an element. A layout without a name only holds others, which then belong to the next element up; so does
	/// the window, whose content view stands for it.
	/// </summary>
	public static bool IsElement(AccessibleNode node)
		=> node.Item is { } item && !(item.Role == MgSemanticRole.Group && item.Landmark == MgLandmark.None && MgAccessibility.IsStructural(item));

	public static (string Role, string? Subrole) RoleOf(AccessibleNode node)
	{
		var item = node.Item!;
		return item.Role switch
		{
			MgSemanticRole.Text => ("AXStaticText", null),
			MgSemanticRole.Header => ("AXHeading", null),
			MgSemanticRole.Button => ("AXButton", null),
			MgSemanticRole.TextField when item.IsPassword => ("AXTextField", "AXSecureTextField"),
			MgSemanticRole.TextField => (item.IsMultiline ? "AXTextArea" : "AXTextField", null),
			MgSemanticRole.CheckBox => ("AXCheckBox", null),
			MgSemanticRole.Switch => ("AXCheckBox", "AXSwitch"),
			MgSemanticRole.Slider => ("AXSlider", null),
			MgSemanticRole.ProgressBar => (item is { IsBusy: true, Range: null } ? "AXBusyIndicator" : "AXProgressIndicator", null),
			MgSemanticRole.Image => ("AXImage", null),
			MgSemanticRole.Link => ("AXLink", null),
			MgSemanticRole.List => ("AXList", null),
			MgSemanticRole.ListItem => (node.Children.Count == 0 ? "AXStaticText" : "AXGroup", null),
			// Tabs are the radio buttons of their tab group, as NSTabView's.
			MgSemanticRole.Tab => ("AXRadioButton", "AXTabButton"),
			MgSemanticRole.TabList => ("AXTabGroup", null),
			MgSemanticRole.RadioButton => ("AXRadioButton", null),
			MgSemanticRole.RadioGroup => ("AXRadioGroup", null),
			MgSemanticRole.Stepper => ("AXIncrementor", null),
			MgSemanticRole.MenuBar => ("AXMenuBar", null),
			MgSemanticRole.Menu => ("AXMenu", null),
			MgSemanticRole.MenuItem => ("AXMenuItem", null),
			MgSemanticRole.Dialog => ("AXGroup", "AXApplicationDialog"),
			MgSemanticRole.Alert => ("AXGroup", "AXApplicationAlertDialog"),
			MgSemanticRole.Grid => ("AXGrid", null),
			MgSemanticRole.Cell => ("AXCell", null),
			MgSemanticRole.ComboBox => ("AXPopUpButton", null),
			MgSemanticRole.Toolbar => ("AXToolbar", null),
			MgSemanticRole.ScrollView => ("AXScrollArea", null),
			_ => ("AXGroup", item.Landmark switch
			{
				MgLandmark.Navigation => "AXLandmarkNavigation",
				MgLandmark.Main => "AXLandmarkMain",
				MgLandmark.Search => "AXLandmarkSearch",
				MgLandmark.Banner => "AXLandmarkBanner",
				MgLandmark.Complementary => "AXLandmarkComplementary",
				MgLandmark.ContentInfo => "AXLandmarkContentInfo",
				_ => null,
			}),
		};
	}

	/// <summary>A static text says its text as its value: with a label too, VoiceOver would read it twice.</summary>
	public static bool IsStaticText(AccessibleNode node) => RoleOf(node).Role == "AXStaticText";

	/// <summary>The value: a string, a bool (1 or 0), a double, an int (a heading's level), or null.</summary>
	public static object? ValueOf(AccessibleNode node)
	{
		var item = node.Item!;
		return item switch
		{
			_ when IsStaticText(node) => string.IsNullOrEmpty(item.Value) || item.Value == item.Label ? item.Label : $"{item.Label}, {item.Value}",
			{ Role: MgSemanticRole.TextField } => node.Text ?? "",
			{ Role: MgSemanticRole.Header } => Math.Max(1, item.HeadingLevel),
			{ Role: MgSemanticRole.Tab } => item.Selected == true,
			{ Checked: { } on } => on,
			{ Range: { } range } => range.Current,
			_ => string.IsNullOrEmpty(item.Value) ? null : item.Value,
		};
	}

	/// <summary>What the value says, where the value itself is a number.</summary>
	public static string? ValueDescriptionOf(AccessibleNode node)
		=> node.Item is { Range: not null, Value: { Length: > 0 } value } ? value : null;

	/// <summary>The text attributes apply: a field's text, and what a label says.</summary>
	public static string? TextOf(AccessibleNode node)
		=> node.Item!.Role is MgSemanticRole.TextField or MgSemanticRole.Text or MgSemanticRole.Header ? node.Text ?? "" : null;

	public static bool Can(AccessibleNode node, MgSemanticCapabilities capability) => node.Item is { Enabled: true } item && item.Capabilities.HasFlag(capability);

	/// <summary>A click does something here (a field only takes the focus).</summary>
	public static bool CanPress(AccessibleNode node) => Can(node, MgSemanticCapabilities.Activate) && node.Item!.Role != MgSemanticRole.TextField;

	public static bool CanSetRange(AccessibleNode node) => node.Item is { Enabled: true, Range: not null, Role: MgSemanticRole.Slider or MgSemanticRole.Stepper };

	/// <summary>Whether AppKit may use a method for the node (<c>isAccessibilitySelectorAllowed:</c>): what isn't allowed isn't offered to clients.</summary>
	public static bool IsAllowed(AccessibleNode node, string selector)
	{
		var item = node.Item!;
		return selector switch
		{
			"accessibilityPerformPress" => CanPress(node),
			"accessibilityPerformIncrement" => Can(node, MgSemanticCapabilities.Increment),
			"accessibilityPerformDecrement" => Can(node, MgSemanticCapabilities.Decrement),
			"accessibilityPerformShowMenu" => Can(node, MgSemanticCapabilities.ShowMenu),
			"accessibilityPerformCancel" => Can(node, MgSemanticCapabilities.Dismiss),
			"accessibilityPerformScrollToVisible" => item.IsOffscreen || item.Capabilities.HasFlag(MgSemanticCapabilities.Scroll),
			"setAccessibilityValue:" => node.CanSetText || CanSetRange(node),
			"setAccessibilityFocused:" => item.IsFocusable,
			"setAccessibilitySelected:" => item.Selected is not null,
			"isAccessibilityExpanded" => item.Expanded is not null,
			"setAccessibilityExpanded:" => item.Expanded is not null && item.Enabled,
			"isAccessibilityRequired" => item.Role is MgSemanticRole.TextField or MgSemanticRole.ComboBox or MgSemanticRole.CheckBox || item.IsRequired,
			"accessibilityMinValue" or "accessibilityMaxValue" => item.Range is not null,
			"accessibilityValueDescription" => ValueDescriptionOf(node) is not null,
			"accessibilityPlaceholderValue" => !string.IsNullOrEmpty(item.Placeholder),
			"accessibilitySelectedChildren" => node.HasSelection,
			"accessibilityTabs" => item.Role == MgSemanticRole.TabList,
			"accessibilityNumberOfCharacters" or "accessibilitySelectedText" or "accessibilitySelectedTextRange"
				or "accessibilityVisibleCharacterRange" or "accessibilityInsertionPointLineNumber" or "accessibilityStringForRange:"
				or "accessibilityAttributedStringForRange:" or "accessibilityLineForIndex:" or "accessibilityRangeForLine:"
				or "accessibilityRangeForIndex:" or "accessibilityStyleRangeForIndex:" or "accessibilityRangeForPosition:"
				or "accessibilityFrameForRange:" => TextOf(node) is not null,
			"setAccessibilitySelectedTextRange:" => item.TextSelection is not null,
			"accessibilityRowCount" or "accessibilityColumnCount" or "accessibilityCellForColumn:row:" => node.Table is not null,
			"accessibilityRowIndexRange" or "accessibilityColumnIndexRange" => node.Cell is not null,
			_ => true,
		};
	}
}
