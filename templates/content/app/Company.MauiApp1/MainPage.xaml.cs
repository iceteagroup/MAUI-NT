namespace Company.MauiApp1;

public partial class MainPage : ContentPage
{
	int _count;

	public MainPage()
	{
		InitializeComponent();
	}

	void OnCounterClicked(object? sender, EventArgs e)
	{
		_count++;
		StatusLabel.Text = $"Clicked {_count} time{(_count == 1 ? "" : "s")}";
	}
}
