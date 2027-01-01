// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Suite;

namespace SuiteGallery;

/// <summary>A form whose fields take their items from lists: one, several, a tree, new ones, and those of a server.</summary>
public partial class LookupPage : ContentPage
{
	readonly Staffing _form = new();

	public LookupPage()
	{
		InitializeComponent();
		BindingContext = _form;
	}

	void OnNewLabel(object? sender, LookupNewItemEventArgs e)
	{
		_form.Labels.Add(e.Text);
		e.Item = e.Text;
	}
}
