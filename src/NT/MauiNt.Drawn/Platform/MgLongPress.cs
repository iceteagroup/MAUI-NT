using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>
/// Raises <see cref="LongPressGestureRecognizer"/>s. The window watches its presses here rather than each view's gesture
/// manager, because whatever takes the press (a scroll view, a list item) mustn't decide whether it's a long one.
/// </summary>
/// <remarks>
/// The recognizers of the pressed view apply, else those of its nearest ancestor that has any. A press on a control in it
/// that reacts to presses itself (a button) stays the control's. The wait ends when the pointer lifts, moves farther than
/// <see cref="LongPressGestureRecognizer.AllowableMovement"/>, starts to scroll or swipe something, or a second finger
/// comes down.
/// <para>
/// A recognized press belongs to the recognizer, as with UIKit: the view that had it gets a cancel, so it doesn't tap,
/// click, select or scroll. Only a view that can still use it (a drag, pan or swipe gesture, a text box) keeps it, and
/// then doesn't tap. The states are Started, Running for moves, and Completed or Canceled at the end.
/// <see cref="LongPressGestureRecognizer.NumberOfTouchesRequired"/> isn't used, as on Android and Windows.
/// </para>
/// </remarks>
internal sealed class MgLongPress
{
	sealed class Press
	{
		public required long Id;
		public required MgView Node;
		public required View View;
		public required Point Start;
		public Point At;
		public required List<LongPressGestureRecognizer> Waiting;
		public List<LongPressGestureRecognizer> Recognized = new();
	}

	Press? _press;

	/// <summary>Whether pointer <paramref name="id"/> made a long press that hasn't ended.</summary>
	public bool IsRecognized(long id) => _press is { Recognized.Count: > 0 } press && press.Id == id;

	/// <summary>
	/// A press starts. <paramref name="recognized"/> runs before the first recognizer is raised: the window takes the press
	/// from its view there. <paramref name="handler"/> is the view that handled the press, if any.
	/// </summary>
	public void Pressed(MgPointerEventArgs e, MgView? target, MgView? handler, bool only, Action<MgPointerEventArgs> recognized)
	{
		if (!only)
		{
			// A second finger: a pinch, not a long press.
			if (_press is { Recognized.Count: 0 })
				_press = null;
			return;
		}
		_press = null;
		if (e.Device == MgPointerDevice.Mouse && e.Buttons != MgPointerButtons.Primary || e.Buttons.HasFlag(MgPointerButtons.Secondary))
			return;
		if (Find(target, handler) is not var (node, view, recognizers))
			return;
		var press = _press = new Press { Id = e.PointerId, Node = node, View = view, Start = e.WindowPosition, At = e.WindowPosition, Waiting = recognizers };
		foreach (var recognizer in recognizers.ToList())
			view.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(recognizer.MinimumPressDuration), () => Recognize(press, recognizer, e, recognized));
	}

	static (MgView Node, View View, List<LongPressGestureRecognizer> Recognizers)? Find(MgView? target, MgView? handler)
	{
		var native = false;
		for (var node = target; node is not null and not MgRoot; node = node.Parent)
		{
			native |= node == handler && node is not (Controls.MgScrollView or MgItemContainer);
			if (node.VirtualView is View { GestureRecognizers.Count: > 0 } view
				&& view.GestureRecognizers.OfType<LongPressGestureRecognizer>().ToList() is { Count: > 0 } recognizers)
				return node.IsEffectivelyEnabled ? (node, view, recognizers) : null;
			// A child that only has gestures of its own (a tap) leaves the long press to the view around it.
			if (native && node.VirtualView is { } element)
			{
				if (element is not View { GestureRecognizers.Count: > 0 })
					return null;
				native = false;
			}
		}
		return null;
	}

	void Recognize(Press press, LongPressGestureRecognizer recognizer, MgPointerEventArgs e, Action<MgPointerEventArgs> recognized)
	{
		if (_press != press || !press.Waiting.Remove(recognizer) || press.Node.Root is null || !press.Node.IsEffectivelyEnabled)
			return;
		var first = press.Recognized.Count == 0;
		press.Recognized.Add(recognizer);
		if (first)
			recognized(e);
		var position = MgGesturePositions.From(press.At);
		recognizer.SendLongPressing(press.View, GestureStatus.Started, position);
		recognizer.SendLongPressed(press.View, position);
	}

	/// <summary>The pointer moved. <paramref name="taken"/>: something scrolls, swipes or pans with it.</summary>
	public void Moved(long id, Point position, bool taken)
	{
		if (_press is not { } press || press.Id != id)
			return;
		press.At = position;
		var distance = Math.Sqrt(Math.Pow(position.X - press.Start.X, 2) + Math.Pow(position.Y - press.Start.Y, 2));
		press.Waiting.RemoveAll(r => taken || distance > r.AllowableMovement);
		Send(press, GestureStatus.Running);
	}

	/// <summary>The press ended.</summary>
	public void Ended(long id, Point? position)
	{
		if (_press is not { } press || press.Id != id)
			return;
		_press = null;
		press.At = position ?? press.At;
		Send(press, position is null ? GestureStatus.Canceled : GestureStatus.Completed);
	}

	static void Send(Press press, GestureStatus status)
	{
		foreach (var recognizer in press.Recognized.ToList())
			recognizer.SendLongPressing(press.View, status, MgGesturePositions.From(press.At));
	}
}
