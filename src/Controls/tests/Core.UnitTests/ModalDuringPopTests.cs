using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Maui.Controls.Platform;
using NSubstitute;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// dotnet/maui#41256: a modal page pushed or popped while another one is being popped
	public class ModalDuringPopTests : BaseTestFixture
	{
		static (Window Window, ContentPage Root) CreateWindow()
		{
			var context = Substitute.For<IMauiContext>();
			context.Services.Returns(Substitute.For<IServiceProvider>());
			var handler = Substitute.For<IElementHandler>();
			handler.MauiContext.Returns(context);
			var root = new ContentPage { Handler = Substitute.For<IViewHandler>() };
			return (new Window { Handler = handler, Parent = Substitute.For<Element, IApplication>(), Page = root }, root);
		}

		static IEnumerable<Page> PlatformStack(Window window) =>
			((IEnumerable<Page>)typeof(ModalNavigationManager)
				.GetField("_platformModalPages", BindingFlags.Instance | BindingFlags.NonPublic)
				.GetValue(window.ModalNavigationManager)).ToList();

		[Fact]
		public async Task AModalPushedFromDisappearingReplacesThePoppedOne()
		{
			var (window, root) = CreateWindow();
			var first = new ContentPage();
			var second = new ContentPage();
			var events = new List<string>();
			window.ModalPopped += (_, e) => events.Add(e.Modal == first ? "popped first" : "popped second");
			window.ModalPushed += (_, e) => events.Add(e.Modal == first ? "pushed first" : "pushed second");
			await root.Navigation.PushModalAsync(first);
			Task push = null;
			first.Disappearing += (_, _) => push ??= root.Navigation.PushModalAsync(second);

			Assert.Same(first, await root.Navigation.PopModalAsync());
			await push;

			Assert.Equal(new[] { second }, root.Navigation.ModalStack);
			Assert.Equal(new[] { second }, PlatformStack(window));
			Assert.Equal(new[] { "pushed first", "popped first", "pushed second" }, events);
		}

		[Fact]
		public async Task AModalPoppedFromDisappearingIsPoppedNext()
		{
			var (window, root) = CreateWindow();
			var first = new ContentPage();
			var second = new ContentPage();
			await root.Navigation.PushModalAsync(first);
			await root.Navigation.PushModalAsync(second);
			Task<Page> pop = null;
			second.Disappearing += (_, _) => pop ??= root.Navigation.PopModalAsync();

			Assert.Same(second, await root.Navigation.PopModalAsync());
			Assert.Same(first, await pop);

			Assert.Empty(root.Navigation.ModalStack);
			Assert.Empty(PlatformStack(window));
		}

		[Fact]
		public async Task APopThatFindsNoPageLeftFailsAsBefore()
		{
			var (window, root) = CreateWindow();
			var modal = new ContentPage();
			await root.Navigation.PushModalAsync(modal);
			await root.Navigation.PopModalAsync();

			await Assert.ThrowsAsync<InvalidOperationException>(() => root.Navigation.PopModalAsync());

			// The failed pop doesn't hold up the next page
			await root.Navigation.PushModalAsync(modal);
			Assert.Equal(new[] { modal }, PlatformStack(window));
		}

		[Fact]
		public async Task AnExceptionFromDisappearingDoesNotHoldUpTheNextPage()
		{
			var (window, root) = CreateWindow();
			var modal = new ContentPage();
			await root.Navigation.PushModalAsync(modal);
			modal.Disappearing += (_, _) => throw new NotSupportedException();
			await Assert.ThrowsAsync<NotSupportedException>(() => root.Navigation.PopModalAsync());

			var push = root.Navigation.PushModalAsync(new ContentPage());

			Assert.Same(push, await Task.WhenAny(push, Task.Delay(5000)));
		}
	}
}
