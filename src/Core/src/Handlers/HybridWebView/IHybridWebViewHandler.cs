using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface IHybridWebViewHandler : IViewHandler
	{
		new IHybridWebView VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}