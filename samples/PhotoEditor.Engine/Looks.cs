// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Text.Json;
using System.Text.Json.Serialization;

namespace TinyClips.Photo;

/// <summary>Named styles as JSON, without reflection: trimmed and ahead-of-time compiled applications read them too.</summary>
public static class PhotoLooks
{
	public static string Write(IEnumerable<ScreenshotLook> looks) => JsonSerializer.Serialize(looks.ToArray(), LooksJson.Default.ScreenshotLookArray);

	/// <summary>The styles that are complete and in range; what another version wrote differently is left out.</summary>
	public static List<ScreenshotLook> Read(string json)
	{
		try
		{
			return [.. (JsonSerializer.Deserialize(json, LooksJson.Default.ScreenshotLookArray) ?? [])
				.Where(l => l is { Style.IsValid: true } && !string.IsNullOrWhiteSpace(l.Name))];
		}
		catch (Exception e) when (e is JsonException or NotSupportedException or ArgumentException)
		{
			return [];
		}
	}

	/// <summary>The style of a picture: its background, and its marks as the tools draw the next ones.</summary>
	/// <param name="templates">What the tools draw next; they win over the marks that are there.</param>
	public static ScreenshotLookStyle Of(PhotoScene scene, IEnumerable<AnnotationSnapshot> templates)
	{
		var side = Math.Min(scene.Visible.Width, scene.Visible.Height);
		var tools = scene.Style.Tools;
		foreach (var mark in scene.Layers.Select(l => l.Mark).Concat(templates))
		{
			var next = PhotoTools.Remember(tools, mark, side);
			// What a tool draws next has no size yet.
			tools = mark.Bounds.Width > 0 ? next : next with { LensSize = tools.LensSize, PointerSize = tools.PointerSize, Counter = next.Counter with { Scale = tools.Counter.Scale } };
		}
		return scene.Style with { Tools = tools };
	}
}

[JsonSerializable(typeof(ScreenshotLook[]))]
sealed partial class LooksJson : JsonSerializerContext;
