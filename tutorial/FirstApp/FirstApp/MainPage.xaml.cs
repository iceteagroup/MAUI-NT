namespace FirstApp;

/// <summary>The order screen.</summary>
public partial class MainPage : ContentPage
{
	public MainPage()
	{
		InitializeComponent();
		DrinkPicker.SelectedIndex = 0;
	}

	async void OnPlaceOrder(object? sender, EventArgs e)
	{
		string name = NameEntry.Text?.Trim() ?? "";
		if (name.Length == 0)
		{
			await DisplayAlertAsync("Coffee order", "Please enter your name.", "OK");
			NameEntry.Focus();
			return;
		}

		string size = SmallRadioButton.IsChecked ? "small" : LargeRadioButton.IsChecked ? "large" : "medium";
		string milk = MilkCheckBox.IsChecked ? "with milk" : "without milk";

		await Navigation.PushAsync(new SummaryPage($"{name}, your {size} {DrinkPicker.SelectedItem} {milk} is on its way."));
	}
}
