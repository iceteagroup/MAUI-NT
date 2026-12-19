// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.Concurrent;
using System.Globalization;
using MauiNt.Theming;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>
/// Colors of the modern controls. Every color has a palette name (<c>"ChipLabel.Success"</c>, the names of MAUI NT and
/// WinForms NT) and a light and a dark default. A <see cref="Color"/> or <see cref="SolidColorBrush"/> resource with the
/// palette name, anywhere above the control or in the application, restyles it. Without one, a color that has a theme
/// token takes it from the applied NT theme (<see cref="NtTheme"/>), so the controls follow Fluent, Material, iOS, ...;
/// the light or dark default applies otherwise.
/// </summary>
public static class ModernTheme
{
	static readonly ConcurrentDictionary<string, Color> s_parsed = new();

	/// <summary>Gets whether the controls draw their dark colors (the application's effective theme).</summary>
	public static bool IsDark => Application.Current?.RequestedTheme == AppTheme.Dark;

	/// <summary>Gets a palette color for <paramref name="element"/>.</summary>
	/// <param name="element">The control (its resources and its parents' are searched for the palette name).</param>
	/// <param name="name">The palette name.</param>
	/// <param name="light">The light default (<c>#RRGGBB</c> or <c>#AARRGGBB</c>).</param>
	/// <param name="dark">The dark default.</param>
	/// <param name="token">The NT theme token that replaces the defaults when a theme is applied, or null.</param>
	public static Color Get(Element? element, string name, string light, string dark, string? token = null)
	{
		if (Find(element, name) is { } custom)
			return custom;
		var isDark = IsDark;
		if (token is not null && NtTheme.Current is { } theme && theme.Colors(isDark).TryGetValue(token, out var themed))
			return themed;
		return Parse(isDark ? dark : light);
	}

	/// <summary>
	/// A track color (meters, gauges, segmented buttons): the palette name, else the theme's track token softened toward
	/// the view background (themes draw slider tracks strong), else the defaults.
	/// </summary>
	public static Color SoftTrack(Element? element, string name, string light, string dark)
	{
		if (Find(element, name) is { } custom)
			return custom;
		var isDark = IsDark;
		if (NtTheme.Current is { } theme)
		{
			var background = theme.Color("ViewBackground", isDark).WithAlpha(1);
			var track = theme.Color("TrackBackground", isDark);
			var solid = Mix(background, track.WithAlpha(1), track.Alpha);
			return Mix(background, solid, isDark ? 0.4 : 0.25);
		}
		return Parse(isDark ? dark : light);
	}

	/// <summary>Gets a resource color by key from the element's resources, its parents' or the application's.</summary>
	public static Color? Find(Element? element, string key)
	{
		for (var e = element; e is not null; e = e.Parent)
		{
			if (e is VisualElement { Resources: { } resources } && resources.TryGetValue(key, out var value) && ToColor(value) is { } color)
				return color;
		}
		return Application.Current?.Resources is { } app && app.TryGetValue(key, out var appValue) ? ToColor(appValue) : null;
	}

	static Color? ToColor(object? value) => value switch
	{
		Color c => c,
		SolidColorBrush b => b.Color,
		string s => ResolvedTheme.ParseHex(s),
		_ => null,
	};

	/// <summary>Parses <c>#RRGGBB</c> or <c>#AARRGGBB</c>.</summary>
	public static Color Parse(string text) => s_parsed.GetOrAdd(text, static t => ResolvedTheme.ParseHex(t) ?? Colors.Transparent);

	/// <summary>Text that reads on <paramref name="fill"/>: white on dark and saturated fills, near-black on light ones.</summary>
	public static Color OnColor(Color fill)
	{
		static double Linear(float c) => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
		var luminance = 0.2126 * Linear(fill.Red) + 0.7152 * Linear(fill.Green) + 0.0722 * Linear(fill.Blue);
		return luminance > 0.36 ? Color.FromRgb(0x10, 0x18, 0x28) : Colors.White;
	}

	/// <summary>The color with its alpha multiplied by <paramref name="opacity"/>.</summary>
	public static Color WithOpacity(Color color, double opacity) => color.WithAlpha((float)(color.Alpha * Math.Clamp(opacity, 0, 1)));

	/// <summary>Mixes two colors (<paramref name="t"/> = 0 gives <paramref name="a"/>).</summary>
	public static Color Mix(Color a, Color b, double t)
	{
		var f = (float)Math.Clamp(t, 0, 1);
		return new Color(a.Red + (b.Red - a.Red) * f, a.Green + (b.Green - a.Green) * f, a.Blue + (b.Blue - a.Blue) * f, a.Alpha + (b.Alpha - a.Alpha) * f);
	}

	/// <summary>The font family the controls draw with: the theme's, else the backend's default.</summary>
	public static string FontFamily => Application.Current?.Resources.TryGetValue("Nt.FontFamily", out var f) == true && f is string family ? family : Microsoft.Maui.Platform.MauiGraphics.MgFonts.DefaultFamily ?? "sans-serif";

	/// <summary>The monospace family (captions of KPI panels, timestamps).</summary>
	public static string MonospaceFontFamily => Application.Current?.Resources.TryGetValue("Nt.MonospaceFontFamily", out var f) == true && f is string family ? family : "monospace";

	/// <summary>The theme's base font size, 14 without a theme.</summary>
	public static float FontSize => Application.Current?.Resources.TryGetValue("Nt.FontSize", out var f) == true && f is double size ? (float)size : 14f;

	internal static string Format(double value, string? format) => string.IsNullOrEmpty(format) ? value.ToString("0.##", CultureInfo.CurrentCulture) : value.ToString(format, CultureInfo.CurrentCulture);
}
