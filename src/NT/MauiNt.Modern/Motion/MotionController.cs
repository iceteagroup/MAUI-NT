// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

/// <summary>
/// The Motion state of one element (<c>element.Motion()</c>): plays its animations, wires the triggers of the
/// <see cref="Motion"/> attached properties, and controls the running animation (<see cref="Stop"/>,
/// <see cref="Pause"/>, <see cref="Resume"/>, <see cref="Seek"/>). One animation runs at a time: a new one replaces it.
/// </summary>
public sealed class MotionController
{
	static readonly TimeSpan s_settle = TimeSpan.FromMilliseconds(150);
	static readonly TimeSpan s_reducedFade = TimeSpan.FromMilliseconds(150);
	static readonly ConditionalWeakTable<MotionAnimation, MotionAnimation> s_reducedFades = new();
	static readonly ConditionalWeakTable<MotionAnimation, MotionAnimation> s_instants = new();

	readonly VisualElement _element;
	readonly MotionTransitions _transitions;
	MgView? _node;
	Run? _current;

	// The way back from an interaction that ended: no animation of the element's any more (Current is null)
	Run? _settling;

	// The frame asked for (a window that closed never draws the one it was asked for)
	object? _frame;

	bool _wasVisible;
	(MgRoot Root, long Pointer)? _press;
	bool _focused;

	// Taken out of the window and not (yet) put back: views are taken out and put in again to change their order
	object? _leaving;
	MgRoot? _root;
	(MgGhost Ghost, MgView Parent)? _ghost;

	// Its exit has played: it leaves without playing it again
	bool _exited;
	bool _hiding;

	MotionController(VisualElement element)
	{
		_element = element;
		_transitions = new MotionTransitions(element);
		element.HandlerChanged += (_, _) => Connect();
		element.PropertyChanged += OnPropertyChanged;
		Connect();
	}

	internal static MotionController For(VisualElement element)
	{
		if (element.GetValue(Motion.ControllerProperty) is not MotionController controller)
		{
			controller = new MotionController(element);
			element.SetValue(Motion.ControllerProperty, controller);
		}
		return controller;
	}

	/// <summary>Gets the element.</summary>
	public VisualElement Element => _element;

	/// <summary>Gets the animation running or holding its end state (fill forwards), or null.</summary>
	public MotionAnimation? Current => _current?.Animation;

	/// <summary>Gets whether an animation is playing (not ended; paused counts).</summary>
	public bool IsRunning => _current is { Ended: false };

	/// <summary>Gets whether the running animation is paused.</summary>
	public bool IsPaused => _current is { Paused: true };

	/// <summary>Gets whether the element is playing its exit animation.</summary>
	public bool IsExiting => _current is { Ended: false, IsExit: true };

	/// <summary>Plays an animation (see <see cref="MotionExtensions.AnimateAsync(VisualElement, MotionAnimation)"/>).</summary>
	public Task<MotionResult> Play(MotionAnimation animation)
	{
		ArgumentNullException.ThrowIfNull(animation);
		return Start(animation, MotionTrigger.Manual);
	}

	/// <summary>Plays the element's <see cref="Motion.AnimationProperty"/>.</summary>
	public Task<MotionResult> Play() =>
		Motion.GetAnimation(_element) is { } animation ? Start(animation, MotionTrigger.Manual) : Task.FromResult(MotionResult.Skipped);

	/// <summary>
	/// Plays the element's exit animation (<see cref="Motion.ExitProperty"/>, or a Hidden/Unloaded
	/// <see cref="Motion.AnimationProperty"/>) and completes when it ends. The element keeps the exit's last frame
	/// until <see cref="Stop"/> or another animation; hide or remove it meanwhile.
	/// </summary>
	public Task<MotionResult> ExitAsync() =>
		ExitAnimation is { } exit ? Start(exit, MotionTrigger.Hidden) : Task.FromResult(MotionResult.Skipped);

	/// <summary>
	/// Plays the exit animation, then removes the element from its parent (a layout's children, the content of a page, a
	/// <see cref="ContentView"/>, a <see cref="Border"/> or a <see cref="ScrollView"/>).
	/// </summary>
	public async Task<MotionResult> RemoveAsync()
	{
		var result = await ExitAsync();
		if (_element.Dispatcher is { IsDispatchRequired: true } dispatcher)
			await dispatcher.DispatchAsync(RemoveNow);
		else
			RemoveNow();
		return result;
	}

	void RemoveNow()
	{
		_exited = true;
		if (_element is View view)
		{
			switch (_element.Parent)
			{
				case Layout layout:
					layout.Children.Remove(view);
					break;
				case ContentView content when content.Content == view:
					content.Content = null;
					break;
				case Border border when border.Content == view:
					border.Content = null;
					break;
				case ScrollView scroll when scroll.Content == view:
					scroll.Content = null;
					break;
				case ContentPage page when page.Content == view:
					page.Content = null;
					break;
			}
		}
		Leave(_leaving);
		_exited = false;
		Stop();
	}

	/// <summary>Stops the animation; the element shows its own values again.</summary>
	public void Stop()
	{
		_settling = null;
		if (_current is { } run)
		{
			_current = null;
			Finish(run, MotionResult.Stopped);
			EndExit(run);
		}
		Show(null);
	}

	/// <summary>Pauses the animation.</summary>
	public void Pause()
	{
		if (_current is { Ended: false, Paused: false } run)
		{
			run.Position = run.PositionAt(Now);
			run.Paused = true;
		}
	}

	/// <summary>Resumes a paused animation.</summary>
	public void Resume()
	{
		if (_current is { Paused: true } run)
		{
			run.Paused = run.Ended = false;
			run.Start = Now - run.Position;
			RequestFrame();
			Watch(run);
		}
	}

	/// <summary>
	/// Pauses the animation at <paramref name="time"/> after its start (delay included) and shows that frame: scrubbing,
	/// and deterministic frames in tests. <see cref="Resume"/> continues from there (also after the animation ended).
	/// </summary>
	public void Seek(TimeSpan time)
	{
		if (_current is { } run)
		{
			run.Position = time;
			run.Paused = true;
			Show(run);
		}
	}

	// ── The element's node and window ───────────────────────────────────────

	void Connect()
	{
		var node = _element.Handler?.PlatformView as MgView;
		if (node == _node)
			return;
		if (_node is { } old)
		{
			old.Attached -= OnAttached;
			old.Detached -= OnDetached;
			old.VisibleChanged -= OnVisibleChanged;
			old.PointerEntered -= OnPointerEntered;
			old.PointerExited -= OnPointerExited;
			old.PointerPressed -= OnPointerPressed;
			old.PreviewPointerPressed -= OnPointerPressed;
			old.FocusMoved -= OnFocusMoved;
			old.Motion = null;
			// (a view that is taken out loses its handler, and gets another when it is put back)
			if (old.Root is not null)
				OnDetached(old, EventArgs.Empty);
		}
		_node = node;
		if (node is null)
			return;
		node.Attached += OnAttached;
		node.Detached += OnDetached;
		node.VisibleChanged += OnVisibleChanged;
		node.PointerEntered += OnPointerEntered;
		node.PointerExited += OnPointerExited;
		node.PointerPressed += OnPointerPressed;
		node.PreviewPointerPressed += OnPointerPressed;
		node.FocusMoved += OnFocusMoved;
		OnAnimationsChanged();
		if (node.Root is not null)
			OnAttached(node, EventArgs.Empty);
	}

	internal void SetTransitions(MotionTransitionCollection? transitions) => _transitions.Set(transitions, _node?.Root is not null);

	internal void OnAnimationsChanged()
	{
		MgMotionInterop.SetKeepsShown(_element, ExitAnimation is null ? null : KeepsShown);
		// A layout without a background lets the pointer through: it takes it to be hovered or pressed
		if (_node is { HandlesInput: false } node && (Slot(Motion.HoverProperty, MotionTrigger.Hover) ?? Slot(Motion.PressProperty, MotionTrigger.Press)) is not null)
			node.HandlesInput = true;
	}

	// Animations for the triggers.
	MotionAnimation? Slot(BindableProperty property, params ReadOnlySpan<MotionTrigger> triggers)
	{
		if (_element.GetValue(property) is MotionAnimation animation)
			return animation;
		return Motion.GetAnimation(_element) is { } any && triggers.Contains(Motion.GetTrigger(_element)) ? any : null;
	}

	MotionAnimation? ExitAnimation => Slot(Motion.ExitProperty, MotionTrigger.Unloaded, MotionTrigger.Hidden);

	void OnAttached(object? sender, EventArgs e)
	{
		_root = _node!.Root;
		if (_leaving is not null)
		{
			// Put back at once
			_leaving = null;
			_ghost = null;
			_node.IsExiting = _current is { IsExit: true };
			Show(_current ?? _settling);
			_frame = null;
			RequestFrame();
			return;
		}
		_exited = false;
		_frame = null;
		_transitions.Attach();
		_focused = HasFocus;
		if (_node!.IsVisible && !_wasVisible)
		{
			_wasVisible = true;
			if (Slot(Motion.EnterProperty, MotionTrigger.Loaded) is { } enter)
				Start(enter, MotionTrigger.Loaded);
		}
		RequestFrame();
	}

	void OnDetached(object? sender, EventArgs e)
	{
		if (_leaving is not null || sender is not MgView node)
			return;
		var leaving = _leaving = new object();
		_ghost = !_exited && !(_current is { IsExit: true }) && Motion.GetExitOnRemove(_element)
			&& ExitAnimation is { IsInfinite: false } exit && Reduce(Frozen(exit), MotionTrigger.Unloaded).Animation is not null
			? MgGhost.Create(node) : null;

		// Before the next frame (the picture of it is there with no frame between), or soon where none comes (a closed window)
		_root?.BeforePaint(() => Leave(leaving));
		_root = null;
		_element.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(100), () => Leave(leaving));
	}

	void Leave(object? leaving)
	{
		if (leaving is null || _leaving != leaving)
			return;
		_leaving = null;
		if (_ghost is { } ghost && ghost.Parent.Root is not null && ExitAnimation is { } exit)
			GhostRun.Start(ghost.Ghost, ghost.Parent, Reduce(Frozen(exit), MotionTrigger.Unloaded).Animation, Motion.GetTransformOrigin(_element));
		_ghost = null;
		_exited = false;
		_focused = false;
		EndPress();
		_wasVisible = false;
		_transitions.Detach();
		Stop();
	}

	void OnVisibleChanged(object? sender, EventArgs e)
	{
		if (_node is not { Root: not null } node || node.IsVisible == _wasVisible)
			return;
		_wasVisible = node.IsVisible;
		if (node.IsVisible)
		{
			if (Slot(Motion.EnterProperty, MotionTrigger.Visible) is { } enter)
				Start(enter, MotionTrigger.Visible);
		}
		else if (_current is { } run && (Rank(run.Trigger) > 0 || run is { IsExit: true, Ended: true }))
		{
			// (after ExitAsync: it is not to come back as the exit left it)
			EndPress();
			Stop();
		}
	}

	/// <summary>The element itself is being hidden: whether it stays shown for its exit.</summary>
	bool KeepsShown()
	{
		if (_hiding)
			return false;
		if (_current is { Ended: false, KeepVisible: true })
			return true;
		if (_node is not { Root: not null, IsVisible: true } || _exited || _current is { IsExit: true } || ExitAnimation is not { IsInfinite: false } exit)
			return false;
		Start(exit, MotionTrigger.Hidden, keepVisible: true);
		return _current is { Ended: false, KeepVisible: true };
	}

	void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		// Shown again while its exit plays: it never was hidden, so nothing else tells
		if (e.PropertyName == nameof(VisualElement.IsVisible) && _element.IsVisible && _current is { Ended: false, KeepVisible: true })
		{
			if (Slot(Motion.EnterProperty, MotionTrigger.Visible) is { } enter)
				Start(enter, MotionTrigger.Visible);
			else
				Stop();
		}
	}

	// ── Interaction ─────────────────────────────────────────────────────────

	void OnPointerEntered(object? sender, MgPointerEventArgs e) => Interact(MotionTrigger.Hover, Motion.HoverProperty);

	void OnPointerExited(object? sender, MgPointerEventArgs e)
	{
		var pressed = EndPress();
		Settle(MotionTrigger.Hover);
		if (pressed)
			Settle(MotionTrigger.Press);
		ResumeInteraction();
	}

	void OnPointerPressed(object? sender, MgPointerEventArgs e)
	{
		if (_press is not null || e.Buttons != MgPointerButtons.Primary || _node is not { Root: { } root } || Slot(Motion.PressProperty, MotionTrigger.Press) is null)
			return;
		// The release goes to the view that took the press, which may be one inside or around this one
		_press = (root, e.PointerId);
		root.PressEnded += OnPressEnded;
		Interact(MotionTrigger.Press, Motion.PressProperty);
	}

	bool EndPress()
	{
		if (_press is not { } press)
			return false;
		press.Root.PressEnded -= OnPressEnded;
		_press = null;
		return true;
	}

	void OnPressEnded(long pointer)
	{
		if (_press is not { } press || press.Pointer != pointer)
			return;
		EndPress();
		Settle(MotionTrigger.Press);
		ResumeInteraction();
	}

	bool HasFocus => _node is { Root.FocusedView: { } focused } node && (focused == node || node.IsAncestorOf(focused));

	void OnFocusMoved(object? sender, EventArgs e)
	{
		var focused = HasFocus;
		if (focused == _focused)
			return;
		_focused = focused;
		if (focused)
		{
			Interact(MotionTrigger.Focus, Motion.FocusProperty);
			return;
		}
		Settle(MotionTrigger.Focus);
		ResumeInteraction();
	}

	// Interaction triggers rank press, focus, hover: a lower one does not replace a higher one that plays.
	static int Rank(MotionTrigger trigger) => trigger switch
	{
		MotionTrigger.Press => 3,
		MotionTrigger.Focus => 2,
		MotionTrigger.Hover => 1,
		_ => 0,
	};

	void Interact(MotionTrigger trigger, BindableProperty property)
	{
		if (Slot(property, trigger) is not { } animation || IsBusy || !_element.IsEnabled)
			return;
		if (_current is { Ended: false } running && Rank(running.Trigger) > Rank(trigger))
			return;
		Start(animation, trigger);
	}

	// When an interaction ends, an endless animation of a state that still holds plays again (focus, then hover).
	void ResumeInteraction()
	{
		if (_current is { Ended: false } || IsBusy)
			return;
		if (_focused && Slot(Motion.FocusProperty, MotionTrigger.Focus) is { IsInfinite: true } focus)
			Start(focus, MotionTrigger.Focus);
		else if (_node is { IsPointerOver: true } && Slot(Motion.HoverProperty, MotionTrigger.Hover) is { IsInfinite: true } hover)
			Start(hover, MotionTrigger.Hover);
	}

	// An enter or exit plays: interaction animations wait.
	bool IsBusy => _current is { Ended: false, Trigger: MotionTrigger.Loaded or MotionTrigger.Visible or MotionTrigger.Hidden or MotionTrigger.Unloaded };

	/// <summary>Ends an interaction animation smoothly: what the element shows eases back to its own values.</summary>
	void Settle(MotionTrigger trigger)
	{
		if (_current is not { } run || run.Trigger != trigger || _node is not { } node)
			return;
		if (Motion.IsReducedFor(_element) || node.Motion is not { } shown)
		{
			Stop();
			return;
		}

		// One keyframe, what is shown now: the rest is the element's own, as in CSS
		var back = new MotionAnimation { Duration = s_settle, Easing = MotionEasing.EaseOut, TransformOrigin = shown.Origin, BackfaceVisible = shown.BackfaceVisible };
		back.Add(new MotionKeyframe(0)
		{
			Opacity = shown.Opacity,
			X = shown.X + shown.RelativeX * node.Width,
			Y = shown.Y + shown.RelativeY * node.Height,
			ScaleX = shown.ScaleX,
			ScaleY = shown.ScaleY,
			Rotate = shown.Rotate,
			SkewX = shown.SkewX,
			SkewY = shown.SkewY,
			RotateX = shown.RotateX,
			RotateY = shown.RotateY,
		});
		back.Freeze();
		_current = null;
		_settling = new Run(back, back, trigger, shown.Origin);
		RequestFrame();
		Finish(run, MotionResult.Stopped);
	}

	// ── Reduced motion ──────────────────────────────────────────────────────

	/// <summary>
	/// What plays under reduced motion: nothing for interaction triggers, attention seekers and endless animations;
	/// a short fade of the opacity keyframes for the others; their end state at once when they have no opacity.
	/// </summary>
	(MotionAnimation? Animation, MotionResult Result) Reduce(MotionAnimation animation, MotionTrigger trigger)
	{
		if (!Motion.IsReducedFor(_element))
			return (animation, MotionResult.Completed);
		if (trigger is MotionTrigger.Hover or MotionTrigger.Press or MotionTrigger.Focus || animation.IsAttention || animation.IsInfinite)
			return (null, MotionResult.Skipped);
		if (MotionPlan.For(animation).Animates(MotionChannel.Opacity))
			return (s_reducedFades.GetValue(animation, ReducedFade), MotionResult.Completed);
		if (trigger is MotionTrigger.Hidden or MotionTrigger.Unloaded || animation.Fill is MotionFill.None or MotionFill.Backwards)
			return (null, MotionResult.Skipped);
		return (s_instants.GetValue(animation, static a => a.With(TimeSpan.Zero, MotionEasing.Linear, TimeSpan.Zero, 1)), MotionResult.Skipped);
	}

	static MotionAnimation ReducedFade(MotionAnimation animation)
	{
		var fade = new MotionAnimation
		{
			Name = animation.Name,
			Duration = animation.Duration < s_reducedFade ? animation.Duration : s_reducedFade,
			Easing = MotionEasing.Linear,
			Direction = animation.Direction is MotionDirection.Reverse or MotionDirection.AlternateReverse ? MotionDirection.Reverse : MotionDirection.Normal,
			Fill = MotionFill.Both,
		};
		foreach (var k in animation.Keyframes)
		{
			if (k.Opacity is { } opacity)
				fade.Add(new MotionKeyframe(k.At) { Opacity = opacity });
		}
		fade.Freeze();
		return fade;
	}

	// ── Playing ─────────────────────────────────────────────────────────────

	static TimeSpan Now => Stopwatch.GetElapsedTime(0);

	// What plays is a snapshot: later changes of the animation apply to its next run.
	static MotionAnimation Frozen(MotionAnimation animation) => animation.IsFrozen ? animation : animation.With();

	/// <summary>Starts an animation, replacing the running one.</summary>
	Task<MotionResult> Start(MotionAnimation animation, MotionTrigger trigger, bool keepVisible = false)
	{
		var (played, result) = Reduce(Frozen(animation), trigger);
		if (played is null)
			return Task.FromResult(MotionResult.Skipped);

		var previous = _current;
		var run = new Run(animation, played, trigger, played.TransformOrigin ?? Motion.GetTransformOrigin(_element)) { KeepVisible = keepVisible, ResultWhenDone = result };
		_settling = null;
		_current = run;
		if (run.IsExit)
		{
			if (_node is { } node)
				node.IsExiting = true;
			if (HasFocus)
				_node!.Root!.Focus(null);
		}
		Show(run);
		RequestFrame();
		Watch(run);
		if (previous is not null)
		{
			Finish(previous, MotionResult.Stopped);
			if (!run.IsExit || previous.KeepVisible)
				EndExit(previous);
		}
		return run.Completion.Task;
	}

	/// <summary>
	/// The run also ends where no frames are drawn (a minimized window, an element that isn't in one), so that nobody waits
	/// for it forever.
	/// </summary>
	void Watch(Run run)
	{
		if (run.Played.IsInfinite || _element.Dispatcher is not { } dispatcher)
			return;
		var left = run.Played.TotalDuration - run.PositionAt(Now) + TimeSpan.FromMilliseconds(250);
		dispatcher.DispatchDelayed(left, () =>
		{
			if (_current != run || run.Ended || run.Paused)
				return;
			run.Start ??= run.Created;
			if (!Tick(run))
				Watch(run);
		});
	}

	void RequestFrame()
	{
		if (_frame is not null || _node is not { Root: not null } node || !(_settling is not null || _current is { Ended: false, Paused: false }))
			return;
		var frame = _frame = new object();
		node.RequestAnimationFrame(_ =>
		{
			if (_frame != frame)
				return;
			_frame = null;
			if (_current is { Ended: false, Paused: false } run)
			{
				run.Start ??= Now;
				Tick(run);
			}
			else if (_settling is { } settling)
			{
				settling.Start ??= Now;
				if (settling.PositionAt(Now) >= settling.Played.TotalDuration)
					_settling = null;
				Show(_settling);
			}
			RequestFrame();
		});
	}

	/// <summary>Shows the run as it is now; true when it ended.</summary>
	bool Tick(Run run)
	{
		run.Position = run.PositionAt(Now);
		if (run.Position < run.Played.TotalDuration)
		{
			Show(run);
			return false;
		}

		// An exit holds its last frame until Stop; one that hid the element lets go as the element is hidden.
		var holds = run.IsExit ? !run.KeepVisible : run.Played.Fill is MotionFill.Forwards or MotionFill.Both;
		run.Ended = true;
		if (holds)
			Show(run);
		else
		{
			_current = null;
			EndExit(run);
			if (_current is null)
				Show(null);
		}
		run.Completion.TrySetResult(run.ResultWhenDone);
		return true;
	}

	void Show(Run? run)
	{
		if (_node is not { } node)
			return;
		if (run is null)
		{
			node.Motion = null;
			return;
		}
		// (what an exit holds after its end is its last frame, whatever its fill)
		var plan = MotionPlan.For(run.Played);
		var frame = plan.FrameAt(run.Position, node.Opacity, run.Origin);
		if (frame is null && run.IsExit && run.Position >= run.Played.TotalDuration)
			frame = plan.FrameAt(run.Position - TimeSpan.FromTicks(1), node.Opacity, run.Origin);
		node.Motion = frame;
	}

	static void Finish(Run run, MotionResult result)
	{
		if (run.Ended)
			return;
		run.Ended = true;
		run.Completion.TrySetResult(result);
	}

	/// <summary>An exit is over, played or not: the element takes input again, and its own IsVisible applies.</summary>
	void EndExit(Run run)
	{
		if (!run.IsExit)
			return;
		if (_node is { } node && _current is not { IsExit: true })
			node.IsExiting = false;
		if (run.KeepVisible)
		{
			_hiding = true;
			MgMotionInterop.UpdateVisibility(_element);
			_hiding = false;
		}
	}

	sealed class Run(MotionAnimation animation, MotionAnimation played, MotionTrigger trigger, Point origin)
	{
		public readonly MotionAnimation Animation = animation;
		public readonly MotionAnimation Played = played;
		public readonly MotionTrigger Trigger = trigger;
		public readonly Point Origin = origin;
		public readonly TimeSpan Created = Now;
		public readonly TaskCompletionSource<MotionResult> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
		public bool KeepVisible;
		public MotionResult ResultWhenDone;
		public bool Ended;
		public bool Paused;

		/// <summary>When it was drawn first, moved back by what it had played when it was resumed.</summary>
		public TimeSpan? Start;

		/// <summary>The time after the start that is shown.</summary>
		public TimeSpan Position;

		public bool IsExit => Trigger is MotionTrigger.Hidden or MotionTrigger.Unloaded;

		public TimeSpan PositionAt(TimeSpan now) => Paused || Start is not { } start ? Position : now - start;
	}

	/// <summary>The exit of an element that was removed, on a picture of it.</summary>
	static class GhostRun
	{
		public static void Start(MgGhost ghost, MgView parent, MotionAnimation? exit, Point origin)
		{
			if (exit is null)
				return;
			var plan = MotionPlan.For(exit);
			var own = ghost.Opacity;
			TimeSpan? start = null;
			void Next(TimeSpan _)
			{
				start ??= Now;
				var position = Now - start.Value;
				if (position >= exit.TotalDuration || ghost.Root is null)
				{
					parent.RemoveGhost(ghost);
					return;
				}
				ghost.Motion = plan.FrameAt(position, own, exit.TransformOrigin ?? origin);
				ghost.RequestAnimationFrame(Next);
			}
			ghost.Motion = plan.FrameAt(TimeSpan.Zero, own, exit.TransformOrigin ?? origin);
			parent.AddGhost(ghost);
			ghost.RequestAnimationFrame(Next);
		}
	}
}
