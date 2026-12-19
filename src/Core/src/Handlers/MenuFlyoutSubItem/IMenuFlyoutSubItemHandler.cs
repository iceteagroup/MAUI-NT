using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public interface IMenuFlyoutSubItemHandler : IElementHandler
	{
		void Add(IMenuElement view);
		void Remove(IMenuElement view);
		void Clear();
		void Insert(int index, IMenuElement view);
		new PlatformView PlatformView { get; }
		new IMenuFlyoutSubItem VirtualView { get; }
	}
}
