// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Text;
using Microsoft.Maui;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Application = Microsoft.Maui.Controls.Application;
using Window = Microsoft.Maui.Controls.Window;

namespace MauiNt.Automation;

/// <summary>MAUI NT: what an <see cref="AccessibilityAudit"/> checks.</summary>
public enum AccessibilityRule
{
	/// <summary>An interactive element has no accessible name (WCAG 4.1.2): a screen reader announces only its role.</summary>
	MissingName,

	/// <summary>Text has less contrast with its background than WCAG 1.4.3 (AA) asks: 4.5:1, or 3:1 for large text.</summary>
	LowContrast,

	/// <summary>A pointer target is smaller than 24 by 24 (WCAG 2.5.8, AA).</summary>
	SmallTarget,

	/// <summary>An enabled interactive element cannot be reached with the Tab key (WCAG 2.1.1).</summary>
	NotKeyboardReachable,

	/// <summary>An image has no text alternative (WCAG 1.1.1): no semantic description.</summary>
	ImageWithoutText,
}

/// <summary>MAUI NT: how serious an <see cref="AccessibilityIssue"/> is.</summary>
public enum AccessibilitySeverity
{
	/// <summary>Fails the WCAG criterion.</summary>
	Error,

	/// <summary>Probably fails it; check by hand (the audit cannot see every exception the criterion allows).</summary>
	Warning,
}

/// <summary>MAUI NT: a problem an <see cref="AccessibilityAudit"/> found.</summary>
/// <param name="Rule">The rule.</param>
/// <param name="Severity">How serious it is.</param>
/// <param name="Element">The element.</param>
/// <param name="Path">The names (or types) of the element and its parents, from the page: <c>MainPage/Grid/SaveButton</c>.</param>
/// <param name="Message">What is wrong and how to fix it.</param>
public sealed record AccessibilityIssue(AccessibilityRule Rule, AccessibilitySeverity Severity, Element Element, string Path, string Message);

/// <summary>MAUI NT: what an <see cref="AccessibilityAudit"/> checks, and its thresholds.</summary>
public sealed class AccessibilityAuditOptions
{
	/// <summary>The rules to check (default: all).</summary>
	public ISet<AccessibilityRule> Rules { get; init; } = new HashSet<AccessibilityRule>(Enum.GetValues<AccessibilityRule>());

	/// <summary>The contrast normal text needs (default 4.5, WCAG AA; 7 for AAA).</summary>
	public double MinimumContrast { get; init; } = 4.5;

	/// <summary>The contrast large text needs: 24 or more, or bold 18.66 or more (default 3, WCAG AA).</summary>
	public double MinimumLargeTextContrast { get; init; } = 3;

	/// <summary>The smallest width and height of a pointer target (default 24, WCAG 2.5.8; 44 for 2.5.5).</summary>
	public double MinimumTargetSize { get; init; } = 24;

	/// <summary>Whether to check elements that are not visible (default false).</summary>
	public bool IncludeHidden { get; init; }
}

/// <summary>
/// MAUI NT: checks a page (or any element) for common accessibility problems: interactive elements without an accessible
/// name, text with too little contrast, pointer targets that are too small, elements the keyboard cannot reach and
/// images without a text alternative. The checks follow WCAG 2.2 AA; run them in a UI test, or ask the MCP agent's
/// <c>audit</c> tool (docs/MCP.md).
/// </summary>
/// <example>
/// <code>
/// foreach (var issue in AccessibilityAudit.Run(page))
///     Console.WriteLine($"{issue.Severity} {issue.Rule} {issue.Path}: {issue.Message}");
/// </code>
/// </example>
public static class AccessibilityAudit
{
	/// <summary>Checks <paramref name="root"/> and everything under it.</summary>
	/// <param name="root">A page, layout or view.</param>
	/// <param name="options">What to check (default: every rule, AA thresholds).</param>
	/// <returns>The problems found, in tree order.</returns>
	public static IReadOnlyList<AccessibilityIssue> Run(Element root, AccessibilityAuditOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(root);
		options ??= new AccessibilityAuditOptions();
		var issues = new List<AccessibilityIssue>();
		Visit(root, options, issues);
		return issues;
	}

	/// <summary>The WCAG contrast ratio of two colors, from 1 (none) to 21 (black on white). Alpha is ignored.</summary>
	public static double ContrastRatio(Color a, Color b)
	{
		ArgumentNullException.ThrowIfNull(a);
		ArgumentNullException.ThrowIfNull(b);
		double la = Luminance(a), lb = Luminance(b);
		return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
	}

	static void Visit(Element element, AccessibilityAuditOptions options, List<AccessibilityIssue> issues)
	{
		if (element is VisualElement visual && !options.IncludeHidden && !visual.IsVisible)
			return;
		Check(element, options, issues);
		foreach (var child in ((IVisualTreeElement)element).GetVisualChildren().OfType<Element>())
			Visit(child, options, issues);
	}

	static void Check(Element element, AccessibilityAuditOptions options, List<AccessibilityIssue> issues)
	{
		var rules = options.Rules;
		var interactive = IsInteractive(element);

		if (interactive && rules.Contains(AccessibilityRule.MissingName) && string.IsNullOrWhiteSpace(NameOf(element)))
		{
			Add(issues, AccessibilityRule.MissingName, AccessibilitySeverity.Error, element,
				$"{element.GetType().Name} has no accessible name: set its text or SemanticProperties.Description.");
		}

		if (element is Image image && rules.Contains(AccessibilityRule.ImageWithoutText)
			&& image.Source is not null
			&& string.IsNullOrWhiteSpace(SemanticProperties.GetDescription(image))
			&& AutomationProperties.GetIsInAccessibleTree(image) != false)
		{
			Add(issues, AccessibilityRule.ImageWithoutText, AccessibilitySeverity.Warning, image,
				"The image has no text alternative: set SemanticProperties.Description, or AutomationProperties.IsInAccessibleTree=\"False\" if it is decorative.");
		}

		if (interactive && element is VisualElement { IsEnabled: true } target)
		{
			if (rules.Contains(AccessibilityRule.NotKeyboardReachable) && !MgSemanticProperties.GetIsTabStop(target))
			{
				Add(issues, AccessibilityRule.NotKeyboardReachable, AccessibilitySeverity.Error, target,
					$"{target.GetType().Name} cannot be reached with the Tab key (MgSemanticProperties.IsTabStop is false).");
			}

			if (rules.Contains(AccessibilityRule.SmallTarget) && target.Width > 0 && target.Height > 0
				&& (target.Width < options.MinimumTargetSize || target.Height < options.MinimumTargetSize))
			{
				Add(issues, AccessibilityRule.SmallTarget, AccessibilitySeverity.Warning, target,
					$"{target.GetType().Name} is {target.Width:0.#} by {target.Height:0.#}, smaller than {options.MinimumTargetSize:0.#} by {options.MinimumTargetSize:0.#}: make it larger, or leave space around it.");
			}
		}

		if (rules.Contains(AccessibilityRule.LowContrast) && TextColorOf(element) is { } text && !string.IsNullOrEmpty(TextOf(element)))
		{
			var (background, assumed) = BackgroundOf(element);
			var ratio = ContrastRatio(Blend(text, background), background);
			var size = FontOf(element, out var bold);
			var large = size >= 24 || (bold && size >= 18.66);
			var needed = large ? options.MinimumLargeTextContrast : options.MinimumContrast;
			if (ratio < needed)
			{
				Add(issues, AccessibilityRule.LowContrast, assumed ? AccessibilitySeverity.Warning : AccessibilitySeverity.Error, element,
					$"Text contrast is {ratio:0.##}:1, below {needed:0.#}:1{(large ? " for large text" : "")} ({text.ToArgbHex()} on {background.ToArgbHex()}{(assumed ? ", the theme's page background" : "")}).");
			}
		}
	}

	static bool IsInteractive(Element element) => element is Button or ImageButton or Entry or Editor or SearchBar or Picker
		or DatePicker or TimePicker or CheckBox or Switch or Slider or Stepper or RadioButton;

	static string? NameOf(Element element)
	{
		if (SemanticProperties.GetDescription(element) is { Length: > 0 } description)
			return description;
#pragma warning disable CS0618 // AutomationProperties.Name and LabeledBy are obsolete but still read by MAUI's platforms.
		if (AutomationProperties.GetName(element) is { Length: > 0 } name)
			return name;
		if (AutomationProperties.GetLabeledBy(element) is { } label && TextOf(label) is { Length: > 0 } labelText)
			return labelText;
#pragma warning restore CS0618
		return element switch
		{
			Button button => button.Text,
			RadioButton radio => radio.Content as string,
			Entry entry => entry.Placeholder,
			Editor editor => editor.Placeholder,
			SearchBar search => search.Placeholder,
			Picker picker => picker.Title,
			_ => null,
		};
	}

	static string? TextOf(Element element) => element switch
	{
		Label label => label.FormattedText is { Spans.Count: > 0 } formatted ? string.Concat(formatted.Spans.Select(s => s.Text)) : label.Text,
		Button button => button.Text,
		InputView input => input.Text,
		_ => null,
	};

	static Color? TextColorOf(Element element) => element switch
	{
		Label label => label.TextColor,
		Button button => button.TextColor,
		InputView input => input.TextColor,
		_ => null,
	};

	static double FontOf(Element element, out bool bold)
	{
		(double size, FontAttributes attributes) = element switch
		{
			Label label => (label.FontSize, label.FontAttributes),
			Button button => (button.FontSize, button.FontAttributes),
			Entry entry => (entry.FontSize, entry.FontAttributes),
			Editor editor => (editor.FontSize, editor.FontAttributes),
			_ => (14d, FontAttributes.None),
		};
		bold = attributes.HasFlag(FontAttributes.Bold);
		return size;
	}

	/// <summary>The color behind an element: the nearest opaque background up the tree, else the theme's page background.</summary>
	static (Color Color, bool Assumed) BackgroundOf(Element element)
	{
		for (var e = element; e is not null; e = e.Parent)
		{
			if (e is VisualElement visual)
			{
				var color = visual.Background is SolidColorBrush { Color: { } brush } ? brush : visual.BackgroundColor;
				if (color is { Alpha: > 0.99f })
					return (color, false);
			}
			if (e is Border { Background: SolidColorBrush { Color: { Alpha: > 0.99f } border } })
				return (border, false);
		}
		var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
		return (dark ? Color.FromRgb(0x1E, 0x20, 0x26) : Colors.White, true);
	}

	static Color Blend(Color top, Color under) => top.Alpha >= 1 ? top : new Color(
		top.Red * top.Alpha + under.Red * (1 - top.Alpha),
		top.Green * top.Alpha + under.Green * (1 - top.Alpha),
		top.Blue * top.Alpha + under.Blue * (1 - top.Alpha));

	static double Luminance(Color c) => 0.2126 * Channel(c.Red) + 0.7152 * Channel(c.Green) + 0.0722 * Channel(c.Blue);

	static double Channel(float v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);

	static void Add(List<AccessibilityIssue> issues, AccessibilityRule rule, AccessibilitySeverity severity, Element element, string message)
		=> issues.Add(new AccessibilityIssue(rule, severity, element, PathOf(element), message));

	static string PathOf(Element element)
	{
		var parts = new List<string>();
		for (var e = element; e is not null and not Application; e = e.Parent)
		{
			if (e is Window)
				break;
			parts.Add(!string.IsNullOrEmpty(e.StyleId) ? e.StyleId : !string.IsNullOrEmpty(e.AutomationId) ? e.AutomationId : e.GetType().Name);
		}
		parts.Reverse();
		return new StringBuilder().AppendJoin('/', parts).ToString();
	}
}
