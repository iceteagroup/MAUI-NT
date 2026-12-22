// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Layouts;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Modern;

/// <summary>What a <see cref="MarkupControl"/> scrolls: its canvas, as high as the content, and the controls inside the text above it.</summary>
internal sealed class MarkupPanel(MarkupControl owner) : Layout
{
	internal MarkupControl Owner => owner;

	protected override ILayoutManager CreateLayoutManager() => new Manager(owner);

	sealed class Manager(MarkupControl owner) : ILayoutManager
	{
		public Size Measure(double widthConstraint, double heightConstraint) => owner.MeasurePanel(widthConstraint);

		public Size ArrangeChildren(Rect bounds) => owner.ArrangePanel(bounds);
	}
}

/// <summary>Draws the content of a <see cref="MarkupControl"/>, and takes its pointer and keyboard.</summary>
internal sealed class MarkupCanvas : GraphicsView, IDrawable, IMgDrawableViewSource
{
	readonly MarkupControl _owner;

	internal MarkupCanvas(MarkupControl owner)
	{
		_owner = owner;
		Drawable = this;
		BackgroundColor = Colors.Transparent;
	}

	void IDrawable.Draw(ICanvas canvas, RectF dirtyRect) => _owner.DrawCanvas(canvas);

	MgDrawableView IMgDrawableViewSource.CreateDrawableView() => new MarkupCanvasView(_owner);
}

internal sealed class MarkupCanvasView : MgDrawableView
{
	readonly MarkupControl _owner;

	internal MarkupCanvasView(MarkupControl owner)
	{
		_owner = owner;
		IsFocusable = true;
		Semantics.Role = owner.CanvasRole;
		PointerPressed += (_, e) => owner.OnPointerPressed(e);
		PointerMoved += (_, e) => owner.OnPointerMoved(e);
		PointerReleased += (_, e) => owner.OnPointerReleased(e);
		PointerCanceled += (_, _) => owner.OnPointerCanceled();
		PointerExited += (_, _) => owner.OnPointerExited();
		KeyDown += (_, e) => owner.OnCanvasKeyDown(e);
		FocusChanged += (_, focused) => owner.OnCanvasFocusChanged(focused);
	}

	protected internal override bool DrawsDefaultFocusRing => false;

	protected internal override string? SemanticText => _owner.CanvasLabel;

	protected internal override void AddVirtualSemantics(List<MgVirtualSemantic> items) => _owner.AddSemantics(items);
}
