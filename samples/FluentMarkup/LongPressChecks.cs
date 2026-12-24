// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>LongPressGestureRecognizer: holding raises it, and a tap, a move or scrolling doesn't (dotnet/maui#41378, #41379).</summary>
static class LongPressChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var states = new List<GestureStatus>();
		var pressed = new List<object?>();
		var commands = 0;
		var taps = 0;
		var clicks = 0;
		LongPressGestureRecognizer LongPress(object name)
		{
			var gesture = new LongPressGestureRecognizer { MinimumPressDuration = 80, CommandParameter = name, Command = new Command(() => commands++) };
			gesture.LongPressed += (_, e) => pressed.Add(e.GetPosition(null) is null ? null : e.Parameter);
			gesture.LongPressing += (_, e) => states.Add(e.Status);
			return gesture;
		}
		void Clear()
		{
			states.Clear();
			pressed.Clear();
			commands = taps = clicks = 0;
		}

		var tap = new TapGestureRecognizer();
		tap.Tapped += (_, _) => taps++;
		var label = new Label { Text = "Hold", HeightRequest = 40, GestureRecognizers = { LongPress("label"), tap } };
		var held = new Button { Text = "Held", GestureRecognizers = { LongPress("button") } };
		held.Clicked += (_, _) => clicks++;
		var plain = new Button { Text = "Plain" };
		plain.Clicked += (_, _) => clicks++;
		var inner = new Label { Text = "Inner", HeightRequest = 40 };
		var card = new VerticalStackLayout { Children = { inner, plain }, GestureRecognizers = { LongPress("card") } };
		var list = new CollectionView
		{
			HeightRequest = 200,
			SelectionMode = SelectionMode.Single,
			ItemsSource = Enumerable.Range(1, 50).ToList(),
			ItemTemplate = new DataTemplate(() =>
			{
				var item = new Label { HeightRequest = 40, GestureRecognizers = { LongPress("item") } };
				item.SetBinding(Label.TextProperty, ".");
				return item;
			}),
		};
		var window = app.Show(new ContentPage { Content = new VerticalStackLayout { Children = { label, held, card, list } } });
		app.Screenshot(window);

		foreach (var device in new[] { MgPointerDevice.Touch, MgPointerDevice.Mouse })
		{
			Press(app, label, device, 200);
			check($"a held press is a long press, and no tap ({device})", pressed.SequenceEqual(["label"]) && commands == 1 && taps == 0
				&& states.SequenceEqual([GestureStatus.Started, GestureStatus.Completed]));
			Clear();
			Press(app, label, device, 0);
			Wait(app, 120);
			check($"a tap is no long press ({device})", pressed.Count == 0 && states.Count == 0 && taps == 1);
			Clear();
			Press(app, label, device, 200, 15);
			check($"a press that moves away is no long press ({device})", pressed.Count == 0 && states.Count == 0);
			Clear();
			Press(app, held, device, 200);
			check($"a button's long press doesn't click it ({device})", pressed.SequenceEqual(["button"]) && clicks == 0);
			Clear();
			Press(app, held, device, 0);
			check($"a button still clicks ({device})", pressed.Count == 0 && clicks == 1);
			Clear();
			Press(app, inner, device, 200);
			check($"a press on a child is the parent's long press ({device})", pressed.SequenceEqual(["card"]));
			Clear();
			Press(app, plain, device, 200);
			check($"a button in it keeps its press ({device})", pressed.Count == 0 && clicks == 1);
			Clear();
		}

		var scrolled = 0.0;
		list.Scrolled += (_, e) => scrolled = e.VerticalOffset;
		Press(app, list, MgPointerDevice.Touch, 200);
		check("an item's long press doesn't select it", pressed.SequenceEqual(["item"]) && list.SelectedItem is null);
		Clear();
		Press(app, list, MgPointerDevice.Touch, 200, 60);
		check("scrolling a list is no long press", pressed.Count == 0 && scrolled > 20);
		Clear();
		Press(app, list, MgPointerDevice.Touch, 0);
		check("a tap still selects the item", pressed.Count == 0 && list.SelectedItem is not null);
		Clear();

		var root = Node(label).Root!;
		var at = Center(label);
		root.OnPointerPressed(7, at, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerPressed(8, new Point(at.X + 30, at.Y), MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		Wait(app, 150);
		check("two fingers are no long press", pressed.Count == 0);
		root.OnPointerReleased(8, at, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerReleased(7, at, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		Clear();
		root.OnPointerPressed(7, at, MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		Wait(app, 150);
		root.OnPointerMoved(7, new Point(at.X + 50, at.Y), MgPointerDevice.Touch, MgPointerButtons.Primary, MgKeyModifiers.None);
		root.OnPointerCanceled(7);
		check("a long press reports moves and a cancel", states.SequenceEqual([GestureStatus.Started, GestureStatus.Running, GestureStatus.Canceled]));

		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static MgView Node(VisualElement view) => (MgView)view.Handler!.PlatformView!;

	static Point Center(VisualElement view)
	{
		var bounds = Node(view).BoundsInRoot();
		return new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
	}

	static void Press(HeadlessApp app, VisualElement view, MgPointerDevice device, int milliseconds, double move = 0)
	{
		var root = Node(view).Root!;
		var at = Center(view);
		root.OnPointerPressed(7, at, device, MgPointerButtons.Primary, MgKeyModifiers.None);
		if (move > 0)
		{
			at = new Point(at.X, at.Y - move);
			root.OnPointerMoved(7, at, device, MgPointerButtons.Primary, MgKeyModifiers.None);
		}
		Wait(app, milliseconds);
		root.OnPointerReleased(7, at, device, MgPointerButtons.Primary, MgKeyModifiers.None);
		app.DoEvents();
	}

	static void Wait(HeadlessApp app, int milliseconds)
	{
		var end = DateTime.UtcNow.AddMilliseconds(milliseconds);
		app.WaitUntil(() => DateTime.UtcNow >= end);
	}
}
