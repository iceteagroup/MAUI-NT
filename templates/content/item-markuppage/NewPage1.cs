using MauiNt.Markup;

namespace Company.Namespace;

/// <summary>
/// A page written in fluent markup. Build() runs again after a code change under hot reload (dotnet watch).
/// </summary>
public sealed class NewPage1 : ContentPage, IMarkupView
{
	public NewPage1()
	{
		this.Title("NewPage1");
		Build();
	}

	public void Build()
	{
		this.Content(
			new VerticalStackLayout()
				.Padding(24)
				.Spacing(12)
				.Children(
					new Label().Text("NewPage1").Font(size: 22, bold: true),
					new Entry().Placeholder("Name"),
					new Button().Text("OK").Start().OnClicked(_ => { })));
	}
}
