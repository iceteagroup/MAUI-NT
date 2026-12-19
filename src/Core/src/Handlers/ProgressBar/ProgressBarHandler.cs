#nullable enable
using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	public partial class ProgressBarHandler : IProgressBarHandler
	{
		public static IPropertyMapper<IProgress, IProgressBarHandler> Mapper = new PropertyMapper<IProgress, ProgressBarHandler>(ViewHandler.ViewMapper)
		{
			[nameof(IProgress.Progress)] = MapProgress,
			[nameof(IProgress.ProgressColor)] = MapProgressColor,
		};

		public static CommandMapper<IProgress, IProgressBarHandler> CommandMapper = new(ViewCommandMapper)
		{
		};

		public ProgressBarHandler() : base(Mapper, CommandMapper)
		{
		}

		public ProgressBarHandler(IPropertyMapper? mapper)
			: base(mapper ?? Mapper, CommandMapper)
		{
		}

		public ProgressBarHandler(IPropertyMapper? mapper, CommandMapper? commandMapper)
			: base(mapper ?? Mapper, commandMapper ?? CommandMapper)
		{
		}

		IProgress IProgressBarHandler.VirtualView => VirtualView;

		PlatformView IProgressBarHandler.PlatformView => PlatformView;
	}
}