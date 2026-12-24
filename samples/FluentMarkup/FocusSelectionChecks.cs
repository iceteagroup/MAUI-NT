// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>Text that an application selects when an Entry gets the focus stays selected after the click (dotnet/maui#26158).</summary>
static class FocusSelectionChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var entry = new Entry { Text = "Microsoft Maui Entry", WidthRequest = 300 };
		var other = new Entry { Text = "Other", WidthRequest = 300 };
		var window = app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { other, entry } } });
		app.Click(other);
		app.Click(entry, 60, 15);
		check("a click puts the caret where it is", entry.CursorPosition > 0 && entry.SelectionLength == 0);

		entry.Focused += (_, _) =>
		{
			entry.CursorPosition = 0;
			entry.SelectionLength = entry.Text.Length;
		};
		app.Click(other);
		app.Click(entry, 60, 15);
		check("the selection of a Focused handler survives the click", entry.CursorPosition == 0 && entry.SelectionLength == entry.Text.Length);

		app.Type(entry, "New");
		check("typing replaces it", entry.Text == "New");

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}
}
