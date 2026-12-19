// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

/// <summary>
/// Shows a view above a window's content (MAUI NT's overlay layer): the suggestion list of an
/// <see cref="AutoSuggestBox"/>, the <see cref="CommandPalette"/>, the toasts of <see cref="Notifications"/>. The view
/// fills the window; a non-modal overlay lets the pointer through where the view has nothing (its root is input
/// transparent), a modal one takes every press.
/// </summary>
public sealed class ModernOverlay
{
	readonly MgViewOverlay _overlay;

	ModernOverlay(MgViewOverlay overlay) => _overlay = overlay;

	/// <summary>Raised on a press outside <see cref="CardView"/> (a modal overlay's backdrop).</summary>
	public event EventHandler? BackdropTapped
	{
		add => _overlay.BackdropTapped += value;
		remove => _overlay.BackdropTapped -= value;
	}

	/// <summary>Gets or sets the part of the view that is not backdrop.</summary>
	public IView? CardView
	{
		get => _overlay.CardView;
		set => _overlay.CardView = value;
	}

	/// <summary>Shows <paramref name="view"/> over the window of <paramref name="anchor"/>; null when the anchor is not shown.</summary>
	public static ModernOverlay? Show(Element anchor, View view, bool modal)
	{
		if (anchor is not VisualElement { Handler: { PlatformView: MgView node, MauiContext: { } context } } || node.Root is not { } root)
			return null;
		if (!modal)
		{
			view.InputTransparent = true;
			if (view is Layout layout)
				layout.CascadeInputTransparent = false;
		}
		// The overlay's view belongs to the anchor's window (its resources, its theme).
		view.Parent = (anchor as VisualElement)?.Window ?? (Element?)Application.Current;
		return new ModernOverlay(MgViewOverlay.Show(root, view, context, modal));
	}

	/// <summary>The bounds of <paramref name="element"/> in its window (logical units), or null when it is not shown.</summary>
	public static Rect? BoundsInWindow(VisualElement element) =>
		element.Handler?.PlatformView is MgView node && node.Root is not null ? node.BoundsInRoot() : null;

	/// <summary>Closes the overlay.</summary>
	public void Close() => _overlay.Close();
}
