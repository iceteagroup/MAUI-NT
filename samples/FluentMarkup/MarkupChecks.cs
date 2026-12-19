// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.CompilerServices;

namespace FluentMarkup;

/// <summary>
/// <c>FluentMarkup --check</c>: checks of the fluent markup layer (MauiNt.Markup), run in the started application (on
/// the headless platform unless MAUINT_PLATFORM says otherwise). Prints one line per check; exits with 0 when all pass.
/// </summary>
static class MarkupChecks
{
	static int s_failed;

	public static int Run()
	{
		Check("generated setters chain and keep the type", () =>
		{
			Button button = new Button().Text("OK").IsEnabled(false).AutomationId("ok").Margin(4, 8);
			return button.Text == "OK" && !button.IsEnabled && button.AutomationId == "ok" && button.Margin == new Thickness(4, 8);
		});
		Check("bool setters default to true", () => new Entry().IsPassword().IsPassword && !new Entry().IsPassword(false).IsPassword);
		Check("collection adders add in order", () =>
		{
			Picker picker = new Picker().Items("Red", "Green", "Blue").SelectedIndex(1);
			VerticalStackLayout stack = new VerticalStackLayout().Children(new Label(), new Label());
			return picker.Items.Count == 3 && (string)picker.SelectedItem == "Green" && stack.Children.Count == 2;
		});
		Check("event helpers pass the element", () =>
		{
			Slider? changed = null;
			double value = 0;
			Slider slider = new Slider().Maximum(100).OnValueChanged((s, e) => { changed = s; value = e.NewValue; });
			slider.Value = 42;
			return changed == slider && value == 42;
		});
		Check("assign and invoke", () =>
		{
			VerticalStackLayout stack = new VerticalStackLayout().Children(
				new Label().Text("A").Assign(out Label a),
				new Label().Invoke(l => l.Text = "B"));
			return stack.Children[0] == a && ((Label)stack.Children[1]).Text == "B";
		});
		Check("rows, columns and cells", () =>
		{
			Grid grid = new Grid().Columns(Auto, Star, Stars(2), 120).Rows(Auto, 30).Children(
				new Label().Cell(1, 2).Assign(out Label label),
				new Entry().Row(0).Column(1, span: 3).Assign(out Entry entry));
			return grid.ColumnDefinitions.Count == 4 && grid.RowDefinitions.Count == 2
				&& grid.ColumnDefinitions[0].Width.IsAuto && grid.ColumnDefinitions[2].Width == new GridLength(2, GridUnitType.Star)
				&& grid.ColumnDefinitions[3].Width == new GridLength(120) && grid.RowDefinitions[1].Height == new GridLength(30)
				&& Grid.GetRow(label) == 1 && Grid.GetColumn(label) == 2
				&& Grid.GetRow(entry) == 0 && Grid.GetColumn(entry) == 1 && Grid.GetColumnSpan(entry) == 3;
		});
		Check("alignment combines", () =>
		{
			Button end = new Button().End().Bottom();
			Button center = new Button().Center();
			return end.HorizontalOptions == LayoutOptions.End && end.VerticalOptions == LayoutOptions.End
				&& center.HorizontalOptions == LayoutOptions.Center && center.VerticalOptions == LayoutOptions.Center;
		});
		Check("colors, fonts and padding", () =>
		{
			Label label = new Label().Font("Arial", 18, bold: true).Foreground(Colors.Blue).Background(Colors.Red).Padding(6);
			return label.FontSize == 18 && label.FontAttributes == FontAttributes.Bold && label.TextColor == Colors.Blue
				&& label.BackgroundColor == Colors.Red && label.Padding == new Thickness(6) && new Button().Italic().FontAttributes == FontAttributes.Italic;
		});
		Check("bindings use the binding context", () =>
		{
			var customer = new CustomerViewModel { Name = "Ada", Vip = true, CreditUsed = 12.5 };
			VerticalStackLayout stack = new VerticalStackLayout().DataContext(customer).Children(
				new Entry().Bind(nameof(CustomerViewModel.Name)).Assign(out Entry name),
				new CheckBox().Bind(nameof(CustomerViewModel.Vip)).Assign(out CheckBox vip),
				new Label().Bind(Label.TextProperty, nameof(CustomerViewModel.Name), convert: v => ((string?)v)?.ToUpperInvariant()).Assign(out Label upper),
				new Label().Bind(Label.TextProperty, nameof(CustomerViewModel.CreditUsed), format: "Credit: {0:0.00}").Assign(out Label credit));
			bool initial = name.Text == "Ada" && vip.IsChecked && upper.Text == "ADA"
				&& credit.Text == string.Format(System.Globalization.CultureInfo.CurrentCulture, "Credit: {0:0.00}", 12.5);
			customer.Name = "Grace";
			bool fromSource = name.Text == "Grace" && upper.Text == "GRACE";
			name.Text = "Linus";
			return initial && fromSource && customer.Name == "Linus";
		});
		Check("bind command and explicit source", () =>
		{
			var model = new CustomerViewModel();
			Button button = new Button().BindCommand(nameof(CustomerViewModel.SaveCommand), parameter: 7, source: model);
			return button.Command == model.SaveCommand && (int)button.CommandParameter == 7;
		});
		Check("typed bindings read the path from the lambda", () =>
		{
			var customer = new CustomerViewModel { Name = "Ada", Vip = true };
			VerticalStackLayout stack = new VerticalStackLayout().DataContext(customer).Children(
				new Entry().Bind((CustomerViewModel c) => c.Name).Assign(out Entry name),
				new CheckBox().Bind((CustomerViewModel c) => c.Vip).Assign(out CheckBox vip),
				new Label().Bind(Label.TextProperty, (CustomerViewModel c) => c.Name, convert: v => ((string?)v)?.ToUpperInvariant()).Assign(out Label upper),
				new Button().BindCommand((CustomerViewModel c) => c.SaveCommand).Assign(out Button save));
			bool initial = name.Text == "Ada" && vip.IsChecked && upper.Text == "ADA" && save.Command == customer.SaveCommand;
			customer.Name = "Grace";
			return initial && name.Text == "Grace";
		});
		Check("binding paths from lambdas", () =>
		{
			bool rejects(string text)
			{
				try
				{
					BindingPath.FromLambda(text);
					return false;
				}
				catch (ArgumentException)
				{
					return true;
				}
			}

			return BindingPath.FromLambda("c => c.Name") == "Name" && BindingPath.FromLambda("(Order o) => o.Customer!.City") == "Customer.City"
				&& BindingPath.FromLambda("x => x") == "." && rejects("selector") && rejects("c => c.Name.ToUpper()");
		});
		Check("styles convert to MAUI styles", () =>
		{
			Style<Button> primary = new Style<Button>((Button.TextColorProperty, Colors.White)).Set(Button.BackgroundColorProperty, Colors.Blue);
			Button button = new Button().Style(primary);
			return button.Style?.TargetType == typeof(Button) && button.TextColor == Colors.White && button.BackgroundColor == Colors.Blue;
		});
		Check("modern controls have their methods", () =>
		{
			MeterBar meter = new MeterBar().Maximum(200).Value(150).Label("Disk");
			ChartView chart = new ChartView().Title("Sales").Categories(new[] { "Q1", "Q2" }).Series(
				new ChartSeries().Name("2026").ChartType(ChartType.Column).Values(new double[] { 10, 14 }));
			return meter.Value == 150 && chart.Series.Count == 1
				&& MarkupExtensions.DefaultBindingProperty(typeof(KpiPanel)) == KpiPanel.ValueProperty;
		});
		Check("themed runs now", () =>
		{
			bool? seen = null;
			new Label().Themed((l, dark) => seen = dark);
			return seen is not null;
		});
		Check("the accessibility audit finds unnamed, faint and unreachable elements", () =>
		{
			var icon = new ImageButton { StyleId = "icon" };
			var save = new Button { Text = "Save" };
			var skipped = new Button { Text = "Skip" };
			Microsoft.Maui.Platform.MauiGraphics.MgSemanticProperties.SetIsTabStop(skipped, false);
			var faint = new Label { Text = "Hard to read", TextColor = Color.FromRgb(0xCC, 0xCC, 0xCC) };
			var clear = new Label { Text = "Easy to read", TextColor = Colors.Black };
			var stack = new VerticalStackLayout { BackgroundColor = Colors.White, Children = { icon, save, skipped, faint, clear } };
			var issues = MauiNt.Automation.AccessibilityAudit.Run(stack);
			return issues.Any(i => i.Rule == MauiNt.Automation.AccessibilityRule.MissingName && i.Element == icon && i.Path.EndsWith("icon"))
				&& !issues.Any(i => i.Element == save)
				&& issues.Any(i => i.Rule == MauiNt.Automation.AccessibilityRule.NotKeyboardReachable && i.Element == skipped)
				&& issues.Any(i => i.Rule == MauiNt.Automation.AccessibilityRule.LowContrast && i.Element == faint && i.Severity == MauiNt.Automation.AccessibilitySeverity.Error)
				&& !issues.Any(i => i.Element == clear)
				&& Math.Abs(MauiNt.Automation.AccessibilityAudit.ContrastRatio(Colors.Black, Colors.White) - 21) < 0.01;
		});
		Check("the page builds", () => new MainPage().Content is Grid { Children.Count: 4 });

		Console.WriteLine(s_failed == 0 ? "FluentMarkup checks: OK" : $"FluentMarkup checks: {s_failed} FAILED");
		return s_failed == 0 ? 0 : 1;
	}

	static void Check(string name, Func<bool> check, [CallerLineNumber] int line = 0)
	{
		bool ok;
		try
		{
			ok = check();
		}
		catch (Exception e)
		{
			Console.WriteLine($"FAIL {name} (line {line}): {e.GetType().Name}: {e.Message}");
			s_failed++;
			return;
		}

		Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name}{(ok ? "" : $" (line {line})")}");
		if (!ok)
			s_failed++;
	}
}
