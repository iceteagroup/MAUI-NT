using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface IContentViewHandler : IViewHandler
	{
		new IContentView VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}