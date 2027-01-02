// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Drawing.Imaging;

namespace CustomMaterials;

/// <summary>Glass with vertical ribs, each of them a lens. <see cref="RibbedGlassStyle"/> draws it.</summary>
public class RibbedGlassMaterial : BackdropMaterial
{
	public static readonly BindableProperty RibWidthProperty =
		BindableProperty.Create(nameof(RibWidth), typeof(double), typeof(RibbedGlassMaterial), 12.0, validateValue: static (_, v) => (double)v is > 0 and < double.PositiveInfinity);

	public RibbedGlassMaterial() => TintOpacity = 0.2;

	/// <summary>Gets or sets the width of a rib, in units.</summary>
	public double RibWidth
	{
		get => (double)GetValue(RibWidthProperty);
		set => SetValue(RibWidthProperty, value);
	}

	protected override BackdropStyle CreateStyle() => new RibbedGlassStyle { RibWidth = (float)RibWidth };
}
