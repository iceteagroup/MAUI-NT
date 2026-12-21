using System;
using System.Collections.Generic;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	public class HybridWebViewTests : BaseTestFixture
	{
		[Fact]
		public void ExplicitInterfaceInvokeTargetPropertiesReturnNullBeforeTargetIsSet()
		{
			var hybridWebView = (IHybridWebView)new HybridWebView();

			Assert.Null(hybridWebView.InvokeJavaScriptTarget);
			Assert.Null(hybridWebView.InvokeJavaScriptType);
		}

		[Fact]
		public void InvokerGetterThrowsBeforeTargetIsSet()
		{
			var hybridWebView = new HybridWebView();

			Assert.Throws<InvalidOperationException>(() => hybridWebView.Invoker);
		}

		// MAUI NT: the web view operations (AddUserScript, RemoveUserScript, Navigate, SetZoom, SetBackgroundColor).

		[Fact]
		public void WebViewOperationsAreSentToTheHandler()
		{
			var commands = new List<(string, object)>();
			var hybridWebView = new HybridWebView();
			hybridWebView.Handler = new RecordingHandler(commands);
			commands.Clear(); // MAUI's own, from connecting

			hybridWebView.AddUserScript("a", "1");
			hybridWebView.RemoveUserScript("a");
			hybridWebView.RemoveUserScript("unknown");
			hybridWebView.Navigate("http://127.0.0.1:5173/");
			hybridWebView.SetZoom(1.5);
			hybridWebView.SetBackgroundColor(Colors.Red);

			Assert.Equal(new (string, object)[]
			{
				("AddUserScript", new KeyValuePair<string, string>("a", "1")),
				("RemoveUserScript", "a"),
				("Navigate", "http://127.0.0.1:5173/"),
				("SetZoom", 1.5),
				("SetBackgroundColor", Colors.Red),
			}, commands);
			Assert.Null(hybridWebView.TakePendingNavigation());
		}

		[Fact]
		public void WebViewOperationsBeforeTheHandlerAreKeptForIt()
		{
			var hybridWebView = new HybridWebView();

			hybridWebView.AddUserScript("a", "1");
			hybridWebView.AddUserScript("b", "2");
			hybridWebView.AddUserScript("a", "3");
			hybridWebView.RemoveUserScript("b");
			hybridWebView.Navigate("http://127.0.0.1:5173/a b");
			hybridWebView.SetZoom(1.5);
			hybridWebView.SetBackgroundColor(Colors.Transparent);

			Assert.Equal(new[] { new KeyValuePair<string, string>("a", "3") }, hybridWebView.UserScripts);
			Assert.Equal(1.5, hybridWebView.Zoom);
			Assert.Equal(Colors.Transparent, hybridWebView.PageBackgroundColor);
			Assert.Equal("http://127.0.0.1:5173/a%20b", hybridWebView.TakePendingNavigation());
			Assert.Null(hybridWebView.TakePendingNavigation());
		}

		[Fact]
		public void WebViewOperationsRejectInvalidArguments()
		{
			var hybridWebView = new HybridWebView();

			Assert.Throws<ArgumentNullException>(() => hybridWebView.AddUserScript(null, ""));
			Assert.Throws<ArgumentNullException>(() => hybridWebView.AddUserScript("a", null));
			Assert.Throws<ArgumentNullException>(() => hybridWebView.RemoveUserScript(null));
			Assert.Throws<ArgumentNullException>(() => hybridWebView.Navigate(null));
			Assert.Throws<ArgumentException>(() => hybridWebView.Navigate("page.html"));
			Assert.Throws<ArgumentNullException>(() => hybridWebView.SetBackgroundColor(null));
			foreach (var zoom in new[] { 0, -1, double.NaN, double.PositiveInfinity })
				Assert.Throws<ArgumentOutOfRangeException>(() => hybridWebView.SetZoom(zoom));
		}

		class RecordingHandler : ViewHandler<HybridWebView, object>
		{
			readonly List<(string, object)> _commands;

			public RecordingHandler(List<(string, object)> commands) : base(new PropertyMapper<IView>()) => _commands = commands;

			protected override object CreatePlatformView() => new();

			public override void Invoke(string command, object args) => _commands.Add((command, args));
		}
	}
}
