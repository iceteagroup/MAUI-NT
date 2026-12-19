// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MauiNt.Theming;

/// <summary>
/// A theme definition: the JSON format of custom themes that MAUI NT shares with WPF NT (docs/THEMES.md,
/// <c>Themes/theme.schema.json</c>), so a definition made with either theme builder works in both. A theme has a palette of named colors, the
/// <see cref="ThemeTokens.All">tokens</see> the control styles use (each a color reference into the palette), and
/// metrics (fonts, the type scale, corner radii, sizes). <c>extends</c> takes the palette, tokens and metrics of a base
/// theme, which this definition's entries override.
/// </summary>
public sealed class ThemeDefinition
{
	/// <summary>Gets or sets the theme family name: the theme modes <c>Name</c>, <c>Name.Light</c> and <c>Name.Dark</c>.</summary>
	public string Name { get; set; } = "";

	/// <summary>Gets or sets the base theme (a registered family name), or null.</summary>
	public string? Extends { get; set; }

	/// <summary>Gets or sets the description.</summary>
	public string? Description { get; set; }

	/// <summary>Gets the palette: a name and its color reference (one for both variants, or one per variant).</summary>
	public Dictionary<string, ColorReference> Palette { get; } = new(StringComparer.Ordinal);

	/// <summary>Gets the tokens: a token name and its color reference.</summary>
	public Dictionary<string, ColorReference> Tokens { get; } = new(StringComparer.Ordinal);

	/// <summary>Gets the metrics, as written (numbers and strings).</summary>
	public Dictionary<string, string> Metrics { get; } = new(StringComparer.Ordinal);

	/// <summary>Reads a definition from JSON.</summary>
	public static ThemeDefinition Parse(string json)
	{
		var root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
			?? throw new FormatException("A theme definition is a JSON object.");
		var definition = new ThemeDefinition
		{
			Name = root["name"]?.GetValue<string>() ?? throw new FormatException("A theme definition needs a name."),
			Extends = root["extends"]?.GetValue<string>(),
			Description = root["description"]?.GetValue<string>(),
		};
		if (root["palette"] is JsonObject palette)
		{
			foreach (var (key, value) in palette)
				definition.Palette[key] = ColorReference.From(value);
		}
		if (root["tokens"] is JsonObject tokens)
		{
			foreach (var (key, value) in tokens)
				definition.Tokens[key] = ColorReference.From(value);
		}
		if (root["metrics"] is JsonObject metrics)
		{
			foreach (var (key, value) in metrics)
			{
				if (value is JsonValue v)
					definition.Metrics[key] = v.TryGetValue<double>(out var number) ? number.ToString(CultureInfo.InvariantCulture) : v.ToString();
			}
		}
		return definition;
	}

	/// <summary>Writes the definition as JSON (what the theme builder saves).</summary>
	public string ToJson()
	{
		var root = new JsonObject { ["$schema"] = "theme.schema.json", ["name"] = Name };
		if (Extends is not null)
			root["extends"] = Extends;
		if (Description is not null)
			root["description"] = Description;
		if (Palette.Count > 0)
			root["palette"] = ToObject(Palette);
		if (Tokens.Count > 0)
			root["tokens"] = ToObject(Tokens);
		if (Metrics.Count > 0)
		{
			var metrics = new JsonObject();
			foreach (var (key, value) in Metrics)
				metrics[key] = double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && !value.Contains(',') ? JsonValue.Create(number) : JsonValue.Create(value);
			root["metrics"] = metrics;
		}
		return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
	}

	static JsonObject ToObject(Dictionary<string, ColorReference> values)
	{
		var result = new JsonObject();
		foreach (var (key, value) in values)
			result[key] = value.ToJson();
		return result;
	}
}

/// <summary>
/// A color in a theme definition: <c>"#RRGGBB"</c>, <c>"#AARRGGBB"</c>, a palette name, either with an opacity
/// (<c>"Brand@0.25"</c>), or one of those per variant (<c>{"light": ..., "dark": ...}</c>).
/// </summary>
public readonly record struct ColorReference(string Light, string Dark)
{
	public ColorReference(string both) : this(both, both)
	{
	}

	public string For(bool dark) => dark ? Dark : Light;

	public bool IsPerVariant => Light != Dark;

	internal JsonNode ToJson() => IsPerVariant ? new JsonObject { ["light"] = Light, ["dark"] = Dark } : JsonValue.Create(Light)!;

	internal static ColorReference From(JsonNode? node) => node switch
	{
		JsonObject o => new ColorReference(o["light"]?.GetValue<string>() ?? "#00000000", o["dark"]?.GetValue<string>() ?? o["light"]?.GetValue<string>() ?? "#00000000"),
		JsonValue v => new ColorReference(v.GetValue<string>()),
		_ => new ColorReference("#00000000"),
	};

	public override string ToString() => IsPerVariant ? $"{Light} / {Dark}" : Light;
}

/// <summary>The token and metric names of the theme format.</summary>
public static class ThemeTokens
{
	/// <summary>Every token, in the order of the format's groups.</summary>
	public static IReadOnlyList<string> All { get; } =
	[
		"WindowBackground", "WindowForeground", "ViewBackground", "ViewForeground", "ViewAlternate",
		"ControlBackground", "ControlForeground", "ControlBorder", "ControlHoverBackground", "ControlHoverForeground", "ControlHoverBorder",
		"ControlPressedBackground", "ControlPressedForeground", "ControlPressedBorder", "ControlCheckedBackground", "ControlCheckedForeground", "ControlCheckedBorder",
		"DefaultBackground", "DefaultForeground", "DefaultBorder", "DefaultHoverBackground", "DefaultPressedBackground",
		"InputBackground", "InputForeground", "InputBorder", "InputHoverBorder", "InputFocusBorder",
		"DisabledBackground", "DisabledForeground", "MutedForeground", "Border", "HeaderBackground", "HeaderForeground",
		"Accent", "OnAccent", "AccentSoft", "OnAccentSoft", "SelectionBackground", "SelectionForeground",
		"HoverBackground", "HoverForeground", "FocusRing", "Link",
		"Danger", "Success", "Warning", "Info", "DangerSoft", "SuccessSoft", "WarningSoft", "InfoSoft", "DangerFill", "OnDangerFill",
		"TooltipBackground", "TooltipForeground", "TooltipBorder", "PopupBackground", "PopupBorder",
		"TrackBackground", "CheckBackground", "CheckBorder", "CheckedBackground", "CheckedBorder", "CheckMark",
		"SwitchTrack", "SwitchTrackBorder", "SwitchKnob", "SwitchCheckedTrack", "SwitchCheckedKnob",
		"ScrollThumb", "ScrollThumbHover", "TabBackground", "TabForeground", "TabSelectedBackground", "TabSelectedForeground", "TabBorder",
	];

	/// <summary>The token groups, as the theme builder shows them.</summary>
	public static IReadOnlyList<(string Group, string[] Tokens)> Groups { get; } =
	[
		("Window and views", ["WindowBackground", "WindowForeground", "ViewBackground", "ViewForeground", "ViewAlternate", "HeaderBackground", "HeaderForeground"]),
		("Buttons", ["ControlBackground", "ControlForeground", "ControlBorder", "ControlHoverBackground", "ControlHoverForeground", "ControlHoverBorder", "ControlPressedBackground", "ControlPressedForeground", "ControlPressedBorder", "ControlCheckedBackground", "ControlCheckedForeground", "ControlCheckedBorder", "DefaultBackground", "DefaultForeground", "DefaultBorder", "DefaultHoverBackground", "DefaultPressedBackground"]),
		("Text fields", ["InputBackground", "InputForeground", "InputBorder", "InputHoverBorder", "InputFocusBorder"]),
		("States", ["DisabledBackground", "DisabledForeground", "MutedForeground", "Border", "HoverBackground", "HoverForeground", "FocusRing", "Link"]),
		("Accent and selection", ["Accent", "OnAccent", "AccentSoft", "OnAccentSoft", "SelectionBackground", "SelectionForeground"]),
		("Status", ["Danger", "Success", "Warning", "Info", "DangerSoft", "SuccessSoft", "WarningSoft", "InfoSoft", "DangerFill", "OnDangerFill"]),
		("Popups", ["TooltipBackground", "TooltipForeground", "TooltipBorder", "PopupBackground", "PopupBorder"]),
		("Check boxes, switches, sliders", ["TrackBackground", "CheckBackground", "CheckBorder", "CheckedBackground", "CheckedBorder", "CheckMark", "SwitchTrack", "SwitchTrackBorder", "SwitchKnob", "SwitchCheckedTrack", "SwitchCheckedKnob"]),
		("Scroll bars and tabs", ["ScrollThumb", "ScrollThumbHover", "TabBackground", "TabForeground", "TabSelectedBackground", "TabSelectedForeground", "TabBorder"]),
	];
}
