// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Buffers.Binary;
using System.Text;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Text;
using MauiNt.Platform;

namespace MauiNt;

/// <summary>
/// The system's fonts without a native font service: the font files of the platform's font directories
/// (<see cref="IPlatform.FontDirectories"/>, the same as MAUI NT's), indexed by family, weight and slant from their
/// OpenType name and OS/2 tables (read here, managed), plus the fonts an application adds. Generic families
/// (sans-serif, serif, monospace, system-ui) map to the platform's usual faces; a character no font of the text has
/// comes from the first indexed font with a glyph for it.
/// </summary>
internal sealed class NtFontProvider : IMgFontProvider
{
	readonly object _gate = new();
	readonly IReadOnlyList<string> _directories;
	List<FontEntry>? _entries;
	readonly Dictionary<(string Family, int Weight, bool Italic), Typeface?> _families = new();
	readonly Dictionary<(int Codepoint, int Weight, bool Italic), Typeface?> _characters = new();
	readonly Dictionary<(string Path, int Index), Typeface?> _loaded = new();

	static readonly string[] SansSerif = ["Segoe UI", "SF Pro Text", "Helvetica Neue", "Noto Sans", "Cantarell", "Ubuntu", "DejaVu Sans", "Liberation Sans", "Arial", "Roboto", "FreeSans"];
	static readonly string[] Serif = ["Noto Serif", "DejaVu Serif", "Liberation Serif", "Times New Roman", "Georgia", "Times", "FreeSerif"];
	static readonly string[] Monospace = ["Cascadia Mono", "Consolas", "SF Mono", "Menlo", "Noto Sans Mono", "DejaVu Sans Mono", "Liberation Mono", "Ubuntu Mono", "Courier New", "FreeMono", "Droid Sans Mono", "Cutive Mono"];

	static readonly string s_ownDirectory = Path.Combine(AppContext.BaseDirectory, "Fonts");

	public NtFontProvider(IReadOnlyList<string> directories) => _directories = directories;

	sealed record FontEntry(string Path, int Index, string Family, string? TypographicFamily, int Weight, bool Italic, bool Color);

	/// <summary>Gets the family names of the indexed fonts.</summary>
	public IEnumerable<string> Families
	{
		get
		{
			lock (_gate)
				return Entries.Select(e => e.TypographicFamily ?? e.Family).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}
	}

	/// <summary>The first family of <paramref name="candidates"/> that is installed, or null.</summary>
	public string? FirstInstalled(IEnumerable<string?> candidates)
	{
		lock (_gate)
		{
			foreach (var candidate in candidates)
			{
				if (!string.IsNullOrEmpty(candidate) && Entries.Any(e => Matches(e, candidate)))
					return candidate;
			}
		}
		return null;
	}

	public Typeface? MatchFamily(string? family, int weight, bool italic)
	{
		var key = (family ?? "", weight, italic);
		lock (_gate)
		{
			if (_families.TryGetValue(key, out var cached))
				return cached;
			Typeface? result = null;
			foreach (var name in Expand(family))
			{
				var best = Entries.Where(e => Matches(e, name) && !e.Color)
					.OrderBy(e => e.Italic == italic ? 0 : 1)
					.ThenBy(e => Math.Abs(e.Weight - weight))
					.FirstOrDefault();
				if (best is not null && (result = Load(best)) is not null)
					break;
			}
			_families[key] = result;
			return result;
		}
	}

	public Typeface? MatchCharacter(int codepoint, int weight, bool italic)
	{
		var key = (codepoint, weight, italic);
		lock (_gate)
		{
			if (_characters.TryGetValue(key, out var cached))
				return cached;
			Typeface? result = null;
			// The generic families' faces first (the most likely to be complete), then every font.
			var ordered = Expand("sans-serif").SelectMany(f => Entries.Where(e => Matches(e, f)))
				.Concat(Entries)
				.Where(e => !e.Color)
				.OrderBy(e => e.Italic == italic ? 0 : 1);
			foreach (var entry in ordered)
			{
				var face = Load(entry);
				if (face is not null && face.ContainsGlyph(codepoint))
				{
					result = face;
					break;
				}
			}
			_characters[key] = result;
			return result;
		}
	}

	static IEnumerable<string> Expand(string? family) => (family ?? "sans-serif").Trim().ToLowerInvariant() switch
	{
		"" or "sans-serif" or "system-ui" or "default" or "-apple-system" => SansSerif,
		"serif" => Serif,
		"monospace" => Monospace,
		_ => [family!],
	};

	static bool Matches(FontEntry entry, string family) =>
		string.Equals(entry.Family, family, StringComparison.OrdinalIgnoreCase)
		|| string.Equals(entry.TypographicFamily, family, StringComparison.OrdinalIgnoreCase);

	Typeface? Load(FontEntry entry)
	{
		if (_loaded.TryGetValue((entry.Path, entry.Index), out var face))
			return face;
		try
		{
			// The application's own fonts are copied: a build or an update may overwrite them in place while it runs.
			face = entry.Path.StartsWith(s_ownDirectory, StringComparison.Ordinal)
				? Typeface.FromData(File.ReadAllBytes(entry.Path), entry.Index)
				: Typeface.FromFile(entry.Path, entry.Index);
		}
		catch (Exception)
		{
			face = null;
		}
		_loaded[(entry.Path, entry.Index)] = face;
		return face;
	}

	List<FontEntry> Entries => _entries ??= Index();

	List<FontEntry> Index()
	{
		var entries = new List<FontEntry>();
		var seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (var directory in _directories.Append(s_ownDirectory))
		{
			if (!Directory.Exists(directory))
				continue;
			IEnumerable<string> files;
			try
			{
				files = Directory.EnumerateFiles(directory, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true });
			}
			catch (Exception)
			{
				continue;
			}
			foreach (var file in files)
			{
				var extension = Path.GetExtension(file).ToLowerInvariant();
				if (extension is not (".ttf" or ".otf" or ".ttc" or ".otc") || !seen.Add(file))
					continue;
				try
				{
					ReadFile(file, entries);
				}
				catch (Exception)
				{
					// A damaged or unreadable font: left out.
				}
			}
		}
		return entries;
	}

	// ── A minimal OpenType reader: the table directory, 'name' (families), 'OS/2' (weight, italic) ──

	static void ReadFile(string path, List<FontEntry> entries)
	{
		using var stream = File.OpenRead(path);
		var header = new byte[12];
		if (stream.Read(header, 0, 12) != 12)
			return;
		var tag = BinaryPrimitives.ReadUInt32BigEndian(header);
		if (tag == 0x74746366) // 'ttcf'
		{
			var count = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(8)), 64);
			var offsets = new byte[count * 4];
			stream.ReadExactly(offsets);
			for (var i = 0; i < count; i++)
			{
				if (ReadFace(stream, BinaryPrimitives.ReadUInt32BigEndian(offsets.AsSpan(i * 4)), path, i) is { } entry)
					entries.Add(entry);
			}
		}
		else if (ReadFace(stream, 0, path, 0) is { } entry)
			entries.Add(entry);
	}

	static FontEntry? ReadFace(Stream stream, uint offset, string path, int index)
	{
		var head = new byte[12];
		stream.Position = offset;
		stream.ReadExactly(head);
		var numTables = BinaryPrimitives.ReadUInt16BigEndian(head.AsSpan(4));
		var directory = new byte[numTables * 16];
		stream.ReadExactly(directory);
		(uint Offset, uint Length)? name = null, os2 = null;
		var color = false;
		var outlines = false;
		for (var i = 0; i < numTables; i++)
		{
			var record = directory.AsSpan(i * 16);
			var t = Encoding.ASCII.GetString(record[..4]);
			var location = (BinaryPrimitives.ReadUInt32BigEndian(record[8..]), BinaryPrimitives.ReadUInt32BigEndian(record[12..]));
			switch (t)
			{
				case "name": name = location; break;
				case "OS/2": os2 = location; break;
				case "glyf" or "CFF " or "CFF2": outlines = true; break;
				case "CBDT" or "sbix" or "COLR": color = true; break;
			}
		}
		if (name is null)
			return null;
		var (family, typographic, subfamily) = ReadNames(stream, name.Value.Offset, name.Value.Length);
		if (family is null)
			return null;
		var weight = 400;
		var italic = subfamily?.Contains("Italic", StringComparison.OrdinalIgnoreCase) == true || subfamily?.Contains("Oblique", StringComparison.OrdinalIgnoreCase) == true;
		if (os2 is { Length: >= 64 } o)
		{
			var table = new byte[64];
			stream.Position = o.Offset;
			stream.ReadExactly(table);
			weight = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(4));
			var selection = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(62));
			italic |= (selection & 0x201) != 0;
		}
		return new FontEntry(path, index, family, typographic, Math.Clamp(weight, 1, 1000), italic, color && !outlines);
	}

	static (string? Family, string? Typographic, string? Subfamily) ReadNames(Stream stream, uint offset, uint length)
	{
		var data = new byte[Math.Min(length, 1 << 20)];
		stream.Position = offset;
		stream.ReadExactly(data);
		var count = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(2));
		var storage = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4));
		string? family = null, typographic = null, subfamily = null;
		int familyRank = int.MaxValue, typographicRank = int.MaxValue, subfamilyRank = int.MaxValue;
		for (var i = 0; i < count; i++)
		{
			var record = data.AsSpan(6 + i * 12, 12);
			var platform = BinaryPrimitives.ReadUInt16BigEndian(record);
			var encoding = BinaryPrimitives.ReadUInt16BigEndian(record[2..]);
			var language = BinaryPrimitives.ReadUInt16BigEndian(record[4..]);
			var nameId = BinaryPrimitives.ReadUInt16BigEndian(record[6..]);
			var size = BinaryPrimitives.ReadUInt16BigEndian(record[8..]);
			var start = storage + BinaryPrimitives.ReadUInt16BigEndian(record[10..]);
			if (nameId is not (1 or 2 or 16) || start + size > data.Length)
				continue;
			// English (US) Windows names first, then other Unicode names, then Macintosh Roman.
			int rank;
			string text;
			if (platform == 3 && encoding is 1 or 10)
			{
				rank = language == 0x409 ? 0 : 1;
				text = Encoding.BigEndianUnicode.GetString(data, start, size);
			}
			else if (platform == 0)
			{
				rank = 2;
				text = Encoding.BigEndianUnicode.GetString(data, start, size);
			}
			else if (platform == 1 && encoding == 0)
			{
				rank = language == 0 ? 3 : 4;
				text = Encoding.Latin1.GetString(data, start, size);
			}
			else
				continue;
			switch (nameId)
			{
				case 1 when rank < familyRank: family = text; familyRank = rank; break;
				case 16 when rank < typographicRank: typographic = text; typographicRank = rank; break;
				case 2 when rank < subfamilyRank: subfamily = text; subfamilyRank = rank; break;
			}
		}
		return (family, typographic, subfamily);
	}
}
