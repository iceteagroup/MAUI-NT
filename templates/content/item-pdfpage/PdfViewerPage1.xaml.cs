namespace Company.Namespace;

/// <summary>A page with the PDF viewer: <c>await Navigation.PushAsync(new PdfViewerPage1("document.pdf"));</c></summary>
public partial class PdfViewerPage1 : ContentPage
{
	readonly string? _path;

	public PdfViewerPage1(string? path = null)
	{
		InitializeComponent();
		_path = path;
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();
		if (_path is not null)
			await Viewer.OpenAsync(_path);     // asks for the password of encrypted files
	}
}
