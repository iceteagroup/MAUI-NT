using MauiNt.Markup;

namespace Company.Namespace;

/// <summary>A reusable view written in fluent markup.</summary>
public sealed class NewView1 : ContentView, IMarkupView
{
	public NewView1()
	{
		Build();
	}

	public void Build()
	{
		this.Content(
			new VerticalStackLayout()
				.Children(
					new Label().Text("NewView1")));
	}
}
