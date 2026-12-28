using System.Linq;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// dotnet/maui#42450
	public class ShellItemWithoutTabsTests : ShellTestBase
	{
		static Tab CreateTab(string title, bool visible = true) => new Tab
		{
			Title = title,
			IsVisible = visible,
			Items = { new ShellContent { Title = title, Content = new ContentPage { Title = title } } },
		};

		static TestShell CreateShell()
		{
			var shell = new TestShell();
			shell.Items.Add(new TabBar { Items = { CreateTab("first") } });
			return shell;
		}

		[Fact]
		public void ItsTabIsShownOnceItIsVisible()
		{
			var shell = CreateShell();
			var tab = CreateTab("admin", visible: false);
			var tabBar = new TabBar { Items = { tab } };
			shell.Items.Add(tabBar);

			shell.CurrentItem = tabBar;
			Assert.Same(tabBar, shell.CurrentItem);

			tab.IsVisible = true;
			Assert.Same(tab, shell.CurrentItem.CurrentItem);
			Assert.Equal("admin", shell.CurrentPage?.Title);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void ItsTabIsShownOnceItIsAdded(bool inShell)
		{
			var shell = CreateShell();
			var tabBar = new TabBar();
			if (inShell)
				shell.Items.Add(tabBar);

			shell.CurrentItem = tabBar;
			tabBar.Items.Add(CreateTab("added"));

			Assert.Same(tabBar, shell.CurrentItem);
			Assert.Equal("added", shell.CurrentPage?.Title);
		}

		[Fact]
		public void TheShellCanGoOnToAnotherItem()
		{
			var shell = CreateShell();
			var tabBar = new TabBar();
			shell.Items.Add(tabBar);

			shell.CurrentItem = tabBar;
			shell.CurrentItem = shell.Items.First();

			Assert.Equal("first", shell.CurrentPage?.Title);
		}
	}
}
