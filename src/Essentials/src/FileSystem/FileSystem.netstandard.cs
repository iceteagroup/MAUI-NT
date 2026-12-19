using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;

namespace Microsoft.Maui.Storage
{
	// MAUI NT (docs/PATCHES.md): the implementation without a native platform is MAUI NT's managed one: the standard
	// folders of the user, files packaged next to the application, and content types from the extension. MAUI NT's host
	// replaces the IFileSystem with the platform's (Android, iOS) where it has one (src/NT/MauiNt/Essentials).
	partial class FileSystemImplementation : IFileSystem
	{
		static string AppFolderName
		{
			get
			{
				var name = Assembly.GetEntryAssembly()?.GetName().Name;
				return string.IsNullOrEmpty(name) ? "MauiNtApp" : name!;
			}
		}

		static string Ensure(string path)
		{
			Directory.CreateDirectory(path);
			return path;
		}

		string PlatformCacheDirectory
		{
			get
			{
				var root = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
				if (string.IsNullOrEmpty(root))
				{
					var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
					root = System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.OSX) ? Path.Combine(home, "Library", "Caches")
						: System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp")
						: Path.Combine(home, ".cache");
				}
				return Ensure(Path.Combine(root!, AppFolderName));
			}
		}

		string PlatformAppDataDirectory
		{
			get
			{
				var root = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
				if (string.IsNullOrEmpty(root))
					root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
				return Ensure(Path.Combine(root!, AppFolderName));
			}
		}

		static string PackagePath(string filename)
		{
			if (filename is null)
				throw new ArgumentNullException(nameof(filename));
			var normalized = filename.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
			var root = AppContext.BaseDirectory;
			var path = Path.GetFullPath(Path.Combine(root, normalized));
			if (!path.StartsWith(Path.GetFullPath(root), StringComparison.Ordinal))
				throw new ArgumentException($"'{filename}' is not inside the application's folder.", nameof(filename));
			// MauiAsset items are copied as they are, or under Resources/Raw.
			if (!File.Exists(path) && File.Exists(Path.Combine(root, "Resources", "Raw", normalized)))
				path = Path.Combine(root, "Resources", "Raw", normalized);
			return path;
		}

		Task<Stream> PlatformOpenAppPackageFileAsync(string filename)
			=> Task.FromResult<Stream>(File.OpenRead(PackagePath(filename)));

		Task<bool> PlatformAppPackageFileExistsAsync(string filename)
			=> Task.FromResult(File.Exists(PackagePath(filename)));
	}

	public partial class FileBase
	{
		static readonly Dictionary<string, string> s_contentTypes = new(StringComparer.OrdinalIgnoreCase)
		{
			[".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".gif"] = "image/gif",
			[".bmp"] = "image/bmp", [".webp"] = "image/webp", [".svg"] = "image/svg+xml", [".ico"] = "image/x-icon",
			[".tif"] = "image/tiff", [".tiff"] = "image/tiff", [".heic"] = "image/heic",
			[".mp4"] = "video/mp4", [".m4v"] = "video/x-m4v", [".mov"] = "video/quicktime", [".avi"] = "video/x-msvideo",
			[".mkv"] = "video/x-matroska", [".webm"] = "video/webm", [".wmv"] = "video/x-ms-wmv", [".mpg"] = "video/mpeg", [".mpeg"] = "video/mpeg",
			[".mp3"] = "audio/mpeg", [".wav"] = "audio/wav", [".ogg"] = "audio/ogg", [".m4a"] = "audio/mp4", [".flac"] = "audio/flac",
			[".pdf"] = "application/pdf", [".txt"] = "text/plain", [".csv"] = "text/csv", [".html"] = "text/html", [".htm"] = "text/html",
			[".css"] = "text/css", [".js"] = "text/javascript", [".json"] = "application/json", [".xml"] = "application/xml",
			[".zip"] = "application/zip", [".gz"] = "application/gzip", [".tar"] = "application/x-tar",
			[".doc"] = "application/msword", [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
			[".xls"] = "application/vnd.ms-excel", [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
			[".ppt"] = "application/vnd.ms-powerpoint", [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
			[".eml"] = "message/rfc822", [".md"] = "text/markdown", [".rtf"] = "application/rtf",
		};

		static string PlatformGetContentType(string extension) =>
			s_contentTypes.TryGetValue(extension.StartsWith(".", StringComparison.Ordinal) ? extension : "." + extension, out var type) ? type : DefaultContentType;

		internal void Init(FileBase file)
		{
		}

		internal virtual Task<Stream> PlatformOpenReadAsync()
			=> Task.FromResult<Stream>(File.OpenRead(FullPath));

		void PlatformInit(FileBase file)
		{
		}
	}
}
