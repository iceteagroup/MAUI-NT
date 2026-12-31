// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace MauiNt.Suite;

/// <summary>Shows a <see cref="TreeView"/>. The control names it itself, so that an application registers nothing.</summary>
public sealed class TreeViewHandler : MgViewHandler<TreeView, TreeSurface>
{
	/// <summary>Creates the handler.</summary>
	public TreeViewHandler() : base(MgViewHandler.ViewMapper)
	{
	}

	protected override TreeSurface CreatePlatformView() => new(VirtualView);

	protected override void ConnectHandler(TreeSurface platformView)
	{
		base.ConnectHandler(platformView);
		platformView.Connect();
	}

	protected override void DisconnectHandler(TreeSurface platformView)
	{
		platformView.Disconnect();
		base.DisconnectHandler(platformView);
	}

	protected override Size MeasureNative(double widthConstraint, double heightConstraint) => PlatformView.Measure(widthConstraint, heightConstraint);
}
