// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using Microsoft.Maui.Graphics;

namespace MauiNt.Theming;

/// <summary>
/// A theme definition with its <c>extends</c> chain merged and every color reference resolved: the tokens' colors for
/// the light and the dark variant, and the metrics with typed accessors.
/// </summary>
public sealed class ResolvedTheme
{
	readonly Dictionary<string, Color> _light;
	readonly Dictionary<string, Color> _dark;

	ResolvedTheme(ThemeDefinition merged, Dictionary<string, Color> light, Dictionary<string, Color> dark)
	{
		Definition = merged;
		_light = light;
		_dark = dark;
	}

	/// <summary>Gets the merged definition (base theme entries overridden by the definition's).</summary>
	public ThemeDefinition Definition { get; }

	/// <summary>Gets the theme family name.</summary>
	public string Name => Definition.Name;

	/// <summary>Gets the tokens' colors of one variant.</summary>
	public IReadOnlyDictionary<string, Color> Colors(bool dark) => dark ? _dark : _light;

	/// <summary>Gets a token's color, transparent when the theme doesn't set it.</summary>
	public Color Color(string token, bool dark) => (dark ? _dark : _light).TryGetValue(token, out var color) ? color : Microsoft.Maui.Graphics.Colors.Transparent;

	/// <summary>Gets a metric as a number.</summary>
	public double Number(string metric, double fallback) =>
		Definition.Metrics.TryGetValue(metric, out var value) && double.TryParse(value.Split(',')[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : fallback;

	/// <summary>Gets a metric as a thickness (<c>"8"</c>, <c>"8,4"</c> or <c>"l,t,r,b"</c>).</summary>
	public Thickness Thickness(string metric, Thickness fallback)
	{
		if (!Definition.Metrics.TryGetValue(metric, out var value))
			return fallback;
		var parts = value.Split(',').Select(p => double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : 0).ToArray();
		return parts.Length switch
		{
			1 => new Thickness(parts[0]),
			2 => new Thickness(parts[0], parts[1]),
			4 => new Thickness(parts[0], parts[1], parts[2], parts[3]),
			_ => fallback,
		};
	}

	/// <summary>Gets a metric as text.</summary>
	public string Text(string metric, string fallback) => Definition.Metrics.TryGetValue(metric, out var value) ? value : fallback;

	/// <summary>Gets a font-family metric's candidates, in order.</summary>
	public string[] Families(string metric) => Text(metric, "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

	/// <summary>
	/// Merges <paramref name="definition"/> over its base themes (found with <paramref name="lookup"/>) and resolves the
	/// colors.
	/// </summary>
	public static ResolvedTheme Resolve(ThemeDefinition definition, Func<string, ThemeDefinition?> lookup)
	{
		var chain = new List<ThemeDefinition> { definition };
		for (var d = definition; d.Extends is { Length: > 0 } baseName;)
		{
			d = lookup(baseName) ?? throw new InvalidOperationException($"Theme '{definition.Name}' extends '{baseName}', which isn't registered.");
			if (chain.Contains(d))
				throw new InvalidOperationException($"Theme '{definition.Name}' extends itself through '{baseName}'.");
			chain.Add(d);
		}
		chain.Reverse();

		var merged = new ThemeDefinition { Name = definition.Name, Extends = definition.Extends, Description = definition.Description };
		foreach (var d in chain)
		{
			foreach (var (k, v) in d.Palette)
				merged.Palette[k] = v;
			foreach (var (k, v) in d.Tokens)
				merged.Tokens[k] = v;
			foreach (var (k, v) in d.Metrics)
				merged.Metrics[k] = v;
		}

		return new ResolvedTheme(merged, ResolveVariant(merged, dark: false), ResolveVariant(merged, dark: true));
	}

	static Dictionary<string, Color> ResolveVariant(ThemeDefinition theme, bool dark)
	{
		var palette = new Dictionary<string, Color>(StringComparer.Ordinal);
		var resolving = new HashSet<string>(StringComparer.Ordinal);

		Color? PaletteColor(string name)
		{
			if (palette.TryGetValue(name, out var known))
				return known;
			if (!theme.Palette.TryGetValue(name, out var reference) || !resolving.Add(name))
				return null;
			var color = Parse(reference.For(dark), PaletteColor);
			resolving.Remove(name);
			if (color is not null)
				palette[name] = color;
			return color;
		}

		var result = new Dictionary<string, Color>(StringComparer.Ordinal);
		foreach (var (token, reference) in theme.Tokens)
		{
			if (Parse(reference.For(dark), PaletteColor) is { } color)
				result[token] = color;
		}
		return result;
	}

	/// <summary>Parses a color reference: <c>#RGB</c>, <c>#RRGGBB</c>, <c>#AARRGGBB</c> or a palette name, with an optional <c>@opacity</c>.</summary>
	public static Color? Parse(string text, Func<string, Color?> palette)
	{
		text = text.Trim();
		var opacity = 1.0;
		var at = text.LastIndexOf('@');
		if (at > 0 && double.TryParse(text.AsSpan(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var o))
		{
			opacity = Math.Clamp(o, 0, 1);
			text = text[..at];
		}
		var color = text.StartsWith('#') ? ParseHex(text) : palette(text);
		return color is null || opacity >= 1 ? color : color.WithAlpha((float)(color.Alpha * opacity));
	}

	/// <summary>Parses <c>#RGB</c>, <c>#RRGGBB</c> or <c>#AARRGGBB</c> (alpha first, as XAML and the theme format write it).</summary>
	public static Color? ParseHex(string text)
	{
		var hex = text.TrimStart('#');
		if (!uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
			return null;
		return hex.Length switch
		{
			3 => Microsoft.Maui.Graphics.Color.FromRgb((int)((v >> 8) & 0xF) * 17, (int)((v >> 4) & 0xF) * 17, (int)(v & 0xF) * 17),
			6 => Microsoft.Maui.Graphics.Color.FromRgb((int)(v >> 16) & 0xFF, (int)(v >> 8) & 0xFF, (int)v & 0xFF),
			8 => Microsoft.Maui.Graphics.Color.FromRgba((int)(v >> 16) & 0xFF, (int)(v >> 8) & 0xFF, (int)v & 0xFF, (int)(v >> 24) & 0xFF),
			_ => null,
		};
	}

	/// <summary>Writes a color as <c>#RRGGBB</c>, or <c>#AARRGGBB</c> when it isn't opaque.</summary>
	public static string ToHex(Color color)
	{
		color.ToRgba(out var r, out var g, out var b, out var a);
		return a == 255 ? $"#{r:X2}{g:X2}{b:X2}" : $"#{a:X2}{r:X2}{g:X2}{b:X2}";
	}
}
