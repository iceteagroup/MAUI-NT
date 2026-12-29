using System.Threading.Tasks;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// The page has the last word on Shell.TabBarIsVisible (dotnet/maui#42448)
	public class ShellTabBarVisibilityTests : ShellTestBase
	{
		static (TestShell Shell, ShellContent Content, ContentPage Page) Create(string owner, bool value)
		{
			var page = new ContentPage();
			var content = new ShellContent { Route = "first", Content = page };
			var tab = new Tab { Items = { content } };
			var tabBar = new TabBar { Items = { tab, new Tab { Items = { new ShellContent { Route = "second", Content = new ContentPage() } } } } };
			var shell = new TestShell();
			BindableObject target = owner switch { "Shell" => shell, "TabBar" => tabBar, "Tab" => tab, _ => content };
			Shell.SetTabBarIsVisible(target, value);
			shell.Items.Add(tabBar);
			return (shell, content, page);
		}

		static bool ShowTabs(Shell shell) => ((IShellItemController)shell.CurrentItem).ShowTabs;

		[Theory]
		[InlineData("Shell", true)]
		[InlineData("TabBar", true)]
		[InlineData("Tab", true)]
		[InlineData("ShellContent", true)]
		[InlineData("Shell", false)]
		[InlineData("TabBar", false)]
		[InlineData("Tab", false)]
		[InlineData("ShellContent", false)]
		public async Task PushedPageWins(string owner, bool value)
		{
			var (shell, _, _) = Create(owner, value);
			Assert.Equal(value, ShowTabs(shell));
			var details = new ContentPage();
			Shell.SetTabBarIsVisible(details, !value);

			await shell.Navigation.PushAsync(details);
			Assert.Equal(!value, ShowTabs(shell));
			Assert.Equal(!value, Shell.GetTabBarIsVisible(details));

			await shell.Navigation.PopAsync();
			Assert.Equal(value, ShowTabs(shell));
		}

		[Theory]
		[InlineData("Shell", true)]
		[InlineData("TabBar", true)]
		[InlineData("Tab", true)]
		[InlineData("ShellContent", true)]
		[InlineData("Shell", false)]
		[InlineData("TabBar", false)]
		public void FirstPageWins(string owner, bool value)
		{
			var page = new ContentPage();
			Shell.SetTabBarIsVisible(page, !value);
			var content = new ShellContent { Route = "first", Content = page };
			var tab = new Tab { Items = { content } };
			var tabBar = new TabBar { Items = { tab, new Tab { Items = { new ShellContent { Route = "second", Content = new ContentPage() } } } } };
			var shell = new TestShell();
			BindableObject target = owner switch { "Shell" => shell, "TabBar" => tabBar, "Tab" => tab, _ => content };
			Shell.SetTabBarIsVisible(target, value);
			shell.Items.Add(tabBar);

			Assert.Equal(!value, ShowTabs(shell));
			Assert.Equal(!value, Shell.GetTabBarIsVisible(page));
		}

		[Fact]
		public void AContentThatChangesAtRunTimeReachesItsPage()
		{
			var (shell, content, page) = Create("ShellContent", true);

			Shell.SetTabBarIsVisible(content, false);

			Assert.False(ShowTabs(shell));
			Assert.False(Shell.GetTabBarIsVisible(page));
		}

		[Fact]
		public async Task AContentThatChangesBehindAPushedPageReachesItsPage()
		{
			var (shell, content, page) = Create("ShellContent", true);
			Shell.SetTabBarIsVisible(content, false);
			await shell.Navigation.PushAsync(new ContentPage());

			Shell.SetTabBarIsVisible(content, true);
			await shell.Navigation.PopAsync();

			Assert.True(ShowTabs(shell));
			Assert.True(Shell.GetTabBarIsVisible(page));
		}
	}
}
