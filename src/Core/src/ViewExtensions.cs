using Microsoft.Maui.Graphics;
using System;
using System.Threading.Tasks;
using Microsoft.Maui.Media;
using System.Collections.Generic;
using System.IO;
using IPlatformViewHandler = Microsoft.Maui.IViewHandler;
using PlatformView = System.Object;
using ParentView = System.Object;

namespace Microsoft.Maui
{
	public static partial class ViewExtensions
	{
		public static void DisconnectHandlers(this IView view)
		{
			// For our first go here
			// My thinking is to build a flat list of all views in the tree
			// And then iterate down the list disconnecting handlers.
			// This gives me a stable list of views to call disconnecthandler on
			// I'm assuming as this PR evolves we'll probably add some interfaces
			// that allow handlers to manage their own children and disconnect flow
			List<IView> _flatList = new List<IView>();
			BuildFlatList(view, _flatList);

			foreach (var viewToDisconnect in _flatList)
			{
				viewToDisconnect.Handler?.DisconnectHandler();
			}

			// Non-IView IVisualTreeElement nodes (e.g. ShellItem/ShellSection) can't be added to
			// the flat list, but traversal must continue through them since their descendants
			// (e.g. pages hosted inside a Shell) can still be IView.
			static void BuildFlatList(object element, List<IView> flatList)
			{
				if (element is IHandlerDisconnectPolicies handlerProperties && handlerProperties.DisconnectPolicy == HandlerDisconnectPolicy.Manual)
				{
					return;
				}

				if (element is IView elementView)
				{
					flatList.Add(elementView);
				}

				if (element is IVisualTreeElement vte)
				{
					foreach (var child in vte.GetVisualChildren())
					{
						BuildFlatList(child, flatList);
					}
				}
			}
		}

		/// <summary>
		/// Captures a screenshot of the specified <paramref name="view"/>.
		/// </summary>
		/// <remarks>
		/// On non-built-in platform TFMs (e.g. <c>net10.0-macos</c> AppKit backends,
		/// <c>net10.0</c> Linux/GTK backends) where MAUI does not ship a screenshot
		/// implementation, capture is routed through the registered screenshot service.
		/// Third-party platform backends opt in by registering an <see cref="IScreenshot"/>
		/// implementation that also implements <see cref="IViewScreenshot"/> in the app's
		/// <see cref="System.IServiceProvider"/>:
		/// <code>
		/// builder.Services.AddSingleton&lt;IScreenshot, AppKitScreenshotImplementation&gt;();
		/// </code>
		/// The dispatch resolves that service from the handler's
		/// <see cref="IElementHandler.MauiContext"/> and forwards the view's container view
		/// (or, failing that, its platform view) to
		/// <see cref="IViewScreenshot.CaptureViewAsync(object)"/>. When no capable service is
		/// registered (or the <see cref="IElementHandler.PlatformView"/> is
		/// <see langword="null"/>), the returned task resolves to <see langword="null"/>.
		/// </remarks>
		public static Task<IScreenshotResult?> CaptureAsync(this IView view)
		{
			// Prefer the container view (clip/shadow/border) like the #if PLATFORM path's
			// view.ToPlatform() does; fall back to the raw platform view. The shared dispatch
			// helper resolves the registered IViewScreenshot and stays graceful (returns null
			// when capture is unavailable) to preserve this path's contract.
			var handler = view?.Handler;
			var captureView = (handler as IViewHandler)?.ContainerView ?? handler?.PlatformView;
			return ScreenshotDispatch.CaptureAsync(handler, captureView);
		}



		internal static bool NeedsContainer(this IView? view)
		{
			if (view?.Clip != null || view?.Shadow != null)
				return true;


			return false;
		}

	}
}
