using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface IEditorHandler : IViewHandler
	{
		new IEditor VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}