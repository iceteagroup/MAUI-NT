using PlatformView = System.Object;

namespace Microsoft.Maui.Maps.Handlers
{
	/// <summary>
	/// Provides handler functionality for the <see cref="IMap"/> control.
	/// </summary>
	public interface IMapHandler : IViewHandler
	{
		/// <inheritdoc/>
		new IMap VirtualView { get; }

		/// <inheritdoc/>
		new PlatformView PlatformView { get; }
		/// <summary>
		/// Updates the specified map element on the platform.
		/// </summary>
		/// <param name="element">The map element to update.</param>
		void UpdateMapElement(IMapElement element);
	}
}
