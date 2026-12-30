// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.
#nullable enable
using System;
using System.Threading;

namespace Microsoft.Maui.Controls
{
	/// <summary>MAUI NT: what a page asks for (<see cref="WebView.PermissionRequested"/>). Not part of .NET MAUI.</summary>
	public enum WebViewPermissionKind
	{
		/// <summary>Another permission, such as the capture of the screen.</summary>
		Unknown = 0,

		/// <summary>Recording sound (<c>getUserMedia</c>).</summary>
		Microphone = 1,

		/// <summary>The camera (<c>getUserMedia</c>).</summary>
		Camera = 2,

		/// <summary>The device's location.</summary>
		Geolocation = 3,

		/// <summary>Showing notifications.</summary>
		Notifications = 4,

		/// <summary>Motion and other sensors.</summary>
		OtherSensors = 5,

		/// <summary>Reading the clipboard (<c>navigator.clipboard.read</c>).</summary>
		ClipboardRead = 6,
	}

	/// <summary>MAUI NT: the answer to a page's request (<see cref="WebView.PermissionRequested"/>). Not part of .NET MAUI.</summary>
	public enum WebViewPermissionState
	{
		/// <summary>What the web engine does without a handler: it asks the user (Windows, macOS) or denies (Linux, Android).</summary>
		Default = 0,

		/// <summary>The page gets what it asks for.</summary>
		Allow = 1,

		/// <summary>The page's call fails.</summary>
		Deny = 2,
	}

	/// <summary>
	/// MAUI NT: a page of a <see cref="WebView"/> or <see cref="HybridWebView"/> asks for the microphone, the camera, the
	/// clipboard or another permission. Not part of .NET MAUI.
	/// </summary>
	public class WebViewPermissionRequestedEventArgs : EventArgs
	{
		int _deferrals;
		Action? _resume;

		internal WebViewPermissionRequestedEventArgs(string uri, WebViewPermissionKind permissionKind, bool isUserInitiated)
		{
			Uri = uri;
			PermissionKind = permissionKind;
			IsUserInitiated = isUserInitiated;
		}

		/// <summary>The origin of the page that asks (<c>https://example.com/</c>).</summary>
		public string Uri { get; }

		/// <summary>What the page asks for. A request for both the microphone and the camera raises the event for each.</summary>
		public WebViewPermissionKind PermissionKind { get; }

		/// <summary>Whether the user's click or key led to the request; false where the web engine doesn't tell.</summary>
		public bool IsUserInitiated { get; }

		/// <summary>The answer, read when the handlers have run and every deferral is complete.</summary>
		public WebViewPermissionState State { get; set; }

		/// <summary>Lets the page wait for an answer that comes later, such as a dialog's: set <see cref="State"/>, then complete the deferral.</summary>
		public WebViewPermissionDeferral GetDeferral()
		{
			Interlocked.Increment(ref _deferrals);
			return new WebViewPermissionDeferral(Release);
		}

		// After the handlers ran: runs resume now, or when the last deferral completes.
		internal void WhenComplete(Action resume)
		{
			_resume = resume;
			Release();
		}

		void Release()
		{
			if (Interlocked.Decrement(ref _deferrals) < 0)
				Interlocked.Exchange(ref _resume, null)?.Invoke();
		}
	}

	/// <summary>MAUI NT: an answer that comes later (<see cref="WebViewPermissionRequestedEventArgs.GetDeferral"/>). Not part of .NET MAUI.</summary>
	public sealed class WebViewPermissionDeferral
	{
		Action? _complete;

		internal WebViewPermissionDeferral(Action complete) => _complete = complete;

		/// <summary>The answer is set. Only the first call counts.</summary>
		public void Complete() => Interlocked.Exchange(ref _complete, null)?.Invoke();
	}
}
