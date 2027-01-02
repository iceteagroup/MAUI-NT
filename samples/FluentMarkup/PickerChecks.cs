// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>Picker: the keys of the closed field, which select without opening the list, as a combo box does on Windows.</summary>
static class PickerChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var changed = 0;
		var picker = new Picker { Title = "Room", ItemsSource = new[] { "Garden view", "Sea view", "Courtyard" } };
		picker.SelectedIndexChanged += (_, _) => changed++;
		var empty = new Picker { Title = "Empty" };
		var date = new DatePicker { Date = new DateTime(2026, 3, 1) };
		app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { picker, empty, date } } });

		picker.Focus();
		app.Press("Up");
		check("Up selects nothing in a picker without a selection", picker.SelectedIndex == -1);
		app.Press("Down");
		check("Down selects the first item, and the list stays closed", picker.SelectedIndex == 0 && !picker.IsOpen && picker.IsFocused);
		app.Press("Down");
		app.Press("Down");
		check("then the next ones", picker.SelectedIndex == 2 && changed == 3);
		app.Press("Down");
		check("and stops at the last one", picker.SelectedIndex == 2 && changed == 3 && picker.IsFocused);
		app.Press("Up");
		check("Up selects the previous item", picker.SelectedIndex == 1);
		app.Press("Home");
		check("Home the first one", picker.SelectedIndex == 0);
		app.Press("End");
		check("End the last one", picker.SelectedIndex == 2 && !picker.IsOpen);

		app.Press("Alt+Down");
		app.Screenshot();
		check("Alt+Down still opens the list", picker.IsOpen && picker.SelectedIndex == 2);
		app.Press("Up");
		check("where the arrow keys only move", picker.IsOpen && picker.SelectedIndex == 2);
		app.Press("Enter");
		check("until Enter selects", !picker.IsOpen && picker.SelectedIndex == 1);

		empty.Focus();
		app.Press("Down");
		app.Press("End");
		check("a picker without items selects nothing", empty.SelectedIndex == -1 && !empty.IsOpen);
		date.Focus();
		app.Press("Down");
		check("the keys don't change a date picker", date.Date == new DateTime(2026, 3, 1) && !date.IsOpen);

		picker.IsEnabled = false;
		app.Press("Down");
		check("nor a disabled picker", picker.SelectedIndex == 1);
	}
}
