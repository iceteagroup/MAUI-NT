using System;
using System.Collections.Generic;
using System.Text;
using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial class MenuFlyoutItemHandler : ElementHandler<IMenuFlyoutItem, PlatformView>,
		IMenuFlyoutItemHandler
	{
		public static IPropertyMapper<IMenuFlyoutItem, IMenuFlyoutItemHandler> Mapper = new PropertyMapper<IMenuFlyoutItem, IMenuFlyoutItemHandler>(ElementMapper)
		{
		};

		public static CommandMapper<IMenuFlyoutItem, IMenuFlyoutItemHandler> CommandMapper = new(ElementCommandMapper)
		{
		};

		public MenuFlyoutItemHandler() : base(Mapper, CommandMapper)
		{

		}

		protected override PlatformView CreatePlatformElement()
		{
			throw new NotImplementedException();
		}
		IMenuFlyoutItem IMenuFlyoutItemHandler.VirtualView => VirtualView;
		PlatformView IMenuFlyoutItemHandler.PlatformView => PlatformView;
	}
}
