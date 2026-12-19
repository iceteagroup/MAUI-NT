using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface ITimePickerHandler : IViewHandler
	{
		new ITimePicker VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}