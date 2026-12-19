namespace MauiNtGallery.Pages;

public partial class ControlsPage : ContentView
{
	public ControlsPage()
	{
		InitializeComponent();
		BindingContext = this;
	}

	public string[] Countries { get; } = ["Italy", "Germany", "United States", "Japan", "Brazil"];

	Page Host => Window?.Page ?? Application.Current!.Windows[0].Page!;

	async void OnAlert(object? sender, EventArgs e)
	{
		var delete = await Host.DisplayAlertAsync("Delete file", "Delete report.pdf? This cannot be undone.", "Delete", "Cancel");
		DialogResult.Text = delete ? "report.pdf deleted" : "Kept report.pdf";
	}

	async void OnExport(object? sender, EventArgs e)
	{
		var format = await Host.DisplayActionSheetAsync("Export as", "Cancel", null, "PDF", "Excel", "CSV");
		DialogResult.Text = format is null or "Cancel" ? "Export canceled" : $"Exported as {format}";
	}

	async void OnRename(object? sender, EventArgs e)
	{
		var name = await Host.DisplayPromptAsync("Rename", "The new name of the file:", "Rename", "Cancel", initialValue: "report.pdf");
		DialogResult.Text = name is null ? "Rename canceled" : $"Renamed to {name}";
	}
}
