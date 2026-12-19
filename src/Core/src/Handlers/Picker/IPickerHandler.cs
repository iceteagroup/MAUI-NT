using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface IPickerHandler : IViewHandler
	{
		new IPicker VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}