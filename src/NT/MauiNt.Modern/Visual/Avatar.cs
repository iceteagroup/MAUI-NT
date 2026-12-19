// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>Presence shown as a dot on an avatar.</summary>
public enum AvatarPresence
{
	None,
	Online,
	Away,
	Busy,
	Offline,
}

/// <summary>Avatar shapes.</summary>
public enum AvatarShape
{
	Circle,
	Rounded,
	Square,
}

/// <summary>
/// A person: initials on a color picked from the name (or <see cref="ColorIndex"/>), a presence dot, and optionally
/// the name (<see cref="Label"/>) and a second line (<see cref="SubLabel"/>) to its right. Palette names
/// <c>Avatar.Back0</c>..<c>Avatar.Back5</c>, <c>Avatar.Fore0</c>..<c>Avatar.Fore5</c>, <c>Avatar.Online</c>,
/// <c>Avatar.Away</c>, <c>Avatar.Busy</c>, <c>Avatar.Offline</c>, <c>Avatar.Label</c>, <c>Avatar.SubLabel</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class Avatar : ModernView
{
	public static readonly BindableProperty NameProperty = Prop<Avatar, string>(nameof(Name), "");
	public static readonly BindableProperty InitialsProperty = Prop<Avatar, string?>(nameof(Initials), null);
	public static readonly BindableProperty LabelProperty = Prop<Avatar, string?>(nameof(Label), null, measure: true);
	public static readonly BindableProperty SubLabelProperty = Prop<Avatar, string?>(nameof(SubLabel), null, measure: true);
	public static readonly BindableProperty PresenceProperty = Prop<Avatar, AvatarPresence>(nameof(Presence), AvatarPresence.None);
	public static readonly BindableProperty ShapeProperty = Prop<Avatar, AvatarShape>(nameof(Shape), AvatarShape.Circle);
	public static readonly BindableProperty SizeProperty = Prop<Avatar, double>(nameof(Size), 40.0, measure: true);
	public static readonly BindableProperty ColorIndexProperty = Prop<Avatar, int>(nameof(ColorIndex), -1);

	/// <summary>Gets or sets the person's name (the initials and the color come from it).</summary>
	public string Name { get => (string)GetValue(NameProperty); set => SetValue(NameProperty, value); }

	/// <summary>Gets or sets the initials, instead of the name's.</summary>
	public string? Initials { get => (string?)GetValue(InitialsProperty); set => SetValue(InitialsProperty, value); }

	/// <summary>Gets or sets the text to the right of the avatar.</summary>
	public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

	/// <summary>Gets or sets the second line to the right.</summary>
	public string? SubLabel { get => (string?)GetValue(SubLabelProperty); set => SetValue(SubLabelProperty, value); }

	/// <summary>Gets or sets the presence dot.</summary>
	public AvatarPresence Presence { get => (AvatarPresence)GetValue(PresenceProperty); set => SetValue(PresenceProperty, value); }

	/// <summary>Gets or sets the shape.</summary>
	public AvatarShape Shape { get => (AvatarShape)GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }

	/// <summary>Gets or sets the diameter.</summary>
	public double Size { get => (double)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

	/// <summary>Gets or sets the color (0 to 5), or -1 to pick it from the name.</summary>
	public int ColorIndex { get => (int)GetValue(ColorIndexProperty); set => SetValue(ColorIndexProperty, value); }

	/// <summary>Raised on a click.</summary>
	public event EventHandler? Clicked;

	protected override bool TracksHover => false;

	float LabelSize => (float)Math.Max(12, Math.Min(15, Size * 0.34));

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var width = Size;
		if (!string.IsNullOrEmpty(Label) || !string.IsNullOrEmpty(SubLabel))
			width += 12 + Math.Max(MeasureText(Label, LabelSize, FontWeights.Medium).Width, MeasureText(SubLabel, LabelSize - 1).Width) + 2;
		return new Size(width, Size);
	}

	internal static (Color Back, Color Fore) Colors(Element e, int index) => index switch
	{
		0 => (ModernTheme.Get(e, "Avatar.Back0", "#DDE4FF", "#2E3366"), ModernTheme.Get(e, "Avatar.Fore0", "#424BDB", "#AEB4FF")),
		1 => (ModernTheme.Get(e, "Avatar.Back1", "#D7F2ED", "#1C3D3A"), ModernTheme.Get(e, "Avatar.Fore1", "#008C92", "#5FD3CF")),
		2 => (ModernTheme.Get(e, "Avatar.Back2", "#FFEAD2", "#47331F"), ModernTheme.Get(e, "Avatar.Fore2", "#B76320", "#F2B37A")),
		3 => (ModernTheme.Get(e, "Avatar.Back3", "#F3DFF2", "#43263F"), ModernTheme.Get(e, "Avatar.Fore3", "#9F4099", "#E39ADB")),
		4 => (ModernTheme.Get(e, "Avatar.Back4", "#E5EDCD", "#33401F"), ModernTheme.Get(e, "Avatar.Fore4", "#628125", "#B5D66E")),
		5 => (ModernTheme.Get(e, "Avatar.Back5", "#DCEAF6", "#1F3448"), ModernTheme.Get(e, "Avatar.Fore5", "#28678D", "#8CC3EA")),
		_ => (ModernTheme.Get(e, "Avatar.Background", "#E5E8EF", "#3A4152"), ModernTheme.Get(e, "Avatar.Foreground", "#58627A", "#C3CBDA")),
	};

	internal static Color PresenceColor(Element e, AvatarPresence presence) => presence switch
	{
		AvatarPresence.Online => ModernTheme.Get(e, "Avatar.Online", "#00B56A", "#22C77F", "Success"),
		AvatarPresence.Away => ModernTheme.Get(e, "Avatar.Away", "#F49A26", "#F5A83F", "Warning"),
		AvatarPresence.Busy => ModernTheme.Get(e, "Avatar.Busy", "#EF4454", "#F25C6A", "Danger"),
		_ => ModernTheme.Get(e, "Avatar.Offline", "#9AA4B5", "#7C8597"),
	};

	/// <summary>Draws one avatar disc (shared with <see cref="AvatarGroup"/>).</summary>
	internal static void DrawDisc(ICanvas canvas, Element owner, RectF disc, string? name, string? initials, int colorIndex, AvatarShape shape, AvatarPresence presence, Color? ring)
	{
		var index = colorIndex >= 0 ? colorIndex % 6 : string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(initials) ? -1 : StableHash(name ?? initials) % 6;
		var (back, fore) = Colors(owner, index);
		var radius = shape switch { AvatarShape.Circle => disc.Width / 2, AvatarShape.Rounded => disc.Width * 0.22f, _ => 2f };
		if (ring is { } r)
		{
			canvas.FillColor = r;
			canvas.FillRoundedRectangle(disc.Inflate(2, 2), radius + 2);
		}
		canvas.FillColor = back;
		canvas.FillRoundedRectangle(disc, radius);
		var text = initials ?? InitialsOf(name);
		if (string.IsNullOrEmpty(text))
			text = "•";
		DrawText(canvas, text, disc.X, disc.Y, disc.Width * 0.38f, fore, FontWeights.SemiBold, Microsoft.Maui.Graphics.HorizontalAlignment.Center, disc.Width, disc.Height);
		if (presence != AvatarPresence.None)
		{
			var d = Math.Max(8, disc.Width * 0.26f);
			var dot = new RectF(disc.Right - d + (shape == AvatarShape.Circle ? -disc.Width * 0.02f : 2), disc.Bottom - d + (shape == AvatarShape.Circle ? -disc.Width * 0.02f : 2), d, d);
			canvas.FillColor = ModernTheme.Get(owner, "Avatar.Ring", "#FFFFFF", "#1E2026", "WindowBackground");
			canvas.FillEllipse(dot.Inflate(2, 2));
			canvas.FillColor = PresenceColor(owner, presence);
			canvas.FillEllipse(dot);
		}
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		var size = (float)Math.Min(Size, bounds.Height);
		var disc = new RectF(bounds.X, bounds.Y + (bounds.Height - size) / 2, size, size);
		DrawDisc(canvas, this, disc, Name, Initials, ColorIndex, Shape, Presence, null);
		var hasLabel = !string.IsNullOrEmpty(Label);
		var hasSub = !string.IsNullOrEmpty(SubLabel);
		if (!hasLabel && !hasSub)
			return;
		var x = disc.Right + 12;
		var w = bounds.Right - x;
		var lh = LabelSize * 1.3f;
		var total = (hasLabel ? lh : 0) + (hasSub ? lh : 0);
		var y = bounds.Center.Y - total / 2;
		if (hasLabel)
		{
			DrawText(canvas, Label, x, y, LabelSize, Palette("Avatar.Label", "#14213A", "#E6EAF2", "WindowForeground"), FontWeights.Medium, width: w, height: lh);
			y += lh;
		}
		if (hasSub)
			DrawText(canvas, SubLabel, x, y, LabelSize - 1, Palette("Avatar.SubLabel", "#8290A8", "#8D99AE", "MutedForeground"), width: w, height: lh);
	}

	protected override void OnClicked(PointF point, string? part) => Clicked?.Invoke(this, EventArgs.Empty);
}
