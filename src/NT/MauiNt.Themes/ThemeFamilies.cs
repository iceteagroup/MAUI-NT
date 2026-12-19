// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace MauiNt.Theming;

/// <summary>
/// The registered theme families: the built-in ones (Fluent, Material, iOS, Bootstrap, Breeze, Aero2) and the ones the
/// application adds with <see cref="Register(ThemeDefinition)"/> or <see cref="Load(string)"/>.
/// </summary>
/// <remarks>Select one with <c>Application.ThemeMode</c> (App.xaml: <c>ThemeMode="Contoso"</c>).</remarks>
public static class ThemeFamilies
{
	static readonly Dictionary<string, ThemeDefinition> s_definitions = new(StringComparer.OrdinalIgnoreCase);
	static readonly Dictionary<string, ResolvedTheme> s_resolved = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>The built-in families, in the order the gallery and theme builder list them.</summary>
	public static IReadOnlyList<string> BuiltIn { get; } = ["Fluent", "Material", "iOS", "Bootstrap", "Breeze", "Aero2"];

	static ThemeFamilies()
	{
		var assembly = typeof(ThemeFamilies).Assembly;
		foreach (var name in BuiltIn)
		{
			using var stream = assembly.GetManifestResourceStream($"MauiNt.Themes.{name}.theme.json")
				?? throw new InvalidOperationException($"The built-in theme {name} is missing.");
			using var reader = new StreamReader(stream);
			var definition = ThemeDefinition.Parse(reader.ReadToEnd());
			s_definitions[definition.Name] = definition;
		}
	}

	/// <summary>Gets the registered family names.</summary>
	public static IReadOnlyCollection<string> Names
	{
		get
		{
			lock (s_definitions)
				return [.. BuiltIn, .. s_definitions.Keys.Where(k => !BuiltIn.Contains(k, StringComparer.OrdinalIgnoreCase))];
		}
	}

	/// <summary>Registers (or replaces) a theme family. Replacing the family in use applies it again.</summary>
	public static void Register(ThemeDefinition definition)
	{
		ArgumentException.ThrowIfNullOrEmpty(definition.Name);
		lock (s_definitions)
		{
			s_definitions[definition.Name] = definition;
			s_resolved.Clear();
		}
		NtTheme.OnRegistered(definition.Name);
	}

	/// <summary>Reads a theme definition file (<c>*.theme.json</c>) and registers it.</summary>
	public static ThemeDefinition Load(string path)
	{
		var definition = ThemeDefinition.Parse(File.ReadAllText(path));
		Register(definition);
		return definition;
	}

	/// <summary>Gets a registered definition, or null.</summary>
	public static ThemeDefinition? Find(string name)
	{
		lock (s_definitions)
			return s_definitions.TryGetValue(name, out var d) ? d : null;
	}

	/// <summary>Gets a registered family, resolved.</summary>
	public static ResolvedTheme Get(string name)
	{
		lock (s_definitions)
		{
			if (s_resolved.TryGetValue(name, out var resolved))
				return resolved;
			var definition = s_definitions.TryGetValue(name, out var d) ? d : throw new ArgumentException($"No theme named '{name}' is registered.", nameof(name));
			return s_resolved[name] = ResolvedTheme.Resolve(definition, n => s_definitions.TryGetValue(n, out var b) ? b : null);
		}
	}

	/// <summary>
	/// The family that matches the system: Material on Android, iOS on Apple systems, Breeze on KDE Plasma, Fluent
	/// elsewhere.
	/// </summary>
	public static string NativeFamily
	{
		get
		{
			if (OperatingSystem.IsAndroid())
				return "Material";
			if (OperatingSystem.IsIOS() || OperatingSystem.IsMacCatalyst() || OperatingSystem.IsMacOS())
				return "iOS";
			if (OperatingSystem.IsLinux() && (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("KDE", StringComparison.OrdinalIgnoreCase))
				return "Breeze";
			return "Fluent";
		}
	}
}
