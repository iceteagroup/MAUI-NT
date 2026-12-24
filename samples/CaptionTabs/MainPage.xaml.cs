// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt;
using MauiNt.Platform.Windowing;
using Microsoft.Maui.Controls.Shapes;

namespace CaptionTabs;

/// <summary>A page with its tabs, an icon, a search box and the window buttons in the title bar.</summary>
public partial class MainPage : ContentPage
{
	public MainPage()
	{
		InitializeComponent();
		foreach (var name in new[] { "Overview", "Orders", "Customers" })
		{
			var tab = new Border
			{
				WidthRequest = 110, StrokeThickness = 0, Padding = new Thickness(12, 0),
				StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(6, 6, 0, 0) },
				Content = new Label { Text = name, FontSize = 12, VerticalOptions = LayoutOptions.Center },
			};
			OnTap(tab, () => Select(tab));
			Tabs.Add(tab);
		}
		Select((Border)Tabs[0]);
	}

	/// <summary>Makes the bar the window's title bar, with the application's own window buttons.</summary>
	public void UseAsTitleBar(Window window)
	{
		NtWindow.SetTitleBarView(window, Bar);
		NtWindow.SetMaximizeButton(window, Maximize);   // Windows 11 snap layouts
		OnTap(Minimize, () => NtWindow.SetState(window, PlatformWindowState.Minimized));
		OnTap(Maximize, () => NtWindow.SetState(window, NtWindow.GetState(window) == PlatformWindowState.Maximized ? PlatformWindowState.Normal : PlatformWindowState.Maximized));
		OnTap(CloseButton, () => NtWindow.RequestClose(window));

		// Where the platform keeps its own frame or has none (a browser, a phone), the bar has no window buttons.
		ShowButtons();
		window.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == "HasTitleBar")
				ShowButtons();
		};

		void ShowButtons()
		{
			// (macOS keeps its three buttons over the left end of the bar)
			var hasTitleBar = NtWindow.GetHasTitleBar(window);
			Buttons.IsVisible = hasTitleBar && !OperatingSystem.IsMacOS();
			Bar.Padding = new Thickness(hasTitleBar && OperatingSystem.IsMacOS() ? 78 : 0, 0, 0, 0);
		}
	}

	void Select(Border selected)
	{
		foreach (var tab in Tabs.OfType<Border>())
		{
			tab.BackgroundColor = tab == selected ? Color.FromArgb("#383838") : Colors.Transparent;
			((Label)tab.Content!).TextColor = tab == selected ? Colors.White : Colors.Silver;
		}
		Body.Text = ((Label)selected.Content!).Text;
	}

	static void OnTap(View view, Action action) => view.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(action) });
}
