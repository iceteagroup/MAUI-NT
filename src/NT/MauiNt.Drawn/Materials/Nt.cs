// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

[assembly: Microsoft.Maui.Controls.XmlnsDefinition("http://schemas.microsoft.com/dotnet/2021/maui", "Microsoft.Maui.Controls")]

namespace Microsoft.Maui.Controls;

/// <summary>
/// What MAUI-NT adds to every view, with the same names as in WinForms-NT and WPF-NT: <c>bar.Material = new GlassMaterial()</c>
/// in C#, <c>&lt;Border Nt.Material="Glass"&gt;</c> in XAML. See docs/MATERIALS.md.
/// </summary>
/// <remarks>
/// <para>A Border, a Button, a layout and every other view that draws a background have the material in place of it.</para>
/// <para>
/// Under increased contrast, the system's reduced transparency, and where <see cref="PreferSolid"/> asks for it, glass and
/// acrylic are a solid surface in the theme's color. Metal is only under increased contrast.
/// </para>
/// <para>
/// Labels on a material are black or white with it, unless they have a color of their own. Others take the color from the
/// dynamic resource <see cref="MaterialForegroundResource"/>.
/// </para>
/// </remarks>
public static class Nt
{
	/// <summary>The key of the color for text and symbols on a material, in the resources of each view with one.</summary>
	public const string MaterialForegroundResource = "Nt.MaterialForeground";

	/// <summary>What a view is made of; null for its own background.</summary>
	public static readonly BindableProperty MaterialProperty = BindableProperty.CreateAttached("Material", typeof(SurfaceMaterial), typeof(Nt), null);

	/// <summary>The corners of a material on a layout or another view without corners of its own, in units (a Border has its shape, a Button its corners).</summary>
	public static readonly BindableProperty CornerRadiusProperty =
		BindableProperty.CreateAttached("CornerRadius", typeof(double), typeof(Nt), 0.0, validateValue: static (_, v) => (double)v is >= 0 and < double.PositiveInfinity);

	static readonly BindablePropertyKey s_isMaterialDarkKey = BindableProperty.CreateAttachedReadOnly("IsMaterialDark", typeof(bool), typeof(Nt), false);

	/// <summary>Whether the surface is dark now, so that what is on it has to be light.</summary>
	public static readonly BindableProperty IsMaterialDarkProperty = s_isMaterialDarkKey.BindableProperty;

	static readonly BindablePropertyKey s_isMaterialActiveKey = BindableProperty.CreateAttachedReadOnly("IsMaterialActive", typeof(bool), typeof(Nt), false);

	/// <summary>Whether the view shows its material now, and not a solid surface.</summary>
	public static readonly BindableProperty IsMaterialActiveProperty = s_isMaterialActiveKey.BindableProperty;

	static bool s_preferSolid;

	extension(View view)
	{
		/// <summary>
		/// Gets or sets what the view is made of: <see cref="GlassMaterial"/>, <see cref="MetalMaterial"/>,
		/// <see cref="WoodMaterial"/> or another <see cref="SurfaceMaterial"/>, or null for its own background.
		/// </summary>
		public SurfaceMaterial? Material
		{
			get => GetMaterial(view);
			set => SetMaterial(view, value);
		}
	}

	/// <summary>Gets <see cref="MaterialProperty"/>.</summary>
	public static SurfaceMaterial? GetMaterial(BindableObject view) => (SurfaceMaterial?)view.GetValue(MaterialProperty);

	/// <summary>Sets <see cref="MaterialProperty"/>.</summary>
	public static void SetMaterial(BindableObject view, SurfaceMaterial? value) => view.SetValue(MaterialProperty, value);

	/// <summary>Gets <see cref="CornerRadiusProperty"/>.</summary>
	public static double GetCornerRadius(BindableObject view) => (double)view.GetValue(CornerRadiusProperty);

	/// <summary>Sets <see cref="CornerRadiusProperty"/>.</summary>
	public static void SetCornerRadius(BindableObject view, double value) => view.SetValue(CornerRadiusProperty, value);

	/// <summary>Gets <see cref="IsMaterialDarkProperty"/>.</summary>
	public static bool GetIsMaterialDark(BindableObject view) => (bool)view.GetValue(IsMaterialDarkProperty);

	/// <summary>Gets <see cref="IsMaterialActiveProperty"/>.</summary>
	public static bool GetIsMaterialActive(BindableObject view) => (bool)view.GetValue(IsMaterialActiveProperty);

	/// <summary>
	/// Gets or sets whether views of glass and acrylic are solid. On by default over a remote connection, where everything
	/// that moves behind them has to be sent again with them. Set on the UI thread.
	/// </summary>
	public static bool PreferSolid
	{
		get => s_preferSolid;
		set
		{
			if (s_preferSolid == value)
				return;
			s_preferSolid = value;
			MgTheme.RaiseChanged();
		}
	}

	internal static bool Shows(SurfaceMaterial material) =>
		!MgAccessibilitySettings.IncreaseContrast && (material is not BackdropMaterial || (!s_preferSolid && !MgAccessibilitySettings.ReduceTransparency));

	internal static void SetState(BindableObject view, bool active, bool dark)
	{
		view.SetValue(s_isMaterialActiveKey, active);
		view.SetValue(s_isMaterialDarkKey, dark);
	}

	internal static void Map(IViewHandler handler, IView view)
	{
		if (handler is not IMgViewHandler { Node: { } node } || view is not VisualElement element)
			return;
		var material = GetMaterial(element);
		if (node.Material?.Material == material)
		{
			if (material is not null)
				node.Invalidate();
			return;
		}
		node.Material?.Remove(material is null);
		node.Material = material is null ? null : new MgMaterialSurface(node, element, material);
	}
}
