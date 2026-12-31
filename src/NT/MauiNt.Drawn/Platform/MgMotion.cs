using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>
/// One frame of a CSS-style animation on a node (<see cref="MgView.Motion"/>): the node's own transform, then scale, skew,
/// rotation, 3D rotation and translation about the origin, in the order of WPF NT's Motion.
/// </summary>
internal sealed class MgMotionFrame
{
	/// <summary>The opacity shown instead of the node's own; null: the node's own.</summary>
	public double? Opacity { get; init; }

	/// <summary>Translation in device-independent units.</summary>
	public double X { get; init; }

	public double Y { get; init; }

	/// <summary>Translation in parts of the node's size (1: its whole width), as the size is when the frame is drawn.</summary>
	public double RelativeX { get; init; }

	public double RelativeY { get; init; }

	public double ScaleX { get; init; } = 1;

	public double ScaleY { get; init; } = 1;

	/// <summary>Degrees, as every angle here.</summary>
	public double Rotate { get; init; }

	public double SkewX { get; init; }

	public double SkewY { get; init; }

	public double RotateX { get; init; }

	public double RotateY { get; init; }

	/// <summary>The origin relative to the node's size, before the node's own transform.</summary>
	public Point Origin { get; init; } = new(0.5, 0.5);

	/// <summary>Whether the node shows, mirrored, while a 3D rotation turns its back to the viewer.</summary>
	public bool BackfaceVisible { get; init; }

	/// <summary>A 3D rotation turned the node's back to the viewer, and the back is hidden.</summary>
	public bool IsBackHidden => !BackfaceVisible && (RotateX != 0 || RotateY != 0) && Math.Cos(RotateX * Math.PI / 180) * Math.Cos(RotateY * Math.PI / 180) < 0;

	/// <summary>
	/// The matrix after the node's own transform <paramref name="own"/> (without its place in the parent). The canvas takes
	/// affine matrices only, so a 3D rotation is its projection without perspective, as for RotationX and RotationY
	/// (<see cref="MgView.LocalTransform"/>).
	/// </summary>
	public RenderMatrix ToMatrix(Size size, RenderMatrix own)
	{
		var x = (float)(X + RelativeX * size.Width);
		var y = (float)(Y + RelativeY * size.Height);
		if (ScaleX == 1 && ScaleY == 1 && Rotate == 0 && SkewX == 0 && SkewY == 0 && RotateX == 0 && RotateY == 0)
			return RenderMatrix.CreateTranslation(x, y);
		var origin = own.MapPoint(new RenderPoint((float)(Origin.X * size.Width), (float)(Origin.Y * size.Height)));
		var m = RenderMatrix.CreateTranslation(origin.X + x, origin.Y + y);
		if (RotateX != 0 || RotateY != 0)
			m = m.PreConcat(RenderMatrix.CreateScale(MgView.ProjectedCos(RotateY), MgView.ProjectedCos(RotateX)));
		if (Rotate != 0)
			m = m.PreConcat(RenderMatrix.CreateRotationDegrees((float)Rotate));
		if (SkewX != 0 || SkewY != 0)
		{
			var skew = RenderMatrix.Identity;
			skew.SkewX = (float)Math.Tan(SkewX * Math.PI / 180);
			skew.SkewY = (float)Math.Tan(SkewY * Math.PI / 180);
			m = m.PreConcat(skew);
		}
		if (ScaleX != 1 || ScaleY != 1)
			m = m.PreConcat(RenderMatrix.CreateScale((float)ScaleX, (float)ScaleY));
		return m.PreConcat(RenderMatrix.CreateTranslation(-origin.X, -origin.Y));
	}
}

/// <summary>A picture of a removed node where it was in its parent (<see cref="MgView.AddGhost"/>).</summary>
internal sealed class MgGhost : MgView
{
	readonly RenderPicture _picture;
	readonly RenderMatrix _place;

	MgGhost(RenderPicture picture, RenderMatrix place, Size size, double opacity)
	{
		_picture = picture;
		_place = place;
		Frame = new Rect(Point.Zero, size);
		Opacity = opacity;
	}

	internal override RenderMatrix OwnTransform(double x, double y) => _place;

	/// <summary>The picture's own extent: a shadow or a badge reaches outside the bounds.</summary>
	protected override Rect PaintBounds
	{
		get
		{
			var r = _picture.CullRect;
			return new Rect(r.Left, r.Top, r.Width, r.Height);
		}
	}

	protected override void OnDraw(MgCanvas canvas) => canvas.DrawPicture(_picture);

	/// <summary>
	/// For a node being removed (<see cref="MgView.Detached"/>): a picture of it, and the parent and place it had. Null when it
	/// goes with a page or a view that has more in it, when its parent is not in a window, or when it was out of sight there.
	/// </summary>
	public static (MgGhost Ghost, MgView Parent)? Create(MgView node)
	{
		// The node itself was removed, or a container of nothing else (a list's item).
		var place = node.OwnTransform(node.Frame.X, node.Frame.Y);
		var top = node;
		while (top.Parent is { } parent)
		{
			if (parent.Children.Count != 1 || parent.VirtualView is Page)
				return null;
			place = RenderMatrix.CreateTranslation((float)-parent.ChildrenOffset.X, (float)-parent.ChildrenOffset.Y).PreConcat(place);
			place = parent.LocalTransform.PreConcat(place);
			top = parent;
		}
		if (top.FormerParent is not { Root: { } root } former || node.VirtualView is Page || node.Opacity <= 0)
			return null;

		// What scrolled out of sight goes without being seen.
		var shown = former.TransformToRoot().PreConcat(RenderMatrix.CreateTranslation((float)-former.ChildrenOffset.X, (float)-former.ChildrenOffset.Y))
			.PreConcat(place).MapRect(node.Bounds.ToRenderRect());
		for (var v = former; v is not null; v = v.Parent)
		{
			if (!v.IsVisible)
				return null;
			if (v.ClipsChildrenTo is { } clip)
				shown = MgDamage.Intersect(shown, v.TransformToRoot().MapRect(clip.ToRenderRect()));
		}
		shown = MgDamage.Intersect(shown, root.Bounds.ToRenderRect());
		if (shown.IsEmpty || node.RecordContent() is not { } picture)
			return null;
		return (new MgGhost(picture, place, node.Frame.Size, node.Opacity), former);
	}
}

/// <summary>What MauiNt.Modern's Motion needs of MAUI's own classes, which it doesn't see the inside of.</summary>
internal static class MgMotionInterop
{
	/// <summary>
	/// Asks <paramref name="keepsShown"/> when the view itself is being hidden (<c>IsVisible = false</c>): true keeps it shown and
	/// in the layout until <see cref="UpdateVisibility"/> is called with the function answering false.
	/// </summary>
	public static void SetKeepsShown(VisualElement element, Func<bool>? keepsShown) => element.KeepsShown = keepsShown;

	/// <summary>Applies the view's own IsVisible.</summary>
	public static void UpdateVisibility(VisualElement element)
		=> ((IPropertyPropagationController)element).PropagatePropertyChanged(VisualElement.IsVisibleProperty.PropertyName);

	/// <summary>
	/// Whether a value can be shown over the property's own: not while a two-way binding would write it to the source.
	/// </summary>
	public static bool CanShow(BindableObject target, BindableProperty property)
		=> !property.IsReadOnly && target.GetContext(property)?.Bindings.GetValue() is var binding
			&& (binding is null || binding.GetRealizedMode(property) is BindingMode.OneWay or BindingMode.OneTime);

	/// <summary>Shows a value over the property's own (local, bound, styled), which stays set below it.</summary>
	public static void Show(BindableObject target, BindableProperty property, object? value)
		=> target.SetValue(property, value, SetterSpecificity.FromHandler);

	/// <summary>The property shows its own value again.</summary>
	public static void ShowOwn(BindableObject target, BindableProperty property)
		=> target.ClearValue(property, SetterSpecificity.FromHandler);
}
