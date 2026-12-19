using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface ISwipeItemMenuItemHandler : IElementHandler
	{
		new ISwipeItemMenuItem VirtualView { get; }
		new PlatformView PlatformView { get; }
#if NETSTANDARD2_0
		ImageSourcePartLoader? SourceLoader { get; }
#else
		ImageSourcePartLoader? SourceLoader => null;
#endif
	}
}
