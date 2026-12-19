// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections.ObjectModel;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>A person (or unit) of an <see cref="OrgChart"/>.</summary>
public class OrgNode
{
	/// <summary>Gets or sets the name.</summary>
	public string Name { get; set; } = "";

	/// <summary>Gets or sets the role under the name.</summary>
	public string? Title { get; set; }

	/// <summary>Gets or sets the tone of the card's top edge.</summary>
	public ModernTone Tone { get; set; } = ModernTone.Primary;

	/// <summary>Gets or sets whether the node's reports are hidden.</summary>
	public bool IsCollapsed { get; set; }

	/// <summary>Gets the reports.</summary>
	public IList<OrgNode> Children { get; } = new List<OrgNode>();

	public override string ToString() => Name;
}

/// <summary>
/// An organization chart: cards with an avatar, the name and the role, laid out top-down
/// with each manager centered over their reports and elbow connectors; a node with reports has a button that collapses
/// and expands them (<see cref="NodeToggled"/>). Clicking a card selects it (<see cref="SelectedNode"/>). Palette names
/// <c>OrgChart.Card</c>, <c>OrgChart.Connector</c>, <c>OrgChart.Text</c>, <c>OrgChart.Muted</c>.
/// </summary>
[ContentProperty(nameof(Roots))]
[Category("Modern")]
[ToolboxItem(true)]
public partial class OrgChart : ModernView
{
	public static readonly BindableProperty SelectedNodeProperty = Prop<OrgChart, OrgNode?>(nameof(SelectedNode), null, mode: BindingMode.TwoWay);

	public OrgChart()
	{
		Roots.CollectionChanged += (_, _) => Refresh();
	}

	/// <summary>Gets the top nodes.</summary>
	public ObservableCollection<OrgNode> Roots { get; } = new();

	/// <summary>Gets or sets the selected node.</summary>
	public OrgNode? SelectedNode { get => (OrgNode?)GetValue(SelectedNodeProperty); set => SetValue(SelectedNodeProperty, value); }

	/// <summary>Raised on a click on a card.</summary>
	public event EventHandler<OrgNodeEventArgs>? NodeClicked;

	/// <summary>Raised when a node's reports were collapsed or expanded.</summary>
	public event EventHandler<OrgNodeEventArgs>? NodeToggled;

	const float CardWidth = 168;
	const float CardHeight = 64;
	const float HGap = 16;
	const float VGap = 36;

	readonly List<OrgNode> _drawn = new();

	// The width of a subtree: its leaves side by side.
	static float SubtreeWidth(OrgNode node) =>
		node.IsCollapsed || node.Children.Count == 0
			? CardWidth
			: Math.Max(CardWidth, node.Children.Sum(SubtreeWidth) + (node.Children.Count - 1) * HGap);

	static int Depth(OrgNode node) => node.IsCollapsed || node.Children.Count == 0 ? 1 : 1 + node.Children.Max(Depth);

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var width = Roots.Sum(SubtreeWidth) + Math.Max(0, Roots.Count - 1) * HGap * 2;
		var depth = Roots.Count == 0 ? 1 : Roots.Max(Depth);
		return new Size(Math.Max(width, double.IsInfinity(widthConstraint) ? 0 : widthConstraint), depth * (CardHeight + VGap) - VGap + 16);
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		_drawn.Clear();
		var total = Roots.Sum(SubtreeWidth) + Math.Max(0, Roots.Count - 1) * HGap * 2;
		var x = bounds.X + Math.Max(0, (bounds.Width - total) / 2);
		foreach (var root in Roots)
		{
			var width = SubtreeWidth(root);
			DrawNode(canvas, root, x, bounds.Y + 4, width);
			x += width + HGap * 2;
		}
	}

	// Draws a node centered over its subtree's width, then its reports; returns the card.
	RectF DrawNode(ICanvas canvas, OrgNode node, float left, float top, float width)
	{
		var card = new RectF(left + (width - CardWidth) / 2, top, CardWidth, CardHeight);
		var index = _drawn.Count;
		_drawn.Add(node);
		var connector = Palette("OrgChart.Connector", "#C8CFDC", "#465061", "Border");
		if (!node.IsCollapsed && node.Children.Count > 0)
		{
			var childTop = top + CardHeight + VGap;
			var busY = top + CardHeight + VGap / 2;
			var x = left + (width - (node.Children.Sum(SubtreeWidth) + (node.Children.Count - 1) * HGap)) / 2;
			var centers = new List<float>();
			foreach (var child in node.Children)
			{
				var w = SubtreeWidth(child);
				var childCard = DrawNode(canvas, child, x, childTop, w);
				centers.Add(childCard.Center.X);
				x += w + HGap;
			}
			canvas.StrokeColor = connector;
			canvas.StrokeSize = 1.5f;
			canvas.DrawLine(card.Center.X, card.Bottom, card.Center.X, busY);
			canvas.DrawLine(centers.Min(), busY, centers.Max(), busY);
			foreach (var c in centers)
				canvas.DrawLine(c, busY, c, childTop);
		}

		var text = ModernTones.Text(this, "OrgChart");
		var fill = Palette("OrgChart.Card", "#FFFFFF", "#262B34", "ViewBackground");
		var part = $"node:{index}";
		SetPart(part, card);
		var selected = node == SelectedNode;
		var tone = ModernTones.Strong(this, "OrgChart", node.Tone);
		canvas.SetShadow(new SizeF(0, 1), 3, Color.FromRgba(0, 0, 0, IsDark ? 50 : 18));
		canvas.FillColor = fill;
		canvas.FillRoundedRectangle(card, 8);
		canvas.SetShadow(SizeF.Zero, 0, null);
		canvas.StrokeColor = selected ? tone : HoverPart == part ? ModernTheme.WithOpacity(tone, 0.6) : ModernTones.Border(this, "OrgChart");
		canvas.StrokeSize = selected ? 2 : 1;
		canvas.DrawRoundedRectangle(card.Inflate(-0.5f, -0.5f), 8);
		canvas.FillColor = tone;
		canvas.FillRoundedRectangle(new RectF(card.X + 10, card.Y, card.Width - 20, 3), 1.5f);
		Avatar.DrawDisc(canvas, this, new RectF(card.X + 10, card.Y + 14, 36, 36), node.Name, null, -1, AvatarShape.Circle, AvatarPresence.None, fill);
		DrawText(canvas, node.Name, card.X + 54, card.Y + 14, 13, text, FontWeights.SemiBold, width: card.Width - 62, height: 18);
		DrawText(canvas, node.Title, card.X + 54, card.Y + 33, 11.5f, ModernTones.Muted(this, "OrgChart"), width: card.Width - 62, height: 16);

		if (node.Children.Count > 0)
		{
			var toggle = new RectF(card.Center.X - 10, card.Bottom - 10, 20, 20);
			SetPart($"toggle:{index}", toggle);
			canvas.FillColor = fill;
			canvas.FillCircle(toggle.Center.X, toggle.Center.Y, 10);
			canvas.StrokeColor = connector;
			canvas.StrokeSize = 1.2f;
			canvas.DrawCircle(toggle.Center.X, toggle.Center.Y, 9.5f);
			if (node.IsCollapsed)
			{
				DrawText(canvas, node.Children.Count.ToString(System.Globalization.CultureInfo.CurrentCulture), toggle.X, toggle.Y, 10.5f, text, FontWeights.SemiBold, HorizontalAlignment.Center, toggle.Width, toggle.Height);
			}
			else
			{
				canvas.StrokeColor = text;
				canvas.DrawLine(toggle.Center.X - 4, toggle.Center.Y, toggle.Center.X + 4, toggle.Center.Y);
			}
		}
		return card;
	}

	static int Index(string? part, string prefix) => part is not null && part.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(part.AsSpan(prefix.Length), out var index) ? index : -1;

	protected override void OnClicked(PointF point, string? part)
	{
		var toggle = Index(part, "toggle:");
		if (toggle >= 0 && toggle < _drawn.Count)
		{
			Toggle(_drawn[toggle]);
			return;
		}
		var index = Index(part, "node:");
		if (index >= 0 && index < _drawn.Count)
		{
			SelectedNode = _drawn[index];
			NodeClicked?.Invoke(this, new OrgNodeEventArgs(_drawn[index]));
		}
	}

	/// <summary>Collapses or expands a node's reports.</summary>
	public void Toggle(OrgNode node)
	{
		node.IsCollapsed = !node.IsCollapsed;
		NodeToggled?.Invoke(this, new OrgNodeEventArgs(node));
		Refresh();
	}

	/// <summary>Every node, depth first.</summary>
	public IEnumerable<OrgNode> AllNodes()
	{
		var stack = new Stack<OrgNode>(Roots.Reverse());
		while (stack.Count > 0)
		{
			var node = stack.Pop();
			yield return node;
			for (var i = node.Children.Count - 1; i >= 0; i--)
				stack.Push(node.Children[i]);
		}
	}
}

public partial class OrgChart : IAutomationData
{
	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("select_node", "Selects a person (NodeClicked).", Param("node", typeof(object), "The name or index (depth first)."));
		yield return Action("toggle_node", "Collapses or expands a person's reports (NodeToggled).", Param("node", typeof(object), "The name or index (depth first)."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		var nodes = AllNodes().ToList();
		switch (action)
		{
			case "select_node":
			{
				var node = nodes[IndexOf(nodes, arguments.GetValueOrDefault("node"), n => n.Name)];
				SelectedNode = node;
				NodeClicked?.Invoke(this, new OrgNodeEventArgs(node));
				return Report(("selected", node.Name));
			}
			case "toggle_node":
			{
				var node = nodes[IndexOf(nodes, arguments.GetValueOrDefault("node"), n => n.Name)];
				Toggle(node);
				return Report(("node", node.Name), ("collapsed", node.IsCollapsed));
			}
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		var rows = new List<IReadOnlyList<object?>>();
		void Add(OrgNode node, OrgNode? manager, int level)
		{
			rows.Add([node.Name, node.Title, manager?.Name, level, node.Children.Count, node.IsCollapsed]);
			foreach (var child in node.Children)
				Add(child, node, level + 1);
		}
		foreach (var root in Roots)
			Add(root, null, 0);
		return Page("orgchart", ["Name", "Title", "Manager", "Level", "Reports", "Collapsed"], rows, offset, limit, new() { ["selected"] = SelectedNode?.Name });
	}
}

/// <summary>A node of an <see cref="OrgChart"/>.</summary>
public sealed class OrgNodeEventArgs(OrgNode node) : EventArgs
{
	public OrgNode Node { get; } = node;
}
