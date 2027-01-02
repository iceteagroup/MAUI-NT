// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace Microsoft.Maui.Controls;

/// <summary>
/// A plate of a material nothing shows through, with light on it and a shadow. Text on it is black or white, as its color
/// is. System.Drawing-NT draws it.
/// </summary>
public abstract class OpaqueMaterial : SurfaceMaterial
{
	public static readonly BindableProperty ColorProperty = BindableProperty.Create(nameof(Color), typeof(Color), typeof(OpaqueMaterial), null);

	public static readonly BindableProperty HighlightProperty = Create(nameof(Highlight), typeof(OpaqueMaterial), 0.85, IsPart);

	private protected OpaqueMaterial()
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

	private protected abstract MgMaterialKind Look { get; }

	private protected virtual RenderColor? GetColor(RenderColor background) => Color?.ToRender().WithAlpha(255);

	internal override MgMaterialLook CreateLook(double darkness, RenderColor background) => new() { Kind = Look, Color = GetColor(background), Highlight = (float)Highlight };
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

	private protected override MgMaterialKind Look => Finish == MetalFinish.Polished ? MgMaterialKind.PolishedMetal : MgMaterialKind.Metal;
}

/// <summary>A board of wood with its grain along it; oak by default.</summary>
public class WoodMaterial : OpaqueMaterial
{
	private protected override MgMaterialKind Look => MgMaterialKind.Wood;
}

/// <summary>Woven carbon fiber under a clear coat; dark gray by default.</summary>
public class CarbonFiberMaterial : OpaqueMaterial
{
	private protected override MgMaterialKind Look => MgMaterialKind.CarbonFiber;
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

	private protected override MgMaterialKind Look => Stitched ? MgMaterialKind.StitchedLeather : MgMaterialKind.Leather;
}

/// <summary>A sheet of slightly rough, matte paper; warm white by default.</summary>
public class PaperMaterial : OpaqueMaterial
{
	private protected override MgMaterialKind Look => MgMaterialKind.Paper;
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

	private protected override MgMaterialKind Look => Kind switch
	{
		StoneKind.Slate => MgMaterialKind.Slate,
		StoneKind.Concrete => MgMaterialKind.Concrete,
		_ => MgMaterialKind.Marble,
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

	private protected override MgMaterialKind Look => Finish == PlasticFinish.Matte ? MgMaterialKind.MattePlastic : MgMaterialKind.Plastic;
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

	private protected override MgMaterialKind Look => Pressed ? MgMaterialKind.PressedSoft : MgMaterialKind.Soft;

	private protected override RenderColor? GetColor(RenderColor background) => base.GetColor(background) ?? background;
}

/// <summary>A holographic foil that shines in all colors; silver by default.</summary>
public class HolographicMaterial : OpaqueMaterial
{
	private protected override MgMaterialKind Look => MgMaterialKind.Holographic;
}
