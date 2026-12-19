using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public interface IMenuFlyoutItemHandler : IElementHandler
	{
		new IMenuFlyoutItem VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}
