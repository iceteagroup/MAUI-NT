using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Devices;

namespace Microsoft.Maui.Storage
{
	partial class FilePickerImplementation : IFilePicker
	{
		Task<IEnumerable<FileResult>> PlatformPickAsync(PickOptions options, bool allowMultiple = false)
			=> throw new NotImplementedInReferenceAssemblyException();
	}

	// MAUI NT (docs/PATCHES.md): the file types are file name extensions, the same on every MAUI NT platform (the
	// pickers of the desktops, the browser's accept list; Android and iOS backends map them to their own types).
	public partial class FilePickerFileType
	{
		sealed class ExtensionFileType : FilePickerFileType
		{
			readonly string[] _extensions;

			public ExtensionFileType(params string[] extensions) => _extensions = extensions;

			protected override IEnumerable<string> GetPlatformFileType(DevicePlatform platform) => _extensions;
		}

		static FilePickerFileType PlatformImageFileType()
			=> new ExtensionFileType(".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".heic", ".svg");

		static FilePickerFileType PlatformPngFileType()
			=> new ExtensionFileType(".png");

		static FilePickerFileType PlatformJpegFileType()
			=> new ExtensionFileType(".jpg", ".jpeg");

		static FilePickerFileType PlatformVideoFileType()
			=> new ExtensionFileType(".mp4", ".m4v", ".mov", ".avi", ".mkv", ".webm", ".wmv", ".mpg", ".mpeg");

		static FilePickerFileType PlatformPdfFileType()
			=> new ExtensionFileType(".pdf");
	}
}
