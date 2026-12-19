
namespace Microsoft.Maui.Controls;

/// <summary>
/// Provides platform-specific information about the <see cref="WebViewInitializingEventArgs"/> event.
/// </summary>
public class PlatformWebViewInitializingEventArgs
{
	readonly WebViewInitializationStartedEventArgs _coreArgs;

	internal PlatformWebViewInitializingEventArgs(WebViewInitializationStartedEventArgs args)
	{
		_coreArgs = args;
	}


}
