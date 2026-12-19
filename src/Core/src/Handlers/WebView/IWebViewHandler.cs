using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface IWebViewHandler : IViewHandler
	{
		new IWebView VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}