#nullable enable
using PlatformView = System.Object;
using QueryEditor = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial interface ISearchBarHandler : IViewHandler
	{
		new ISearchBar VirtualView { get; }
		new PlatformView PlatformView { get; }
		QueryEditor? QueryEditor { get; }
	}
}