// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Theming;

/// <summary>
/// Applies a theme to a MAUI application: the theme mode names a family and optionally a variant (<c>Fluent</c> follows
/// the system's light or dark setting, <c>Fluent.Light</c> and <c>Fluent.Dark</c> fix it, <c>Native</c> picks the
/// family of the system, <see cref="ThemeFamilies.NativeFamily"/>).
/// </summary>
/// <remarks>
/// Applying a theme puts one resource dictionary first in <c>Application.Resources.MergedDictionaries</c>, so the app's
/// own resources and styles win over it. It holds:
/// <list type="bullet">
/// <item><c>Nt.&lt;Token&gt;</c> colors and <c>Nt.&lt;Token&gt;Brush</c> brushes for every token, switched between the
/// light and dark variant when the effective app theme changes (use them with DynamicResource);</item>
/// <item>the metrics: <c>Nt.FontFamily</c>, <c>Nt.FontSize</c>, the type scale (<c>Nt.H1FontSize</c> ...),
/// <c>Nt.CornerRadius</c>, <c>Nt.ControlHeight</c> and the paddings;</item>
/// <item>implicit styles for the MAUI controls and keyed styles (<c>AccentButtonStyle</c>, <c>CardStyle</c>,
/// <c>TitleTextStyle</c>, ...), see <see cref="NtStyles"/>.</item>
/// </list>
/// It also sets the drawn controls' own tokens (MgTheme) from the theme, so text fields, pickers, menus, tabs and
/// focus rings that the styles don't reach match too.
/// </remarks>
internal static class NtTheme
{
	static Application? s_application;
	static ResourceDictionary? s_resources;
	static bool? s_appliedDark;

	/// <summary>Gets the mode last applied (<c>Fluent</c>, <c>Fluent.Dark</c>, ...).</summary>
	public static string Mode { get; private set; } = "";

	/// <summary>Gets the applied theme family.</summary>
	public static ResolvedTheme? Current { get; private set; }

	/// <summary>Gets whether the dark variant shows now.</summary>
	public static bool IsDark => s_appliedDark ?? false;

	/// <summary>Raised after a theme is applied or the variant changes.</summary>
	public static event EventHandler? Changed;

	/// <summary>Splits a theme mode into the family and the fixed variant (null when it follows the system).</summary>
	public static (string Family, AppTheme Variant) ParseMode(string mode)
	{
		var family = mode.Trim();
		var variant = AppTheme.Unspecified;
		if (family.EndsWith(".Light", StringComparison.OrdinalIgnoreCase))
		{
			variant = AppTheme.Light;
			family = family[..^6];
		}
		else if (family.EndsWith(".Dark", StringComparison.OrdinalIgnoreCase))
		{
			variant = AppTheme.Dark;
			family = family[..^5];
		}
		else if (family.Equals("Light", StringComparison.OrdinalIgnoreCase) || family.Equals("Dark", StringComparison.OrdinalIgnoreCase))
		{
			variant = family.Equals("Dark", StringComparison.OrdinalIgnoreCase) ? AppTheme.Dark : AppTheme.Light;
			family = "Native";
		}
		if (family.Length == 0 || family.Equals("Native", StringComparison.OrdinalIgnoreCase) || family.Equals("System", StringComparison.OrdinalIgnoreCase))
			family = ThemeFamilies.NativeFamily;
		return (family, variant);
	}

	/// <summary>
	/// Applies <c>Application.ThemeMode</c>: a theme mode, <c>None</c> (no theme: the drawn controls' own look) or the
	/// path of a theme file (<c>*.theme.json</c>, registered and applied following the light or dark setting).
	/// </summary>
	public static void ApplyThemeMode(string? mode, Application application)
	{
		mode = string.IsNullOrWhiteSpace(mode) ? "Native" : mode.Trim();
		if (mode.Equals("None", StringComparison.OrdinalIgnoreCase))
		{
			Clear(application);
			return;
		}
		if (mode.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
			mode = ThemeFamilies.Load(mode).Name;
		Apply(mode, application);
	}

	/// <summary>Removes the applied theme: the app's own resources and the drawn controls' default look remain.</summary>
	static void Clear(Application application)
	{
		if (s_resources is not null)
			((IList<ResourceDictionary>)application.Resources.MergedDictionaries).Remove(s_resources);
		s_resources = null;
		if (s_defaultLight is not null && s_defaultDark is not null)
		{
			MgTheme.Light = s_defaultLight;
			MgTheme.Dark = s_defaultDark;
			MgTheme.RaiseChanged();
		}
		Current = null;
		Mode = "None";
		s_appliedDark = null;
		Changed?.Invoke(null, EventArgs.Empty);
	}

	/// <summary>Applies the theme again when its family was registered anew (the theme builder's live preview).</summary>
	internal static void OnRegistered(string family)
	{
		if (Current is not null && s_application is not null && Current.Name.Equals(family, StringComparison.OrdinalIgnoreCase))
			Apply(Mode, s_application);
	}

	/// <summary>Applies a theme mode to <paramref name="application"/> (Application.Current when null).</summary>
	public static void Apply(string mode, Application? application = null)
	{
		application ??= Application.Current ?? throw new InvalidOperationException("No MAUI application is running.");
		var (family, variant) = ParseMode(mode);
		Apply(ThemeFamilies.Get(family), variant, application);
		Mode = mode;
	}

	/// <summary>Applies a resolved theme (a registered family, or a definition being edited in the theme builder).</summary>
	public static void Apply(ResolvedTheme theme, AppTheme variant = AppTheme.Unspecified, Application? application = null)
	{
		application ??= Application.Current ?? throw new InvalidOperationException("No MAUI application is running.");
		if (!ReferenceEquals(s_application, application))
		{
			if (s_application is not null)
				s_application.RequestedThemeChanged -= OnRequestedThemeChanged;
			s_application = application;
			application.RequestedThemeChanged += OnRequestedThemeChanged;
		}

		Current = theme;
		Mode = variant == AppTheme.Unspecified ? theme.Name : $"{theme.Name}.{variant}";
		SetDrawnTokens(theme);
		application.UserAppTheme = variant;

		var resources = application.Resources;
		if (s_resources is null || !resources.MergedDictionaries.Contains(s_resources))
		{
			s_resources = new ResourceDictionary();
			((IList<ResourceDictionary>)resources.MergedDictionaries).Insert(0, s_resources);
		}
		s_appliedDark = null;
		Refresh(application);
		NtStyles.Fill(s_resources, theme);
	}

	static void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e)
	{
		if (s_application is not null)
			Refresh(s_application);
	}

	static void Refresh(Application application)
	{
		if (Current is null || s_resources is null)
			return;
		var dark = application.RequestedTheme == AppTheme.Dark;
		if (s_appliedDark == dark)
			return;
		s_appliedDark = dark;
		foreach (var (token, color) in Current.Colors(dark))
		{
			s_resources[$"Nt.{token}"] = color;
			s_resources[$"Nt.{token}Brush"] = new SolidColorBrush(color);
			// What is on a view with a material has the color of that; where the theme has no material, this one.
			if (token == "WindowForeground")
				s_resources[Nt.MaterialForegroundResource] = color;
		}
		Changed?.Invoke(null, EventArgs.Empty);
	}

	/// <summary>The first installed family of a font metric, or the drawn backend's default.</summary>
	internal static string Family(ResolvedTheme theme, string metric)
	{
		foreach (var candidate in theme.Families(metric))
		{
			if (MgFonts.Provider?.MatchFamily(candidate, 400, false) is not null)
				return candidate;
		}
		return metric == "MonospaceFontFamily" ? "monospace" : MgFonts.DefaultFamily ?? "sans-serif";
	}

	/// <summary>Sets the drawn controls' tokens (what text fields, pickers, menus and tabs draw with) from the theme.</summary>
	static void SetDrawnTokens(ResolvedTheme theme)
	{
		MgTheme Map(MgTheme basis, bool dark)
		{
			RenderColor C(string token) => theme.Color(token, dark).ToRender();
			return basis with
			{
				Background = C("WindowBackground"),
				Surface = C("PopupBackground"),
				SurfaceVariant = C("TrackBackground"),
				OnSurface = C("WindowForeground"),
				OnSurfaceMuted = C("MutedForeground"),
				Outline = C("InputBorder"),
				Primary = C("Accent"),
				OnPrimary = C("OnAccent"),
				PrimaryContainer = C("AccentSoft"),
				Error = C("Danger"),
				CornerRadius = (float)theme.Number("CornerRadius", basis.CornerRadius),
				ControlHeight = (float)theme.Number("ControlHeight", basis.ControlHeight),
				FocusRingWidth = (float)theme.Number("FocusRingThickness", basis.FocusRingWidth),
				FontFamily = Family(theme, "FontFamily"),
				FontSize = (float)theme.Number("FontSize", basis.FontSize),
				MenuItemPadding = theme.Thickness("MenuItemPadding", basis.MenuItemPadding),
				// (a finger needs more than a theme made for a pointer gives)
				MinimumItemHeight = OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() ? 32 : 0,
				PopupCornerRadius = (float)theme.Number("LargeCornerRadius", basis.PopupCornerRadius),
			};
		}

		s_defaultLight ??= MgTheme.Light;
		s_defaultDark ??= MgTheme.Dark;
		MgTheme.Light = Map(s_defaultLight, dark: false);
		MgTheme.Dark = Map(s_defaultDark, dark: true);
		MgTheme.RaiseChanged();
	}

	static MgTheme? s_defaultLight, s_defaultDark;
}
