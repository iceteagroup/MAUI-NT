// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

// What assistive technology and automation see of a formatted text (docs/MCP.md): its paragraphs, links and copy buttons
// as parts, the controls of the application as themselves.
public abstract partial class MarkupControl
{
	/// <summary>What the content is for a screen reader.</summary>
	internal virtual MgSemanticRole CanvasRole => MgSemanticRole.Group;

	internal virtual string? CanvasLabel => null;

	/// <summary>Adds what a screen reader reads of the content.</summary>
	internal abstract void AddSemantics(List<MgVirtualSemantic> items);

	/// <summary>A part for a screen reader, or null for one that belongs to another.</summary>
	private protected virtual MgVirtualSemantic? Describe(Part part)
	{
		if (part.Key is not TextPart key)
			return new MgVirtualSemantic(MgSemanticRole.Button, part.ToolTip ?? "", part.Bounds, null) { Enabled = part.Enabled };
		if (key.Kind == "copy")
			return new MgVirtualSemantic(MgSemanticRole.Button, ModernText.CopyCode, part.Bounds, null);

		// The other lines of a link belong to its first.
		var link = key.Text.Links[key.Index];
		return key.Line > 0 ? null : new MgVirtualSemantic(MgSemanticRole.Link, link.Text, part.Bounds, null) { Hint = link.Title ?? link.Url };
	}

	/// <summary>A click on a link: its index, its text or its address.</summary>
	private protected Dictionary<string, object?> ClickLink(MarkupText text, object? what)
	{
		var wanted = System.Convert.ToString(what, CultureInfo.InvariantCulture) ?? "";
		var index = text.Links.ToList().FindIndex(l => l.Url.Equals(wanted, StringComparison.OrdinalIgnoreCase));
		if (index < 0)
			index = AutomationTools.IndexOf(text.Links, what, l => l.Text, "link");
		var link = text.Links[index];
		ClickPart(new TextPart(text, "link", index, 0), "the link " + link.Text);
		return AutomationTools.Report(("clicked", link.Text), ("url", link.Url));
	}

	/// <summary>A click on a part, scrolled into view first.</summary>
	private protected void ClickPart(object key, string what)
	{
		if (!IsEnabled)
			throw new AutomationException($"the {GetType().Name} is disabled");
		if (FindPart(key) is not { } part)
			throw new AutomationException($"{what} is not shown");
		if (!part.Enabled)
			throw new AutomationException($"{what} is disabled");
		EnsureVisible(part.Bounds);
		part.Activate();
	}
}

/// <summary>The arguments and results of the actions.</summary>
internal static class AutomationTools
{
	internal static Dictionary<string, object?> Report(params (string Key, object? Value)[] fields) => fields.ToDictionary(f => f.Key, f => f.Value);

	internal static string Text(object? value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";

	internal static object Required(IReadOnlyDictionary<string, object?> arguments, string name) => arguments.GetValueOrDefault(name) ?? throw new AutomationException($"'{name}' is needed");

	/// <summary>An item by its index or its text (exact, then in any case, then a part of it).</summary>
	internal static int IndexOf<T>(IReadOnlyList<T> items, object? value, Func<T, string> text, string kind)
	{
		var wanted = Text(value);
		foreach (var match in new Func<string, bool>[] { s => s == wanted, s => s.Equals(wanted, StringComparison.OrdinalIgnoreCase) })
		{
			for (var i = 0; i < items.Count; i++)
			{
				if (match(text(items[i])))
					return i;
			}
		}
		if (int.TryParse(wanted, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index))
			return index >= 0 && index < items.Count ? index : throw new AutomationException($"{kind} {index} is out of range ({items.Count} there)");
		for (var i = 0; i < items.Count; i++)
		{
			if (wanted.Length > 0 && text(items[i]).Contains(wanted, StringComparison.OrdinalIgnoreCase))
				return i;
		}
		throw new AutomationException($"no {kind} '{wanted}' ({string.Join(", ", items.Take(20).Select(text))})");
	}

	/// <summary>A page of rows: the columns asked for, as shown or as they are.</summary>
	internal static AutomationDataPage Page<T>(IReadOnlyList<T> items, int offset, int limit, AutomationDataOptions options, string[] columns, Func<T, object?[]> shown, Func<T, object?[]> values, Dictionary<string, object?> details)
	{
		var indexes = options.Columns is { Count: > 0 } wanted
			? wanted.Select(c => Array.FindIndex(columns, k => k.Equals(c, StringComparison.OrdinalIgnoreCase)) is var i and >= 0 ? i
				: int.TryParse(c, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n < columns.Length ? n
				: throw new AutomationException($"no column '{c}' ({string.Join(", ", columns)})")).ToArray()
			: Enumerable.Range(0, columns.Length).ToArray();
		var page = items.Skip(offset).Take(limit).ToList();
		IReadOnlyList<object?> Pick(object?[] row) => indexes.Select(i => row[i]).ToArray();
		return new AutomationDataPage(indexes.Select(i => columns[i]).ToArray(), page.Select(item => Pick(shown(item))).ToList(), items.Count)
		{
			Values = options.UnderlyingValues ? page.Select(item => Pick(values(item))).ToList() : null,
			Details = details,
		};
	}
}

public abstract partial class MarkupView : IAutomationActions, IAutomationData
{
	IEnumerable<AutomationActionInfo> IAutomationActions.GetActions() =>
	[
		new("click_link", "Clicks a link of the text (LinkClick; the application decides what opens).", [new("link", typeof(object), "The link: its index, its text or its address.")]),
		new("select_text", "Selects a text (its first occurrence) and scrolls it into view; without a text, everything.", [new("text", typeof(string), "The text to select, as it is shown.", false)]),
	];

	object? IAutomationActions.Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		EnsureLayout();
		switch (action)
		{
			case "click_link":
				return ClickLink(_content, AutomationTools.Required(arguments, "link"));
			case "select_text":
				if (!IsTextSelectionEnabled)
					throw new AutomationException("text cannot be selected (IsTextSelectionEnabled is off)");
				if (AutomationTools.Text(arguments.GetValueOrDefault("text")) is { Length: > 0 } text)
				{
					var start = PlainText.IndexOf(text, StringComparison.OrdinalIgnoreCase);
					if (start < 0)
						throw new AutomationException($"the text does not contain '{text}'");
					Select(start, text.Length);
					EnsureVisible(_content.BoundsOf(start, text.Length).FirstOrDefault());
				}
				else
					SelectAll();
				return AutomationTools.Report(("selected", SelectedText));
			default:
				throw new AutomationException($"unknown action '{action}'");
		}
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit) => ((IAutomationData)this).GetData(offset, limit, new AutomationDataOptions());

	AutomationDataPage IAutomationData.GetData(int offset, int limit, AutomationDataOptions options) =>
		AutomationTools.Page(PlainText.Split('\n'), offset, limit, options, ["Text"], line => [line], line => [line], new()
		{
			["kind"] = "formatted text",
			["links"] = _content.Links.Select(l => new Dictionary<string, object?> { ["text"] = l.Text, ["url"] = l.Url }).ToArray(),
			["selected"] = SelectedText,
		});

	// Screen readers read the paragraphs, and the links and buttons after the paragraph they are in.
	internal override void AddSemantics(List<MgVirtualSemantic> items)
	{
		EnsureLayout();
		var others = Parts.Select(Describe).OfType<MgVirtualSemantic>().ToList();
		var start = 0;
		foreach (var line in _content.Text.Split('\n'))
		{
			if (!string.IsNullOrWhiteSpace(line))
			{
				var bounds = _content.BoundsOf(start, line.Length).Aggregate(default(Rect), MarkupText.Union);
				items.Add(new MgVirtualSemantic(MgSemanticRole.Text, line.Replace('\t', ' '), bounds, null));
				items.AddRange(others.Where(p => p.Bounds.Y < bounds.Bottom));
				others.RemoveAll(p => p.Bounds.Y < bounds.Bottom);
			}
			start += line.Length + 1;
		}
		items.AddRange(others);
	}
}
