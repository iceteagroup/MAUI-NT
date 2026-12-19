using System.Globalization;

namespace HelloMauiNt;

public partial class MainPage : ContentPage
{
	public MainPage()
	{
		Resources["Percent"] = new PercentConverter();
		InitializeComponent();
		Greeting.Text = "Click Greet.";
	}

	void OnGreet(object? sender, EventArgs e) => Greeting.Text = $"Hello, {NameEntry.Text}! Volume {Volume.Value:0}.";

	void OnReset(object? sender, EventArgs e)
	{
		NameEntry.Text = string.Empty;
		Volume.Value = 0;
		Greeting.Text = "Reset.";
	}

	sealed class PercentConverter : IValueConverter
	{
		public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is double d ? d / 100 : 0d;
		public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is double d ? d * 100 : 0d;
	}
}
