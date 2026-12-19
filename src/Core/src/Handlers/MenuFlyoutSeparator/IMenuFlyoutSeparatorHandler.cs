using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public interface IMenuFlyoutSeparatorHandler : IElementHandler
	{
		new PlatformView PlatformView { get; }
		new IMenuFlyoutSeparator VirtualView { get; }
	}
}
