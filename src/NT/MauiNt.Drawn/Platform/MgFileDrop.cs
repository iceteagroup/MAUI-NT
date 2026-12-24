// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>
/// MAUI NT: a view that takes files (or text) dragged from the system (a file manager, another application). The view
/// under the pointer, or its nearest ancestor that implements it, gets the drag: <see cref="OnFileDragOver"/> as it
/// moves (files may be empty until the drop where the system tells them only then), <see cref="OnFileDragLeave"/> when
/// it leaves, <see cref="OnFilesDropped"/> at the drop. Positions are in the view's units, relative to the window.
/// </summary>
public interface IMgFileDropTarget
{
	/// <summary>The drag moved over the view; return whether it would take the drop.</summary>
	bool OnFileDragOver(IReadOnlyList<string> files, Point position);

	/// <summary>The drag left the view, or was canceled.</summary>
	void OnFileDragLeave();

	/// <summary>The files (or text) were dropped on the view; return whether it took them.</summary>
	bool OnFilesDropped(IReadOnlyList<string> files, string? text, Point position);
}

/// <summary>
/// MAUI NT: the files of a drop from the system on a view with a <see cref="Microsoft.Maui.Controls.DropGestureRecognizer"/>. The text of
/// a drop is the package's (<see cref="Microsoft.Maui.Controls.DataPackageView.GetTextAsync"/>); .NET MAUI has no place of its own for files.
/// </summary>
public static class MgDropData
{
	/// <summary>The key of the files' paths in the package's Properties.</summary>
	public const string FilesProperty = "Files";

	/// <summary>The paths of the files that are dropped; none while they are still dragged, where the system doesn't tell them.</summary>
	public static IReadOnlyList<string> GetFiles(Microsoft.Maui.Controls.DataPackageView data)
		=> data.Properties.TryGetValue(FilesProperty, out var files) && files is IReadOnlyList<string> paths ? paths : [];
}

/// <summary>The kind of a system drag event (<see cref="MgRoot.OnFileDrop"/>).</summary>
public enum MgFileDropKind
{
	Enter,
	Over,
	Leave,
	Drop,
}

/// <summary>What a drop does with the data.</summary>
[Flags]
public enum MgDragEffects
{
	None = 0,
	Copy = 1,
	Move = 2,
	Link = 4,
}

/// <summary>What is dragged: files, addresses, text and HTML.</summary>
public sealed class MgDragData
{
	public IReadOnlyList<string> Files { get; init; } = [];

	/// <summary>Addresses that are not files.</summary>
	public IReadOnlyList<string> Uris { get; init; } = [];

	public string? Text { get; init; }

	public string? Html { get; init; }
}

/// <summary>A node that takes drags itself (a page drawn into the window): it says at each point which effect a drop there has.</summary>
internal interface IMgDragTarget
{
	MgDragEffects OnDrag(MgFileDropKind kind, Point position, MgDragData data, MgDragEffects allowed);
}

public sealed partial class MgRoot
{
	IMgDragTarget? _dragTarget;
	MgDragEffects _dragEffect;

	/// <summary>
	/// A drag over the window (window units); returns the effect a drop there has. A page the window draws answers for
	/// itself; where it takes nothing, and everywhere else, the drag is <see cref="OnFileDrop"/>'s. A web view that is an
	/// <see cref="IMgFileDropTarget"/> gets the drag instead of its page.
	/// </summary>
	public MgDragEffects OnDrag(MgFileDropKind kind, Point position, MgDragData data, MgDragEffects allowed)
	{
		if (kind == MgFileDropKind.Leave)
		{
			LeaveDragTarget();
			OnFileDrop(kind, position, [], null);
			return MgDragEffects.None;
		}
		var node = HitTestWindow(position);
		var target = node?.VirtualView is IMgFileDropTarget ? null : node as IMgDragTarget;
		if (target != _dragTarget)
			LeaveDragTarget();
		if (target is not null)
		{
			var local = node!.FromRoot(position);
			if (kind != MgFileDropKind.Drop || _dragTarget is null)
			{
				_dragTarget = target;
				_dragEffect = target.OnDrag(MgFileDropKind.Over, local, data, allowed);
			}
			if (_dragEffect != MgDragEffects.None)
			{
				// (what took the drag under the page before is no longer asked)
				OnFileDrop(MgFileDropKind.Leave, position, [], null);
				if (kind != MgFileDropKind.Drop)
					return _dragEffect;
				_dragTarget = null;
				return target.OnDrag(kind, local, data, allowed);
			}
			if (kind == MgFileDropKind.Drop)
				LeaveDragTarget();
		}
		return OnFileDrop(kind, position, data.Files, data.Text) ? MgDragEffects.Copy : MgDragEffects.None;
	}

	void LeaveDragTarget()
	{
		_dragTarget?.OnDrag(MgFileDropKind.Leave, Point.Zero, new MgDragData(), MgDragEffects.None);
		_dragTarget = null;
		_dragEffect = MgDragEffects.None;
	}

	IMgFileDropTarget? _fileDropTarget;

	/// <summary>A drag of files or text from the system (window units); returns whether a view takes it.</summary>
	public bool OnFileDrop(MgFileDropKind kind, Point position, IReadOnlyList<string> files, string? text = null)
	{
		if (kind == MgFileDropKind.Leave)
		{
			_fileDropTarget?.OnFileDragLeave();
			_fileDropTarget = null;
			return false;
		}
		UpdateLayout();
		IMgFileDropTarget? target = null;
		for (var node = HitTestWindow(position); node is not null && target is null; node = node.Parent)
			target = node.VirtualView as IMgFileDropTarget ?? node as IMgFileDropTarget ?? MgSystemDrop.TargetFor(node.VirtualView);
		if (!Equals(target, _fileDropTarget))
		{
			_fileDropTarget?.OnFileDragLeave();
			_fileDropTarget = target;
		}
		if (target is null)
			return false;
		if (kind != MgFileDropKind.Drop)
			return target.OnFileDragOver(files, position);
		_fileDropTarget = null;
		var taken = target.OnFilesDropped(files, text, position);
		// (a recognizer that got its Drop gets no DragLeave)
		if (!taken || target is not MgSystemDrop)
			target.OnFileDragLeave();
		return taken;
	}
}
