// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Modern;

/// <summary>What a modern control is as a whole, for a screen reader.</summary>
internal sealed record ModernNodeInfo(MgSemanticRole Role, string? Label = null)
{
	internal string? Value { get; init; }

	internal MgSemanticRange? Range { get; init; }

	/// <summary>Takes a value a screen reader sets; null when the value is only shown.</summary>
	internal Action<double>? SetValue { get; init; }

	internal bool? Checked { get; init; }

	/// <summary>How many of a list's items can be selected.</summary>
	internal MgSemanticSelectionMode Selection { get; init; }
}

/// <summary>The drawn parts of a modern control that a screen reader reads one by one, in reading order.</summary>
internal sealed class ModernParts(ModernView owner)
{
	internal sealed record Item(MgVirtualSemantic Semantic, RectF Bounds, Action? Invoke, Action<double>? SetValue);

	internal List<Item> Items { get; } = [];

	/// <summary>Adds a part that drawing registered (<see cref="ModernView.SetPart"/>); activating it is a click on it.</summary>
	internal void Add(MgSemanticRole role, string? label, string part, bool? selected = null, bool? isChecked = null, bool enabled = true, string? hint = null, bool? expanded = null)
	{
		if (owner.PartBounds(part) is { } bounds)
			Add(role, label, bounds, () => owner.Click(bounds, part), selected, isChecked, enabled, hint, expanded);
	}

	/// <summary>Adds a part at <paramref name="bounds"/> (the control's coordinates).</summary>
	internal void Add(MgSemanticRole role, string? label, RectF bounds, Action? invoke = null, bool? selected = null, bool? isChecked = null, bool enabled = true, string? hint = null, bool? expanded = null)
		=> Add(new MgVirtualSemantic(role, label ?? "", default, selected) { Checked = isChecked, Enabled = enabled, Hint = string.IsNullOrEmpty(hint) ? null : hint, Expanded = expanded }, bounds, invoke, null);

	/// <summary>Adds a slider.</summary>
	internal void AddSlider(string label, string value, MgSemanticRange range, RectF bounds, Action<double> set)
		=> Add(new MgVirtualSemantic(MgSemanticRole.Slider, label, default, null) { Value = value, Range = range }, bounds, null, set);

	void Add(MgVirtualSemantic semantic, RectF bounds, Action? invoke, Action<double>? set)
	{
		if (!string.IsNullOrWhiteSpace(semantic.Label) && bounds.Width > 0 && bounds.Height > 0)
			Items.Add(new Item(semantic, bounds, invoke, set));
	}
}

// What a screen reader reads of the self-drawn controls (docs/ACCESSIBILITY.md, "The modern controls"): each control says
// what it is and names its parts, in ModernSemantics.Controls.cs; the node passes them to the accessibility tree.
public abstract partial class ModernView : IMgDrawableViewSource
{
	// The size the parts were last drawn for; null when they changed since.
	SizeF? _partsOf;

	MgDrawableView IMgDrawableViewSource.CreateDrawableView() => new ModernNode(this);

	/// <summary>What the control is; null (an application's own drawing) leaves it to SemanticProperties.</summary>
	private protected virtual ModernNodeInfo? Describe() => null;

	/// <summary>Adds the parts that read on their own.</summary>
	private protected virtual void DescribeParts(ModernParts parts)
	{
	}

	internal RectF? PartBounds(string part) => _parts.TryGetValue(part, out var bounds) ? bounds : null;

	/// <summary>A click on a part, as the pointer gives it.</summary>
	internal void Click(RectF bounds, string part)
	{
		OnClicked(bounds.Center, part);
		Invalidate();
	}

	ModernParts ReadParts()
	{
		var parts = new ModernParts(this);
		var bounds = new RectF(0, 0, (float)Width, (float)Height);
		if (bounds.Width <= 0 || bounds.Height <= 0)
			return parts;
		// Drawing places the parts. What is scrolled out of view was not drawn yet: draw it to nowhere.
		if (_partsOf != bounds.Size)
		{
			using var picture = new PictureCanvas(0, 0, bounds.Width, bounds.Height);
			Draw(picture, bounds);
			_partsOf = bounds.Size;
		}
		DescribeParts(parts);
		return parts;
	}

	/// <summary>The texts that aren't empty, as one.</summary>
	private protected static string Said(params string?[] texts) => string.Join(", ", texts.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!.Trim()));

	/// <summary>A part that only informs, or an item that reacts to a click.</summary>
	private protected static MgSemanticRole ItemRole(bool clickable) => clickable ? MgSemanticRole.ListItem : MgSemanticRole.Text;

	/// <summary>The node of a modern control in the window's drawn tree.</summary>
	sealed class ModernNode : MgDrawableView
	{
		readonly ModernView _owner;

		internal ModernNode(ModernView owner)
		{
			_owner = owner;
			UpdateRole();
		}

		// The role follows the control's properties and events (a card is a button once something handles its click).
		void UpdateRole()
		{
			var role = _owner.Describe()?.Role ?? MgSemanticRole.None;
			// A text the application made tappable reads as a button, as any other tappable view.
			Semantics.Role = role == MgSemanticRole.Text && Semantics.ActivatesOnTap ? MgSemanticRole.None : role;
		}

		protected override void OnDraw(MgCanvas canvas)
		{
			UpdateRole();
			base.OnDraw(canvas);
		}

		protected internal override string? SemanticText => _owner.Describe()?.Label;

		protected internal override string? SemanticValue => _owner.Describe()?.Value;

		protected internal override bool? SemanticChecked => _owner.Describe()?.Checked;

		protected internal override MgSemanticRange? SemanticRange => _owner.Describe()?.Range;

		protected internal override bool SemanticSetValue(double value)
		{
			if (_owner.Describe()?.SetValue is not { } set)
				return false;
			set(value);
			return true;
		}

		protected internal override MgSemanticCollection? SemanticCollection
		{
			get
			{
				if (_owner.Describe() is not { Role: MgSemanticRole.List } info)
					return null;
				var count = _owner.ReadParts().Items.Count(IsItem);
				return new(count, count, 1, info.Selection);
			}
		}

		static bool IsItem(ModernParts.Item item) => item.Semantic.Role == MgSemanticRole.ListItem;

		protected internal override void AddVirtualSemantics(List<MgVirtualSemantic> items)
		{
			var parts = _owner.ReadParts().Items;
			var (count, index) = (parts.Count(IsItem), 0);
			foreach (var part in parts)
			{
				var (a, b) = (ToRoot(new Point(part.Bounds.X, part.Bounds.Y)), ToRoot(new Point(part.Bounds.Right, part.Bounds.Bottom)));
				items.Add(part.Semantic with
				{
					Bounds = new Rect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y)),
					CollectionItem = IsItem(part) ? new MgSemanticCollectionItem(index++, count) : null,
				});
			}
		}

		// The part is clicked itself, not the point in its middle: another part can lie over it.
		protected internal override bool OnVirtualSemanticAction(int index, MgSemanticAction action)
		{
			var parts = _owner.ReadParts().Items;
			if (index >= parts.Count || parts[index] is not { Invoke: { } invoke, Semantic: { Enabled: true } part })
				return false;
			var wanted = action switch
			{
				MgSemanticAction.Activate => true,
				MgSemanticAction.Expand => part.Expanded == false,
				MgSemanticAction.Collapse => part.Expanded == true,
				_ => false,
			};
			if (wanted)
				invoke();
			return wanted;
		}

		protected internal override bool OnVirtualSemanticSetValue(int index, double value)
		{
			var parts = _owner.ReadParts().Items;
			if (index >= parts.Count || parts[index].SetValue is not { } set)
				return false;
			set(value);
			return true;
		}
	}
}
