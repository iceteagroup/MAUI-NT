// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>A FlexLayout in a FlexLayout has the size and the place it asks for (dotnet/maui#42320).</summary>
static class NestedFlexChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		foreach (var (name, options) in new[] { ("default", LayoutOptions.Fill), ("Start", LayoutOptions.Start) })
		{
			var taps = 0;
			var tap = new TapGestureRecognizer();
			tap.Tapped += (_, _) => taps++;
			var content = new BoxView { WidthRequest = 30, HeightRequest = 40 };
			var nested = new FlexLayout
			{
				WidthRequest = 120, HeightRequest = 40, HorizontalOptions = options, VerticalOptions = options, BackgroundColor = Colors.Blue,
				GestureRecognizers = { tap }, Children = { content },
			};
			var outer = new FlexLayout { HeightRequest = 40, Children = { new BoxView { WidthRequest = 60, HeightRequest = 40 }, nested } };
			var window = app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { outer } } });
			app.DoEvents();

			check($"a nested FlexLayout with {name} options has its size", nested.Frame == new Rect(60, 0, 120, 40) && content.Frame == new Rect(0, 0, 30, 40));
			// The middle of the nested layout, beside its content.
			app.Click(nested);
			check($"a nested FlexLayout with {name} options gets taps", taps == 1);

			Application.Current!.CloseWindow(window);
			app.DoEvents();
		}
	}
}
