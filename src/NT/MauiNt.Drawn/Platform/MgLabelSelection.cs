using System.Text;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>
/// The selection over a window's selectable labels (<see cref="MgText"/>): from a place in one label to a place in the same or
/// another label of its scope. A window has one, so a selection that begins lets go of the one before it.
/// </summary>
internal sealed class MgLabelSelection
{
	MgView? _scope;
	MgLabelView? _anchor;
	(int Start, int End) _anchorUnit;
	MgLabelView? _end;
	int _endIndex;
	MgTextGranularity _unit = MgTextGranularity.Character;
	Dictionary<MgLabelView, (int Start, int End)> _ranges = new();
	List<MgLabelView> _order = new();

	public bool IsEmpty => _ranges.Count == 0;

	/// <summary>What is selected of <paramref name="label"/>; an empty range when nothing is.</summary>
	public (int Start, int End) RangeOf(MgLabelView label) => _ranges.GetValueOrDefault(label);

	/// <summary>A press in a label: the selection starts there, or runs there when <paramref name="extend"/> is set and one exists.</summary>
	public void Begin(MgLabelView label, int index, int clicks, bool extend)
	{
		var scope = ScopeOf(label);
		if (extend && _anchor is not null && _scope == scope)
		{
			ExtendTo(label, index);
			return;
		}

		_scope = scope;
		_anchor = label;
		_unit = clicks switch { 1 => MgTextGranularity.Character, 2 => MgTextGranularity.Word, _ => MgTextGranularity.Document };
		_anchorUnit = UnitAt(label, index);
		ExtendTo(label, index);
	}

	/// <summary>The pointer moved with the button held: the selection runs to the selectable text nearest to it.</summary>
	public void DragTo(Point window)
	{
		if (_scope is null || _anchor is null)
			return;
		var nearest = Labels(_scope).MinBy(label => Distance(label.BoundsInRoot(), window));
		if (nearest is not null)
			ExtendTo(nearest, ((IMgSemanticText)nearest).GetOffsetAtPoint(window));
	}

	public void SelectAll(MgLabelView label)
	{
		_scope = ScopeOf(label);
		var labels = Labels(_scope);
		if (labels.Count == 0)
			return;
		_unit = MgTextGranularity.Character;
		_anchor = labels[0];
		_anchorUnit = (0, 0);
		ExtendTo(labels[^1], labels[^1].Text.Length);
	}

	public void Clear()
	{
		_scope = null;
		_anchor = _end = null;
		Take(new(), new());
	}

	/// <summary>A label's text changed. Text that is only written on keeps what is selected in it; any other change lets go.</summary>
	public void TextChanged(MgLabelView label, string before)
	{
		if ((_ranges.ContainsKey(label) || label == _anchor || label == _end) && !label.Text.StartsWith(before, StringComparison.Ordinal))
			Clear();
	}

	/// <summary>A label left the window: a selection that has text of it, or starts or ends in it, is let go.</summary>
	public void Forget(MgLabelView label)
	{
		if (_ranges.ContainsKey(label) || label == _anchor || label == _end)
			Clear();
	}

	/// <summary>The selected text: labels that stand side by side are parted by a tab, the others by a new line.</summary>
	public string Text
	{
		get
		{
			var text = new StringBuilder();
			MgLabelView? previous = null;
			foreach (var label in _order)
			{
				var (start, end) = _ranges[label];
				if (previous is not null)
				{
					var (above, here) = (previous.BoundsInRoot(), label.BoundsInRoot());
					text.Append(here.Top < above.Bottom - 1 && here.Left >= above.Right - 1 ? "\t" : "\n");
				}
				text.Append(label.Text, start, end - start);
				previous = label;
			}
			return text.ToString();
		}
	}

	void ExtendTo(MgLabelView label, int index)
	{
		if (_anchor is null || _scope is null)
			return;
		_end = label;
		_endIndex = Math.Clamp(index, 0, label.Text.Length);

		var labels = Labels(_scope);
		var from = labels.IndexOf(_anchor);
		var to = labels.IndexOf(label);
		if (from < 0 || to < 0)
		{
			Clear();
			return;
		}

		var unit = _unit == MgTextGranularity.Character ? (Start: _endIndex, End: _endIndex) : UnitAt(label, _endIndex);
		var ranges = new Dictionary<MgLabelView, (int Start, int End)>();
		var order = new List<MgLabelView>();
		for (var i = Math.Min(from, to); i <= Math.Max(from, to); i++)
		{
			var (start, end) = (0, labels[i].Text.Length);
			if (from == to)
				(start, end) = (Math.Min(_anchorUnit.Start, unit.Start), Math.Max(_anchorUnit.End, unit.End));
			else if (i == from)
				(start, end) = from < to ? (_anchorUnit.Start, end) : (0, _anchorUnit.End);
			else if (i == to)
				(start, end) = from < to ? (0, unit.End) : (unit.Start, end);
			(start, end) = (Math.Clamp(start, 0, labels[i].Text.Length), Math.Clamp(end, 0, labels[i].Text.Length));
			if (end <= start)
				continue;
			ranges[labels[i]] = (start, end);
			order.Add(labels[i]);
		}
		Take(ranges, order);
	}

	// Only the labels whose part changed are drawn again.
	void Take(Dictionary<MgLabelView, (int Start, int End)> ranges, List<MgLabelView> order)
	{
		var before = _ranges;
		_ranges = ranges;
		_order = order;
		foreach (var label in before.Keys.Union(ranges.Keys))
		{
			if (before.GetValueOrDefault(label) != ranges.GetValueOrDefault(label))
				label.Invalidate();
		}
	}

	(int Start, int End) UnitAt(MgLabelView label, int index) => _unit switch
	{
		MgTextGranularity.Character => (index, index),
		MgTextGranularity.Word => MgTextNavigation.Boundary(label.Text, index, MgTextGranularity.Word),
		_ => (0, label.Text.Length),
	};

	static MgView ScopeOf(MgLabelView label)
	{
		for (var view = label.Parent; view is not null; view = view.Parent)
		{
			if (view.VirtualView is BindableObject element && MgText.GetIsSelectionScope(element))
				return view;
		}
		return label;
	}

	/// <summary>The selectable labels that are shown in <paramref name="scope"/>, in reading order: from the top, and from the left where they stand side by side.</summary>
	static List<MgLabelView> Labels(MgView scope)
	{
		var labels = new List<MgLabelView>();
		Collect(scope, labels);
		return labels;
	}

	static void Collect(MgView view, List<MgLabelView> labels)
	{
		if (!view.IsVisible)
			return;
		if (view is MgLabelView { IsSelectable: true } label)
			labels.Add(label);
		// (a list that draws only what is in sight has its rows in the order they were made, so it is the place that says the order)
		foreach (var child in view.Children.OrderBy(c => Math.Round(c.Frame.Top)).ThenBy(c => c.Frame.Left))
			Collect(child, labels);
	}

	// How far a point is from a label: the line it stands in counts before how far it is at its side.
	static double Distance(Rect bounds, Point point)
	{
		var down = Math.Max(0, Math.Max(bounds.Top - point.Y, point.Y - bounds.Bottom));
		var across = Math.Max(0, Math.Max(bounds.Left - point.X, point.X - bounds.Right));
		return down * 10_000 + across;
	}
}
