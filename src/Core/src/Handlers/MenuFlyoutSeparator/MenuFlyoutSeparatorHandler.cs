using System;
using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial class MenuFlyoutSeparatorHandler : ElementHandler<IMenuFlyoutSeparator, PlatformView>, IMenuFlyoutSeparatorHandler
	{
		public static IPropertyMapper<IMenuFlyoutSeparator, IMenuFlyoutSeparatorHandler> Mapper = new PropertyMapper<IMenuFlyoutSeparator, IMenuFlyoutSeparatorHandler>(ElementMapper)
		{
		};

		public static CommandMapper<IMenuFlyoutSeparator, IMenuFlyoutSeparatorHandler> CommandMapper = new(ElementCommandMapper)
		{
		};

		public MenuFlyoutSeparatorHandler() : this(Mapper, CommandMapper)
		{

		}

		public MenuFlyoutSeparatorHandler(IPropertyMapper mapper, CommandMapper? commandMapper = null) : base(mapper, commandMapper)
		{

		}

		protected override PlatformView CreatePlatformElement()
		{
			throw new NotImplementedException();
		}

		IMenuFlyoutSeparator IMenuFlyoutSeparatorHandler.VirtualView => VirtualView;
		PlatformView IMenuFlyoutSeparatorHandler.PlatformView => PlatformView;
	}
}
