using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface ISliderHandler : IViewHandler
	{
		new ISlider VirtualView { get; }
		new PlatformView PlatformView { get; }
	}
}