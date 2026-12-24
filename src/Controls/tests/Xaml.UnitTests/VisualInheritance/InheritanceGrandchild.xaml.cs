using System;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.UnitTests;
using Xunit;

namespace Microsoft.Maui.Controls.Xaml.UnitTests;

/// <summary>A class without XAML between two that have it.</summary>
public class InheritanceDerivedInCode : InheritanceDerived
{
	public InheritanceDerivedInCode() => ok.Text = "changed in code";
}

public partial class InheritanceGrandchild : InheritanceDerivedInCode
{
	public InheritanceGrandchild() => InitializeComponent();

	[Collection("Xaml Inflation")]
	public class InheritanceGrandchildTests : IDisposable
	{
		public InheritanceGrandchildTests() => DispatcherProvider.SetCurrent(new DispatcherProviderStub());

		public void Dispose()
		{
			BaseInflator = default;
			DispatcherProvider.SetCurrent(null);
		}

		[Theory]
		[XamlInflatorPairData]
		internal void SeveralLevels(XamlInflator from, XamlInflator inflator)
		{
			BaseInflator = from;
			var page = new InheritanceGrandchild(inflator);
			Assert.Equal("Derived", page.Title);
			Assert.Equal("Help me", page.help.Text);
			Assert.Equal("Store", page.ok.Text);
			Assert.Equal("from the grandchild", page.Resources["own"]);
			Assert.Equal("from the base", page.Resources["caption"]);
		}

		[Theory]
		[XamlInflatorPairData]
		internal void InheritedElementsMoveToNewElements(XamlInflator from, XamlInflator inflator)
		{
			BaseInflator = from;
			var page = new InheritanceGrandchild(inflator);
			Assert.Same(page.scroll, page.Content);
			Assert.Same(page.root, page.scroll.Content);
			Assert.Equal(new Thickness(4), page.root.Margin);
			Assert.Equal(new IView[] { page.buttons, page.content, page.border }, page.root.Children);
			Assert.Same(page.cancel, page.border.Content);
			Assert.Equal("Close", page.cancel.Text);
			Assert.DoesNotContain(page.cancel, page.buttons.Children);
			Assert.Same(page.border, page.cancel.Parent);
		}
	}
}
