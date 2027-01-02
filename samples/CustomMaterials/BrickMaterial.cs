// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Drawing.Imaging;

namespace CustomMaterials;

/// <summary>A wall of bricks; red by default. <see cref="BrickStyle"/> draws it.</summary>
public class BrickMaterial : OpaqueMaterial
{
	public static readonly BindableProperty MortarProperty = BindableProperty.Create(nameof(Mortar), typeof(Color), typeof(BrickMaterial), Color.FromRgb(203, 196, 186));

	/// <summary>Gets or sets the color of the joints between the bricks.</summary>
	public Color Mortar
	{
		get => (Color)GetValue(MortarProperty);
		set => SetValue(MortarProperty, value);
	}

	protected override SurfaceStyle CreateStyle() => new BrickStyle { JointColor = System.Drawing.Color.FromArgb(Mortar.ToInt()) };
}
