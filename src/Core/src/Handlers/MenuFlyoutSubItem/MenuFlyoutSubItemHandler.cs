using System;
using System.Collections.Generic;
using System.Text;
using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial class MenuFlyoutSubItemHandler : ElementHandler<IMenuFlyoutSubItem, PlatformView>, IMenuFlyoutSubItemHandler
	{
		public static IPropertyMapper<IMenuFlyoutSubItem, IMenuFlyoutSubItemHandler> Mapper = new PropertyMapper<IMenuFlyoutSubItem, IMenuFlyoutSubItemHandler>(ElementMapper)
		{
		};

		public static CommandMapper<IMenuFlyoutSubItem, IMenuFlyoutSubItemHandler> CommandMapper = new(ElementCommandMapper)
		{
			[nameof(IMenuFlyoutSubItemHandler.Add)] = MapAdd,
			[nameof(IMenuFlyoutSubItemHandler.Remove)] = MapRemove,
			[nameof(IMenuFlyoutSubItemHandler.Clear)] = MapClear,
			[nameof(IMenuFlyoutSubItemHandler.Insert)] = MapInsert,
		};

		public MenuFlyoutSubItemHandler() : this(Mapper, CommandMapper)
		{

		}

		public MenuFlyoutSubItemHandler(IPropertyMapper mapper, CommandMapper? commandMapper = null) : base(mapper, commandMapper)
		{

		}

		public static void MapAdd(IMenuFlyoutSubItemHandler handler, IMenuElement layout, object? arg)
		{
			if (arg is MenuFlyoutSubItemHandlerUpdate args)
			{
				handler.Add(args.MenuElement);
			}
		}

		public static void MapRemove(IMenuFlyoutSubItemHandler handler, IMenuElement layout, object? arg)
		{
			if (arg is MenuFlyoutSubItemHandlerUpdate args)
			{
				handler.Remove(args.MenuElement);
			}
		}

		public static void MapInsert(IMenuFlyoutSubItemHandler handler, IMenuElement layout, object? arg)
		{
			if (arg is MenuFlyoutSubItemHandlerUpdate args)
			{
				handler.Insert(args.Index, args.MenuElement);
			}
		}

		public static void MapClear(IMenuFlyoutSubItemHandler handler, IMenuElement layout, object? arg)
		{
			handler.Clear();
		}
		IMenuFlyoutSubItem IMenuFlyoutSubItemHandler.VirtualView => VirtualView;
		PlatformView IMenuFlyoutSubItemHandler.PlatformView => PlatformView;
		private protected override void OnDisconnectHandler(object platformView)
		{
			base.OnDisconnectHandler(platformView);
			foreach (var item in VirtualView)
				item?.Handler?.DisconnectHandler();
		}
	}
}
