// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using SD = System.Drawing;

namespace MauiNt.Modern;

/// <summary>
/// What a <see cref="MarkupText"/> looks like: the font and colors of its control. Two looks with the same values are
/// equal, so a text is styled again only when something changed.
/// </summary>
internal sealed record MarkupLook
{
	internal required SD.Font Font { get; init; }

	internal required SD.FontFamily MonospaceFamily { get; init; }

	internal required Color ForeColor { get; init; }

	internal required Color LinkColor { get; init; }

	internal required Color MutedColor { get; init; }

	internal required Color CodeBackColor { get; init; }

	internal required Color TableHeaderColor { get; init; }

	internal required Color BorderColor { get; init; }

	internal required Color AccentColor { get; init; }

	internal required Color SelectionColor { get; init; }

	internal string? StyleSheet { get; init; }

	/// <summary>The function that colors code, or null.</summary>
	internal Func<string, string, IEnumerable<MarkupHighlight>?>? CodeHighlighter { get; init; }

	/// <summary>The functions that show tags: the same collection for all looks of a control, which makes its texts again when it changes.</summary>
	internal MarkupTagHandlerCollection? TagHandlers { get; init; }

	internal bool RightToLeft { get; init; }

	/// <summary>The names of the fenced blocks shown by a template, joined (part of the equality).</summary>
	internal string ObjectNames { get; init; } = string.Empty;

	internal SD.Markup.MarkupStyle ToStyle(Func<string, SD.Image?> images)
	{
		var style = new SD.Markup.MarkupStyle
		{
			ForeColor = ToSdm(ForeColor),
			LinkColor = ToSdm(LinkColor),
			MutedColor = ToSdm(MutedColor),
			CodeBackColor = ToSdm(CodeBackColor),
			BorderColor = ToSdm(BorderColor),
			AccentColor = ToSdm(AccentColor),
			SelectionColor = ToSdm(SelectionColor),
			MonospaceFontFamily = MonospaceFamily,
			RightToLeft = RightToLeft,
			ImageResolver = images!,
			StyleSheet = Css(StyleSheet)!,
		};
		foreach (var name in ObjectNames.Split('\n', StringSplitOptions.RemoveEmptyEntries))
			style.ObjectNames.Add(name);
		if (CodeHighlighter is { } highlighter)
		{
			style.CodeHighlighter = (language, code) => highlighter(language, code)?.Select(h => h.ToSdm())!;
		}

		foreach ((string name, Func<MarkupTag, MarkupTagContent?> handler) in TagHandlers!)
		{
			style.TagHandlers[name] = tag => handler(new MarkupTag(tag.Name, tag.Attributes, tag.Text))?.ToSdm()!;
		}

		return style;
	}

	// SDM draws the headers of Markdown tables in the color of code: the palette has a color for each.
	string? Css(string? own)
	{
		if (TableHeaderColor.Equals(CodeBackColor))
			return own;
		TableHeaderColor.ToRgb(out var r, out var g, out var b);
		return string.Create(CultureInfo.InvariantCulture, $"th {{ background-color: rgba({r},{g},{b},{TableHeaderColor.Alpha:0.###}) }}\n{own}");
	}

	internal static SD.Color ToSdm(Color color)
	{
		color.ToRgba(out var r, out var g, out var b, out var a);
		return SD.Color.FromArgb(a, r, g, b);
	}
}

/// <summary>The SDM fonts of the families MAUI NT draws with: the system's by name, those of the application from their data.</summary>
internal static class MarkupFonts
{
	static readonly Dictionary<(string Family, float Size), SD.Font> s_fonts = [];
	static readonly Dictionary<string, SD.FontFamily> s_families = new(StringComparer.OrdinalIgnoreCase);

	// The collections of the application's own fonts (their families stay valid as long as the collection lives).
	static readonly List<SD.Text.PrivateFontCollection> s_collections = [];
	static readonly string[] s_monospace = ["Cascadia Mono", "Consolas", "Menlo", "Liberation Mono", "DejaVu Sans Mono", "Noto Sans Mono", "Droid Sans Mono", "Courier New", "Courier"];
	static readonly object s_lock = new();

	static MarkupFonts() => MgFonts.FontsChanged += (_, _) =>
	{
		lock (s_lock)
		{
			s_fonts.Clear();
			s_families.Clear();
		}
	};

	internal static SD.FontFamily Monospace
	{
		get
		{
			lock (s_lock)
			{
				var name = ModernTheme.MonospaceFontFamily;
				var key = "monospace:" + name;
				if (!s_families.TryGetValue(key, out var family))
				{
					// A theme can name a font of the application; the generic name is no font.
					family = name != "monospace" && MgFonts.Resolve(name, FontWeights.Regular, false) is { } face && face.FamilyName.Contains("Mono", StringComparison.OrdinalIgnoreCase) ? Resolve(name) : null;
					family ??= s_monospace.Select(Named).FirstOrDefault(f => f is not null) ?? SD.FontFamily.GenericMonospace;
					s_families[key] = family;
				}
				return family;
			}
		}
	}

	/// <summary>The font of a family (null for the theme's), its size in device independent units.</summary>
	internal static SD.Font Get(string? family, double size)
	{
		var key = (string.IsNullOrEmpty(family) ? ModernTheme.FontFamily : family, (float)Math.Clamp(size, 1, 1000));
		lock (s_lock)
		{
			if (!s_fonts.TryGetValue(key, out var font))
			{
				if (!s_families.TryGetValue(key.Item1, out var resolved))
					s_families[key.Item1] = resolved = Resolve(key.Item1);
				s_fonts[key] = font = new SD.Font(resolved, key.Item2, SD.FontStyle.Regular, SD.GraphicsUnit.Pixel);
			}
			return font;
		}
	}

	static SD.FontFamily Resolve(string family)
	{
		var face = MgFonts.Resolve(family, FontWeights.Regular, false);
		return Named(face.FamilyName) ?? Load(family) ?? Named(family) ?? SD.FontFamily.GenericSansSerif;
	}

	static SD.FontFamily? Named(string name)
	{
		try
		{
			var family = new SD.FontFamily(name);

			// SDM can give another family for a name it does not have.
			return string.Equals(family.Name, name, StringComparison.OrdinalIgnoreCase) ? family : null;
		}
		catch (ArgumentException)
		{
			return null;
		}
	}

	// The regular, bold and italic faces of a family from the data MAUI NT draws them with.
	static SD.FontFamily? Load(string family)
	{
		var collection = new SD.Text.PrivateFontCollection();
		var name = MgFonts.Resolve(family, FontWeights.Regular, false).FamilyName;
		var added = new HashSet<(int Length, int Hash)>();
		foreach (var (weight, italic) in new[] { (FontWeights.Regular, false), (FontWeights.Bold, false), (FontWeights.Regular, true), (FontWeights.Bold, true) })
		{
			var face = MgFonts.Resolve(family, weight, italic);
			var data = face.GetFaceData();
			var hash = new HashCode();
			hash.AddBytes(data[..Math.Min(4096, data.Length)]);
			if (face.FamilyName != name || !added.Add((data.Length, hash.ToHashCode())))
				continue;
			var memory = Marshal.AllocCoTaskMem(data.Length);
			try
			{
				Marshal.Copy(data.ToArray(), 0, memory, data.Length);
				collection.AddMemoryFont(memory, data.Length);
			}
			catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException or ExternalException)
			{
				// A face that cannot be read: the others are used.
			}
			finally
			{
				Marshal.FreeCoTaskMem(memory);
			}
		}
		var families = collection.Families;
		if (families.Length == 0)
		{
			collection.Dispose();
			return null;
		}
		s_collections.Add(collection);
		return families[0];
	}
}
