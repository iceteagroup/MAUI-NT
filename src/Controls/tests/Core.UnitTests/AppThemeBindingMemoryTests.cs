using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Graphics;
using Xunit;

namespace Microsoft.Maui.Controls.Core.UnitTests
{
	// An AppThemeBinding that outlives its target (dotnet/maui#42528)
	public class AppThemeBindingMemoryTests : BaseTestFixture
	{
		readonly Application _app;

		public AppThemeBindingMemoryTests()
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

		static AppThemeBinding Themed() => new() { Light = Colors.Black, Dark = Colors.White };

		[MethodImpl(MethodImplOptions.NoInlining)]
		static WeakReference BindALabel(AppThemeBinding binding)
		{
			var label = new Label();
			label.SetBinding(Label.TextColorProperty, binding);
			Assert.Equal(Colors.Black, label.TextColor);
			return new WeakReference(label);
		}

		[Fact, Category(TestCategory.Memory)]
		public async Task TheBindingDoesNotKeepItsTarget()
		{
			var binding = Themed();
			var label = BindALabel(binding);

			Assert.False(await label.WaitForCollect(), "The binding keeps the label");

			_app.UserAppTheme = AppTheme.Dark;
			GC.KeepAlive(binding);
		}

		[Fact]
		public async Task TheTargetFollowsTheThemeAfterACollection()
		{
			var label = new Label();
			label.SetBinding(Label.TextColorProperty, Themed());
			_app.LoadPage(new ContentPage { Content = label });

			await TestHelpers.Collect();
			_app.UserAppTheme = AppTheme.Dark;
			Assert.Equal(Colors.White, label.TextColor);

			label.RemoveBinding(Label.TextColorProperty);
			_app.UserAppTheme = AppTheme.Light;
			Assert.NotEqual(Colors.Black, label.TextColor);
		}
	}
}
