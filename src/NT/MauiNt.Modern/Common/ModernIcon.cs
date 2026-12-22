// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Text;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using Microsoft.Maui.Platform.MauiGraphics.Svg;

namespace MauiNt.Modern;

/// <summary>
/// Icons given as a string: SVG markup, path data of a 24 unit grid, a data URI, or an SVG or image file of the
/// application. An SVG is drawn in the color of the text where it says <c>currentColor</c>.
/// </summary>
internal static class ModernIcon
{
	sealed class Entry
	{
		internal string? Svg;
		internal RenderImage? Image;
		internal bool Loading;
		internal readonly List<Action> Waiting = [];
		internal readonly Dictionary<Color, RenderPicture?> Pictures = [];
	}

	static readonly Dictionary<string, Entry> s_entries = new(StringComparer.Ordinal);

	/// <summary>Whether the string is an icon. A file that still loads counts as one; <paramref name="loaded"/> runs when it is known.</summary>
	internal static bool Has(string? source, Action? loaded = null) => Get(source, loaded) is { } entry && (entry.Loading || entry.Svg is not null || entry.Image is not null);

	/// <summary>Draws the icon as large as the rectangle allows; false when the string is no icon.</summary>
	internal static bool Draw(ICanvas canvas, string? source, Rect bounds, Color tint, Action? loaded = null, bool cover = false)
	{
		if (Get(source, loaded) is not { } entry)
			return false;
		if (entry.Loading)
			return true;
		if (entry.Svg is { } svg)
		{
			if (!entry.Pictures.TryGetValue(tint, out var picture))
			{
				if (entry.Pictures.Count > 16)
					entry.Pictures.Clear();
				entry.Pictures[tint] = picture = MgSvg.Load(svg.Replace("currentColor", tint.WithAlpha(1).ToHex(), StringComparison.OrdinalIgnoreCase));
			}
			if (picture is null || canvas is not MgGraphicsCanvas { Canvas: { } target })
				return false;
			var paint = tint.Alpha < 1 ? new RenderPaint { Color = RenderColors.Black.WithOpacity(tint.Alpha) } : null;
			MgSvg.Draw(target, picture, ToRender(Fit(picture.CullRect.Width, picture.CullRect.Height, bounds, cover)), paint);
			return true;
		}
		if (entry.Image is not { } image)
			return false;
		var fit = Fit(image.Width, image.Height, bounds, cover);
		canvas.DrawImage(new MgGraphicsImage(image), (float)fit.X, (float)fit.Y, (float)fit.Width, (float)fit.Height);
		return true;
	}

	/// <summary>The icon as an image, for a menu.</summary>
	internal static RenderImage? Image(string? source, Color tint)
	{
		if (Get(source, null) is not { Loading: false } entry)
			return null;
		if (entry.Svg is null)
			return entry.Image;
		return MgSvg.Load(entry.Svg.Replace("currentColor", tint.WithAlpha(1).ToHex(), StringComparison.OrdinalIgnoreCase)) is { } picture ? RenderImage.FromPicture(picture, 48, 48) : null;
	}

	internal static RenderRect ToRender(Rect r) => RenderRect.Create((float)r.X, (float)r.Y, (float)r.Width, (float)r.Height);

	static Rect Fit(double width, double height, Rect bounds, bool cover)
	{
		double x = bounds.Width / Math.Max(1, width), y = bounds.Height / Math.Max(1, height);
		var scale = cover ? Math.Max(x, y) : Math.Min(x, y);
		return new Rect(bounds.X + ((bounds.Width - (width * scale)) / 2), bounds.Y + ((bounds.Height - (height * scale)) / 2), width * scale, height * scale);
	}

	static Entry? Get(string? source, Action? loaded)
	{
		if (string.IsNullOrWhiteSpace(source))
			return null;
		if (!s_entries.TryGetValue(source, out var entry))
		{
			s_entries[source] = entry = new Entry();
			var text = source.Trim();
			if (text.StartsWith('<'))
				entry.Svg = text;
			else if (IsPath(text))
				entry.Svg = $"<svg viewBox='0 0 24 24' fill='currentColor'><path d='{text}'/></svg>";
			else if (text.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
				Read(entry, DataOf(text));
			else if (!text.Contains("://", StringComparison.Ordinal) && Path.GetExtension(text).ToLowerInvariant() is ".svg" or ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".webp")
				Load(entry, text);
		}
		if (entry.Loading && loaded is not null && !entry.Waiting.Contains(loaded))
			entry.Waiting.Add(loaded);
		return entry;
	}

	static bool IsPath(string text) => text.Length > 3 && text[0] is 'M' or 'm' && (char.IsDigit(text[1]) || text[1] is ' ' or '-' or '.') && !text.EndsWith(".svg", StringComparison.OrdinalIgnoreCase);

	static byte[]? DataOf(string uri)
	{
		var comma = uri.IndexOf(',');
		if (comma < 0)
			return null;
		try
		{
			var data = Uri.UnescapeDataString(uri[(comma + 1)..]);
			return uri[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase) ? Convert.FromBase64String(data) : Encoding.UTF8.GetBytes(data);
		}
		catch (FormatException)
		{
			return null;
		}
	}

	static void Read(Entry entry, byte[]? data)
	{
		if (data is null)
			return;
		var head = Encoding.UTF8.GetString(data, 0, Math.Min(512, data.Length)).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
		if (head.StartsWith('<'))
			entry.Svg = Encoding.UTF8.GetString(data).TrimStart('\uFEFF');
		else
			entry.Image = RenderImage.FromEncodedData(data);
	}

	static async void Load(Entry entry, string file)
	{
		entry.Loading = true;
		try
		{
			Read(entry, await MgImages.ReadAppFileAsync(file));
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
		{
			// No such file: the text is shown.
		}
		finally
		{
			entry.Loading = false;
			var waiting = entry.Waiting.ToArray();
			entry.Waiting.Clear();
			foreach (var action in waiting)
				action();
		}
	}
}
