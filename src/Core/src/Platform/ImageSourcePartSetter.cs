using System;
using PlatformImage = System.Object;

namespace Microsoft.Maui.Platform
{
	abstract class ImageSourcePartSetter<T> : IImageSourcePartSetter
		where T : class, IElementHandler
	{
		readonly WeakReference<T> _handler;

		public ImageSourcePartSetter(T handler) =>
			_handler = new(handler);

		public IImageSourcePart? ImageSourcePart =>
			Handler?.VirtualView as IImageSourcePart ?? Handler?.VirtualView as IImage;

		public T? Handler => _handler.GetTargetOrDefault();

		IElementHandler? IImageSourcePartSetter.Handler => Handler;

		public abstract void SetImageSource(PlatformImage? platformImage);
	}
}
