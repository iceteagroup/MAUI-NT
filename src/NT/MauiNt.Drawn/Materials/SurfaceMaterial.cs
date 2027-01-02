// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace Microsoft.Maui.Controls;

/// <summary>
/// What a view has instead of its background (<see cref="Nt.MaterialProperty"/>): glass or acrylic
/// (<see cref="BackdropMaterial"/>), or metal, wood, leather and others (<see cref="OpaqueMaterial"/>). XAML also takes
/// their names, such as Glass and Wood, and None. See docs/MATERIALS.md.
/// </summary>
/// <remarks>Views can share one, as a resource. A property that changes shows on all of them.</remarks>
[TypeConverter(typeof(SurfaceMaterialConverter))]
public abstract class SurfaceMaterial : BindableObject
{
	// Weak: a material in the application's resources outlives the views that have it.
	readonly List<WeakReference<MgMaterialSurface>> _surfaces = [];

	private protected SurfaceMaterial()
	{
	}

	internal void Attach(MgMaterialSurface surface)
	{
		_surfaces.RemoveAll(static w => !w.TryGetTarget(out _));
		_surfaces.Add(new(surface));
	}

	internal void Detach(MgMaterialSurface surface) => _surfaces.RemoveAll(w => !w.TryGetTarget(out var other) || other == surface);

	/// <inheritdoc/>
	protected override void OnPropertyChanged([CallerMemberName] string? propertyName = null)
	{
		base.OnPropertyChanged(propertyName);
		foreach (var reference in _surfaces.ToArray())
		{
			if (reference.TryGetTarget(out var surface))
				surface.OnMaterialChanged();
		}
	}

	/// <summary>What is drawn now.</summary>
	internal abstract MgMaterialLook CreateLook(double darkness, RenderColor background);

	private protected static BindableProperty Create(string name, Type owner, double value, BindableProperty.ValidateValueDelegate validate) =>
		BindableProperty.Create(name, typeof(double), owner, value, validateValue: validate);

	private protected static bool IsLength(BindableObject material, object value) => (double)value is >= 0 and < double.PositiveInfinity;

	private protected static bool IsPart(BindableObject material, object value) => (double)value is >= 0 and <= 1;
}

/// <summary>Whether a <see cref="BackdropMaterial"/> is light or dark.</summary>
public enum MaterialAppearance
{
	/// <summary>
	/// <see cref="GlassMaterial"/> and every material with a tint of its own follow what is behind the view;
	/// <see cref="FrostedGlassMaterial"/> and <see cref="AcrylicMaterial"/> follow the theme.
	/// </summary>
	Automatic,

	/// <summary>Light, with black text.</summary>
	Light,

	/// <summary>Dark, with white text.</summary>
	Dark,
}

/// <summary>A material that shows what is behind the view, such as glass.</summary>
/// <remarks>
/// For a material of your own, derive a <see cref="BackdropStyle"/> that draws it, and a class from this one that returns it
/// from <see cref="CreateStyle"/>. The style draws whenever something behind the view changes, so it has to be fast.
/// </remarks>
public abstract class BackdropMaterial : SurfaceMaterial
{
	public static readonly BindableProperty AppearanceProperty =
		BindableProperty.Create(nameof(Appearance), typeof(MaterialAppearance), typeof(BackdropMaterial), MaterialAppearance.Automatic);

	public static readonly BindableProperty TintProperty =
		BindableProperty.Create(nameof(Tint), typeof(Color), typeof(BackdropMaterial), null);

	public static readonly BindableProperty TintOpacityProperty =
		Create(nameof(TintOpacity), typeof(BackdropMaterial), double.NaN, static (m, v) => double.IsNaN((double)v) || IsPart(m, v));

	/// <summary>Initializes a new instance of the <see cref="BackdropMaterial"/> class.</summary>
	protected BackdropMaterial()
	{
	}

	/// <summary>Gets or sets whether the material is light or dark.</summary>
	public MaterialAppearance Appearance
	{
		get => (MaterialAppearance)GetValue(AppearanceProperty);
		set => SetValue(AppearanceProperty, value);
	}

	/// <summary>
	/// Gets or sets the color over what is behind the view; its alpha is the strength. Null, the default, is the light or
	/// dark tint of the material, and <see cref="Colors.Transparent"/> is none.
	/// </summary>
	public Color? Tint
	{
		get => (Color?)GetValue(TintProperty);
		set => SetValue(TintProperty, value);
	}

	/// <summary>
	/// Gets or sets the strength of the tint, from 0 (clear) to 1 (nothing shows through); NaN, the default, takes the one
	/// of the tint. Less makes the view more transparent, and text on it harder to read.
	/// </summary>
	public double TintOpacity
	{
		get => (double)GetValue(TintOpacityProperty);
		set => SetValue(TintOpacityProperty, value);
	}

	/// <summary>Whether it turns light or dark with what is behind it, and not with the theme.</summary>
	internal bool FollowsPicture => Appearance == MaterialAppearance.Automatic && (IsClear || Tint is not null);

	/// <summary>Whether it follows what is behind it without a tint of its own too.</summary>
	private protected virtual bool IsClear => true;

	/// <summary>Where the light and the dark tint come from.</summary>
	private protected virtual (GlassStyle Light, GlassStyle Dark) Looks => (GlassStyle.Light, GlassStyle.Dark);

	/// <summary>
	/// Returns a new style that draws the material as its properties are now. Its <see cref="BackdropStyle.Tint"/> is set
	/// afterwards: <see cref="Tint"/>, or a light or dark one. It draws later: it must not use the material.
	/// </summary>
	protected abstract BackdropStyle CreateStyle();

	internal override MgMaterialLook CreateLook(double darkness, RenderColor background)
	{
		var style = CreateStyle();
		if (OwnTint is { } own)
		{
			style.Tint = own.ToDrawing();
		}
		else
		{
			var (light, dark) = Looks;
			var tint = GlassStyle.MixTint(light.Tint, dark.Tint, (float)darkness);
			style.Tint = Opacity is { } opacity ? System.Drawing.Color.FromArgb((int)MathF.Round(opacity * 255), tint) : tint;
		}
		return new() { Backdrop = style };
	}

	/// <summary>A tint of its own, with its strength; null for that of the material.</summary>
	internal RenderColor? OwnTint => Tint?.ToRender() is not { } tint ? null : Opacity is { } opacity ? tint.WithAlpha((byte)Math.Round(opacity * 255)) : tint;

	private protected float? Opacity => double.IsNaN(TintOpacity) ? null : (float)TintOpacity;
}

/// <summary>
/// Clear glass. It blurs and bends what is behind the view, with light on its rim and a shadow, and turns light or dark
/// with it.
/// </summary>
public class GlassMaterial : BackdropMaterial
{
	// The bend of the glass of System.Drawing-NT, in units, for a refraction of 1.
	const double FullRefraction = 32.5;

	public static readonly BindableProperty BlurProperty =
		BindableProperty.Create(nameof(Blur), typeof(double), typeof(GlassMaterial), 3.0, validateValue: IsLength, defaultValueCreator: static m => ((GlassMaterial)m).DefaultBlur);

	public static readonly BindableProperty RefractionProperty = Create(nameof(Refraction), typeof(GlassMaterial), 0.8, IsPart);

	public static readonly BindableProperty ThicknessProperty = Create(nameof(Thickness), typeof(GlassMaterial), 15, IsLength);

	public static readonly BindableProperty HighlightProperty = Create(nameof(Highlight), typeof(GlassMaterial), 0.85, IsPart);

	public static readonly BindableProperty SaturationProperty = Create(nameof(Saturation), typeof(GlassMaterial), 1.35, IsLength);

	/// <summary>Gets or sets how much what is behind the glass is blurred, in units.</summary>
	public double Blur
	{
		get => (double)GetValue(BlurProperty);
		set => SetValue(BlurProperty, value);
	}

	/// <summary>Gets or sets how far the edge bends what is behind it, from 0 (not at all) to 1.</summary>
	public double Refraction
	{
		get => (double)GetValue(RefractionProperty);
		set => SetValue(RefractionProperty, value);
	}

	/// <summary>Gets or sets the width of the bent edge, in units.</summary>
	public double Thickness
	{
		get => (double)GetValue(ThicknessProperty);
		set => SetValue(ThicknessProperty, value);
	}

	/// <summary>Gets or sets the strength of the light on the rim, from 0 to 1.</summary>
	public double Highlight
	{
		get => (double)GetValue(HighlightProperty);
		set => SetValue(HighlightProperty, value);
	}

	/// <summary>Gets or sets the saturation of what is behind the glass: 1 keeps it, 0 is gray.</summary>
	public double Saturation
	{
		get => (double)GetValue(SaturationProperty);
		set => SetValue(SaturationProperty, value);
	}

	private protected virtual double DefaultBlur => 3;

	/// <inheritdoc/>
	protected override BackdropStyle CreateStyle() => new GlassStyle
	{
		BlurRadius = (float)Blur, Refraction = (float)(Refraction * FullRefraction), EdgeWidth = (float)Thickness,
		Highlight = (float)Highlight, Saturation = (float)Saturation,
	};
}

/// <summary>Frosted glass, for panels with text: more blur and more tint than <see cref="GlassMaterial"/>, light or dark as the theme is.</summary>
public class FrostedGlassMaterial : GlassMaterial
{
	private protected override double DefaultBlur => 8;

	private protected override bool IsClear => false;

	private protected override (GlassStyle Light, GlassStyle Dark) Looks => (GlassStyle.FrostedLight, GlassStyle.FrostedDark);
}

/// <summary>
/// Acrylic. A strong blur and a tint, flat, without the bent edge and the light of glass. It is light or dark as the theme
/// is.
/// </summary>
public class AcrylicMaterial : BackdropMaterial
{
	public static readonly BindableProperty BlurProperty = Create(nameof(Blur), typeof(AcrylicMaterial), 20, IsLength);

	/// <summary>Gets or sets how much what is behind the view is blurred, in units.</summary>
	public double Blur
	{
		get => (double)GetValue(BlurProperty);
		set => SetValue(BlurProperty, value);
	}

	private protected override bool IsClear => false;

	private protected override (GlassStyle Light, GlassStyle Dark) Looks => (GlassStyle.AcrylicLight, GlassStyle.AcrylicDark);

	/// <inheritdoc/>
	protected override BackdropStyle CreateStyle()
	{
		var style = GlassStyle.AcrylicLight;
		style.BlurRadius = (float)Blur;
		return style;
	}
}

/// <summary>Makes a <see cref="SurfaceMaterial"/> from its name: None, Glass, Metal, Wood and so on.</summary>
public sealed class SurfaceMaterialConverter : TypeConverter
{
	static readonly string[] s_names = ["None", "Glass", "FrostedGlass", "Acrylic", "Metal", "Wood", "CarbonFiber", "Leather", "Paper", "Stone", "Plastic", "Soft", "Holographic"];

	/// <inheritdoc/>
	public override bool CanConvertFrom(ITypeDescriptorContext? context, Type sourceType) => sourceType == typeof(string) || base.CanConvertFrom(context, sourceType);

	/// <inheritdoc/>
	public override object? ConvertFrom(ITypeDescriptorContext? context, CultureInfo? culture, object value) =>
		value is string text ? Create(text) : base.ConvertFrom(context, culture, value);

	/// <inheritdoc/>
	public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;

	/// <inheritdoc/>
	public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context) => new(s_names);

	internal static SurfaceMaterial? Create(string name) => name.Trim().ToUpperInvariant() switch
	{
		"" or "NONE" => null,
		"GLASS" => new GlassMaterial(),
		"FROSTEDGLASS" => new FrostedGlassMaterial(),
		"ACRYLIC" => new AcrylicMaterial(),
		"METAL" => new MetalMaterial(),
		"WOOD" => new WoodMaterial(),
		"CARBONFIBER" => new CarbonFiberMaterial(),
		"LEATHER" => new LeatherMaterial(),
		"PAPER" => new PaperMaterial(),
		"STONE" => new StoneMaterial(),
		"PLASTIC" => new PlasticMaterial(),
		"SOFT" => new SoftMaterial(),
		"HOLOGRAPHIC" => new HolographicMaterial(),
		_ => throw new FormatException($"{name} is not a material. Use {string.Join(", ", s_names)}."),
	};
}
