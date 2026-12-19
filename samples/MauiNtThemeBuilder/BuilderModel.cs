using MauiNt.Theming;

namespace MauiNtThemeBuilder;

/// <summary>
/// The theme being built: a base family and this theme's overrides of its palette, tokens and metrics. The definition
/// it saves extends the base, in the NT theme format (theme.schema.json).
/// </summary>
public sealed class BuilderModel
{
	public string Name { get; set; } = "Contoso";

	public string BaseFamily { get; set; } = "Fluent";

	public string? Description { get; set; } = "A custom theme made with the MAUI NT theme builder.";

	public Dictionary<string, ColorReference> Palette { get; } = new(StringComparer.Ordinal);

	public Dictionary<string, ColorReference> Tokens { get; } = new(StringComparer.Ordinal);

	public Dictionary<string, string> Metrics { get; } = new(StringComparer.Ordinal);

	/// <summary>Raised after every edit.</summary>
	public event EventHandler? Changed;

	public ThemeDefinition BaseDefinition => ThemeFamilies.Find(BaseFamily) ?? ThemeFamilies.Find("Fluent")!;

	/// <summary>The definition the builder saves.</summary>
	public ThemeDefinition ToDefinition()
	{
		var d = new ThemeDefinition { Name = Name, Extends = BaseFamily, Description = Description };
		foreach (var (k, v) in Palette)
			d.Palette[k] = v;
		foreach (var (k, v) in Tokens)
			d.Tokens[k] = v;
		foreach (var (k, v) in Metrics)
			d.Metrics[k] = v;
		return d;
	}

	/// <summary>The theme with the overrides applied.</summary>
	public ResolvedTheme Resolve() => ResolvedTheme.Resolve(ToDefinition(), ThemeFamilies.Find);

	/// <summary>Loads a definition: a family that extends a registered one keeps its base; others become the base.</summary>
	public void Load(ThemeDefinition definition)
	{
		Palette.Clear();
		Tokens.Clear();
		Metrics.Clear();
		Name = definition.Name;
		Description = definition.Description;
		if (definition.Extends is { } baseName && ThemeFamilies.Find(baseName) is not null)
		{
			BaseFamily = baseName;
			foreach (var (k, v) in definition.Palette)
				Palette[k] = v;
			foreach (var (k, v) in definition.Tokens)
				Tokens[k] = v;
			foreach (var (k, v) in definition.Metrics)
				Metrics[k] = v;
		}
		else
		{
			ThemeFamilies.Register(definition);
			BaseFamily = definition.Name;
			Name = definition.Name + " Custom";
		}
		RaiseChanged();
	}

	public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

	/// <summary>The current reference of a token (the override, else the base's).</summary>
	public ColorReference TokenReference(string token) =>
		Tokens.TryGetValue(token, out var t) ? t : Resolve().Definition.Tokens.TryGetValue(token, out var b) ? b : new ColorReference("#00000000");

	/// <summary>
	/// Sets a color for a token where it comes from: the palette entry the token names (so every token sharing it
	/// follows), else the token itself.
	/// </summary>
	public void SetTokenColor(string token, string light, string dark)
	{
		var merged = Resolve().Definition;
		var reference = merged.Tokens.TryGetValue(token, out var r) ? r : new ColorReference("#00000000");
		string? PaletteName(string text) => text.StartsWith('#') || text.Contains('@') ? null : merged.Palette.ContainsKey(text) ? text : null;
		var lightName = PaletteName(reference.Light);
		var darkName = PaletteName(reference.Dark);
		if (lightName is not null && lightName == darkName)
			Palette[lightName] = new ColorReference(light, dark);
		else
			Tokens[token] = new ColorReference(light, dark);
	}

	/// <summary>Sets the accent and the colors derived from it (hover, pressed, soft, text on it).</summary>
	public void SetAccent(Microsoft.Maui.Graphics.Color accent)
	{
		string H(Microsoft.Maui.Graphics.Color c) => ResolvedTheme.ToHex(c);
		var on = ColorMath.OnColor(accent);
		var darkAccent = ColorMath.Tint(accent, 0.25);
		SetTokenColor("Accent", H(accent), H(darkAccent));
		SetTokenColor("DefaultBackground", H(accent), H(darkAccent));
		SetTokenColor("DefaultBorder", H(accent), H(darkAccent));
		SetTokenColor("DefaultHoverBackground", H(ColorMath.Shade(accent, 0.1)), H(ColorMath.Tint(accent, 0.35)));
		SetTokenColor("DefaultPressedBackground", H(ColorMath.Shade(accent, 0.2)), H(ColorMath.Tint(accent, 0.15)));
		SetTokenColor("AccentSoft", H(ColorMath.Tint(accent, 0.86)), H(ColorMath.Shade(accent, 0.62)));
		SetTokenColor("OnAccentSoft", H(ColorMath.Shade(accent, 0.35)), H(ColorMath.Tint(accent, 0.55)));
		SetTokenColor("SelectionBackground", H(accent), H(darkAccent));
		SetTokenColor("FocusRing", H(accent), H(darkAccent));
		SetTokenColor("InputFocusBorder", H(accent), H(darkAccent));
		SetTokenColor("Link", H(ColorMath.Shade(accent, 0.05)), H(ColorMath.Tint(accent, 0.4)));
		SetTokenColor("CheckedBackground", H(accent), H(darkAccent));
		SetTokenColor("CheckedBorder", H(accent), H(darkAccent));
		SetTokenColor("SwitchCheckedTrack", H(accent), H(darkAccent));
		SetTokenColor("ControlCheckedBackground", H(accent), H(darkAccent));
		foreach (var token in new[] { "OnAccent", "DefaultForeground", "SelectionForeground", "CheckMark", "SwitchCheckedKnob", "ControlCheckedForeground" })
			SetTokenColor(token, H(on), H(ColorMath.OnColor(darkAccent)));
		RaiseChanged();
	}
}

/// <summary>Color arithmetic of the builder .</summary>
public static class ColorMath
{
	public static Microsoft.Maui.Graphics.Color Mix(Microsoft.Maui.Graphics.Color a, Microsoft.Maui.Graphics.Color b, double t) =>
		new(a.Red + (b.Red - a.Red) * (float)t, a.Green + (b.Green - a.Green) * (float)t, a.Blue + (b.Blue - a.Blue) * (float)t, 1);

	public static Microsoft.Maui.Graphics.Color Tint(Microsoft.Maui.Graphics.Color c, double amount) => Mix(c, Colors.White, amount);

	public static Microsoft.Maui.Graphics.Color Shade(Microsoft.Maui.Graphics.Color c, double amount) => Mix(c, Colors.Black, amount);

	public static double Luminance(Microsoft.Maui.Graphics.Color c)
	{
		static double L(float v) => v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
		return 0.2126 * L(c.Red) + 0.7152 * L(c.Green) + 0.0722 * L(c.Blue);
	}

	public static double Contrast(Microsoft.Maui.Graphics.Color a, Microsoft.Maui.Graphics.Color b)
	{
		var la = Luminance(a);
		var lb = Luminance(b);
		return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
	}

	public static Microsoft.Maui.Graphics.Color OnColor(Microsoft.Maui.Graphics.Color c) =>
		Contrast(Colors.White, c) >= Contrast(Microsoft.Maui.Graphics.Color.FromRgb(0x1A, 0x1A, 0x1A), c) ? Colors.White : Microsoft.Maui.Graphics.Color.FromRgb(0x1A, 0x1A, 0x1A);
}
