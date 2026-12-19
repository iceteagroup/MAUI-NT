#nullable enable
using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial class SwitchHandler : ISwitchHandler
	{
		public static IPropertyMapper<ISwitch, ISwitchHandler> Mapper = new PropertyMapper<ISwitch, ISwitchHandler>(ViewHandler.ViewMapper)
		{
			[nameof(ISwitch.IsOn)] = MapIsOn,
			[nameof(ISwitch.ThumbColor)] = MapThumbColor,
			[nameof(ISwitch.TrackColor)] = MapTrackColor,
		};

		public static CommandMapper<ISwitch, ISwitchHandler> CommandMapper = new(ViewCommandMapper)
		{
		};

		public SwitchHandler() : base(Mapper, CommandMapper)
		{
		}

		public SwitchHandler(IPropertyMapper? mapper)
			: base(mapper ?? Mapper, CommandMapper)
		{
		}

		public SwitchHandler(IPropertyMapper? mapper, CommandMapper? commandMapper)
			: base(mapper ?? Mapper, commandMapper ?? CommandMapper)
		{
		}

		ISwitch ISwitchHandler.VirtualView => VirtualView;

		PlatformView ISwitchHandler.PlatformView => PlatformView;
	}
}