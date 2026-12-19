// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace FluentMarkup;

/// <summary>
/// A customer editor and a small dashboard, written in fluent markup (docs/MARKUP.md): no XAML, no
/// InitializeComponent; the layout, the bindings, the styles and the event handlers are one expression. The same
/// page as WinForms-NT's and WPF NT's samples/FluentMarkup, written for MAUI.
/// </summary>
public sealed class MainPage : ContentPage, IMarkupView
{
	static readonly Style<Label> s_fieldLabel = new(
		(View.VerticalOptionsProperty, LayoutOptions.Center),
		(View.MarginProperty, new Thickness(0, 6, 12, 6)));

	readonly CustomerViewModel _customer = new();

	public MainPage()
	{
		this.Padding(16);
		Build();
	}

	/// <summary>The content; hot reload (dotnet watch) runs it again after a code change (IMarkupView).</summary>
	public void Build()
	{
		this.DataContext(_customer)
			.Content(
				new Grid()
					.Columns(Stars(1), Stars(1))
					.Rows(Auto, Star, Auto)
					.ColumnSpacing(16)
					.Children(Header(), CustomerEditor().Cell(1, 0), Dashboard().Cell(1, 1), Buttons().Cell(2, 0).ColumnSpan(2)));
	}

	static View Header() => new HorizontalStackLayout()
		.Spacing(12)
		.Cell(0, 0).ColumnSpan(2).Margin(0, 0, 0, 12)
		.Children(
			new Label().Bind(nameof(CustomerViewModel.Name)).Font(size: 26, bold: true),
			new ChipLabel().Text("VIP").Tone(ModernTone.Success).Variant(ChipVariant.Soft).ShowDot().CenterVertical()
				.Bind(IsVisibleProperty, nameof(CustomerViewModel.Vip)));

	static View CustomerEditor() => new Border()
		.Padding(16)
		.Content(
			new Grid()
				.Columns(Auto, Star)
				.Rows(Auto, Auto, Auto, Auto, Auto, Auto, Auto, Star)
				.RowSpacing(6)
				.Children(
					new Label().Text("Customer").Font(size: 18, bold: true).Cell(0, 0).ColumnSpan(2).Margin(0, 0, 0, 8),
					new Label().Text("Name").Style(s_fieldLabel).Cell(1, 0),
					new Entry().Bind(nameof(CustomerViewModel.Name)).Cell(1, 1),
					new Label().Text("Email").Style(s_fieldLabel).Cell(2, 0),
					new Entry().Keyboard(Keyboard.Email).Bind(nameof(CustomerViewModel.Email)).Cell(2, 1),
					new Label().Text("Country").Style(s_fieldLabel).Cell(3, 0),
					new Picker().ItemsSource(CustomerViewModel.Countries).Bind(nameof(CustomerViewModel.Country)).Cell(3, 1),
					new Label().Text("Credit limit").Style(s_fieldLabel).Cell(4, 0),
					new NumericUpDown().Maximum(100_000).Minimum(0).Increment(500).Format("N0")
						.Bind(nameof(CustomerViewModel.CreditLimit)).Cell(4, 1),
					new Label().Text("Credit used").Style(s_fieldLabel).Cell(5, 0),
					new NumericUpDown().Maximum(100_000).Minimum(0).Increment(250).Format("N0")
						.Bind(nameof(CustomerViewModel.CreditUsed)).Cell(5, 1),
					new HorizontalStackLayout().Cell(6, 1).Children(
						new CheckBox().Bind(nameof(CustomerViewModel.Vip)),
						new Label().Text("VIP customer").CenterVertical())));

	static View Dashboard() => new Grid()
		.Columns(Star, Star)
		.Rows(Auto, Auto, Star)
		.ColumnSpacing(8)
		.Children(
			new KpiPanel().Title("Credit used").Tone(ModernTone.Primary)
				.Bind(nameof(CustomerViewModel.CreditUsed), format: "{0:N0} €")
				.Cell(0, 0),
			new KpiPanel().Title("Credit limit").Tone(ModernTone.Neutral)
				.Bind(nameof(CustomerViewModel.CreditLimit), format: "{0:N0} €")
				.Cell(0, 1),
			new MeterBar().Label("Credit use").Maximum(100)
				.Thresholds(new MeterThreshold().Value(70).Tone(ModernTone.Warning), new MeterThreshold().Value(90).Tone(ModernTone.Danger))
				.Bind(nameof(CustomerViewModel.CreditUse))
				.Margin(0, 12).Cell(1, 0).ColumnSpan(2),
			new ChartView().Title("Orders per month")
				.Categories(new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun" })
				.Series(
					new ChartSeries().Name("2026").ChartType(ChartType.Column).Values(new double[] { 12, 18, 15, 22, 27, 25 }),
					new ChartSeries().Name("2025").ChartType(ChartType.Spline).Values(new double[] { 10, 12, 14, 16, 18, 21 }))
				.Cell(2, 0).ColumnSpan(2));

	static View Buttons() => new HorizontalStackLayout()
		.Spacing(8)
		.End().Margin(0, 12, 0, 0)
		.Children(
			new Label().Bind(nameof(CustomerViewModel.Status)).CenterVertical().Margin(0, 0, 8, 0),
			new Button().Text("Dark theme").Size(120, 36)
				.OnClick(b => Application.Current!.UserAppTheme = Application.Current.RequestedTheme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark)
				.Themed((b, dark) => b.Text = dark ? "Light theme" : "Dark theme"),
			new Button().Text("Clear").Size(120, 36).BindCommand((CustomerViewModel vm) => vm.ResetCommand),
			new Button().Text("Save").Size(120, 36).DynamicResource(Button.BackgroundColorProperty, "Nt.Accent")
				.Foreground(Colors.White).Bold().BindCommand((CustomerViewModel vm) => vm.SaveCommand));
}
