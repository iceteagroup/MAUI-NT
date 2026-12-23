using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Controls.Platform;
using NSubstitute;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// dotnet/maui#12970: dialogs that the first page of a window asks for before it is on screen
	public class EarlyAlertTests : BaseTestFixture
	{
		class EarlyPage : ContentPage
		{
			public EarlyPage() => Title = "Early";

			public Task<bool> Alert { get; private set; }

			protected override void OnAppearing()
			{
				base.OnAppearing();
				Alert ??= DisplayAlertAsync("Title", "Message", "Yes", "No");
			}
		}

		static (Window Window, List<Page> Shown) CreateWindow()
		{
			var shown = new List<Page>();
			var services = Substitute.For<IServiceProvider, IKeyedServiceProvider>();
			Func<Page, AlertArguments, Task<bool>> alert = (page, _) =>
			{
				shown.Add(page);
				return Task.FromResult(true);
			};
			((IKeyedServiceProvider)services)
				.GetKeyedService(typeof(Func<Page, AlertArguments, Task<bool>>), AlertManager.DisplayAlertServiceKey)
				.Returns(alert);
			var context = Substitute.For<IMauiContext>();
			context.Services.Returns(services);
			var handler = Substitute.For<IElementHandler>();
			handler.MauiContext.Returns(context);
			return (new Window { Handler = handler, Parent = Substitute.For<Element, IApplication>() }, shown);
		}

		static Page Host(string host, Page page) => host switch
		{
			"window" => page,
			"tab" => new TabbedPage { Children = { page, new ContentPage() } },
			"detail" => new FlyoutPage { Flyout = new ContentPage { Title = "Flyout" }, Detail = page },
			"navigation in a tab" => new TabbedPage { Children = { new NavigationPage(page) } },
			"navigation in the detail" => new FlyoutPage { Flyout = new ContentPage { Title = "Flyout" }, Detail = new NavigationPage(page) },
			_ => throw new ArgumentOutOfRangeException(nameof(host)),
		};

		[Theory]
		[InlineData("window")]
		[InlineData("tab")]
		[InlineData("detail")]
		[InlineData("navigation in a tab")]
		[InlineData("navigation in the detail")]
		public async Task AnAlertFromOnAppearingShowsOnceTheWindowHasItsPage(string host)
		{
			var (window, shown) = CreateWindow();
			var page = new EarlyPage();
			var root = Host(host, page);

			window.Page = root;
			Assert.NotNull(page.Alert);
			Assert.Empty(shown);

			root.Handler = Substitute.For<IViewHandler>();

			Assert.Equal(new Page[] { page }, shown);
			Assert.True(await page.Alert);
		}

		[Fact]
		public async Task AnAlertFromTheConstructorShowsOnceTheWindowHasItsPage()
		{
			var (window, shown) = CreateWindow();
			var page = new ContentPage();
			var alert = page.DisplayAlertAsync("Title", "Message", "Yes", "No");

			window.Page = page;
			page.Handler = Substitute.For<IViewHandler>();

			Assert.Equal(new Page[] { page }, shown);
			Assert.True(await alert);
		}

		[Fact]
		public void ATabThatIsNotShownKeepsItsAlert()
		{
			var (window, shown) = CreateWindow();
			var hidden = new ContentPage();
			var root = new TabbedPage { Children = { new ContentPage(), hidden } };
			_ = hidden.DisplayAlertAsync("Title", "Message", "Yes", "No");

			window.Page = root;
			root.Handler = Substitute.For<IViewHandler>();
			Assert.Empty(shown);

			root.CurrentPage = hidden;
			Assert.Equal(new Page[] { hidden }, shown);
		}
	}
}
