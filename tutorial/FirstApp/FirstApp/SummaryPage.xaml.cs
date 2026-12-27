namespace FirstApp;

/// <summary>The summary screen.</summary>
public partial class SummaryPage : ContentPage
{
	public SummaryPage(string summary)
	{
		InitializeComponent();
		SummaryLabel.Text = summary;
	}

	async void OnBack(object? sender, EventArgs e) => await Navigation.PopAsync();
}
