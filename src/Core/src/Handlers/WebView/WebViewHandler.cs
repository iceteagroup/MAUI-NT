using PlatformView = System.Object;


namespace Microsoft.Maui.Handlers
{
	public partial class WebViewHandler : IWebViewHandler
	{
		public static IPropertyMapper<IWebView, IWebViewHandler> Mapper = new PropertyMapper<IWebView, IWebViewHandler>(ViewHandler.ViewMapper)
		{
			[nameof(IWebView.Source)] = MapSource,
			[nameof(IWebView.UserAgent)] = MapUserAgent,
		};

		public static CommandMapper<IWebView, IWebViewHandler> CommandMapper = new(ViewCommandMapper)
		{
			[nameof(IWebView.GoBack)] = MapGoBack,
			[nameof(IWebView.GoForward)] = MapGoForward,
			[nameof(IWebView.Reload)] = MapReload,
			[nameof(IWebView.Eval)] = MapEval,
			[nameof(IWebView.EvaluateJavaScriptAsync)] = MapEvaluateJavaScriptAsync,
		};

		public WebViewHandler() : base(Mapper, CommandMapper)
		{
		}

		public WebViewHandler(IPropertyMapper? mapper = null, CommandMapper? commandMapper = null)
			: base(mapper ?? Mapper, commandMapper ?? CommandMapper)
		{
		}

		IWebView IWebViewHandler.VirtualView => VirtualView;

		PlatformView IWebViewHandler.PlatformView => PlatformView;
	}
}