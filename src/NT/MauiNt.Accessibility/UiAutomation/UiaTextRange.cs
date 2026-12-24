// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility.UiAutomation;

/// <summary>
/// A range of a field's text. Positions are UTF-16 indexes, kept inside the text as it is now; a password's text is bullets.
/// </summary>
[GeneratedComClass]
[SupportedOSPlatform("windows")]
internal sealed partial class UiaTextRange(UiaNode owner, int start, int end) : ITextRangeProvider
{
	// TextPatternRangeEndpoint.
	const int StartPoint = 0;

	const int IsReadOnlyAttribute = 40015;

	int _start = start;
	int _end = end;

	UiaBridge Bridge => owner.Bridge;

	(AccessibleNode Node, string Text, int Start, int End) Read()
	{
		var node = owner.Node;
		var text = node.Text ?? "";
		var from = Math.Clamp(_start, 0, text.Length);
		return (node, text, from, Math.Clamp(_end, from, text.Length));
	}

	UiaTextRange Other(ITextRangeProvider? range)
		=> range is UiaTextRange other && other.Owner.Id == owner.Id ? other : throw new ArgumentException("The range is another element's.");

	UiaNode Owner => owner;

	/// <summary>TextUnit: Character, Format, Word, Line, Paragraph, Page, Document. The text has one format and one page.</summary>
	static MgTextGranularity UnitOf(int unit) => unit switch
	{
		0 => MgTextGranularity.Character,
		2 => MgTextGranularity.Word,
		3 => MgTextGranularity.Line,
		4 => MgTextGranularity.Paragraph,
		_ => MgTextGranularity.Document,
	};

	// ── Units ───────────────────────────────────────────────────────────────

	/// <summary>The end is a line of its own, an empty one, after a line break.</summary>
	static bool HasEmptyLastLine(string text, MgTextGranularity unit)
		=> unit is MgTextGranularity.Line or MgTextGranularity.Paragraph && text.Length > 0 && text[^1] is '\n' or '\u2029';

	(int Start, int End) UnitAt(AccessibleNode node, string text, int index, MgTextGranularity unit)
		=> index == text.Length && (text.Length == 0 || HasEmptyLastLine(text, unit)) ? (index, index) : Bridge.Boundary(node, text, index, unit);

	int Next(AccessibleNode node, string text, int index, MgTextGranularity unit)
		=> index >= text.Length ? text.Length : Math.Clamp(UnitAt(node, text, index, unit).End, index + 1, text.Length);

	int Previous(AccessibleNode node, string text, int index, MgTextGranularity unit)
		=> index <= 0 ? 0 : Math.Clamp(Bridge.Boundary(node, text, index - 1, unit).Start, 0, index - 1);

	/// <summary>Moves a position over units; returns where it is and how many units it moved (negative: backward).</summary>
	(int Index, int Moved) MoveIndex(AccessibleNode node, string text, int index, MgTextGranularity unit, int count)
	{
		var moved = 0;
		while (moved != count)
		{
			var next = count > 0 ? Next(node, text, index, unit) : Previous(node, text, index, unit);
			if (next == index)
				break;
			index = next;
			moved += Math.Sign(count);
		}
		return (index, moved);
	}

	// ── ITextRangeProvider ──────────────────────────────────────────────────

	ITextRangeProvider ITextRangeProvider.Clone() => new UiaTextRange(owner, _start, _end);

	bool ITextRangeProvider.Compare(ITextRangeProvider? range)
		=> range is UiaTextRange other && other.Owner.Id == owner.Id && other.Read() is var theirs && Read() is var ours && (theirs.Start, theirs.End) == (ours.Start, ours.End);

	int ITextRangeProvider.CompareEndpoints(int endpoint, ITextRangeProvider? targetRange, int targetEndpoint)
		=> Endpoint(endpoint) - Other(targetRange).Endpoint(targetEndpoint);

	int Endpoint(int endpoint) => Read() is var range && endpoint == StartPoint ? range.Start : range.End;

	/// <summary>Moves an endpoint; the other one goes with it when it would be on the wrong side.</summary>
	void SetEndpoint(int endpoint, int index)
	{
		var (_, _, from, to) = Read();
		(_start, _end) = endpoint == StartPoint ? (index, Math.Max(index, to)) : (Math.Min(index, from), index);
	}

	void ITextRangeProvider.ExpandToEnclosingUnit(int unit)
	{
		var (node, text, from, _) = Read();
		(_start, _end) = UnitAt(node, text, from, UnitOf(unit));
	}

	ITextRangeProvider? ITextRangeProvider.FindAttribute(int attributeId, ComVariant value, bool backward) => null;

	ITextRangeProvider? ITextRangeProvider.FindText(string? text, bool backward, bool ignoreCase)
	{
		if (string.IsNullOrEmpty(text))
			throw new ArgumentException("There is no text to find.");
		var (_, all, from, to) = Read();
		var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
		var index = backward ? all[from..to].LastIndexOf(text, comparison) : all[from..to].IndexOf(text, comparison);
		return index < 0 ? null : new UiaTextRange(owner, from + index, from + index + text.Length);
	}

	ComVariant ITextRangeProvider.GetAttributeValue(int attributeId)
	{
		if (attributeId == IsReadOnlyAttribute)
			return ComVariant.Create(!owner.Node.CanSetText);
		Marshal.ThrowExceptionForHR(UiaNative.UiaGetReservedNotSupportedValue(out var unsupported));
		return ComVariant.CreateRaw(VarEnum.VT_UNKNOWN, unsupported);
	}

	/// <summary>A rectangle (left, top, width, height) per line, of what is in view.</summary>
	nint ITextRangeProvider.GetBoundingRectangles()
	{
		var (node, text, from, to) = Read();
		if (from == to || !node.IsShown)
			return UiaNative.ArrayOf(Array.Empty<double>());
		var rectangles = Bridge.OnUiThread(
			() => AccessibilityBridge.Services(node, text)?.GetRangeRects(from, to - from).Select(r => AccessibilityBridge.ToScreen(node, r).Intersect(node.Bounds)).ToArray() ?? [], []);
		return UiaNative.ArrayOf(rectangles.Where(r => r.Width > 0 && r.Height > 0).SelectMany(r => new[] { r.X, r.Y, r.Width, r.Height }).ToArray());
	}

	IRawElementProviderSimple ITextRangeProvider.GetEnclosingElement() => owner;

	string ITextRangeProvider.GetText(int maxLength)
	{
		var (_, text, from, to) = Read();
		return text.Substring(from, maxLength < 0 ? to - from : Math.Min(maxLength, to - from));
	}

	int ITextRangeProvider.Move(int unit, int count)
	{
		var (node, text, from, to) = Read();
		if (count == 0)
			return 0;
		var granularity = UnitOf(unit);
		if (from == to)
		{
			(_start, var steps) = MoveIndex(node, text, from, granularity, count);
			_end = _start;
			return steps;
		}

		// A range goes to the start of its unit, over the units, and takes the unit it is in then. The end isn't in one.
		var (index, moved) = MoveIndex(node, text, UnitAt(node, text, from, granularity).Start, granularity, count);
		if (count > 0 && moved > 0 && index == text.Length && !HasEmptyLastLine(text, granularity))
		{
			index = Previous(node, text, index, granularity);
			moved--;
		}
		(_start, _end) = UnitAt(node, text, index, granularity);
		return moved;
	}

	int ITextRangeProvider.MoveEndpointByUnit(int endpoint, int unit, int count)
	{
		var (node, text, from, to) = Read();
		var (index, moved) = MoveIndex(node, text, endpoint == StartPoint ? from : to, UnitOf(unit), count);
		SetEndpoint(endpoint, index);
		return moved;
	}

	void ITextRangeProvider.MoveEndpointByRange(int endpoint, ITextRangeProvider? targetRange, int targetEndpoint)
		=> SetEndpoint(endpoint, Other(targetRange).Endpoint(targetEndpoint));

	void ITextRangeProvider.Select()
	{
		var (node, _, from, to) = Read();
		if (node.Item?.TextSelection is null)
			throw new InvalidOperationException();
		Bridge.Post(node, () => AccessibilityBridge.SetSelection(node, from, to));
	}

	// The field has one selection.
	void ITextRangeProvider.AddToSelection() => throw new InvalidOperationException();

	void ITextRangeProvider.RemoveFromSelection() => throw new InvalidOperationException();

	void ITextRangeProvider.ScrollIntoView(bool alignToTop) => Bridge.Do(owner.Node, MgSemanticAction.ShowOnScreen);

	nint ITextRangeProvider.GetChildren() => UiaNative.ArrayOf(Array.Empty<object>());
}
