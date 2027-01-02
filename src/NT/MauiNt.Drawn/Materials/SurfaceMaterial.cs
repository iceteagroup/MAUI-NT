// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace Microsoft.Maui.Controls;

/// <summary>
/// What a view has instead of its background (<see cref="Nt.MaterialProperty"/>): <see cref="GlassMaterial"/>,
/// <see cref="FrostedGlassMaterial"/>, <see cref="AcrylicMaterial"/> or <see cref="MetalMaterial"/>. XAML also takes the
/// names Glass, FrostedGlass, Acrylic, Metal and None. See docs/MATERIALS.md.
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
	internal abstract MgMaterialLook CreateLook(double darkness);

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

/// <summary>A material that shows what is behind the view, blurred and with a tint.</summary>
public abstract class BackdropMaterial : SurfaceMaterial
{
	public static readonly BindableProperty AppearanceProperty =
		BindableProperty.Create(nameof(Appearance), typeof(MaterialAppearance), typeof(BackdropMaterial), MaterialAppearance.Automatic);

	public static readonly BindableProperty TintProperty =
		BindableProperty.Create(nameof(Tint), typeof(Color), typeof(BackdropMaterial), null);

	public static readonly BindableProperty TintOpacityProperty =
		Create(nameof(TintOpacity), typeof(BackdropMaterial), double.NaN, static (m, v) => double.IsNaN((double)v) || IsPart(m, v));

	private protected BackdropMaterial()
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

	private protected abstract bool IsClear { get; }

	private protected abstract (RenderColor Light, RenderColor Dark) Tints { get; }

	private protected RenderColor CurrentTint(double darkness)
	{
		RenderColor tint;
		if (Tint is { } own)
		{
			tint = own.ToRender();
		}
		else
		{
			var (light, dark) = Tints;
			byte Mix(byte a, byte b) => (byte)Math.Round(a + (b - a) * Math.Clamp(darkness, 0, 1));
			tint = new RenderColor(Mix(light.Red, dark.Red), Mix(light.Green, dark.Green), Mix(light.Blue, dark.Blue), Mix(light.Alpha, dark.Alpha));
		}
		return double.IsNaN(TintOpacity) ? tint : tint.WithAlpha((byte)Math.Round(TintOpacity * 255));
	}

	/// <summary>How bright the view looks over something of the <paramref name="brightness"/>: a tint of its own counts.</summary>
	internal float Over(float brightness)
	{
		if (Tint is not { } tint)
			return brightness;
		var opacity = double.IsNaN(TintOpacity) ? tint.Alpha : TintOpacity;
		var own = 0.299 * tint.Red + 0.587 * tint.Green + 0.114 * tint.Blue;
		return (float)(brightness * (1 - opacity) + own * opacity);
	}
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

	private protected override bool IsClear => true;

	private protected override (RenderColor Light, RenderColor Dark) Tints => (new(251, 252, 255, 118), new(42, 48, 64, 84));

	internal override MgMaterialLook CreateLook(double darkness) => new()
	{
		Blur = (float)Blur, Refraction = (float)(Refraction * FullRefraction), EdgeWidth = (float)Thickness,
		Highlight = (float)Highlight, Saturation = (float)Saturation, Color = CurrentTint(darkness),
	};
}

/// <summary>Frosted glass, for panels with text: more blur and more tint than <see cref="GlassMaterial"/>, light or dark as the theme is.</summary>
public class FrostedGlassMaterial : GlassMaterial
{
	private protected override double DefaultBlur => 8;

	private protected override bool IsClear => false;

	// Black text on the light one and white text on the dark one can be read over anything.
	private protected override (RenderColor Light, RenderColor Dark) Tints => (new(250, 251, 255, 132), new(36, 38, 46, 150));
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

	private protected override (RenderColor Light, RenderColor Dark) Tints => (new(249, 249, 249, 150), new(40, 40, 40, 160));

	internal override MgMaterialLook CreateLook(double darkness) => new() { Blur = (float)Blur, Saturation = 1.25f, Color = CurrentTint(darkness) };
}

/// <summary>The surface of a <see cref="MetalMaterial"/>.</summary>
public enum MetalFinish
{
	/// <summary>Fine horizontal scratches and a soft light.</summary>
	Brushed,

	/// <summary>Smooth, with the reflection of a horizon.</summary>
	Polished,
}

/// <summary>
/// A plate of metal, with a lit rim and a shadow. Nothing shows through; text on it is black or white, as its color is.
/// </summary>
public class MetalMaterial : SurfaceMaterial
{
	static readonly Color s_steel = Color.FromRgb(196, 200, 206);

	public static readonly BindableProperty ColorProperty = BindableProperty.Create(nameof(Color), typeof(Color), typeof(MetalMaterial), s_steel);

	public static readonly BindableProperty FinishProperty = BindableProperty.Create(nameof(Finish), typeof(MetalFinish), typeof(MetalMaterial), MetalFinish.Brushed);

	public static readonly BindableProperty HighlightProperty = Create(nameof(Highlight), typeof(MetalMaterial), 0.85, IsPart);

	/// <summary>Gets or sets the color of the metal; steel by default. Its alpha is not used.</summary>
	public Color Color
	{
		get => (Color?)GetValue(ColorProperty) ?? s_steel;
		set => SetValue(ColorProperty, value);
	}

	/// <summary>Gets or sets whether it is brushed or polished.</summary>
	public MetalFinish Finish
	{
		get => (MetalFinish)GetValue(FinishProperty);
		set => SetValue(FinishProperty, value);
	}

	/// <summary>Gets or sets the strength of the light on it, from 0 to 1.</summary>
	public double Highlight
	{
		get => (double)GetValue(HighlightProperty);
		set => SetValue(HighlightProperty, value);
	}

	/// <summary>Whether white text is easier to read on it than black text.</summary>
	internal bool IsDark
	{
		get
		{
			static double Linear(double value) => value <= 0.04 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
			var color = Color;
			return 0.2126 * Linear(color.Red) + 0.7152 * Linear(color.Green) + 0.0722 * Linear(color.Blue) < 0.2;
		}
	}

	internal override MgMaterialLook CreateLook(double darkness) => new()
	{
		IsMetal = true, IsPolished = Finish == MetalFinish.Polished, Highlight = (float)Highlight, Color = Color.ToRender().WithAlpha(255),
	};
}

/// <summary>Makes a <see cref="SurfaceMaterial"/> from its name: Glass, FrostedGlass, Acrylic, Metal or None.</summary>
public sealed class SurfaceMaterialConverter : TypeConverter
{
	static readonly string[] s_names = ["None", "Glass", "FrostedGlass", "Acrylic", "Metal"];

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
		_ => throw new FormatException($"{name} is not a material. Use {string.Join(", ", s_names)}."),
	};
}
