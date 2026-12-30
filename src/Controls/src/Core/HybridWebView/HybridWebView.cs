using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Threading.Tasks;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Controls
{
	/// <summary>
	/// A <see cref="View"/> that presents local HTML content in a web view and allows JavaScript and C# code to
	/// communicate by using messages and by invoking methods.
	/// </summary>
	[System.ComponentModel.ToolboxItem(true)]
	public class HybridWebView : View, IHybridWebView
	{
		/// <summary>Bindable property for <see cref="DefaultFile"/>.</summary>
		public static readonly BindableProperty DefaultFileProperty;
		/// <summary>Bindable property for <see cref="HybridRoot"/>.</summary>
		public static readonly BindableProperty HybridRootProperty;

		[UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", Justification = "BindableProperty.Create preserves public methods on the declaring type; it does not call the annotated legacy SetInvokeJavaScriptTarget overload.")]
		[UnconditionalSuppressMessage("Trimming", "IL3050:RequiresDynamicCode", Justification = "BindableProperty.Create preserves public methods on the declaring type; it does not call the annotated legacy SetInvokeJavaScriptTarget overload.")]
		static HybridWebView()
		{
			DefaultFileProperty = BindableProperty.Create(nameof(DefaultFile), typeof(string), typeof(HybridWebView), defaultValue: "index.html");
			HybridRootProperty = BindableProperty.Create(nameof(HybridRoot), typeof(string), typeof(HybridWebView), defaultValue: "wwwroot");
		}

		/// <inheritdoc/>
		public string? DefaultFile
		{
			get { return (string)GetValue(DefaultFileProperty); }
			set { SetValue(DefaultFileProperty, value); }
		}

		/// <inheritdoc/>
		public string? HybridRoot
		{
			get { return (string)GetValue(HybridRootProperty); }
			set { SetValue(HybridRootProperty, value); }
		}

		HybridWebViewInvoker? _invoker;

		[EditorBrowsable(EditorBrowsableState.Never)]
		public HybridWebViewInvoker Invoker
		{
			get => _invoker ?? throw new InvalidOperationException($"No invoker is configured. Call {nameof(SetInvokeJavaScriptTarget)} to set up JS-to-.NET method invocation.");
			set => _invoker = value;
		}

		/// <inheritdoc/>
		object? IHybridWebView.InvokeJavaScriptTarget
		{
			get => _invoker?.InvokeJavaScriptTarget;
			set => Invoker.InvokeJavaScriptTarget = value;
		}

		/// <inheritdoc/>
		Type? IHybridWebView.InvokeJavaScriptType
		{
			get => _invoker?.InvokeJavaScriptType;
			set => Invoker.InvokeJavaScriptType = value;
		}

		[RequiresUnreferencedCode("Use SetInvokeJavaScriptTarget<T>(T target, JsonSerializerContext jsonSerializerContext) for trimming and NativeAOT compatibility.")]
#if !NETSTANDARD
		[RequiresDynamicCode("Use SetInvokeJavaScriptTarget<T>(T target, JsonSerializerContext jsonSerializerContext) for trimming and NativeAOT compatibility.")]
#endif
		public void SetInvokeJavaScriptTarget<T>(T target) where T : class
		{
			if (target is null)
			{
				throw new ArgumentNullException(nameof(target));
			}

			Invoker = new ReflectionHybridWebViewInvoker(target, typeof(T));
		}

		/// <inheritdoc/>
		public void SetInvokeJavaScriptTarget<T>(T target, JsonSerializerContext jsonSerializerContext) where T : class
		{
			if (target is null)
			{
				throw new ArgumentNullException(nameof(target));
			}

			if (jsonSerializerContext is null)
			{
				throw new ArgumentNullException(nameof(jsonSerializerContext));
			}

			// The source generator interceptor must replace this method call at compile time
			// and register a generated implementation with fully typed delegates. Reaching
			// this body means interception failed (for example, the analyzer was not
			// referenced), which is a non-recoverable build/configuration bug.
			throw new InvalidOperationException(
				"SetInvokeJavaScriptTarget<T>(T, JsonSerializerContext) must be intercepted by the source generator. " +
				"Ensure the Microsoft.Maui.Core.HybridWebViewSourceGen analyzer is referenced.");
		}

		void IHybridWebView.RawMessageReceived(string rawMessage)
		{
			RawMessageReceived?.Invoke(this, new HybridWebViewRawMessageReceivedEventArgs(rawMessage));
		}

		/// <summary>
		/// Raised when a raw message is received from the web view. Raw messages are strings that have no additional processing.
		/// </summary>
		public event EventHandler<HybridWebViewRawMessageReceivedEventArgs>? RawMessageReceived;

		/// <inheritdoc/>
		void IInitializationAwareWebView.WebViewInitializationStarted(WebViewInitializationStartedEventArgs args)
		{
			var platformArgs = new PlatformWebViewInitializingEventArgs(args);
			var e = new WebViewInitializingEventArgs(platformArgs);
			WebViewInitializing?.Invoke(this, e);
		}

		/// <summary>
		/// Raised when the web view is initializing. This event allows the application to perform additional configuration.
		/// </summary>
		public event EventHandler<WebViewInitializingEventArgs>? WebViewInitializing;

		/// <inheritdoc/>
		void IInitializationAwareWebView.WebViewInitializationCompleted(WebViewInitializationCompletedEventArgs args)
		{
			var platformArgs = new PlatformWebViewInitializedEventArgs(args);
			var e = new WebViewInitializedEventArgs(platformArgs);
			WebViewInitialized?.Invoke(this, e);
		}

		/// <summary>
		/// Raised when the web view has been initialized.
		/// </summary>
		public event EventHandler<WebViewInitializedEventArgs>? WebViewInitialized;

		/// <inheritdoc/>
		bool IWebRequestInterceptingWebView.WebResourceRequested(WebResourceRequestedEventArgs args)
		{
			var platformArgs = new PlatformWebViewWebResourceRequestedEventArgs(args);
			var e = new WebViewWebResourceRequestedEventArgs(platformArgs);
			WebResourceRequested?.Invoke(this, e);
			return e.Handled;
		}

		/// <summary>
		/// Raised when a web resource is requested. This event allows the application to intercept the request and provide a
		/// custom response.
		/// The event handler can set the <see cref="WebViewWebResourceRequestedEventArgs.Handled"/> property to true
		/// to indicate that the request has been handled and no further processing is needed. If the event handler does set this
		/// property to true, it must also call the
		/// <see cref="WebViewWebResourceRequestedEventArgs.SetResponse(int, string, System.Collections.Generic.IReadOnlyDictionary{string, string}?, System.IO.Stream?)"/>
		/// or <see cref="WebViewWebResourceRequestedEventArgs.SetResponse(int, string, System.Collections.Generic.IReadOnlyDictionary{string, string}?, System.Threading.Tasks.Task{System.IO.Stream?})"/>
		/// method to provide a response to the request.
		/// </summary>
		public event EventHandler<WebViewWebResourceRequestedEventArgs>? WebResourceRequested;

		/// <summary>
		/// Sends a raw message to the code running in the web view. Raw messages have no additional processing.
		/// </summary>
		/// <param name="rawMessage"></param>
		public void SendRawMessage(string rawMessage)
		{
			Handler?.Invoke(
				nameof(IHybridWebView.SendRawMessage),
				new HybridWebViewRawMessage
				{
					Message = rawMessage,
				});
		}

		// MAUI NT: the web view's own operations. The handler applies what was set before it connected, ahead of the
		// first page, and applies it again when the view gets a new handler.
		readonly Dictionary<string, string> _userScripts = new(StringComparer.Ordinal);
		string? _pendingNavigation;

		internal IReadOnlyDictionary<string, string> UserScripts => _userScripts;

		internal double? Zoom { get; private set; }

		internal Color? PageBackgroundColor { get; private set; }

		// The address given to Navigate before there was a handler; the handler that connects takes it once.
		internal string? TakePendingNavigation()
		{
			var url = _pendingNavigation;
			_pendingNavigation = null;
			return url;
		}

		/// <summary>
		/// MAUI NT: adds a script that runs in every frame when its document is created, before the page's own scripts. It
		/// runs from the next page load on, on every page the view shows, not only the application's. A script added with
		/// the same <paramref name="id"/> is replaced.
		/// </summary>
		/// <param name="id">The name to remove or replace the script with.</param>
		/// <param name="source">The JavaScript source.</param>
		public void AddUserScript(string id, string source)
		{
			_ = id ?? throw new ArgumentNullException(nameof(id));
			_ = source ?? throw new ArgumentNullException(nameof(source));

			_userScripts[id] = source;
			Handler?.Invoke(nameof(AddUserScript), new KeyValuePair<string, string>(id, source));
		}

		/// <summary>
		/// MAUI NT: removes a script added with <see cref="AddUserScript"/>. The page shown now keeps what the script did.
		/// </summary>
		/// <param name="id">The script's name; an unknown one is ignored.</param>
		public void RemoveUserScript(string id)
		{
			_ = id ?? throw new ArgumentNullException(nameof(id));

			if (_userScripts.Remove(id))
				Handler?.Invoke(nameof(RemoveUserScript), id);
		}

		/// <summary>
		/// MAUI NT: shows the page at an absolute address, such as a local server's, instead of <see cref="DefaultFile"/>.
		/// Called before the view has a handler, it is the first page shown. Only the application's own pages can send
		/// messages to .NET and invoke its methods.
		/// </summary>
		/// <param name="url">The absolute address.</param>
		/// <exception cref="ArgumentException"><paramref name="url"/> is not an absolute address.</exception>
		public void Navigate(string url)
		{
			_ = url ?? throw new ArgumentNullException(nameof(url));
			if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
				throw new ArgumentException("The address must be absolute.", nameof(url));

			// Escaped: the system's web view on macOS takes no address with a space in it.
			url = uri.AbsoluteUri;

			if (Handler is { } handler)
				handler.Invoke(nameof(Navigate), url);
			else
				_pendingNavigation = url;
		}

		/// <summary>MAUI NT: sets the zoom of the page (1 is 100%).</summary>
		/// <param name="zoom">The zoom factor, more than 0.</param>
		public void SetZoom(double zoom)
		{
			if (!(zoom > 0) || double.IsInfinity(zoom))
				throw new ArgumentOutOfRangeException(nameof(zoom));

			Zoom = zoom;
			Handler?.Invoke(nameof(SetZoom), zoom);
		}

		/// <summary>
		/// MAUI NT: sets the color the web view shows behind the page, where the page draws no background;
		/// <see cref="Colors.Transparent"/> shows what is under the view. <see cref="VisualElement.BackgroundColor"/> is
		/// the color under the web view.
		/// </summary>
		/// <remarks>
		/// Windows draws a partly transparent color opaque; on macOS the web view only tells transparent from opaque.
		/// </remarks>
		/// <param name="color">The color.</param>
		public void SetBackgroundColor(Color color)
		{
			PageBackgroundColor = color ?? throw new ArgumentNullException(nameof(color));
			Handler?.Invoke(nameof(SetBackgroundColor), color);
		}

		/// <summary>
		/// MAUI NT: a page asks for the microphone, the camera, the clipboard or another permission. Raised on the UI thread;
		/// without a handler, or with <see cref="WebViewPermissionState.Default"/>, the web engine decides as it does in .NET MAUI.
		/// </summary>
		public event EventHandler<WebViewPermissionRequestedEventArgs>? PermissionRequested;

		internal void SendPermissionRequested(WebViewPermissionRequestedEventArgs args) => PermissionRequested?.Invoke(this, args);

		// The empty summary lets ECMA inherit it after mdoc replaces the legacy unqualified inheritdoc.
		/// <inheritdoc cref="InvokeJavaScriptAsync{TReturnType}(string, JsonTypeInfo{TReturnType}, object[], JsonTypeInfo[])"/>
		/// <summary />
		/// <param name="methodName">The name of the JavaScript method to invoke.</param>
		/// <param name="paramValues">Optional array of objects to be passed to the JavaScript method by JSON-encoding each one.</param>
		/// <param name="paramJsonTypeInfos">Optional array of metadata about serializing the types of the parameters specified by <paramref name="paramValues"/>.</param>
		/// <returns>A <see cref="Task"/> object with the current status of the asynchronous operation.</returns>
		public async Task InvokeJavaScriptAsync(
			string methodName,
			object?[]? paramValues = null,
			JsonTypeInfo?[]? paramJsonTypeInfos = null)
		{
			if (string.IsNullOrEmpty(methodName))
			{
				throw new ArgumentException($"The method name cannot be null or empty.", nameof(methodName));
			}
			if (paramValues != null && paramJsonTypeInfos == null)
			{
				throw new ArgumentException($"The parameter values were provided, but the parameter JSON type infos were not.", nameof(paramJsonTypeInfos));
			}
			if (paramValues == null && paramJsonTypeInfos != null)
			{
				throw new ArgumentException($"The parameter JSON type infos were provided, but the parameter values were not.", nameof(paramValues));
			}
			if (paramValues != null && paramValues.Length != paramJsonTypeInfos!.Length)
			{
				throw new ArgumentException($"The number of parameter values does not match the number of parameter JSON type infos.", nameof(paramValues));
			}

			await Handler?.InvokeAsync(
				nameof(IHybridWebView.InvokeJavaScriptAsync),
				new HybridWebViewInvokeJavaScriptRequest(methodName, null, paramValues, paramJsonTypeInfos))!;
		}

		/// <summary>
		/// Invokes a JavaScript method named <paramref name="methodName"/> and optionally passes in the parameter values specified
		/// by <paramref name="paramValues"/> by JSON-encoding each one.
		/// </summary>
		/// <param name="methodName">The name of the JavaScript method to invoke.</param>
		/// <param name="returnTypeJsonTypeInfo">Metadata about deserializing the return value from the JavaScript method call to type <typeparamref name="TReturnType"/>.</param>
		/// <param name="paramValues">Optional array of objects to be passed to the JavaScript method by JSON-encoding each one.</param>
		/// <param name="paramJsonTypeInfos">Optional array of metadata about serializing the types of the parameters specified by <paramref name="paramValues"/>.</param>
		/// <returns>A <see cref="Task"/> object with the current status of the asynchronous operation.</returns>
		public async Task<TReturnType?> InvokeJavaScriptAsync<TReturnType>(
			string methodName,
			JsonTypeInfo<TReturnType> returnTypeJsonTypeInfo,
			object?[]? paramValues = null,
			JsonTypeInfo?[]? paramJsonTypeInfos = null)
		{
			if (string.IsNullOrEmpty(methodName))
			{
				throw new ArgumentException($"The method name cannot be null or empty.", nameof(methodName));
			}
			if (paramValues != null && paramJsonTypeInfos == null)
			{
				throw new ArgumentException($"The parameter values were provided, but the parameter JSON type infos were not.", nameof(paramJsonTypeInfos));
			}
			if (paramValues == null && paramJsonTypeInfos != null)
			{
				throw new ArgumentException($"The parameter JSON type infos were provided, but the parameter values were not.", nameof(paramValues));
			}
			if (paramValues != null && paramValues.Length != paramJsonTypeInfos!.Length)
			{
				throw new ArgumentException($"The number of parameter values does not match the number of parameter JSON type infos.", nameof(paramValues));
			}

			var invokeResult = await Handler?.InvokeAsync(
				nameof(IHybridWebView.InvokeJavaScriptAsync),
				new HybridWebViewInvokeJavaScriptRequest(methodName, returnTypeJsonTypeInfo, paramValues, paramJsonTypeInfos))!;

			if (invokeResult is null)
			{
				return default;
			}
			return (TReturnType)invokeResult;
		}

		/// <inheritdoc/>
		public async Task<string?> EvaluateJavaScriptAsync(string script)
		{
			if (script == null)
			{
				return null;
			}

			var result = await Handler!.InvokeAsync(nameof(IHybridWebView.EvaluateJavaScriptAsync),
				new EvaluateJavaScriptAsyncRequest(script));

			return result;
		}
	}
}
