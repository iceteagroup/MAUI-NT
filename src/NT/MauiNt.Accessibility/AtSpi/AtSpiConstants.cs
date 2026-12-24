// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.AtSpi;

/// <summary>AT-SPI2 roles (<c>AtspiRole</c>, at-spi2-core's atspi-constants.h): the ones the drawn controls have.</summary>
internal enum AtSpiRole : uint
{
	Alert = 2,
	CheckBox = 7,
	CheckMenuItem = 8,
	ComboBox = 11,
	Dialog = 16,
	Frame = 23,
	Image = 27,
	Label = 29,
	List = 31,
	ListItem = 32,
	Menu = 33,
	MenuBar = 34,
	MenuItem = 35,
	PageTab = 37,
	PageTabList = 38,
	PasswordText = 40,
	ProgressBar = 42,
	PushButton = 43,
	RadioButton = 44,
	ScrollPane = 49,
	Slider = 51,
	SpinButton = 52,
	Table = 55,
	TableCell = 56,
	Text = 61,
	ToggleButton = 62,
	ToolBar = 63,
	Unknown = 67,
	Application = 75,
	Entry = 79,
	Heading = 83,
	Link = 88,
	ListBox = 98,
	Grouping = 99,
	Landmark = 110,
}

/// <summary>AT-SPI2 states (<c>AtspiStateType</c>).</summary>
internal enum AtSpiState
{
	Active = 1,
	Busy = 3,
	Checked = 4,
	Collapsed = 5,
	Defunct = 6,
	Editable = 7,
	Enabled = 8,
	Expandable = 9,
	Expanded = 10,
	Focusable = 11,
	Focused = 12,
	Modal = 16,
	MultiLine = 17,
	Multiselectable = 18,
	Pressed = 20,
	Selectable = 22,
	Selected = 23,
	Sensitive = 24,
	Showing = 25,
	SingleLine = 26,
	Visible = 30,
	Required = 33,
	InvalidEntry = 36,
	SelectableText = 38,
	Checkable = 41,
	HasPopup = 42,
	ReadOnly = 43,
}

/// <summary>Maps the drawn scene's semantics to AT-SPI2 roles and states.</summary>
internal static class AtSpiMapping
{
	public static AtSpiRole RoleOf(AccessibleNode node) => node.Item is not { } item ? AtSpiRole.Frame : item.Role switch
	{
		MgSemanticRole.Text => AtSpiRole.Label,
		MgSemanticRole.Button => item.Checked is null ? AtSpiRole.PushButton : AtSpiRole.ToggleButton,
		MgSemanticRole.TextField when item.IsPassword => AtSpiRole.PasswordText,
		MgSemanticRole.TextField => item.IsMultiline ? AtSpiRole.Text : AtSpiRole.Entry,
		MgSemanticRole.CheckBox => AtSpiRole.CheckBox,
		// AT-SPI has a switch role since 2.56 only: older screen readers would read it as unknown.
		MgSemanticRole.Switch => AtSpiRole.ToggleButton,
		MgSemanticRole.Slider => AtSpiRole.Slider,
		MgSemanticRole.ProgressBar => AtSpiRole.ProgressBar,
		MgSemanticRole.Image => AtSpiRole.Image,
		MgSemanticRole.Header => AtSpiRole.Heading,
		MgSemanticRole.Link => AtSpiRole.Link,
		MgSemanticRole.List => node.HasSelection ? AtSpiRole.ListBox : AtSpiRole.List,
		MgSemanticRole.ListItem => AtSpiRole.ListItem,
		MgSemanticRole.Tab => AtSpiRole.PageTab,
		MgSemanticRole.TabList => AtSpiRole.PageTabList,
		MgSemanticRole.RadioButton => AtSpiRole.RadioButton,
		MgSemanticRole.Group when item.Landmark != MgLandmark.None => AtSpiRole.Landmark,
		MgSemanticRole.Group or MgSemanticRole.RadioGroup => AtSpiRole.Grouping,
		MgSemanticRole.ScrollView => AtSpiRole.ScrollPane,
		MgSemanticRole.Stepper => AtSpiRole.SpinButton,
		MgSemanticRole.MenuBar => AtSpiRole.MenuBar,
		MgSemanticRole.Menu => AtSpiRole.Menu,
		MgSemanticRole.MenuItem => item.Checked is null ? AtSpiRole.MenuItem : AtSpiRole.CheckMenuItem,
		MgSemanticRole.Dialog => AtSpiRole.Dialog,
		MgSemanticRole.Alert => AtSpiRole.Alert,
		MgSemanticRole.Grid => AtSpiRole.Table,
		MgSemanticRole.Cell => AtSpiRole.TableCell,
		MgSemanticRole.ComboBox => AtSpiRole.ComboBox,
		MgSemanticRole.Toolbar => AtSpiRole.ToolBar,
		_ => AtSpiRole.Unknown,
	};

	/// <summary>The role's name as AT-SPI spells it ("push button").</summary>
	public static string RoleName(AtSpiRole role) => Words(role.ToString(), ' ');

	/// <summary>The state's name in events ("read-only").</summary>
	public static string StateName(AtSpiState state) => Words(state.ToString(), '-');

	static string Words(string name, char separator)
		=> string.Concat(name.Select((c, i) => char.IsUpper(c) ? (i > 0 ? separator.ToString() : "") + char.ToLowerInvariant(c) : c.ToString()));

	/// <summary>The node's states as a 64-bit set (bit n is <see cref="AtSpiState"/> n).</summary>
	public static ulong StatesOf(AccessibleNode node, AccessibilitySnapshot snapshot)
	{
		ulong states = 0;
		void Set(AtSpiState state, bool on = true)
		{
			if (on)
				states |= 1UL << (int)state;
		}

		// Scrolled out of view: visible (it isn't hidden), but not showing.
		Set(AtSpiState.Visible);
		Set(AtSpiState.Showing, node.IsShown);
		if (node.Item is not { } item)
		{
			Set(AtSpiState.Enabled);
			Set(AtSpiState.Sensitive);
			Set(AtSpiState.Active, node.IsActive);
			return states;
		}

		Set(AtSpiState.Enabled, item.Enabled);
		Set(AtSpiState.Sensitive, item.Enabled);
		Set(AtSpiState.Focusable, item.IsFocusable || item.IsFocused);
		Set(AtSpiState.Focused, snapshot.Focused == node.Id);
		Set(AtSpiState.Checkable, item.Checked is not null);
		Set(AtSpiState.Checked, item.Checked == true);
		Set(AtSpiState.Pressed, item.Checked == true && RoleOf(node) == AtSpiRole.ToggleButton);
		Set(AtSpiState.Selectable, item.Selected is not null);
		Set(AtSpiState.Selected, item.Selected == true);
		Set(AtSpiState.Expandable, item.Expanded is not null);
		Set(AtSpiState.Expanded, item.Expanded == true);
		Set(AtSpiState.Collapsed, item.Expanded == false);
		Set(AtSpiState.Multiselectable, node.IsMultipleSelection);
		Set(AtSpiState.HasPopup, item.Role == MgSemanticRole.ComboBox);
		Set(AtSpiState.Busy, item.IsBusy);
		Set(AtSpiState.Modal, item.IsModal);
		Set(AtSpiState.Required, item.IsRequired);
		Set(AtSpiState.InvalidEntry, item.IsInvalid);
		if (item.Role == MgSemanticRole.TextField)
		{
			Set(AtSpiState.SelectableText);
			Set(AtSpiState.MultiLine, item.IsMultiline);
			Set(AtSpiState.SingleLine, !item.IsMultiline);
			Set(AtSpiState.Editable, node.CanSetText);
			Set(AtSpiState.ReadOnly, item.IsReadOnly);
		}
		return states;
	}

	/// <summary>The ARIA landmark's name (<c>xml-roles</c>, as browsers report it).</summary>
	public static string LandmarkName(MgLandmark landmark) => landmark.ToString().ToLowerInvariant();
}
