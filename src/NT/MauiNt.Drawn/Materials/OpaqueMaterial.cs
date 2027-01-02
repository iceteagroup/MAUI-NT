// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Drawing.Imaging;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace Microsoft.Maui.Controls;

/// <summary>
/// A plate of a material nothing shows through, with light on it and a shadow. Text on it is black or white, as its color
/// is. System.Drawing-NT draws it.
/// </summary>
/// <remarks>
/// For a material of your own, derive a <see cref="SurfaceStyle"/> that draws it, and a class from this one that returns it
/// from <see cref="CreateStyle"/>.
/// </remarks>
public abstract class OpaqueMaterial : SurfaceMaterial
{
	public static readonly BindableProperty ColorProperty = BindableProperty.Create(nameof(Color), typeof(Color), typeof(OpaqueMaterial), null);

	public static readonly BindableProperty HighlightProperty = Create(nameof(Highlight), typeof(OpaqueMaterial), 0.85, IsPart);

	/// <summary>Initializes a new instance of the <see cref="OpaqueMaterial"/> class.</summary>
	protected OpaqueMaterial()
	{
	}

	/// <summary>Gets or sets the color of the material; null, the default, gives it its own. Its alpha is not used.</summary>
	public Color? Color
	{
		get => (Color?)GetValue(ColorProperty);
		set => SetValue(ColorProperty, value);
	}

	/// <summary>Gets or sets the strength of the light on it, from 0 to 1.</summary>
	public double Highlight
	{
		get => (double)GetValue(HighlightProperty);
		set => SetValue(HighlightProperty, value);
	}

	/// <summary>
	/// Returns a new style that draws the material as its properties are now. <see cref="Color"/> and <see cref="Highlight"/>
	/// are set on it afterwards. It draws later: it must not use the material.
	/// </summary>
	protected abstract SurfaceStyle CreateStyle();

	private protected virtual RenderColor? GetColor(RenderColor background) => Color?.ToRender().WithAlpha(255);

	internal override MgMaterialLook CreateLook(double darkness, RenderColor background)
	{
		var style = CreateStyle();
		style.Highlight = (float)Highlight;
		if (GetColor(background) is { } color)
			style.Color = color.WithAlpha(255).ToDrawing();
		return new() { Surface = style };
	}
}

/// <summary>The surface of a <see cref="MetalMaterial"/>.</summary>
public enum MetalFinish
{
	/// <summary>Fine horizontal scratches and a soft light.</summary>
	Brushed,

	/// <summary>Smooth, with the reflection of a horizon.</summary>
	Polished,
}

/// <summary>A plate of metal; steel by default.</summary>
public class MetalMaterial : OpaqueMaterial
{
	public static readonly BindableProperty FinishProperty = BindableProperty.Create(nameof(Finish), typeof(MetalFinish), typeof(MetalMaterial), MetalFinish.Brushed);

	/// <summary>Gets or sets whether it is brushed or polished.</summary>
	public MetalFinish Finish
	{
		get => (MetalFinish)GetValue(FinishProperty);
		set => SetValue(FinishProperty, value);
	}

	/// <inheritdoc/>
	protected override SurfaceStyle CreateStyle() => new MetalStyle { Polished = Finish == MetalFinish.Polished };
}

/// <summary>A board of wood with its grain along it; oak by default.</summary>
public class WoodMaterial : OpaqueMaterial
{
	/// <inheritdoc/>
	protected override SurfaceStyle CreateStyle() => new WoodStyle();
}

/// <summary>Woven carbon fiber under a clear coat; dark gray by default.</summary>
public class CarbonFiberMaterial : OpaqueMaterial
{
	/// <inheritdoc/>
	protected override SurfaceStyle CreateStyle() => new CarbonFiberStyle();
}

/// <summary>Leather with a fine grain; saddle brown by default.</summary>
public class LeatherMaterial : OpaqueMaterial
{
	public static readonly BindableProperty StitchedProperty = BindableProperty.Create(nameof(Stitched), typeof(bool), typeof(LeatherMaterial), false);

	/// <summary>Gets or sets whether a seam runs along the edge.</summary>
	public bool Stitched
	{
		get => (bool)GetValue(StitchedProperty);
		set => SetValue(StitchedProperty, value);
	}

	/// <inheritdoc/>
	protected override SurfaceStyle CreateStyle() => new LeatherStyle { Stitched = Stitched };
}

/// <summary>A sheet of slightly rough, matte paper; warm white by default.</summary>
public class PaperMaterial : OpaqueMaterial
{
	/// <inheritdoc/>
	protected override SurfaceStyle CreateStyle() => new PaperStyle();
}

/// <summary>The stone of a <see cref="StoneMaterial"/>.</summary>
public enum StoneKind
{
	/// <summary>Polished, with veins; white by default.</summary>
	Marble,

	/// <summary>Split, with fine layers; dark gray by default.</summary>
	Slate,

	/// <summary>Cast, with pores and stains; gray by default.</summary>
	Concrete,
}

/// <summary>A slab of marble, slate or concrete.</summary>
public class StoneMaterial : OpaqueMaterial
{
	public static readonly BindableProperty KindProperty = BindableProperty.Create(nameof(Kind), typeof(StoneKind), typeof(StoneMaterial), StoneKind.Marble);

	/// <summary>Gets or sets which stone it is.</summary>
	public StoneKind Kind
	{
		get => (StoneKind)GetValue(KindProperty);
		set => SetValue(KindProperty, value);
	}

	/// <inheritdoc/>
	protected override SurfaceStyle CreateStyle() => new StoneStyle
	{
		Pattern = Kind switch { StoneKind.Slate => StonePattern.Slate, StoneKind.Concrete => StonePattern.Concrete, _ => StonePattern.Marble },
	};
}

/// <summary>The surface of a <see cref="PlasticMaterial"/>.</summary>
public enum PlasticFinish
{
	/// <summary>With the reflection of a lamp.</summary>
	Glossy,

	/// <summary>Without a reflection.</summary>
	Matte,
}

/// <summary>A piece of plastic; blue by default.</summary>
public class PlasticMaterial : OpaqueMaterial
{
	public static readonly BindableProperty FinishProperty = BindableProperty.Create(nameof(Finish), typeof(PlasticFinish), typeof(PlasticMaterial), PlasticFinish.Glossy);

	/// <summary>Gets or sets whether it is glossy or matte.</summary>
	public PlasticFinish Finish
	{
		get => (PlasticFinish)GetValue(FinishProperty);
		set => SetValue(FinishProperty, value);
	}

	/// <inheritdoc/>
	protected override SurfaceStyle CreateStyle() => new PlasticStyle { Matte = Finish == PlasticFinish.Matte };
}

/// <summary>
/// A soft surface of the color of what the view lies on, raised or pressed in: only light from the upper left and shadow
/// at the lower right show it.
/// </summary>
public class SoftMaterial : OpaqueMaterial
{
	public static readonly BindableProperty PressedProperty = BindableProperty.Create(nameof(Pressed), typeof(bool), typeof(SoftMaterial), false);

	/// <summary>Gets or sets whether it is pressed in, and not raised.</summary>
	public bool Pressed
	{
		get => (bool)GetValue(PressedProperty);
		set => SetValue(PressedProperty, value);
	}

	/// <inheritdoc/>
	protected override SurfaceStyle CreateStyle() => new SoftStyle { Pressed = Pressed };

	private protected override RenderColor? GetColor(RenderColor background) => base.GetColor(background) ?? background;
}

/// <summary>A holographic foil that shines in all colors; silver by default.</summary>
public class HolographicMaterial : OpaqueMaterial
{
	/// <inheritdoc/>
	protected override SurfaceStyle CreateStyle() => new HolographicStyle();
}
