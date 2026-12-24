// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace FluentMarkup;

/// <summary>
/// Properties of buttons, radio buttons, text boxes, switches, labels and shapes that the drawn controls follow (part of
/// <c>--headless-test</c>).
/// </summary>
static class ControlPropertyChecks
{
	const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8DwHwAFBQIAX8jx0gAAAABJRU5ErkJggg==";

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		Buttons(app, check);
		RadioButtons(app, check);
		TextBoxes(app, check);
		Spans(app, check);
		Shapes(app, check);
	}

	static T Node<T>(IView view) where T : MgView => (T)view.Handler!.PlatformView!;

	/// <summary>Whether a change is seen in the window's picture.</summary>
	static bool Repaints(HeadlessApp app, Action change)
	{
		app.DoEvents();
		var before = app.Screenshot();
		change();
		app.DoEvents();
		return !app.Screenshot().AsSpan().SequenceEqual(before);
	}

	static void Click(MgView node, Point at, MgPointerDevice device = MgPointerDevice.Mouse)
	{
		var point = node.ToRoot(at);
		node.Root!.OnPointerPressed(4, point, device, MgPointerButtons.Primary, MgKeyModifiers.None);
		node.Root!.OnPointerReleased(4, point, device, MgPointerButtons.Primary, MgKeyModifiers.None);
	}

	static void Buttons(HeadlessApp app, Action<string, bool> check)
	{
		var button = new Button { Text = "Text", ImageSource = ImageSource.FromStream(() => new MemoryStream(Convert.FromBase64String(Png))) };
		var toggle = new Switch();
		app.Show(new ContentPage { Content = new VerticalStackLayout { HorizontalOptions = LayoutOptions.Start, Children = { button, toggle } } });
		app.WaitUntil(() => Node<MgButtonView>(button).Image is not null);
		app.DoEvents();
		app.Screenshot();
		var (width, height) = (button.Width, button.Height);
		button.ContentLayout = new Button.ButtonContentLayout(Button.ButtonContentLayout.ImagePosition.Right, 58);
		app.DoEvents();
		app.Screenshot();
		check("Button.ContentLayout: the spacing", Math.Abs(button.Width - width - 50) < 0.5 && button.Height == height);
		button.ContentLayout = new Button.ButtonContentLayout(Button.ButtonContentLayout.ImagePosition.Top, 40);
		app.DoEvents();
		app.Screenshot();
		check("Button.ContentLayout: the image above the text", button.Height > height + 20 && button.Width < width);
		check("Button.ContentLayout: the image below the text", Repaints(app, () => button.ContentLayout = new Button.ButtonContentLayout(Button.ButtonContentLayout.ImagePosition.Bottom, 40)));

		check("Switch.OffColor", Repaints(app, () => toggle.OffColor = Colors.Orange));
		check("Switch.OffColor isn't the color of a switch that is on", Equals(Node<MgSwitchView>(toggle).TrackColor, toggle.OnColor) && Equals(Node<MgSwitchView>(toggle).OffColor, Colors.Orange));
	}

	static void RadioButtons(HeadlessApp app, Action<string, bool> check)
	{
		var templated = new RadioButton { Content = "Templated", GroupName = "g", ControlTemplate = new ControlTemplate(() => new Border { Padding = 10, HeightRequest = 70, Content = new ContentPresenter() }) };
		var view = new BoxView { Color = Colors.Red, WidthRequest = 100, HeightRequest = 50, HorizontalOptions = LayoutOptions.Start };
		var withView = new RadioButton { Content = view, GroupName = "g" };
		var text = new RadioButton { Content = "text", GroupName = "g" };
		app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { templated, withView, text } } });
		check("RadioButton.ControlTemplate shows", templated.Height == 70 && Node<MgRadioButtonView>(templated).Content is not null);
		Click(Node<MgView>(templated), new Point(60, 35));
		check("a click checks a templated radio button", templated.IsChecked);
		check("a RadioButton shows the view that is its content", withView.Height == 50 && view.X == MgRadioButtonView.ContentX && view.Width == 100 && view.Parent == withView);
		Click(Node<MgView>(withView), new Point(60, 25));
		check("a click on its content checks a radio button, and unchecks the others", withView.IsChecked && !templated.IsChecked);

		check("RadioButton.TextTransform", Repaints(app, () => text.TextTransform = TextTransform.Uppercase) && Node<MgRadioButtonView>(text).Text == "TEXT");
		check("RadioButton.CharacterSpacing", Repaints(app, () => text.CharacterSpacing = 5));
		check("RadioButton.BorderWidth", Repaints(app, () => (text.BorderColor, text.BorderWidth) = (Colors.Red, 3)));
		check("RadioButton.CornerRadius", Repaints(app, () => text.CornerRadius = 12));
		templated.ControlTemplate = null;
		app.DoEvents();
		app.Screenshot();
		check("a RadioButton without its template shows its text", Node<MgRadioButtonView>(templated) is { Content: null, IsTemplated: false, Text: "Templated" } && templated.Height < 70);
	}

	static void TextBoxes(HeadlessApp app, Action<string, bool> check)
	{
		var entry = new Entry { Text = "abc", TextTransform = TextTransform.Uppercase, WidthRequest = 200, HorizontalOptions = LayoutOptions.Start, ClearButtonVisibility = ClearButtonVisibility.WhileEditing };
		var editor = new Editor { Text = "abc" };
		var search = new SearchBar { Text = "ABC", TextTransform = TextTransform.Lowercase };
		app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { entry, editor, search } } });
		var node = Node<MgTextBoxView>(entry);
		check("Entry.TextTransform", node.Text == "ABC" && entry.Text == "abc");
		check("SearchBar.TextTransform", Node<MgTextBoxView>(search).Text == "abc");
		editor.TextTransform = TextTransform.Uppercase;
		check("Editor.TextTransform while it is shown", Node<MgTextBoxView>(editor).Text == "ABC");

		// The clear button is at the end of the field: a click there first only focuses it
		var clear = new Point(entry.Width - 24, entry.Height / 2);
		Click(node, clear);
		check("a click where the clear button comes up only focuses the entry", entry.IsFocused && node.Text == "ABC");
		node.Root!.OnTextInput("d");
		check("typed text is transformed", node.Text == "ABCD" && entry.Text == "ABCD" && entry.CursorPosition == 4);
		app.WaitUntil(Elapsed(600));
		Click(node, clear);
		check("the clear button clears the text", entry.Text == "" && entry.IsFocused);
	}

	static Func<bool> Elapsed(int milliseconds)
	{
		var end = DateTime.UtcNow.AddMilliseconds(milliseconds);
		return () => DateTime.UtcNow >= end;
	}

	static void Spans(HeadlessApp app, Action<string, bool> check)
	{
		int link = 0, whole = 0;
		var span = new Span { Text = "link", TextColor = Colors.Blue };
		span.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => link++) });
		var label = new Label { HorizontalOptions = LayoutOptions.Start, FormattedText = new FormattedString { Spans = { new Span { Text = "Some text before a " }, span, new Span { Text = " and more" } } } };
		app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { label } } });
		var node = Node<MgLabelView>(label);
		var bounds = ((IMgSemanticText)node).GetSemanticRangeBounds(19, 4)!.Value;
		var on = node.FromRoot(bounds.Center);
		Click(node, on);
		Click(node, new Point(5, on.Y));
		check("a tap on a Span with a TapGestureRecognizer", link == 1);
		Click(node, on, MgPointerDevice.Touch);
		check("a finger taps a Span", link == 2);
		node.Root!.OnPointerMoved(0, bounds.Center, MgPointerDevice.Mouse, MgPointerButtons.None, MgKeyModifiers.None);
		var over = node.Cursor;
		node.Root!.OnPointerMoved(0, node.ToRoot(new Point(5, on.Y)), MgPointerDevice.Mouse, MgPointerButtons.None, MgKeyModifiers.None);
		check("the pointer is a hand over a Span that takes taps", over == MgCursor.Hand && node.Cursor == MgCursor.Default);
		label.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => whole++) });
		Click(node, on);
		check("a tap on the Span isn't the label's too", link == 3 && whole == 0);
		Click(node, new Point(5, on.Y));
		check("a tap beside the Span is the label's", link == 3 && whole == 1);
	}

	static void Shapes(HeadlessApp app, Action<string, bool> check)
	{
		var line = new Line { X2 = 200, Y1 = 5, Y2 = 5, Stroke = Colors.Black, StrokeThickness = 4, HeightRequest = 10 };
		var path = new Microsoft.Maui.Controls.Shapes.Path { Data = new RectangleGeometry(new Rect(0, 0, 40, 20)), Fill = Colors.Red, WidthRequest = 100, HeightRequest = 100 };
		// A star whose middle is outside with the even-odd rule
		var star = new Polygon { Points = [new(50, 0), new(80, 95), new(0, 35), new(100, 35), new(20, 95)], Fill = Colors.Green, WidthRequest = 100, HeightRequest = 100 };
		app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { line, path, star } } });
		check("Shape.StrokeDashArray while it is shown", Repaints(app, () => line.StrokeDashArray = [4, 2]));
		check("a change in Shape.StrokeDashArray", Repaints(app, () => line.StrokeDashArray.Add(8)));
		var rotate = new RotateTransform(0, 20, 10);
		check("Path.RenderTransform", !Repaints(app, () => path.RenderTransform = rotate) && Repaints(app, () => rotate.Angle = 45));
		check("Polygon.FillRule", Repaints(app, () => star.FillRule = FillRule.Nonzero));
	}
}
