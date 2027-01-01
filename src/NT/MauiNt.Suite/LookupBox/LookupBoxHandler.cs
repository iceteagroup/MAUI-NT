// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace MauiNt.Suite;

/// <summary>Shows a <see cref="LookupBox"/>. The control names it itself, so that an application registers nothing.</summary>
public sealed class LookupBoxHandler : MgViewHandler<LookupBox, LookupSurface>
{
	/// <summary>Creates the handler.</summary>
	public LookupBoxHandler() : base(MgViewHandler.ViewMapper)
	{
	}

	protected override LookupSurface CreatePlatformView() => new(VirtualView);

	protected override void DisconnectHandler(LookupSurface platformView)
	{
		if (CurrentView is { } box)
		{
			box.OnDetached();
			((IView)box.List).Handler?.DisconnectHandler();
		}
		base.DisconnectHandler(platformView);
	}

	protected override Size MeasureNative(double widthConstraint, double heightConstraint) => PlatformView.Measure(widthConstraint, heightConstraint);
}
