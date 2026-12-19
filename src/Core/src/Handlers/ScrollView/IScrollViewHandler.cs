using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface IScrollViewHandler : IViewHandler
	{
		new IScrollView VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}