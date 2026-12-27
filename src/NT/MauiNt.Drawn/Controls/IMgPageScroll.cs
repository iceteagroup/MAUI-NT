using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

/// <summary>
/// A view that scrolls its content and that the remote backend's page can scroll ahead of the server (docs/REMOTE.md,
/// "Local scrolling"): what it shows and what the wheel and a finger do there.
/// </summary>
internal interface IMgPageScroll
{
	/// <summary>The visible part of the content, in window units.</summary>
	Rect ScrollViewport { get; }

	/// <summary>The offsets, for the page: they go on where the view starts over (a looping carousel).</summary>
	Point PageOffset { get; }

	/// <summary>The largest <see cref="PageOffset"/> the user can scroll to (0 on an axis it doesn't scroll).</summary>
	Size PageRange { get; }

	/// <summary>Whether the wheel turns sideways here.</summary>
	bool TurnsWheel { get; }

	/// <summary>The distance between the offsets it settles on after a finger (a carousel's pages); 0: anywhere.</summary>
	double SnapLength { get; }

	/// <summary>The thumbs of the scroll bars drawn over the content now, in window units.</summary>
	IEnumerable<Rect> VisibleBars { get; }

	/// <summary>The scroll bars whose thumb a mouse drags now (shown), with where the thumb runs, in window units.</summary>
	IEnumerable<(bool Vertical, Rect Track, Rect Thumb)> DragBars { get; }

	/// <summary>A finger panned the content on one axis by <paramref name="delta"/> (positive: towards the end). False at its end.</summary>
	bool PanBy(bool vertical, double delta);

	/// <summary>A finger went down that may pan it.</summary>
	void BeginPan();

	/// <summary>That finger lifted; the pans of its fling follow.</summary>
	void EndPan();
}
