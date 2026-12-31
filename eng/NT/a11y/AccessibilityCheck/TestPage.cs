// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Platform.MauiGraphics;

namespace AccessibilityCheck;

/// <summary>The application, and a page with what the sample's own page doesn't have.</summary>
internal static class TestPage
{
	public static Page Page => Application.Current!.Windows[0].Page!;

	public static T OnUi<T>(Func<T> function) => Application.Current!.Dispatcher.DispatchAsync(function).WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();

	public static void OnUi(Action action) => OnUi(() =>
	{
		action();
		return 0;
	});

	public static Label? Status { get; private set; }

	public static Label? Second { get; private set; }

	public static Entry? Name { get; private set; }

	public static Switch? Toggle { get; private set; }

	public static Slider? Volume { get; private set; }

	public static string Invoked { get; private set; } = "";

	/// <summary>Shows the page in place of the sample's.</summary>
	public static void Show() => OnUi(() =>
	{
		Status = new Label { Text = "Idle", AutomationId = "Status" };
		MgSemanticProperties.SetLiveSetting(Status, MgLiveSetting.Polite);
		Second = new Label { Text = "Second line of\ntwo lines" };
		var heading = new Label { Text = "Inbox" };
		SemanticProperties.SetHeadingLevel(heading, SemanticHeadingLevel.Level2);
		var picker = new Picker { Title = "Color", ItemsSource = new[] { "Red", "Green" }, SelectedIndex = 1 };
		var password = new Entry { Text = "secret", IsPassword = true, Placeholder = "Password" };
		var described = new Button { Text = "Send" };
		SemanticProperties.SetHint(described, "Sends the message");
		var stepper = new Stepper(0, 10, 3, 1);
		SemanticProperties.SetDescription(stepper, "Copies");
		var swipe = new SwipeView { Content = new Label { Text = "Swipe me" } };
		swipe.RightItems.Add(new SwipeItem { Text = "Delete", Command = new Command(() => Invoked = "Delete") });
		var list = new CollectionView { ItemsSource = Enumerable.Range(1, 40).Select(i => $"Item {i}").ToArray(), HeightRequest = 160, SelectionMode = SelectionMode.Single };
		Name = new Entry { Text = "Luca", Placeholder = "Your name" };
		Toggle = new Switch { IsToggled = true };
		SemanticProperties.SetDescription(Toggle, "Notifications");
		Volume = new Slider(0, 100, 65);
		SemanticProperties.SetDescription(Volume, "Volume");
		var many = new VerticalStackLayout { heading, Status, Second, picker, password, described, stepper, swipe, list, Name, Toggle, Volume };
		for (var i = 1; i <= 30; i++)
			many.Add(new Button { Text = $"Button {i}" });
		Application.Current!.Windows[0].Page = new ContentPage { Title = "Test", Content = new ScrollView { Content = many } };
	});
}
