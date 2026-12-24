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

public sealed partial class MgRoot
{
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
