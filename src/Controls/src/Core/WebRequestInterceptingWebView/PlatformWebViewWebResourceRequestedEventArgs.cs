using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Microsoft.Maui.Controls;

/// <summary>
/// Provides platform-specific information about the <see cref="WebViewWebResourceRequestedEventArgs"/> event.
/// </summary>
public class PlatformWebViewWebResourceRequestedEventArgs
{

	internal PlatformWebViewWebResourceRequestedEventArgs(WebResourceRequestedEventArgs args)
	{
	}

#pragma warning disable CA1822 // Mark members as static
	internal string? GetRequestUri() => null;

	internal string? GetRequestMethod() => null;

	internal IReadOnlyDictionary<string, string>? GetRequestHeaders() => null;

	internal void SetResponse(int code, string reason, IReadOnlyDictionary<string, string>? headers, Stream? content) { }

	internal Task SetResponseAsync(int code, string reason, IReadOnlyDictionary<string, string>? headers, Task<Stream?> contentTask) => Task.CompletedTask;
#pragma warning restore CA1822 // Mark members as static

}
