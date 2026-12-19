// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections;
using System.Collections.Specialized;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>A person of an <see cref="AvatarGroup"/>.</summary>
public class AvatarItem
{
	public AvatarItem()
	{
	}

	public AvatarItem(string name, AvatarPresence presence = AvatarPresence.None)
	{
		Name = name;
		Presence = presence;
	}

	/// <summary>Gets or sets the name.</summary>
	public string Name { get; set; } = "";

	/// <summary>Gets or sets the initials, instead of the name's.</summary>
	public string? Initials { get; set; }

	/// <summary>Gets or sets the presence.</summary>
	public AvatarPresence Presence { get; set; }

	/// <summary>Gets or sets the color index, or -1 for the name's.</summary>
	public int ColorIndex { get; set; } = -1;

	public override string ToString() => Name;
}

/// <summary>
/// Overlapping avatars of a group of people, with a "+N" disc for those over <see cref="MaxVisible"/>; the name of
/// the avatar under the pointer shows below the group.
/// </summary>
[ContentProperty(nameof(Items))]
[Category("Modern")]
[ToolboxItem(true)]
public partial class AvatarGroup : ModernView
{
	public static readonly BindableProperty SizeProperty = Prop<AvatarGroup, double>(nameof(Size), 40.0, measure: true);
	public static readonly BindableProperty MaxVisibleProperty = Prop<AvatarGroup, int>(nameof(MaxVisible), 5, measure: true);
	public static readonly BindableProperty OverlapProperty = Prop<AvatarGroup, double>(nameof(Overlap), 0.28, measure: true);
	public static readonly BindableProperty ShapeProperty = Prop<AvatarGroup, AvatarShape>(nameof(Shape), AvatarShape.Circle);

	public AvatarGroup()
	{
		Items.CollectionChanged += (_, _) => Refresh();
	}

	/// <summary>Gets the people.</summary>
	public System.Collections.ObjectModel.ObservableCollection<AvatarItem> Items { get; } = new();

	/// <summary>Gets or sets the diameter of each avatar.</summary>
	public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

	/// <summary>Gets or sets how many avatars show before the "+N" disc.</summary>
	public int MaxVisible { get => (int)GetValue(MaxVisibleProperty); set => SetValue(MaxVisibleProperty, value); }

	/// <summary>Gets or sets the overlap, a share of the diameter.</summary>
	public double Overlap { get => (double)GetValue(OverlapProperty); set => SetValue(OverlapProperty, value); }

	/// <summary>Gets or sets the shape.</summary>
	public AvatarShape Shape { get => (AvatarShape)GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }

	/// <summary>Raised on a click on an avatar (the "+N" disc gives a null item).</summary>
	public event EventHandler<AvatarGroupClickedEventArgs>? ItemClicked;

	int Visible => Items.Count > MaxVisible ? Math.Max(0, MaxVisible) : Items.Count;

	int Discs => Visible + (Items.Count > Visible ? 1 : 0);

	float Step => (float)(Size * (1 - Overlap));

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) =>
		new(Discs == 0 ? 0 : Step * (Discs - 1) + Size + 4, Size + 4);

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var size = (float)Size;
		var ring = ModernTheme.Get(this, "Avatar.Ring", "#FFFFFF", "#1E2026", "WindowBackground");
		for (var i = 0; i < Visible; i++)
		{
			var item = Items[i];
			var disc = new RectF(2 + i * Step, 2, size, size);
			SetPart($"item:{i}", disc);
			Avatar.DrawDisc(canvas, this, disc, item.Name, item.Initials, item.ColorIndex, Shape, item.Presence, ring);
			if (HoverPart == $"item:{i}")
			{
				canvas.StrokeColor = ModernTones.Strong(this, "AvatarGroup", ModernTone.Primary);
				canvas.StrokeSize = 2;
				canvas.DrawEllipse(disc.Inflate(1, 1));
			}
		}
		if (Items.Count > Visible)
		{
			var disc = new RectF(2 + Visible * Step, 2, size, size);
			SetPart("more", disc);
			canvas.FillColor = ring;
			canvas.FillEllipse(disc.Inflate(2, 2));
			var (back, fore) = Avatar.Colors(this, -1);
			canvas.FillColor = back;
			canvas.FillEllipse(disc);
			DrawText(canvas, $"+{Items.Count - Visible}", disc.X, disc.Y, size * 0.36f, fore, FontWeights.SemiBold, Microsoft.Maui.Graphics.HorizontalAlignment.Center, disc.Width, disc.Height);
		}
		if (HoverPart is { } part && part.StartsWith("item:", StringComparison.Ordinal))
			ToolTipProperties.SetText(this, Items[int.Parse(part[5..])].Name);
		else if (HoverPart == "more")
			ToolTipProperties.SetText(this, string.Join(", ", Items.Skip(Visible).Select(i => i.Name)));
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part == "more")
			ItemClicked?.Invoke(this, new AvatarGroupClickedEventArgs(null));
		else if (part is not null && part.StartsWith("item:", StringComparison.Ordinal))
			ItemClicked?.Invoke(this, new AvatarGroupClickedEventArgs(Items[int.Parse(part[5..])]));
	}
}

/// <summary>A click on an avatar of an <see cref="AvatarGroup"/>.</summary>
public sealed class AvatarGroupClickedEventArgs(AvatarItem? item) : EventArgs
{
	/// <summary>Gets the person, or null for the "+N" disc.</summary>
	public AvatarItem? Item { get; } = item;
}
