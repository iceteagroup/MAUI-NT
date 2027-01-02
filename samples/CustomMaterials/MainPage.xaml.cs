// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace CustomMaterials;

public partial class MainPage : ContentPage
{
	double _x, _y;

	public MainPage() => InitializeComponent();

	void OnPaint(object? sender, EventArgs e) => Brick.Color = Brick.Color is null ? Colors.Gainsboro : null;

	void OnPan(object? sender, PanUpdatedEventArgs e)
	{
		if (e.StatusType == GestureStatus.Started)
			(_x, _y) = (Pane.TranslationX, Pane.TranslationY);
		else if (e.StatusType == GestureStatus.Running)
			(Pane.TranslationX, Pane.TranslationY) = (_x + e.TotalX, _y + e.TotalY);
	}
}
