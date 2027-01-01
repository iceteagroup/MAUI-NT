// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Drawing;
using System.Globalization;
using MauiNt.Platform;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.Mobile;

/// <summary>Maps the drawn scene's semantics to the nodes that the Android and iOS backends show to TalkBack and VoiceOver.</summary>
internal static class MobileMapping
{
	/// <summary>The node for an item. <paramref name="idOf"/> gives an item's number; <paramref name="flat"/>: scroll views aren't nodes (iOS).</summary>
	public static MobileAccessibilityNode NodeOf(AccessibilitySnapshot snapshot, AccessibleNode node, bool flat, Func<string, int> idOf)
	{
		var item = node.Item!;
		var isField = item.Role == MgSemanticRole.TextField;
		return new MobileAccessibilityNode
		{
			Id = idOf(node.Id),
			ParentId = snapshot.Get(node.ParentId) is { IsWindow: false } parent ? idOf(parent.Id) : 0,
			Children = node.Children.Select(idOf).ToArray(),
			Role = RoleOf(item),
			Label = item.Label,
			Value = ValueOf(item),
			Hint = item.Hint,
			Error = item.ErrorText,
			Placeholder = isField && item.TextLength == 0 && item.Placeholder != item.Label ? item.Placeholder : null,
			AutomationId = string.IsNullOrEmpty(item.AutomationId) ? null : item.AutomationId,
			Text = item.Role is MgSemanticRole.TextField or MgSemanticRole.Text or MgSemanticRole.Header ? node.Text : null,
			SelectionStart = item.TextSelection?.Start ?? 0,
			SelectionEnd = item.TextSelection is { } selection ? selection.Start + selection.Length : 0,
			Bounds = new RectangleF((float)node.Bounds.X, (float)node.Bounds.Y, (float)node.Bounds.Width, (float)node.Bounds.Height),
			IsStop = IsStop(item),
			IsOffscreen = item.IsOffscreen,
			IsEnabled = item.Enabled,
			IsFocusable = item.IsFocusable,
			IsFocused = snapshot.Focused == node.Id,
			IsChecked = item.Checked,
			IsSelected = item.Role == MgSemanticRole.RadioButton ? null : item.Selected,
			IsExpanded = item.Expanded,
			IsPassword = item.IsPassword,
			IsMultiline = item.IsMultiline,
			IsRequired = item.IsRequired,
			IsBusy = item.IsBusy,
			HeadingLevel = item.Role == MgSemanticRole.Header ? Math.Max(1, item.HeadingLevel) : item.HeadingLevel,
			Range = item.Range is { } range ? (range.Minimum, range.Maximum, range.Current) : null,
			Collection = item.Collection is { } c && item.Role is MgSemanticRole.List or MgSemanticRole.Grid
				? (c.RowCount, c.ColumnCount, c.SelectionMode == MgSemanticSelectionMode.Multiple) : null,
			CollectionItem = item.CollectionItem is { } place ? place.Row >= 0 ? (place.Row, Math.Max(0, place.Column)) : (place.Index, 0) : null,
			LiveRegion = (int)item.LiveSetting,
			Actions = ActionsOf(node, flat),
			CustomActions = item.Enabled ? item.CustomActions.Select(a => a.Label).ToArray() : [],
		};
	}

	static MobileAccessibilityRole RoleOf(MgSemanticNode item) => item.Role switch
	{
		MgSemanticRole.Text => MobileAccessibilityRole.Text,
		MgSemanticRole.Header => MobileAccessibilityRole.Header,
		MgSemanticRole.Button => MobileAccessibilityRole.Button,
		MgSemanticRole.Link => MobileAccessibilityRole.Link,
		MgSemanticRole.TextField => item.Landmark == MgLandmark.Search ? MobileAccessibilityRole.SearchField : MobileAccessibilityRole.TextField,
		MgSemanticRole.CheckBox => MobileAccessibilityRole.CheckBox,
		MgSemanticRole.Switch => MobileAccessibilityRole.Switch,
		MgSemanticRole.RadioButton => MobileAccessibilityRole.RadioButton,
		MgSemanticRole.Slider => MobileAccessibilityRole.Slider,
		MgSemanticRole.Stepper => MobileAccessibilityRole.Stepper,
		MgSemanticRole.ProgressBar => MobileAccessibilityRole.ProgressBar,
		MgSemanticRole.Image => MobileAccessibilityRole.Image,
		MgSemanticRole.ComboBox => MobileAccessibilityRole.ComboBox,
		MgSemanticRole.Tab => MobileAccessibilityRole.Tab,
		MgSemanticRole.TabList => MobileAccessibilityRole.TabList,
		MgSemanticRole.MenuItem => MobileAccessibilityRole.MenuItem,
		MgSemanticRole.List or MgSemanticRole.Menu or MgSemanticRole.MenuBar => MobileAccessibilityRole.List,
		MgSemanticRole.ListItem or MgSemanticRole.Cell => MobileAccessibilityRole.ListItem,
		MgSemanticRole.Grid => MobileAccessibilityRole.Grid,
		MgSemanticRole.ScrollView => MobileAccessibilityRole.ScrollView,
		MgSemanticRole.Dialog or MgSemanticRole.Alert => MobileAccessibilityRole.Dialog,
		MgSemanticRole.Group or MgSemanticRole.RadioGroup or MgSemanticRole.Toolbar => MobileAccessibilityRole.Group,
		_ => MobileAccessibilityRole.Other,
	};

	/// <summary>
	/// The cursor stops at items, and at a layout that the application named or made tappable. What only holds items (a
	/// list, a menu, a dialog, a bar) is passed over: the items say where they are.
	/// </summary>
	static bool IsStop(MgSemanticNode item)
		=> !MgAccessibility.IsContainer(item.Role)
			|| item.Capabilities.HasFlag(MgSemanticCapabilities.Activate)
			|| (item.Role is MgSemanticRole.Group or MgSemanticRole.RadioGroup && !MgAccessibility.IsStructural(item));

	static string? ValueOf(MgSemanticNode item)
	{
		if (item.Role == MgSemanticRole.TextField)
			return null;
		if (!string.IsNullOrEmpty(item.Value))
			return item.Value;
		// As the systems' own controls say it: how far a slider is, and what a stepper counts to.
		return item.Range is not { } range ? null
			: item.Role == MgSemanticRole.Stepper ? range.Current.ToString("0.##", CultureInfo.CurrentCulture)
			: item.RangeFraction?.ToString("P0", CultureInfo.CurrentCulture);
	}

	static MobileAccessibilityActions ActionsOf(AccessibleNode node, bool flat)
	{
		var item = node.Item!;
		var actions = MobileAccessibilityActions.None;
		void Add(bool condition, MobileAccessibilityActions action) => actions |= condition ? action : 0;
		bool Has(MgSemanticCapabilities capability) => item.Capabilities.HasFlag(capability);

		if (item.Enabled)
		{
			Add(Has(MgSemanticCapabilities.Activate), MobileAccessibilityActions.Activate);
			Add(item.IsFocusable && !item.IsFocused, MobileAccessibilityActions.Focus);
			Add(item.IsFocusable && item.IsFocused, MobileAccessibilityActions.ClearFocus);
			Add(Has(MgSemanticCapabilities.Increment), MobileAccessibilityActions.Increment);
			Add(Has(MgSemanticCapabilities.Decrement), MobileAccessibilityActions.Decrement);
			Add(Has(MgSemanticCapabilities.ShowMenu), MobileAccessibilityActions.ShowMenu);
			Add(item.Expanded == false, MobileAccessibilityActions.Expand);
			Add(item.Expanded == true, MobileAccessibilityActions.Collapse);
			Add(node.CanSetText, MobileAccessibilityActions.SetText);
			Add(item.Range is not null && item.Role is MgSemanticRole.Slider or MgSemanticRole.Stepper, MobileAccessibilityActions.SetValue);
		}
		Add(Has(MgSemanticCapabilities.Dismiss), MobileAccessibilityActions.Dismiss);
		Add(item.IsOffscreen || Has(MgSemanticCapabilities.Scroll), MobileAccessibilityActions.ShowOnScreen);
		if (flat)
			Add(Has(MgSemanticCapabilities.Scroll), MobileAccessibilityActions.ScrollForward | MobileAccessibilityActions.ScrollBackward | MobileAccessibilityActions.ScrollLeft | MobileAccessibilityActions.ScrollRight);
		else
		{
			Add(item.Scroll.HasFlag(MgSemanticScroll.Forward), MobileAccessibilityActions.ScrollForward);
			Add(item.Scroll.HasFlag(MgSemanticScroll.Backward), MobileAccessibilityActions.ScrollBackward);
		}
		return actions;
	}

	/// <summary>The node says something else now.</summary>
	public static bool SaysSomethingElse(MobileAccessibilityNode a, MobileAccessibilityNode b)
		=> a.Label != b.Label || a.Value != b.Value || a.Text != b.Text || a.Hint != b.Hint || a.Error != b.Error || a.Placeholder != b.Placeholder
			|| a.SelectionStart != b.SelectionStart || a.SelectionEnd != b.SelectionEnd || a.IsEnabled != b.IsEnabled || a.IsChecked != b.IsChecked
			|| a.IsSelected != b.IsSelected || a.IsExpanded != b.IsExpanded || a.IsBusy != b.IsBusy || a.IsRequired != b.IsRequired
			|| a.Range != b.Range || a.Role != b.Role || a.HeadingLevel != b.HeadingLevel || a.Collection != b.Collection
			|| a.CollectionItem != b.CollectionItem || a.Actions != b.Actions || !a.CustomActions.SequenceEqual(b.CustomActions);
}
