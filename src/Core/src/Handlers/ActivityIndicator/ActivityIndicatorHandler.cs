using PlatformView = System.Object;

namespace Microsoft.Maui.Handlers
{
	/// <summary>
	/// Represents the view handler for the abstract <see cref="IActivityIndicator"/> view and its platform-specific implementation.
	/// </summary>
	/// <seealso href="https://learn.microsoft.com/dotnet/maui/user-interface/handlers/">Conceptual documentation on handlers</seealso>
	public partial class ActivityIndicatorHandler : IActivityIndicatorHandler
	{
		public static IPropertyMapper<IActivityIndicator, IActivityIndicatorHandler> Mapper = new PropertyMapper<IActivityIndicator, IActivityIndicatorHandler>(ViewHandler.ViewMapper)
		{
			[nameof(IActivityIndicator.Color)] = MapColor,
			[nameof(IActivityIndicator.IsRunning)] = MapIsRunning,
		};

		public static CommandMapper<IActivityIndicator, IActivityIndicatorHandler> CommandMapper = new(ViewCommandMapper);

		public ActivityIndicatorHandler() : base(Mapper, CommandMapper)
		{

		}

		public ActivityIndicatorHandler(IPropertyMapper? mapper)
			: base(mapper ?? Mapper, CommandMapper)
		{
		}

		public ActivityIndicatorHandler(IPropertyMapper? mapper, CommandMapper? commandMapper)
			: base(mapper ?? Mapper, commandMapper ?? CommandMapper)
		{
		}

		IActivityIndicator IActivityIndicatorHandler.VirtualView => VirtualView;

		PlatformView IActivityIndicatorHandler.PlatformView => PlatformView;

		/// <summary>
		/// Maps the abstract <see cref="IActivityIndicator.IsRunning"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="activityIndicator">The associated <see cref="IActivityIndicator"/> instance.</param>
		public static partial void MapIsRunning(IActivityIndicatorHandler handler, IActivityIndicator activityIndicator);

		/// <summary>
		/// Maps the abstract <see cref="IActivityIndicator.Color"/> property to the platform-specific implementations.
		/// </summary>
		/// <param name="handler">The associated handler.</param>
		/// <param name="activityIndicator">The associated <see cref="IActivityIndicator"/> instance.</param>
		public static partial void MapColor(IActivityIndicatorHandler handler, IActivityIndicator activityIndicator);

	}
}
