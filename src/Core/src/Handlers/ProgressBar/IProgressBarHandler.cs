using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface IProgressBarHandler : IViewHandler
	{
		new IProgress VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}