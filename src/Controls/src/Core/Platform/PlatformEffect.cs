#nullable disable
using System;
using PlatformView = System.Object;

namespace Microsoft.Maui.Controls.Platform
{
	public abstract class PlatformEffect : PlatformEffect<PlatformView, PlatformView>
	{
		internal override void SendAttached()
		{
			_ = Element ?? throw new InvalidOperationException("Element cannot be null here");
			Control = (PlatformView)Element.Handler.PlatformView;

			if (Element.Handler is IViewHandler vh)
				Container = (PlatformView)(vh.ContainerView ?? vh.PlatformView);
			else
				Container = Control;

			base.SendAttached();
		}
	}
}