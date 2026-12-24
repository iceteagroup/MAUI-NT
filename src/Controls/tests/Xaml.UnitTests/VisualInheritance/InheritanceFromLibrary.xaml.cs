using System;
using System.Linq;
using Controls.Xaml.UnitTests.ExternalAssembly;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.UnitTests;
using Xunit;
using static Microsoft.Maui.Controls.Xaml.UnitTests.MockSourceGenerator;

namespace Microsoft.Maui.Controls.Xaml.UnitTests;

public partial class InheritanceFromLibrary : InheritanceLibraryView
{
	public InheritanceFromLibrary() => InitializeComponent();

	[Collection("Xaml Inflation")]
	public class InheritanceFromLibraryTests : IDisposable
	{
		public InheritanceFromLibraryTests() => DispatcherProvider.SetCurrent(new DispatcherProviderStub());

		public void Dispose() => DispatcherProvider.SetCurrent(null);

		[Theory]
		[XamlInflatorData]
		internal void BaseClassInALibrary(XamlInflator inflator)
		{
			var view = new InheritanceFromLibrary(inflator);
			Assert.Equal("application", view.header.Text);
			Assert.Equal(new IView[] { view.header, view.entry }, view.stack.Children);
		}

		const string Namespaces = """
			xmlns="http://schemas.microsoft.com/dotnet/2021/maui" xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml" xmlns:local="clr-namespace:Test"
			""";

		[Theory]
		[InlineData("""<Label x:Name="hidden" Text="a" />""", "MAUIX2024")]
		[InlineData("""<Button x:Name="header" Text="a" />""", "MAUIX2025")]
		[InlineData("""<Label x:Name="header" x:ChildIndex="-1" />""", "MAUIX2026")]
		[InlineData("""<Label x:Name="header" x:ChildIndex="0" />""", null)]
		[InlineData("""<View x:Name="header" Opacity="0.5" />""", null)]
		internal void ErrorsOfTheSourceGenerator(string content, string error)
		{
			var result = CreateMauiCompilation()
				.WithAdditionalSource("""
					namespace Test;
					public partial class BaseView : Microsoft.Maui.Controls.ContentView { }
					public partial class DerivedView : BaseView { public DerivedView() => InitializeComponent(); }
					""")
				.RunMauiSourceGenerator(
					new AdditionalXamlFile("Derived.xaml", $"<local:BaseView {Namespaces} x:Class=\"Test.DerivedView\">{content}</local:BaseView>"),
					new AdditionalXamlFile("Base.xaml", $"<ContentView {Namespaces} x:Class=\"Test.BaseView\"><VerticalStackLayout><Label x:Name=\"header\" x:FieldModifier=\"protected\" /><Label x:Name=\"hidden\" /></VerticalStackLayout></ContentView>"));

			Assert.Equal(error is null ? [] : [error], result.Diagnostics.Select(d => d.Id));
		}
	}
}
