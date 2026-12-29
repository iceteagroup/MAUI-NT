using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Graphics;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// AppThemeBinding on an icon or a brush that belongs to another element (dotnet/maui#42429)
	public class OwnedValueThemeTests : BaseTestFixture
	{
		readonly Application _app;

		public OwnedValueThemeTests()
		{
			AppInfo.SetCurrent(new MockAppInfo { RequestedTheme = AppTheme.Light });
			Application.Current = _app = new Application();
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
				Application.Current = null;
			base.Dispose(disposing);
		}

		static FontImageSource ThemedIcon()
		{
			var icon = new FontImageSource { Glyph = "A" };
			icon.SetAppThemeColor(FontImageSource.ColorProperty, Colors.Black, Colors.White);
			return icon;
		}

		void AssertFollows(BindableObject owner, BindableProperty property, FontImageSource icon)
		{
			var raised = 0;
			owner.PropertyChanged += (_, e) => raised += e.PropertyName == property.PropertyName ? 1 : 0;
			Assert.Equal(Colors.Black, icon.Color);

			_app.UserAppTheme = AppTheme.Dark;
			Assert.Equal(Colors.White, icon.Color);
			Assert.True(raised > 0, $"{property.PropertyName} wasn't raised");

			_app.UserAppTheme = AppTheme.Light;
			Assert.Equal(Colors.Black, icon.Color);
		}

		[Theory]
		[InlineData("Content")]
		[InlineData("Section")]
		[InlineData("Item")]
		public void ShellIconFollows(string owner)
		{
			var content = new ShellContent { Title = "Home", Content = new ContentPage() };
			var section = new Tab { Items = { content } };
			var item = new TabBar { Items = { section } };
			_app.LoadPage(new Shell { Items = { item } });
			BaseShellItem target = owner switch { "Content" => content, "Section" => section, _ => item };
			var icon = ThemedIcon();
			target.Icon = icon;

			AssertFollows(target, BaseShellItem.IconProperty, icon);
		}

		[Fact]
		public void IconOfAnImplicitTabFollows()
		{
			var icon = ThemedIcon();
			var content = new ShellContent { Title = "Home", Icon = icon, Content = new ContentPage() };
			var shell = new Shell { Items = { new TabBar { Items = { content } } } };
			_app.LoadPage(shell);

			AssertFollows(content.Parent, BaseShellItem.IconProperty, icon);
		}

		[Fact]
		public void PageIconFollows()
		{
			var icon = ThemedIcon();
			var page = new ContentPage { IconImageSource = icon };
			_app.LoadPage(new TabbedPage { Children = { page } });

			AssertFollows(page, Page.IconImageSourceProperty, icon);
		}

		[Fact]
		public void PageBackgroundImageFollows()
		{
			var icon = ThemedIcon();
			var page = new ContentPage { BackgroundImageSource = icon };
			_app.LoadPage(page);

			AssertFollows(page, Page.BackgroundImageSourceProperty, icon);
		}

		[Fact]
		public void SliderThumbImageFollows()
		{
			var icon = ThemedIcon();
			var slider = new Slider { ThumbImageSource = icon };
			_app.LoadPage(new ContentPage { Content = slider });

			AssertFollows(slider, Slider.ThumbImageSourceProperty, icon);
		}

		[Fact]
		public void ShadowBrushFollows()
		{
			var brush = new SolidColorBrush();
			brush.SetAppThemeColor(SolidColorBrush.ColorProperty, Colors.Black, Colors.White);
			var label = new Label { Shadow = new Shadow { Brush = brush } };
			_app.LoadPage(new ContentPage { Content = label });
			var raised = 0;
			label.PropertyChanged += (_, e) => raised += e.PropertyName == nameof(VisualElement.Shadow) ? 1 : 0;

			_app.UserAppTheme = AppTheme.Dark;

			Assert.Equal(Colors.White, brush.Color);
			Assert.True(raised > 0);
		}

		[Fact]
		public void OneIconInSeveralTabsFollows()
		{
			var icon = ThemedIcon();
			var first = new ShellContent { Icon = icon, Content = new ContentPage() };
			var second = new ShellContent { Icon = icon, Content = new ContentPage() };
			_app.LoadPage(new Shell { Items = { new TabBar { Items = { first, second } } } });

			first.Icon = null;

			AssertFollows(second, BaseShellItem.IconProperty, icon);
		}

		[Fact]
		public async Task ASharedIconDoesNotKeepItsPagesAlive()
		{
			var icon = ThemedIcon();
			var brush = new SolidColorBrush(Colors.Red);

			[MethodImpl(MethodImplOptions.NoInlining)]
			WeakReference[] Create()
			{
				var page = new ContentPage { IconImageSource = icon, BackgroundImageSource = icon };
				var slider = new Slider { ThumbImageSource = icon };
				var content = new ShellContent { Icon = icon };
				var shadow = new Shadow { Brush = brush };
				return [new(page), new(slider), new(content), new(shadow)];
			}

			foreach (var reference in Create())
				Assert.False(await reference.WaitForCollect(), "An owner is still alive");
			GC.KeepAlive(icon);
			GC.KeepAlive(brush);
		}
	}
}
