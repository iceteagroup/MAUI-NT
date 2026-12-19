using PlatformView = System.Object;

namespace Microsoft.Maui.Maps.Handlers
{
	/// <summary>
	/// Provides handler functionality for <see cref="IMapPin"/> objects.
	/// </summary>
	public interface IMapPinHandler : IElementHandler
	{
		/// <inheritdoc/>
		new IMapPin VirtualView { get; }

		/// <inheritdoc/>
		new PlatformView PlatformView { get; }
	}
}
