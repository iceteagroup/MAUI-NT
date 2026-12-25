using System.Runtime.CompilerServices;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>
/// One MAUI drag and drop gesture inside a window: started by a view's <see cref="DragGestureRecognizer"/>, it shows a
/// translucent snapshot of the source under the pointer, raises DragOver / DragLeave on the
/// <see cref="DropGestureRecognizer"/> of the view under the pointer (the nearest ancestor that allows drops), Drop on
/// release, and DropCompleted on the source.
/// </summary>
internal sealed class MgDragSession
{
	readonly View _source;
	readonly DragGestureRecognizer _drag;
	readonly DataPackage _data;
	readonly MgRoot _root;
	readonly MgDragPreview _preview;
	View? _target;

	MgDragSession(View source, DragGestureRecognizer drag, DataPackage data, MgRoot root, MgDragPreview preview)
	{
		_source = source;
		_drag = drag;
		_data = data;
		_root = root;
		_preview = preview;
	}

	/// <summary>Raises DragStarting and, unless the app cancels it, starts the drag. Null when canceled.</summary>
	public static MgDragSession? Start(View source, MgView node, DragGestureRecognizer drag, Point window, Point grabOffset)
	{
		if (node.Root is not { } root)
			return null;
		var args = drag.SendDragStarting(source, MgGesturePositions.From(window), null);
		if (args.Cancel)
			return null;
		var preview = new MgDragPreview(node.RecordPicture(), new Size(node.Width, node.Height), grabOffset);
		root.ShowOverlay(preview);
		var session = new MgDragSession(source, drag, args.Data, root, preview);
		session.Move(window);
		return session;
	}

	public void Move(Point window)
	{
		_preview.MoveTo(window);
		var target = DropTargetAt(window);
		if (target != _target && _target is not null)
			Each(_target, drop => drop.SendDragLeave(NewDragEventArgs(_data, MgGesturePositions.From(window), null)));
		_target = target;
		if (target is not null)
			Each(target, drop => drop.SendDragOver(NewDragEventArgs(_data, MgGesturePositions.From(window), null)));
	}

	public async void Complete(Point window)
	{
		_root.HideOverlay(_preview);
		var target = DropTargetAt(window);
		try
		{
			if (target is not null)
			{
				var over = NewDragEventArgs(_data, MgGesturePositions.From(window), null);
				Each(target, drop => drop.SendDragOver(over));
				if (over.AcceptedOperation != DataPackageOperation.None)
				{
					foreach (var drop in DropRecognizers(target))
						await drop.SendDrop(NewDropEventArgs(_data.View, MgGesturePositions.From(window), null));
				}
			}
		}
		finally
		{
			_drag.SendDropCompleted(new DropCompletedEventArgs());
		}
	}

	public void Cancel()
	{
		_root.HideOverlay(_preview);
		if (_target is not null)
			Each(_target, drop => drop.SendDragLeave(new DragEventArgs(_data)));
		_drag.SendDropCompleted(new DropCompletedEventArgs());
	}

	/// <summary>The nearest view under the pointer (or an ancestor of it) whose DropGestureRecognizer allows drops.</summary>
	View? DropTargetAt(Point window)
	{
		for (var node = _root.HitTestWindow(window); node is not null; node = node.Parent)
		{
			if (node.VirtualView is View view && DropRecognizers(view).Any())
				return view;
		}
		return null;
	}

	internal static IEnumerable<DropGestureRecognizer> DropRecognizers(View view)
		=> view.GestureRecognizers.OfType<DropGestureRecognizer>().Where(d => d.AllowDrop);

	internal static void Each(View view, Action<DropGestureRecognizer> action)
	{
		foreach (var drop in DropRecognizers(view).ToList())
			action(drop);
	}

	// MAUI's position-carrying constructors are internal; UnsafeAccessor binds them at compile time (no reflection).
	[UnsafeAccessor(UnsafeAccessorKind.Constructor)]
	internal static extern DragEventArgs NewDragEventArgs(DataPackage data, Func<IElement?, Point?>? getPosition, PlatformDragEventArgs? platformArgs);

	[UnsafeAccessor(UnsafeAccessorKind.Constructor)]
	internal static extern DropEventArgs NewDropEventArgs(DataPackageView? view, Func<IElement?, Point?>? getPosition, PlatformDropEventArgs? platformArgs);
}

/// <summary>A drag from the system over a view with a <see cref="DropGestureRecognizer"/>: raises DragOver, DragLeave and Drop on it.</summary>
internal sealed record MgSystemDrop(View View) : IMgFileDropTarget
{
	/// <summary>The target for a view that allows drops.</summary>
	public static MgSystemDrop? TargetFor(object? view)
		=> view is View { IsEnabled: true } target && MgDragSession.DropRecognizers(target).Any() ? new MgSystemDrop(target) : null;

	static DataPackage Package(IReadOnlyList<string> files, string? text)
	{
		var data = new DataPackage { Text = text };
		if (files.Count > 0)
			data.Properties[MgDropData.FilesProperty] = files;
		return data;
	}

	bool DragOver(DataPackage data, Point position)
	{
		var args = MgDragSession.NewDragEventArgs(data, MgGesturePositions.From(position), null);
		MgDragSession.Each(View, drop => drop.SendDragOver(args));
		return args.AcceptedOperation != DataPackageOperation.None;
	}

	public bool OnFileDragOver(IReadOnlyList<string> files, Point position) => DragOver(Package(files, null), position);

	public void OnFileDragLeave()
		=> MgDragSession.Each(View, drop => drop.SendDragLeave(new DragEventArgs(new DataPackage())));

	public bool OnFilesDropped(IReadOnlyList<string> files, string? text, Point position)
	{
		var data = Package(files, text);
		if (!DragOver(data, position))
			return false;
		foreach (var drop in MgDragSession.DropRecognizers(View).ToList())
			Send(drop);
		return true;

		async void Send(DropGestureRecognizer drop) => await drop.SendDrop(MgDragSession.NewDropEventArgs(data.View, MgGesturePositions.From(position), null));
	}
}

/// <summary>The dragged view's snapshot, under the pointer where it was grabbed, above everything and transparent to input.</summary>
internal sealed class MgDragPreview : MgOverlay
{
	readonly RenderPicture _picture;
	readonly Size _size;
	readonly Point _grab;
	Point _at;

	public MgDragPreview(RenderPicture picture, Size size, Point grab)
	{
		_picture = picture;
		_size = size;
		_grab = grab;
		InputTransparent = true;
	}

	public override bool IsModal => false;

	public override MgView? HitTest(Point point) => null;

	public override bool Covers(Rect bounds) => new Rect(_at.X - _grab.X, _at.Y - _grab.Y, _size.Width, _size.Height).IntersectsWith(bounds);

	public override void Layout(Size windowSize) => Frame = new Rect(0, 0, windowSize.Width, windowSize.Height);

	public void MoveTo(Point window)
	{
		_at = window;
		Invalidate();
	}

	protected override void OnDraw(MgCanvas canvas)
	{
		var x = (float)(_at.X - _grab.X);
		var y = (float)(_at.Y - _grab.Y);
		var shadow = new RenderPaint { IsAntialias = true, ImageFilter = RenderImageFilter.CreateDropShadowOnly(0, 6, 12, 12, new RenderColor(0, 0, 0, 0x50)) };
		canvas.DrawRect(x, y, (float)_size.Width, (float)_size.Height, shadow);
		var paint = new RenderPaint { Color = RenderColors.Black.WithAlpha(0xC8) };
		canvas.Save();
		canvas.Translate(x, y);
		canvas.DrawPicture(_picture, paint);
		canvas.Restore();
	}

	protected override void OnDetached()
	{
		_picture.Dispose();
		base.OnDetached();
	}
}

/// <summary>GetPosition for MAUI gesture event args: null means the window; a view means that view's coordinates.</summary>
internal static class MgGesturePositions
{
	public static Func<IElement?, Point?> From(Point window) => relativeTo => relativeTo switch
	{
		null => window,
		_ when relativeTo.Handler?.PlatformView is MgView node => node.FromRoot(window),
		_ => null,
	};
}
