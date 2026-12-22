using Microsoft.Maui.Controls;

namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>
/// Attached properties for text that is read and not typed: whether the pointer selects it, and how far a selection runs.
/// </summary>
/// <example>
/// <code>
/// MgText.SetIsSelectable(paragraph, true);        // a Label, with one style or with spans
/// MgText.SetIsSelectionScope(conversation, true); // a drag runs over all the selectable labels in it
/// </code>
/// </example>
/// <remarks>
/// A drag with the mouse or a pen selects by character, a double click a word and a triple click the whole label, and each goes on in
/// that unit when it is dragged. Shift and a click extend. Ctrl+C (⌘C) copies, Ctrl+A selects all of the scope, Escape or a press
/// elsewhere lets go; a secondary click on what is selected shows Copy and Select All. A touch scrolls, as it did.
/// </remarks>
public static class MgText
{
	/// <summary>Whether the text of a <see cref="Label"/> can be selected with the pointer and copied. False by default, as in .NET MAUI.</summary>
	public static readonly BindableProperty IsSelectableProperty =
		BindableProperty.CreateAttached("IsSelectable", typeof(bool), typeof(MgText), false, propertyChanged: static (bindable, _, _) =>
			(bindable as Label)?.Handler?.UpdateValue("IsSelectable"));

	/// <summary>
	/// Whether one selection runs over all the selectable labels inside this view, in reading order. Without a scope around it a label is
	/// one of its own. The nearest scope counts.
	/// </summary>
	public static readonly BindableProperty IsSelectionScopeProperty =
		BindableProperty.CreateAttached("IsSelectionScope", typeof(bool), typeof(MgText), false);

	public static bool GetIsSelectable(BindableObject obj) => (bool)obj.GetValue(IsSelectableProperty);
	public static void SetIsSelectable(BindableObject obj, bool value) => obj.SetValue(IsSelectableProperty, value);
	public static bool GetIsSelectionScope(BindableObject obj) => (bool)obj.GetValue(IsSelectionScopeProperty);
	public static void SetIsSelectionScope(BindableObject obj, bool value) => obj.SetValue(IsSelectionScopeProperty, value);
}
