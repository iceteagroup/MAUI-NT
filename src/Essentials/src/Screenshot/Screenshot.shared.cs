#nullable enable
using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Media
{
	/// <summary>
	/// The Screenshot API lets you take a capture of the current displayed screen of the app.
	/// </summary>
	public interface IScreenshot
	{
		/// <summary>
		/// Gets a value indicating whether capturing screenshots is supported on this device.
		/// </summary>
		bool IsCaptureSupported { get; }

		/// <summary>
		/// Captures a screenshot of the current screen of the running application.
		/// </summary>
		/// <returns>An instance of <see cref="IScreenshotResult"/> with information about the captured screenshot.</returns>
		Task<IScreenshotResult> CaptureAsync();
	}

	/// <summary>
	/// Provides abstractions for the platform screenshot methods when using Screenshot.
	/// </summary>
	public interface IPlatformScreenshot : IScreenshot
	{
	}

	/// <summary>
	/// Provides platform-agnostic view-level screenshot capture.
	/// Third-party platform backends should implement this interface on their <see cref="IScreenshot"/> implementation
	/// to enable element-level screenshot capture.
	/// </summary>
	public interface IViewScreenshot
	{
		/// <summary>
		/// Captures a screenshot of a platform view.
		/// The implementation should cast <paramref name="platformView"/> to the appropriate platform type.
		/// </summary>
		/// <param name="platformView">The platform-specific view object to capture.</param>
		/// <returns>An <see cref="IScreenshotResult"/> with the captured screenshot, or <see langword="null"/> if capture is not supported for the given view type.</returns>
		Task<IScreenshotResult?> CaptureViewAsync(object platformView);
	}

	/// <summary>
	/// A representation of a screenshot, as a result of a screenshot captured by the user.
	/// </summary>
	public interface IScreenshotResult
	{
		/// <summary>
		/// The width of this screenshot in pixels.
		/// </summary>
		int Width { get; }

		/// <summary>
		/// The height of this screenshot in pixels.
		/// </summary>
		int Height { get; }

		/// <summary>
		/// Opens a <see cref="Stream"/> to the corresponding screenshot file on the filesystem.
		/// </summary>
		/// <param name="format">The image format used to read this screenshot.</param>
		/// <param name="quality">The quality used to read this screenshot. Quality only applies when <see cref="ScreenshotFormat.Jpeg"/> is used.</param>
		/// <returns>A <see cref="Stream"/> containing the screenshot file data.</returns>
		Task<Stream> OpenReadAsync(ScreenshotFormat format = ScreenshotFormat.Png, int quality = 100);

		/// <summary>
		/// 
		/// </summary>
		/// <param name="destination">The destination <see cref="Stream"/> to copy the screenshot file data to.</param>
		/// <param name="format">The image format used to copy this screenshot.</param>
		/// <param name="quality">The quality used to copy this screenshot. Quality only applies when <see cref="ScreenshotFormat.Jpeg"/> is used.</param>
		/// <returns>A <see cref="Task"/> object with the current status of the asynchronous operation.</returns>
		Task CopyToAsync(Stream destination, ScreenshotFormat format = ScreenshotFormat.Png, int quality = 100);
	}

	/// <summary>
	/// The Screenshot API lets you take a capture of the current displayed screen of the app.
	/// </summary>
	public static partial class Screenshot
	{
		/// <summary>
		/// Gets a value indicating whether capturing screenshots is supported on this device.
		/// </summary>
		public static bool IsCaptureSupported
			=> Default.IsCaptureSupported;

		/// <summary>
		/// Captures a screenshot of the current screen of the running application.
		/// </summary>
		/// <returns>An instance of <see cref="IScreenshotResult"/> with information about the captured screenshot.</returns>
		/// <exception cref="FeatureNotSupportedException">Thrown when <see cref="IsCaptureSupported"/> is <see langword="false"/>.</exception>
		public static Task<IScreenshotResult> CaptureAsync()
		{
			if (!IsCaptureSupported)
				throw new FeatureNotSupportedException();

			return Default.CaptureAsync();
		}

		static IScreenshot? defaultImplementation;

		/// <summary>
		/// Provides the default implementation for static usage of this API.
		/// </summary>
		public static IScreenshot Default =>
			EssentialsImplementation.GetOrCreate(ref defaultImplementation, static () => new ScreenshotImplementation());

		internal static void SetDefault(IScreenshot? implementation) =>
			EssentialsImplementation.Set(ref defaultImplementation, implementation);
	}

	/// <summary>
	/// This class contains static extension methods for use with <see cref="IScreenshot"/>.
	/// </summary>
	public static class ScreenshotExtensions
	{
		static IPlatformScreenshot AsPlatform(this IScreenshot screenshot)
		{
			if (screenshot is not IPlatformScreenshot platform)
				throw new PlatformNotSupportedException("This implementation of IScreenshot does not implement IPlatformScreenshot.");

			return platform;
		}

	}

	/// <summary>
	/// The possible formats for reading screenshot images.
	/// </summary>
	public enum ScreenshotFormat
	{
		/// <summary>Read the screenshot image as a PNG image.</summary>
		Png,

		/// <summary>Read the screenshot image as a JPEG image.</summary>
		Jpeg
	}

	/// <summary>
	/// A representation of a screenshot, as a result of a screenshot captured by the user.
	/// </summary>
	partial class ScreenshotResult : IScreenshotResult
	{
		public int Width { get; }

		public int Height { get; }

		public Task<Stream> OpenReadAsync(ScreenshotFormat format = ScreenshotFormat.Png, int quality = 100)
			=> PlatformOpenReadAsync(format, quality);

		public Task CopyToAsync(Stream destination, ScreenshotFormat format = ScreenshotFormat.Png, int quality = 100)
			=> PlatformCopyToAsync(destination, format, quality);
	}
}
