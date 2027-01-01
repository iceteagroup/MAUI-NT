// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace MauiNt.Suite;

/// <summary>Shows a <see cref="TreeDataGrid"/>. The control names it itself, so that an application registers nothing.</summary>
public sealed class TreeDataGridHandler : MgViewHandler<TreeDataGrid, TreeDataGridSurface>
{
	/// <summary>Creates the handler.</summary>
	public TreeDataGridHandler() : base(MgViewHandler.ViewMapper)
	{
	}

	protected override TreeDataGridSurface CreatePlatformView() => new(VirtualView);

	protected override void ConnectHandler(TreeDataGridSurface platformView)
	{
		base.ConnectHandler(platformView);
		platformView.Connect();
	}

	protected override void DisconnectHandler(TreeDataGridSurface platformView)
	{
		platformView.Disconnect();
		base.DisconnectHandler(platformView);
	}

	protected override Size MeasureNative(double widthConstraint, double heightConstraint) => PlatformView.Measure(widthConstraint, heightConstraint);
}
