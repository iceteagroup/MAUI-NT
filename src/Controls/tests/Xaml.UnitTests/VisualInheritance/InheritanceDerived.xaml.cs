using System;
using System.Linq;
using System.Reflection;
using Microsoft.Maui.Controls.Core.UnitTests;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.UnitTests;
using Xunit;

namespace Microsoft.Maui.Controls.Xaml.UnitTests;

public partial class InheritanceDerived : InheritanceBase
{
	public InheritanceDerived() => InitializeComponent();

	void OnSave(object sender, EventArgs e) => Log.Add("derived save");

	void OnClicked(object sender, EventArgs e) => Log.Add("derived clicked");

	[Collection("Xaml Inflation")]
	public class InheritanceDerivedTests : IDisposable
	{
		public InheritanceDerivedTests() => DispatcherProvider.SetCurrent(new DispatcherProviderStub());

		public void Dispose()
		{
			BaseInflator = default;
			DispatcherProvider.SetCurrent(null);
		}

		static InheritanceDerived Create(XamlInflator from, XamlInflator inflator)
		{
			BaseInflator = from;
			return new InheritanceDerived(inflator);
		}

		[Theory]
		[XamlInflatorPairData]
		internal void ChangesInheritedElementsInPlace(XamlInflator from, XamlInflator inflator)
		{
			var page = Create(from, inflator);
			Assert.Equal("Derived", page.Title);
			Assert.Same(page.root, page.Content);
			Assert.Equal(new IView[] { page.buttons, page.content }, page.root.Children);
			Assert.Equal("Save", page.ok.Text);
			Assert.Equal("Cancel", page.cancel.Text);
			Assert.Same(page.ok, page.FindByName<Button>("ok"));
			Assert.Same(page.help, page.FindByName<Button>("help"));
			Assert.Equal(1, Grid.GetRow(page.content));
			Assert.Equal(new IView[] { page.name, page.echo }, page.content.Children.Take(2));
		}

		[Theory]
		[XamlInflatorPairData]
		internal void ChildIndexSetsThePosition(XamlInflator from, XamlInflator inflator)
		{
			var page = Create(from, inflator);
			Assert.Equal(new IView[] { page.cancel, page.help, page.ok, page.bound, page.more }, page.buttons.Children);
		}

		[Theory]
		[XamlInflatorPairData]
		internal void HandlersAreAddedPerClass(XamlInflator from, XamlInflator inflator)
		{
			var page = Create(from, inflator);
			page.ok.SendClicked();
			page.cancel.SendClicked();
			Assert.Equal(["base ok", "derived save", "base clicked", "derived clicked"], page.Log);
		}

		[Theory]
		[XamlInflatorPairData]
		internal void ResourcesAreAdded(XamlInflator from, XamlInflator inflator)
		{
			var page = Create(from, inflator);
			Assert.Equal(Colors.Blue, page.Resources["accent"]);
			Assert.Equal("from the base", page.Resources["caption"]);
			Assert.Equal("from the derived", page.Resources["own"]);
			Assert.Equal(Colors.Blue, page.name.TextColor);
			Assert.Equal("from the base", page.more.Text);
		}

		[Theory]
		[XamlInflatorPairData]
		internal void ValuesAndBindingsReplaceEachOther(XamlInflator from, XamlInflator inflator)
		{
			var page = Create(from, inflator);
			page.BindingContext = new { Caption = "bound", Color = Colors.Yellow };
			Assert.Equal("fixed", page.bound.Text);
			Assert.Equal(Colors.Yellow, page.bound.TextColor);
			Assert.Equal("Save", page.echo.Text);
		}

		[Fact]
		internal void InheritedElementsHaveNoFieldInTheDerivedClass()
		{
			var fields = typeof(InheritanceDerived).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Select(f => f.Name);
			Assert.Equal(["echo", "help", "more", "name"], fields.Where(n => !n.StartsWith("__", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal));
		}
	}
}
