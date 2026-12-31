// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>
/// CSS-style animations (part of <c>--headless-test</c>; docs/MODERN.md, "Motion"): the shorthand, easings, keyframes in XAML,
/// enter and exit, hover, press and focus, transitions and reduced motion. Frames are looked at where the clock doesn't matter: at a
/// time the animation is moved to, or where it holds still.
/// </summary>
static class MotionChecks
{
	const int Size = 80;

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		Shorthand(check);
		Xaml(check);
		Frames(app, check);
		EnterAndExit(app, check);
		Removed(app, check);
		Interaction(app, check);
		Transitions(app, check);
		Playing(app, check);
		ReducedMotion(app, check);
	}

	static HeadlessWindow Newest() => ((HeadlessWindowing)PlatformServices.Current.Windowing!).Windows.Last(w => w.Kind == PlatformWindowKind.TopLevel);

	static TimeSpan Ms(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds);

	static bool Near(double a, double b, double by = 0.02) => Math.Abs(a - b) <= by;

	/// <summary>How red the pixel at a point of the page is: 0 (the white page) to 1 (a red box).</summary>
	static double Red(HeadlessApp app, Window window, double x, double y)
	{
		using var stream = new MemoryStream(app.Screenshot(window));
		using var picture = new System.Drawing.Bitmap(stream);
		// (what a red box takes from the white page)
		return 1 - picture.GetPixel((int)x, (int)y).G / 255.0;
	}

	static BoxView Box() => new() { Color = Colors.Red, WidthRequest = Size, HeightRequest = Size, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start };

	/// <summary>A white page with the views in a layout whose first child is at 100, 100.</summary>
	static (Window Window, VerticalStackLayout Layout) Show(HeadlessApp app, params View[] views)
	{
		var layout = new VerticalStackLayout { Padding = new Thickness(100, 100, 0, 0) };
		foreach (var view in views)
			layout.Add(view);
		return (app.Show(new ContentPage { BackgroundColor = Colors.White, Content = layout }), layout);
	}

	static void Shorthand(Action<string, bool> check)
	{
		var a = MotionAnimation.Parse("fade-in-up 400ms cubic-bezier(.2, .9, .3, 1.4) 100ms 2.5 alternate-reverse forwards");
		check("the shorthand sets every part", a.Name == "fade-in-up" && a.Duration == Ms(400) && a.Delay == Ms(100) && a.Iterations == 2.5
			&& a.Direction == MotionDirection.AlternateReverse && a.Fill == MotionFill.Forwards && a.Easing is { IsCubicBezier: true, Y2: 1.4 } && a.IsFrozen);
		var spin = MotionAnimation.Parse("infinite linear spin 1s");
		check("the shorthand takes any order, and the preset's own values for the rest", spin.IsInfinite && spin.Easing.IsLinear && spin.Duration == Ms(1000) && spin.IsAttention && spin.Fill == MotionFill.Both);
		check("the shorthand reads back what it writes", MotionAnimation.Parse(a.ToString()).ToString() == a.ToString());
		check("every preset is known by its name", MotionPresets.Names.Count >= 40 && MotionPresets.Names.All(n => MotionAnimation.Parse(n).Name == n) && MotionPresets.TryGet("fadeInUp", out _));
		check("what isn't an animation is refused", Throws<FormatException>(() => MotionAnimation.Parse("fade-sideways 1s")) && Throws<FormatException>(() => MotionAnimation.Parse("fade-in 1s 2s 3s")));
		check("a preset can't be changed", Throws<InvalidOperationException>(() => MotionPresets.FadeIn.Duration = Ms(1)) && Throws<InvalidOperationException>(() => MotionPresets.FadeIn.Keyframes[0].Opacity = 1));

		// CSS's own curves (cubic-bezier.com)
		check("the easings are CSS's", Near(MotionEasing.Ease.Evaluate(0.5), 0.8024, 0.001) && Near(MotionEasing.EaseIn.Evaluate(0.5), 0.3154, 0.001)
			&& Near(MotionEasing.EaseOut.Evaluate(0.5), 0.6846, 0.001) && Near(MotionEasing.EaseInOut.Evaluate(0.25), 0.1292, 0.001));
		check("steps() jumps where CSS does", MotionEasing.Parse("steps(4)").Evaluate(0.3) == 0.25 && MotionEasing.Parse("steps(4, start)").Evaluate(0.3) == 0.5
			&& MotionEasing.Parse("steps(3, jump-none)").Evaluate(0.5) == 0.5);
		check("a spring passes its end and settles", Enumerable.Range(0, 100).Any(i => MotionEasing.Spring(170, 8).Evaluate(i / 100.0) > 1.1) && MotionEasing.Spring().Evaluate(1) == 1);
		var transitions = MotionTransitionCollection.Parse("Opacity 200ms cubic-bezier(.2, .9, .3, 1) 50ms, BackgroundColor 1s");
		check("transitions are parsed", transitions.Count == 2 && transitions[0].Property == "Opacity" && transitions[0].Delay == Ms(50) && transitions[1].Duration == Ms(1000) && transitions[1].Easing == MotionEasing.Ease);
	}

	static bool Throws<T>(Action action) where T : Exception
	{
		try
		{
			action();
			return false;
		}
		catch (T)
		{
			return true;
		}
	}

	static void Xaml(Action<string, bool> check)
	{
		var layout = new Grid().LoadFromXaml("""
			<Grid xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
			      Motion.Enter="fade-in-up 400ms ease-out" Motion.Exit="fade-out 200ms" Motion.TransformOrigin="0.5,1" Motion.RespectReducedMotion="False"
			      Motion.Transition="Opacity 200ms ease-out, Background 150ms" Motion.Animation="spin 1s linear infinite" Motion.Trigger="Manual">
			  <Motion.Hover>
			    <MotionAnimation Duration="600ms" Iterations="infinite" Direction="Alternate" TransformOrigin="0,1" Easing="cubic-bezier(.2,.9,.3,1.4)">
			      <MotionKeyframe At="0" Scale="1" />
			      <MotionKeyframe At="0.5" Scale="1.06" Y="-10%" Easing="ease-out" />
			      <MotionKeyframe At="1" Scale="1" Rotate="2" X="4" />
			    </MotionAnimation>
			  </Motion.Hover>
			</Grid>
			""");
		check("animations are XAML attributes", Motion.GetEnter(layout) is { Name: "fade-in-up" } enter && enter.Duration == Ms(400) && Motion.GetExit(layout)?.Duration == Ms(200)
			&& Motion.GetTransition(layout)?.Count == 2 && Motion.GetTransformOrigin(layout) == new Point(0.5, 1) && !Motion.GetRespectReducedMotion(layout)
			&& Motion.GetAnimation(layout) is { IsInfinite: true } && Motion.GetTrigger(layout) == MotionTrigger.Manual);
		check("keyframes are XAML elements", Motion.GetHover(layout) is { IsInfinite: true, Direction: MotionDirection.Alternate, Keyframes.Count: 3 } hover && hover.Duration == Ms(600) && hover.TransformOrigin == new Point(0, 1)
			&& hover.Keyframes[1] is { Scale: 1.06, Y: { IsPercent: true, Value: -10 } } middle && middle.Easing == MotionEasing.EaseOut && hover.Keyframes[2] is { Rotate: 2, X.Value: 4 });
	}

	static void Frames(HeadlessApp app, Action<string, bool> check)
	{
		var box = Box();
		var (window, _) = Show(app, box);
		var motion = box.Motion();
		void At(string animation, double milliseconds)
		{
			box.AnimateAsync(animation);
			motion.Seek(Ms(milliseconds));
		}

		At("fade-in 1s linear", 250);
		check("a fade shows the opacity between its keyframes", Near(Red(app, window, 140, 140), 0.25) && box.Opacity == 1);
		At("fade-in 1s linear 500ms backwards", 100);
		check("fill backwards shows the first keyframe during the delay", Red(app, window, 140, 140) == 0);
		At("fade-in 1s linear 500ms forwards", 100);
		check("without it the element shows itself during the delay", Red(app, window, 140, 140) == 1);
		At("fade-in 1s linear 3 alternate", 1750);
		check("alternate plays every other iteration backwards", Near(Red(app, window, 140, 140), 0.25));
		At("slide-in-left 1s linear", 500);
		check("a slide moves by the element's own width", Red(app, window, 50, 140) == 0 && Red(app, window, 65, 140) == 1 && Red(app, window, 135, 140) == 1 && Red(app, window, 145, 140) == 0);
		At("zoom-in 1s linear", 1000);
		box.AnimateAsync(new MotionAnimation { Duration = Ms(1000), Fill = MotionFill.Both, Easing = MotionEasing.Linear }.Add(new MotionKeyframe(1) { ScaleX = 2, SkewY = 0 }));
		motion.Seek(Ms(500));
		check("a missing keyframe at 0 is the element's own value", Red(app, window, 85, 140) == 1 && Red(app, window, 75, 140) == 0 && Red(app, window, 140, 95) == 0);
		At("spin 1s linear", 125);
		check("a rotation turns about the middle", Red(app, window, 104, 104) == 0 && Red(app, window, 140, 90) == 1);
		box.AnimateAsync(new MotionAnimation { Duration = Ms(1000), Easing = MotionEasing.Linear, TransformOrigin = Point.Zero }.Add(new MotionKeyframe(0) { Scale = 0.5 }).Add(new MotionKeyframe(1) { Scale = 0.5 }));
		motion.Seek(Ms(500));
		check("a transform origin holds its point", Red(app, window, 104, 104) == 1 && Red(app, window, 136, 136) == 1 && Red(app, window, 144, 144) == 0);
		box.AnimateAsync(new MotionAnimation { Duration = Ms(1000), Easing = MotionEasing.Linear }.Add(new MotionKeyframe(0) { SkewX = 45 }).Add(new MotionKeyframe(1) { SkewX = 45 }));
		motion.Seek(Ms(500));
		check("a skew moves the bottom one way and the top the other", Red(app, window, 75, 110) == 1 && Red(app, window, 170, 110) == 0 && Red(app, window, 205, 170) == 1 && Red(app, window, 110, 170) == 0);
		At("flip-in-y 1s linear", 0);
		check("a flip begins edge-on", Red(app, window, 110, 140) == 0);
		box.AnimateAsync(new MotionAnimation { Duration = Ms(1000) }.Add(new MotionKeyframe(0) { RotateY = 180 }).Add(new MotionKeyframe(1) { RotateY = 180 }));
		motion.Seek(Ms(500));
		var hidden = Red(app, window, 140, 140) == 0;
		box.AnimateAsync(new MotionAnimation { Duration = Ms(1000), BackfaceVisible = true }.Add(new MotionKeyframe(0) { RotateY = 180 }).Add(new MotionKeyframe(1) { RotateY = 180 }));
		motion.Seek(Ms(500));
		check("the back shows only when it is visible", hidden && Red(app, window, 140, 140) == 1);

		box.TranslationX = 50;
		box.Opacity = 0.5;
		At("slide-in-right 1s linear", 500);
		check("the element's own transform and opacity stay below", Near(Red(app, window, 195, 140), 0.5) && Red(app, window, 185, 140) == 0 && box.TranslationX == 50);
		motion.Stop();
		check("Stop shows the element as it is", Near(Red(app, window, 155, 140), 0.5) && motion.Current is null);
		app.Application.CloseWindow(window);
		app.DoEvents();
	}

	static void EnterAndExit(HeadlessApp app, Action<string, bool> check)
	{
		var (box, below) = (Box(), new BoxView { Color = Colors.Blue, WidthRequest = Size, HeightRequest = Size, HorizontalOptions = LayoutOptions.Start });
		// (an animation that takes long enough to be seen before it moves far)
		Motion.SetEnter(box, MotionAnimation.Parse("slide-in-down 60s linear"));
		Motion.SetExit(box, MotionAnimation.Parse("fade-out 60s linear"));
		var (window, layout) = Show(app, box, below);
		check("an element enters with its window, from its first frame", box.Motion() is { IsRunning: true, Current.Name: "slide-in-down" } && Red(app, window, 140, 140) == 0 && Red(app, window, 140, 60) == 1);
		box.Motion().Stop();

		box.IsVisible = false;
		app.Screenshot(window);
		app.DoEvents();
		check("a hidden element stays, and keeps its place, while it exits", !box.IsVisible && box.Motion().IsExiting && below.Y == box.Y + Size && Red(app, window, 140, 140) > 0.9);
		var hit = ((MgView)box.Handler!.PlatformView!).Root!.HitTestWindow(new Point(140, 140));
		check("it takes no input meanwhile", hit != box.Handler!.PlatformView);
		box.Motion().Seek(Ms(60_000));
		box.Motion().Resume();
		app.WaitUntil(() => !box.Motion().IsRunning);
		app.Screenshot(window);
		app.DoEvents();
		check("it goes when its exit has played", Red(app, window, 140, 90) == 0 && below.Y == box.Y && box.Motion().Current is null);

		box.IsVisible = true;
		app.Screenshot(window);
		app.DoEvents();
		check("it enters when it is shown again", box.Motion() is { IsRunning: true, IsExiting: false, Current.Name: "slide-in-down" } && below.Y == box.Y + Size);
		box.IsVisible = false;
		app.DoEvents();
		box.IsVisible = true;
		app.Screenshot(window);
		app.DoEvents();
		check("shown while it exits, it enters", box.Motion() is { IsRunning: true, IsExiting: false } && ((MgView)box.Handler!.PlatformView!).IsVisible);
		box.Motion().Stop();

		layout.IsVisible = false;
		app.Screenshot(window);
		app.DoEvents();
		check("an element hidden with its parent goes at once", !box.Motion().IsRunning && Red(app, window, 140, 140) == 0);
		layout.IsVisible = true;
		app.Screenshot(window);
		app.DoEvents();
		check("and enters with it", box.Motion() is { IsRunning: true, Current.Name: "slide-in-down" });
		app.Application.CloseWindow(window);
		app.DoEvents();
	}

	static void Removed(HeadlessApp app, Action<string, bool> check)
	{
		var (box, below) = (Box(), new BoxView { Color = Colors.White, WidthRequest = Size, HeightRequest = Size, HorizontalOptions = LayoutOptions.Start });
		Motion.SetExit(box, MotionAnimation.Parse("fade-out 700ms steps(1)"));
		var (window, layout) = Show(app, box, below);
		app.Screenshot(window);
		layout.Remove(box);
		app.DoEvents();
		check("a removed element exits on a picture in its place", box.Handler is null || box.Parent is null && Red(app, window, 140, 140) == 1);
		check("the layout moves on meanwhile", below.Y == 100 && layout.Count == 1);
		app.WaitUntil(() => Red(app, window, 140, 140) == 0);
		check("the picture goes when the exit has played", Red(app, window, 140, 140) == 0);

		layout.Insert(0, box);
		app.Screenshot(window);
		Motion.SetExit(box, MotionAnimation.Parse("fade-out 50ms"));
		var removed = box.Motion().RemoveAsync();
		check("RemoveAsync plays the exit first", layout.Contains(box));
		app.WaitUntil(() => removed.IsCompleted);
		check("and then removes the element", removed.Result == MotionResult.Completed && !layout.Contains(box) && Red(app, window, 140, 140) == 0);

		Motion.SetExit(box, MotionAnimation.Parse("fade-out 700ms steps(1)"));
		Motion.SetEnter(box, MotionAnimation.Parse("fade-in 60s"));
		layout.Add(box);
		app.DoEvents();
		var entering = box.Motion().Current;
		layout.Remove(box);
		layout.Insert(0, box);
		app.DoEvents();
		check("an element that only changes its place neither exits nor enters", entering is not null && box.Motion().Current == entering && box.Motion().IsRunning);
		app.Application.CloseWindow(window);
		app.DoEvents();

		var items = new System.Collections.ObjectModel.ObservableCollection<string> { "a", "b" };
		var list = new CollectionView
		{
			ItemsSource = items,
			ItemTemplate = new DataTemplate(() =>
			{
				var item = new Grid { BackgroundColor = Colors.Red, HeightRequest = Size };
				Motion.SetExit(item, MotionAnimation.Parse("fade-out 700ms steps(1)"));
				return item;
			}),
		};
		window = app.Show(new ContentPage { BackgroundColor = Colors.White, Content = list });
		app.WaitUntil(() => Red(app, window, 40, 120) == 1);
		items.RemoveAt(1);
		app.DoEvents();
		app.DoEvents();
		check("a list's removed item exits", Red(app, window, 40, 120) == 1);
		app.WaitUntil(() => Red(app, window, 40, 120) == 0);
		check("and the others stay", Red(app, window, 40, 40) == 1);
		app.Application.CloseWindow(window);
		app.DoEvents();
	}

	static void Interaction(HeadlessApp app, Action<string, bool> check)
	{
		var entry = new Entry { Text = "x" };
		var card = new Grid { WidthRequest = 200, HeightRequest = Size, HorizontalOptions = LayoutOptions.Start, Children = { entry } };
		entry.VerticalOptions = LayoutOptions.End;
		Motion.SetHover(card, MotionAnimation.Parse("pulse 600ms infinite"));
		Motion.SetPress(card, MotionAnimation.Parse("shake 60s"));
		Motion.SetFocus(card, MotionAnimation.Parse("tada 60s"));
		var (window, _) = Show(app, card);
		var native = Newest();
		string? Playing() => card.Motion() is { IsRunning: true } motion ? motion.Current!.Name : null;

		native.MouseMove(150, 110);
		app.DoEvents();
		check("the pointer over an element plays its hover", Playing() == "pulse");
		native.MouseDown(150, 110);
		app.DoEvents();
		check("a press comes before the hover", Playing() == "shake");
		native.MouseUp(150, 110);
		app.DoEvents();
		check("the hover plays again after the press", Playing() == "pulse");
		entry.Focus();
		app.DoEvents();
		check("the focus in an element plays its focus, before the hover", Playing() == "tada");
		native.MouseMove(500, 400);
		app.DoEvents();
		check("and stays when the pointer leaves", Playing() == "tada");
		entry.Unfocus();
		app.DoEvents();
		check("nothing plays when nothing holds", Playing() is null);
		native.MouseMove(150, 110);
		native.MouseMove(500, 400);
		app.DoEvents();
		check("the hover ends with the pointer's way out", Playing() is null);
		app.Application.CloseWindow(window);
		app.DoEvents();
	}

	static void Transitions(HeadlessApp app, Action<string, bool> check)
	{
		var box = new Grid { BackgroundColor = Colors.White, WidthRequest = Size, HeightRequest = Size, HorizontalOptions = LayoutOptions.Start };
		Motion.SetTransition(box, MotionTransitionCollection.Parse("BackgroundColor 400ms linear, TranslationX 400ms linear 60s"));
		var source = new Label { Text = "0" };
		box.SetBinding(VisualElement.TranslationXProperty, new Binding(nameof(Label.FontSize), source: source));
		source.FontSize = 1;
		var (window, _) = Show(app, box);
		var colors = new List<double>();
		box.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(VisualElement.BackgroundColor))
				colors.Add(box.BackgroundColor.Green);
		};
		box.BackgroundColor = Colors.Red;
		// (the last value on the way may equal the new one already: there is no change to it then)
		app.WaitUntil(() => colors.Count > 3 && colors[^1] < 0.004);
		check("a changed property goes from its old value to the new one", colors.Skip(1).Any(g => g is > 0.05f and < 0.95f) && colors.Skip(1).Zip(colors.Skip(2)).All(p => p.First >= p.Second));
		check("and has the new one after it", box.BackgroundColor == Colors.Red);

		source.FontSize = 40;
		app.DoEvents();
		app.Screenshot(window);
		check("the old value holds during the delay", box.TranslationX == 1 && source.FontSize == 40);
		Motion.SetTransition(box, null);
		check("without the transition the bound value shows, and the binding is still there", box.TranslationX == 40);
		source.FontSize = 20;
		check("and follows its source", box.TranslationX == 20);

		// A value the user's side of a two-way binding would write back
		Motion.SetTransition(box, new MotionTransitionCollection([new MotionTransition(VisualElement.TranslationXProperty, Ms(60_000))]));
		box.SetBinding(VisualElement.TranslationXProperty, new Binding(nameof(Label.FontSize), BindingMode.TwoWay, source: source));
		source.FontSize = 30;
		app.DoEvents();
		app.Screenshot(window);
		check("a two-way bound property changes at once", box.TranslationX == 30 && source.FontSize == 30);
		app.Application.CloseWindow(window);
		app.DoEvents();
	}

	static void Playing(HeadlessApp app, Action<string, bool> check)
	{
		var box = Box();
		var (window, layout) = Show(app, box);
		var watch = System.Diagnostics.Stopwatch.StartNew();
		var run = box.AnimateAsync("fade-in-up 200ms");
		app.WaitUntil(() => run.IsCompleted);
		check("AnimateAsync ends with the animation", run.Result == MotionResult.Completed && watch.ElapsedMilliseconds is >= 200 and < 1500);
		var first = box.AnimateAsync("shake 60s");
		var second = box.AnimateAsync("pulse infinite");
		app.DoEvents();
		check("a new animation stops the one before", first.IsCompleted && first.Result == MotionResult.Stopped && !second.IsCompleted);
		box.Motion().Pause();
		check("Pause holds it", box.Motion() is { IsPaused: true, IsRunning: true });
		box.Motion().Resume();
		layout.Remove(box);
		app.WaitUntil(() => second.IsCompleted);
		check("an animation stops when its element leaves", second.Result == MotionResult.Stopped);
		var outside = box.AnimateAsync("fade-in 100ms");
		app.WaitUntil(() => outside.IsCompleted);
		check("one of an element in no window ends too", outside.Result == MotionResult.Completed);
		app.Application.CloseWindow(window);
		app.DoEvents();
	}

	static void ReducedMotion(HeadlessApp app, Action<string, bool> check)
	{
		var (box, free) = (Box(), Box());
		Motion.SetExit(box, MotionAnimation.Parse("slide-out-left 60s"));
		Motion.SetRespectReducedMotion(free, false);
		var (window, _) = Show(app, box, free);
		var reduced = MgAccessibilitySettings.ReduceMotion;
		MgAccessibilitySettings.ReduceMotion = true;
		try
		{
			var shake = box.AnimateAsync("shake");
			var endless = box.AnimateAsync("fade-in infinite");
			check("reduced motion skips attention seekers and endless animations", shake is { IsCompleted: true, Result: MotionResult.Skipped } && endless is { IsCompleted: true, Result: MotionResult.Skipped });
			var fade = box.AnimateAsync("fade-in-up 60s");
			box.Motion().Seek(Ms(75));
			check("others only fade, and shortly", Near(Red(app, window, 140, 140), 0.5) && Near(Red(app, window, 140, 102), 0.5));
			box.Motion().Stop();
			box.IsVisible = false;
			app.DoEvents();
			check("an exit that doesn't fade goes at once", !box.Motion().IsRunning && !((MgView)box.Handler!.PlatformView!).IsVisible);
			free.AnimateAsync("shake");
			check("RespectReducedMotion=False plays as it is", free.Motion().IsRunning);
		}
		finally
		{
			MgAccessibilitySettings.ReduceMotion = reduced;
		}
		app.Application.CloseWindow(window);
		app.DoEvents();
	}
}
