// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.UiAutomation;

/// <summary>Maps the drawn scene's semantics to UI Automation control types, patterns and properties.</summary>
internal static class UiaMapping
{
	public const string FrameworkId = "MAUI NT";

	public static int ControlTypeOf(AccessibleNode node) => node.Item is not { } item ? UiaControlType.Window : item.Role switch
	{
		MgSemanticRole.Text or MgSemanticRole.Header => UiaControlType.Text,
		// A switch is a button that toggles, as WinUI's.
		MgSemanticRole.Button or MgSemanticRole.Switch => UiaControlType.Button,
		MgSemanticRole.TextField => UiaControlType.Edit,
		MgSemanticRole.CheckBox => UiaControlType.CheckBox,
		MgSemanticRole.Slider => UiaControlType.Slider,
		MgSemanticRole.ProgressBar => UiaControlType.ProgressBar,
		MgSemanticRole.Image => UiaControlType.Image,
		MgSemanticRole.Link => UiaControlType.Hyperlink,
		MgSemanticRole.List => UiaControlType.List,
		MgSemanticRole.ListItem => UiaControlType.ListItem,
		MgSemanticRole.Tab => UiaControlType.TabItem,
		MgSemanticRole.TabList => UiaControlType.Tab,
		MgSemanticRole.RadioButton => UiaControlType.RadioButton,
		MgSemanticRole.Group or MgSemanticRole.RadioGroup => UiaControlType.Group,
		MgSemanticRole.ScrollView => UiaControlType.Pane,
		MgSemanticRole.Stepper => UiaControlType.Spinner,
		MgSemanticRole.MenuBar => UiaControlType.MenuBar,
		MgSemanticRole.Menu => UiaControlType.Menu,
		MgSemanticRole.MenuItem => UiaControlType.MenuItem,
		MgSemanticRole.Dialog or MgSemanticRole.Alert => UiaControlType.Window,
		MgSemanticRole.Grid => UiaControlType.DataGrid,
		MgSemanticRole.Cell => UiaControlType.DataItem,
		MgSemanticRole.ComboBox => UiaControlType.ComboBox,
		MgSemanticRole.Toolbar => UiaControlType.ToolBar,
		_ => UiaControlType.Custom,
	};

	public static bool IsDialog(AccessibleNode node) => node.Item is { Role: MgSemanticRole.Dialog or MgSemanticRole.Alert };

	/// <summary>The node is chosen among others: an item of a selection, or a radio button. Null when it can't be.</summary>
	public static bool? IsSelected(AccessibleNode node)
		=> node.Item is { Role: MgSemanticRole.RadioButton } radio ? radio.Checked : node.Item?.Selected;

	/// <summary>The check state of what toggles (not a radio button's).</summary>
	public static bool? IsOn(AccessibleNode node) => node.Item is { Role: not MgSemanticRole.RadioButton } item ? item.Checked : null;

	/// <summary>The text of the Value pattern, or null without one: fields, pickers, and controls that say their value in words.</summary>
	public static string? ValueOf(AccessibleNode node) => node.Item switch
	{
		null => null,
		// Not even its length.
		{ IsPassword: true } => "",
		{ Role: MgSemanticRole.TextField or MgSemanticRole.ComboBox } item => item.Value ?? "",
		{ Value: { Length: > 0 } value } => value,
		_ => null,
	};

	public static bool HasPattern(AccessibleNode node, int pattern)
	{
		if (node.Item is not { } item)
			return false;
		return pattern switch
		{
			// What a click does has a pattern of its own when it toggles, selects or opens something; a field takes the focus.
			UiaPattern.Invoke => item.Capabilities.HasFlag(MgSemanticCapabilities.Activate) && item.Role != MgSemanticRole.TextField
				&& IsOn(node) is null && IsSelected(node) is null && item.Expanded is null,
			UiaPattern.Toggle => IsOn(node) is not null,
			UiaPattern.Value => ValueOf(node) is not null,
			UiaPattern.RangeValue => item.Range is not null,
			UiaPattern.ExpandCollapse => item.Expanded is not null,
			UiaPattern.Selection => node.HasSelection,
			UiaPattern.SelectionItem => IsSelected(node) is not null,
			UiaPattern.Grid => node.Table is not null,
			UiaPattern.GridItem => node.Cell is not null,
			UiaPattern.ScrollItem => item.IsOffscreen || item.Capabilities.HasFlag(MgSemanticCapabilities.Scroll),
			UiaPattern.Window => IsDialog(node),
			UiaPattern.Text or UiaPattern.Text2 => item.Role == MgSemanticRole.TextField,
			_ => false,
		};
	}

	/// <summary>A property's value (string, bool, int or double), or null when the node doesn't have it.</summary>
	public static object? PropertyOf(AccessibilitySnapshot snapshot, AccessibleNode node, int property)
	{
		switch (property)
		{
			case UiaProperty.ControlType:
				return ControlTypeOf(node);
			case UiaProperty.Name:
				return node.Name;
			case UiaProperty.FrameworkId:
				return FrameworkId;
		}

		// The window handle's own provider answers the rest for a window.
		if (node.Item is not { } item)
			return null;
		return property switch
		{
			UiaProperty.HasKeyboardFocus => snapshot.Focused == node.Id,
			UiaProperty.IsKeyboardFocusable => item.IsFocusable || item.IsFocused,
			UiaProperty.IsEnabled => item.Enabled,
			UiaProperty.AutomationId => item.AutomationId ?? "",
			UiaProperty.HelpText => node.Description.Length > 0 ? node.Description : item.Placeholder ?? "",
			UiaProperty.Culture => CultureOf(item.Language),
			// A layout without a name is no stop for a screen reader; what it holds is.
			UiaProperty.IsControlElement or UiaProperty.IsContentElement => item.Role != MgSemanticRole.Group || !MgAccessibility.IsStructural(item),
			UiaProperty.IsPassword => item.IsPassword,
			UiaProperty.IsOffscreen => item.IsOffscreen,
			UiaProperty.IsRequiredForForm => item.IsRequired,
			UiaProperty.IsDataValidForForm => !item.IsInvalid,
			UiaProperty.LiveSetting => (int)item.LiveSetting,
			UiaProperty.PositionInSet => item.CollectionItem?.PositionInSet,
			UiaProperty.SizeOfSet => item.CollectionItem?.SetSize,
			UiaProperty.LandmarkType => LandmarkOf(item.Landmark),
			UiaProperty.LocalizedLandmarkType => LandmarkNameOf(item.Landmark),
			// HeadingLevel_None is 80050, HeadingLevel1 to 9 follow.
			UiaProperty.HeadingLevel when item.HeadingLevel > 0 => 80050 + Math.Min(item.HeadingLevel, 9),
			UiaProperty.IsDialog => IsDialog(node),
			UiaProperty.ValueValue => ValueOf(node),
			UiaProperty.ValueIsReadOnly => ValueOf(node) is null ? null : !node.CanSetText,
			UiaProperty.RangeValueValue => item.Range?.Current,
			UiaProperty.ToggleState => IsOn(node) is { } on ? (on ? 1 : 0) : null,
			UiaProperty.ExpandCollapseState => item.Expanded is { } expanded ? (expanded ? 1 : 0) : null,
			UiaProperty.SelectionItemIsSelected => IsSelected(node),
			_ => null,
		};
	}

	static object? CultureOf(string? language)
	{
		// LOCALE_CUSTOM_UNSPECIFIED: a language Windows has no number for.
		const int unspecified = 0x1000;
		if (string.IsNullOrEmpty(language))
			return null;
		try
		{
			return CultureInfo.GetCultureInfo(language).LCID is var lcid && lcid != unspecified ? lcid : null;
		}
		catch (CultureNotFoundException)
		{
			return null;
		}
	}

	static object? LandmarkOf(MgLandmark landmark) => landmark switch
	{
		MgLandmark.None => null,
		MgLandmark.Main => 80002,
		MgLandmark.Navigation => 80003,
		MgLandmark.Search => 80004,
		_ => 80000,
	};

	/// <summary>The name of a landmark that UI Automation has no type for.</summary>
	static string? LandmarkNameOf(MgLandmark landmark) => landmark switch
	{
		MgLandmark.None or MgLandmark.Main or MgLandmark.Navigation or MgLandmark.Search => null,
		MgLandmark.ContentInfo => "content information",
		_ => landmark.ToString().ToLowerInvariant(),
	};
}
