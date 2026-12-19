using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface IRefreshViewHandler : IViewHandler
	{
		new IRefreshView VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}