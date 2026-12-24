using System;
using System.Collections.Generic;

namespace Microsoft.Maui.Controls.Xaml.UnitTests;

public partial class InheritanceBase : ContentPage
{
	/// <summary>The inflator that the parameterless constructor uses: the one a derived class calls.</summary>
	[ThreadStatic]
	internal static XamlInflator BaseInflator;

	public InheritanceBase()
	{
		switch (BaseInflator)
		{
			case XamlInflator.SourceGen:
				InitializeComponentSourceGen();
				break;
			case XamlInflator.XamlC:
				InitializeComponentXamlC();
				break;
			default:
				InitializeComponentRuntime();
				break;
		}
	}

	internal List<string> Log { get; } = [];

	void OnOk(object sender, EventArgs e) => Log.Add("base ok");

	// The derived class has a private handler with the same name.
	void OnClicked(object sender, EventArgs e) => Log.Add("base clicked");
}
