using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

/// <summary>
/// Scrolls its content: mouse wheel and trackpad, touch drag with momentum, draggable overlay scroll bars, and
/// animated <see cref="ScrollTo"/>. Nested scroll views pass the wheel on once they can't scroll further.
/// </summary>
public class MgScrollView : MgView, IMgPageScroll
{
	public override bool HandlesPointerNatively => true;

	const double DragSlop = 8;
	const double BarThickness = 6;
	const double BarMargin = 2;

	ScrollOrientation _orientation = ScrollOrientation.Vertical;
	ScrollBarVisibility _horizontalBar = ScrollBarVisibility.Default;
	ScrollBarVisibility _verticalBar = ScrollBarVisibility.Default;
	Point _pressStart;
	Point _offsetAtPress;
	bool _dragging;
	(Point Position, TimeSpan Time)[] _samples = [];
	Vector2 _velocity;
	bool _flinging;
	TimeSpan _lastFrame;
	(Point From, Point To, TimeSpan Start, TimeSpan Duration)? _animation;
	TimeSpan _barsShownAt = TimeSpan.FromDays(-1);
	bool _barsFading;
	// The bars' opacity as of the last animation frame: drawing uses it, so a frame draws the same however often it's rendered.
	double _barOpacity;
	bool? _draggingVerticalBar;
	double _barGrab;

	public MgScrollView()
	{
		ClipsToBounds = true;
	}

	/// <summary>Raised when the scroll position changes, with the new offsets.</summary>
	public event EventHandler<Point>? Scrolled;

	/// <summary>Raised when a scroll started by <see cref="ScrollTo"/> has finished.</summary>
	public event EventHandler? ScrollFinished;

	public ScrollOrientation Orientation { get => _orientation; set { _orientation = value; Clamp(); } }
	public ScrollBarVisibility HorizontalScrollBarVisibility { get => _horizontalBar; set => Set(ref _horizontalBar, value); }
	public ScrollBarVisibility VerticalScrollBarVisibility { get => _verticalBar; set => Set(ref _verticalBar, value); }

	protected bool ScrollsHorizontally => _orientation is ScrollOrientation.Horizontal or ScrollOrientation.Both;
	protected bool ScrollsVertically => _orientation is ScrollOrientation.Vertical or ScrollOrientation.Both;

	public Point ScrollOffset => ChildrenOffset;

	/// <summary>The extent of the content: the far edges of the children. A virtualizing subclass reports its own.</summary>
	public virtual Size ContentSize
	{
		get
		{
			double right = 0, bottom = 0;
			foreach (var child in Children)
			{
				right = Math.Max(right, child.Frame.Right);
				bottom = Math.Max(bottom, child.Frame.Bottom);
			}
			return new Size(right + ContentInset.Right, bottom + ContentInset.Bottom);
		}
	}

	/// <summary>
	/// Room around the content inside the scrolled area (the safe area of a ScrollView under a system bar): the content
	/// starts clear of the bar and scrolls under it. The handler places the content past the leading insets; the
	/// trailing ones extend <see cref="ContentSize"/>.
	/// </summary>
	public Thickness ContentInset { get; set; }

	/// <summary>
	/// Clips the content to the area inside <see cref="ContentInset"/>, so it doesn't scroll under the bar: an Android
	/// ScrollView's safe-area padding (clipToPadding) rather than iOS's content inset.
	/// </summary>
	public bool ClipsToContentInset { get; set; }

	Rect InsetBounds => MgSafeArea.Inner(Bounds.Size, ContentInset);

	protected override void ClipChildren(MgCanvas canvas)
	{
		if (ClipsToContentInset && ContentInset != default)
			canvas.ClipRect(InsetBounds.ToRenderRect());
		else
			base.ClipChildren(canvas);
	}

	protected override Rect? ChildClipBounds => ClipsToContentInset && ContentInset != default ? InsetBounds : base.ChildClipBounds;

	protected double MaxX => ScrollsHorizontally ? Math.Max(0, ContentSize.Width - Width) : 0;
	protected double MaxY => ScrollsVertically ? Math.Max(0, ContentSize.Height - Height) : 0;

	/// <summary>Re-clamps the offset after the content or viewport changed size.</summary>
	public void Clamp() => SetOffset(ChildrenOffset);

	/// <summary>
	/// Scrolls at once so a rectangle in window coordinates lies inside the viewport, <paramref name="margin"/> from its
	/// edges (the top-left edge wins when it doesn't fit). Used to keep the focused text field above the on-screen keyboard.
	/// </summary>
	public void RevealRootRect(Rect rectInRoot, double margin)
	{
		var topLeft = FromRoot(rectInRoot.Location);
		var bottomRight = FromRoot(new Point(rectInRoot.Right, rectInRoot.Bottom));
		var offset = ChildrenOffset;
		double Delta(double start, double end, double viewport)
		{
			if (end + margin > viewport)
				return Math.Min(end + margin - viewport, start - margin);
			return start - margin < 0 ? start - margin : 0;
		}
		var dx = ScrollsHorizontally ? Delta(topLeft.X, bottomRight.X, Width) : 0;
		var dy = ScrollsVertically ? Delta(topLeft.Y, bottomRight.Y, Height) : 0;
		if (dx == 0 && dy == 0)
			return;
		_flinging = false;
		_animation = null;
		SetOffset(new Point(offset.X + dx, offset.Y + dy));
	}

	protected internal override MgSemanticScroll SemanticScroll
	{
		get
		{
			var offset = ChildrenOffset;
			var horizontal = !ScrollsVertically && ScrollsHorizontally;
			var position = horizontal ? offset.X : offset.Y;
			var max = horizontal ? MaxX : MaxY;
			var scroll = MgSemanticScroll.Container | (horizontal ? MgSemanticScroll.Horizontal : MgSemanticScroll.None);
			if (position < max - 0.5)
				scroll |= MgSemanticScroll.Forward;
			if (position > 0.5)
				scroll |= MgSemanticScroll.Backward;
			return scroll;
		}
	}

	/// <summary>A screen reader's page scroll: most of a viewport, so the last visible line stays in view.</summary>
	protected internal override bool SemanticScrollPage(bool forward)
	{
		var horizontal = !ScrollsVertically && ScrollsHorizontally;
		var page = (horizontal ? Width : Height) * 0.8 * (forward ? 1 : -1);
		var before = ChildrenOffset;
		ScrollTo(before.X + (horizontal ? page : 0), before.Y + (horizontal ? 0 : page), animated: false);
		return ChildrenOffset != before;
	}


	/// <summary>"Page 2 of 5" style position for assistive technology after a page scroll (1-based page, page count).</summary>
	public virtual (int Page, int Pages) PagePosition
	{
		get
		{
			var vertical = MaxY > 0;
			var viewport = vertical ? Height : Width;
			var content = vertical ? ContentSize.Height : ContentSize.Width;
			var offset = vertical ? ChildrenOffset.Y : ChildrenOffset.X;
			if (viewport <= 0)
				return (1, 1);
			var pages = Math.Max(1, (int)Math.Ceiling(content / viewport));
			var page = Math.Clamp((int)Math.Round(offset / viewport) + 1, 1, pages);
			return (page, pages);
		}
	}

	void SetOffset(Point offset)
	{
		var clamped = new Point(Math.Clamp(offset.X, 0, MaxX), Math.Clamp(offset.Y, 0, MaxY));
		if (clamped == ChildrenOffset)
			return;
		ChildrenOffset = clamped;
		ShowBars();
		Scrolled?.Invoke(this, clamped);
	}

	protected override void OnSizeChanged()
	{
		base.OnSizeChanged();
		Clamp();
	}

	/// <summary>
	/// Moves the offset without scrolling: the same content is at the new place (a looping carousel that starts over). A drag
	/// or an animation goes on from there.
	/// </summary>
	internal void MoveOffset(double dx, double dy)
	{
		Point Moved(Point p) => new(p.X + dx, p.Y + dy);
		ChildrenOffset = Moved(ChildrenOffset);
		_offsetAtPress = Moved(_offsetAtPress);
		if (_animation is { } a)
			_animation = a with { From = Moved(a.From), To = Moved(a.To) };
		Invalidate();
	}

	/// <summary>Counts the calls of <see cref="ScrollTo"/>: which one is running, for <see cref="RetargetScroll"/>.</summary>
	internal int ScrollCount { get; private set; }

	/// <summary>Gives an animated <see cref="ScrollTo"/> another end; false when it isn't running any more, or another one is.</summary>
	internal bool RetargetScroll(int scroll, Point target)
	{
		if (_animation is not { } a || scroll != ScrollCount)
			return false;
		_animation = a with { To = new Point(Math.Clamp(target.X, 0, MaxX), Math.Clamp(target.Y, 0, MaxY)) };
		return true;
	}

	/// <summary>Scrolls to an offset, animated or at once; <see cref="ScrollFinished"/> follows.</summary>
	public void ScrollTo(double x, double y, bool animated)
	{
		ScrollCount++;
		_flinging = false;
		var target = new Point(Math.Clamp(x, 0, MaxX), Math.Clamp(y, 0, MaxY));
		if (!animated || Root is null || MgAccessibilitySettings.ReduceMotion)
		{
			_animation = null;
			SetOffset(target);
			ScrollFinished?.Invoke(this, EventArgs.Empty);
			return;
		}
		_animation = (ChildrenOffset, target, TimeSpan.MinValue, TimeSpan.FromMilliseconds(250));
		RequestAnimationFrame(AnimateScroll);
	}

	void AnimateScroll(TimeSpan now)
	{
		if (_animation is not { } a)
			return;
		if (a.Start == TimeSpan.MinValue)
			_animation = a = a with { Start = now };
		var t = Math.Clamp((now - a.Start).TotalMilliseconds / a.Duration.TotalMilliseconds, 0, 1);
		var eased = 1 - Math.Pow(1 - t, 3);
		SetOffset(new Point(a.From.X + (a.To.X - a.From.X) * eased, a.From.Y + (a.To.Y - a.From.Y) * eased));
		if (t < 1)
		{
			RequestAnimationFrame(AnimateScroll);
			return;
		}
		_animation = null;
		ScrollFinished?.Invoke(this, EventArgs.Empty);
	}

	// ── Wheel ───────────────────────────────────────────────────────────────

	protected override void OnPointerWheel(MgPointerEventArgs e)
	{
		if (!AllowsUserScroll)
			return;
		var dx = e.WheelDelta.X;
		var dy = e.WheelDelta.Y;
		// A horizontal-only scroller takes the vertical wheel too.
		if (!ScrollsVertically && ScrollsHorizontally && dx == 0)
			(dx, dy) = (dy, 0);
		if (e.Modifiers.HasFlag(MgKeyModifiers.Shift) && ScrollsHorizontally && dx == 0)
			(dx, dy) = (dy, 0);

		var before = ChildrenOffset;
		_animation = null;
		_flinging = false;
		SetOffset(new Point(before.X + (ScrollsHorizontally ? dx : 0), before.Y + (ScrollsVertically ? dy : 0)));
		// Handled only when it moved: otherwise an outer scroll view gets the wheel.
		e.Handled = ChildrenOffset != before;
	}

	// ── The remote backend's page (docs/REMOTE.md, "Local scrolling") ───────

	/// <summary>The largest offsets the user can scroll to (0 on an axis it doesn't scroll).</summary>
	internal Size UserScrollRange => AllowsUserScroll ? new Size(MaxX, MaxY) : Size.Zero;

	internal virtual Point PageOffset => ChildrenOffset;

	internal virtual Size PageRange => UserScrollRange;

	internal virtual double SnapLength => 0;

	internal virtual void BeginPan()
	{
	}

	internal virtual void EndPan()
	{
	}

	Rect IMgPageScroll.ScrollViewport => ScrollViewport;
	Point IMgPageScroll.PageOffset => PageOffset;
	Size IMgPageScroll.PageRange => PageRange;
	bool IMgPageScroll.TurnsWheel => TurnsWheel;
	double IMgPageScroll.SnapLength => SnapLength;
	IEnumerable<Rect> IMgPageScroll.VisibleBars => VisibleBars;
	IEnumerable<(bool Vertical, Rect Track, Rect Thumb)> IMgPageScroll.DragBars => DragBars;
	bool IMgPageScroll.PanBy(bool vertical, double delta) => PanBy(vertical, delta);
	void IMgPageScroll.BeginPan() => BeginPan();
	void IMgPageScroll.EndPan() => EndPan();

	/// <summary>Whether the wheel turns sideways here: a horizontal-only scroller takes the vertical wheel too.</summary>
	internal bool TurnsWheel => ScrollsHorizontally && !ScrollsVertically;

	/// <summary>The visible part of the content, in window units.</summary>
	internal Rect ScrollViewport
	{
		get
		{
			var bounds = BoundsInRoot();
			if (!ClipsToContentInset || ContentInset == default)
				return bounds;
			var inner = InsetBounds;
			return new Rect(bounds.X + inner.X, bounds.Y + inner.Y, inner.Width, inner.Height);
		}
	}

	/// <summary>The thumbs of the scroll bars drawn over the content now, in window units.</summary>
	internal IEnumerable<Rect> VisibleBars
	{
		get
		{
			if (_barOpacity <= 0 && _verticalBar != ScrollBarVisibility.Always && _horizontalBar != ScrollBarVisibility.Always)
				yield break;
			var origin = BoundsInRoot().Location;
			if (ShowsVerticalBar)
				yield return VerticalThumb().Offset(origin.X, origin.Y);
			if (ShowsHorizontalBar)
				yield return HorizontalThumb().Offset(origin.X, origin.Y);
		}
	}

	/// <summary>The scroll bars a mouse drags, while they are shown, in window units.</summary>
	internal IEnumerable<(bool Vertical, Rect Track, Rect Thumb)> DragBars
	{
		get
		{
			if (!AllowsUserScroll || (_barOpacity <= 0 && _verticalBar != ScrollBarVisibility.Always && _horizontalBar != ScrollBarVisibility.Always))
				yield break;
			var origin = BoundsInRoot().Location;
			if (ShowsVerticalBar)
				yield return (true, new Rect(origin.X + Width - BarThickness - BarMargin, origin.Y + BarMargin, BarThickness, Height - 2 * BarMargin),
					VerticalThumb().Offset(origin.X, origin.Y));
			if (ShowsHorizontalBar)
				yield return (false, new Rect(origin.X + BarMargin, origin.Y + Height - BarThickness - BarMargin, Width - 2 * BarMargin, BarThickness),
					HorizontalThumb().Offset(origin.X, origin.Y));
		}
	}

	/// <summary>A finger panned the content on one axis by <paramref name="delta"/> (positive: towards the end). False at its end.</summary>
	internal bool PanBy(bool vertical, double delta)
	{
		var before = ChildrenOffset;
		_animation = null;
		_flinging = false;
		SetOffset(vertical ? new Point(before.X, before.Y + delta) : new Point(before.X + delta, before.Y));
		return ChildrenOffset != before;
	}

	// ── Drag (touch and pen) ────────────────────────────────────────────────

	/// <summary>Mouse drags scroll too (a carousel), not only touch and pen.</summary>
	public bool AllowsMouseDrag { get; set; }

	/// <summary>
	/// Whether the user can scroll: a drag, the wheel, or a scroll bar. What is inside takes its input either way, and the
	/// application can scroll (a CarouselView without IsSwipeEnabled).
	/// </summary>
	public bool AllowsUserScroll { get; set; } = true;

	bool Drags(MgPointerEventArgs e) => AllowsUserScroll && (e.Device != MgPointerDevice.Mouse || AllowsMouseDrag);

	MgPointerEventArgs? _press;
	bool _pressStopsScroll;
	bool _pressMoved;

	protected internal override void OnPreviewPointerPressed(MgPointerEventArgs e)
	{
		if (Drags(e))
			BeginDrag(e);
	}

	protected internal override bool OnInterceptPointerMoved(MgPointerEventArgs e)
	{
		if (!Drags(e) || _dragging)
			return false;
		var dx = e.WindowPosition.X - _pressStart.X;
		var dy = e.WindowPosition.Y - _pressStart.Y;
		var wants = (ScrollsVertically && MaxY > 0 && Math.Abs(dy) > DragSlop && Math.Abs(dy) >= Math.Abs(dx))
			|| (ScrollsHorizontally && MaxX > 0 && Math.Abs(dx) > DragSlop && Math.Abs(dx) >= Math.Abs(dy));
		// Nested scrolling on touch: take the drag only if this view can move that way, and a scroll view under the
		// finger inside this one can't (it keeps its own drag; at its edge the drag goes to whoever can use it, such
		// as a RefreshView's pull or this view).
		if (wants && (!CanScrollToward(dx, dy) || InnerScrollCanTake(dx, dy)))
			wants = false;
		_dragging = wants;
		return wants;
	}

	/// <summary>Another gesture on this view takes the press: it no longer scrolls.</summary>
	private protected void StopDrag() => _dragging = false;

	/// <summary>A drag across the scrolling direction, such as a horizontal one on a vertical list.</summary>
	protected internal override bool YieldsDrag(MgPointerEventArgs e)
	{
		// (once the content follows the finger, it keeps the drag)
		var scrolled = Math.Max(Math.Abs(ChildrenOffset.X - _offsetAtPress.X), Math.Abs(ChildrenOffset.Y - _offsetAtPress.Y));
		if (scrolled > DragSlop || !Drags(e))
			return false;
		var dx = Math.Abs(e.WindowPosition.X - _pressStart.X);
		var dy = Math.Abs(e.WindowPosition.Y - _pressStart.Y);
		return Math.Max(dx, dy) > DragSlop && (dx > dy ? !ScrollsHorizontally : !ScrollsVertically);
	}

	/// <summary>Whether a drag by (dx, dy) (finger movement) would move the content, along its main axis.</summary>
	bool CanScrollToward(double dx, double dy)
	{
		if (!AllowsUserScroll)
			return false;
		if (Math.Abs(dy) >= Math.Abs(dx))
			return ScrollsVertically && (dy < 0 ? ChildrenOffset.Y < MaxY - 0.5 : ChildrenOffset.Y > 0.5);
		return ScrollsHorizontally && (dx < 0 ? ChildrenOffset.X < MaxX - 0.5 : ChildrenOffset.X > 0.5);
	}

	bool InnerScrollCanTake(double dx, double dy)
	{
		for (var v = HitTest(FromRoot(_pressStart)); v is not null && v != this; v = v.Parent)
		{
			if (v is MgScrollView inner && inner.CanScrollToward(dx, dy))
				return true;
		}
		return false;
	}

	void BeginDrag(MgPointerEventArgs e)
	{
		// Called twice for a press that nothing in this view takes: while it goes down to its target, and back up
		_pressStopsScroll = _flinging || _animation is not null || (_press == e && _pressStopsScroll);
		_press = e;
		_pressMoved = false;
		_pressStart = e.WindowPosition;
		_offsetAtPress = ChildrenOffset;
		_flinging = false;
		_animation = null;
		_samples = [(e.WindowPosition, CurrentTime())];
	}

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		// The scroll bars take mouse drags.
		var bar = BarAt(e.Position);
		if (bar is not null && e.Device == MgPointerDevice.Mouse)
		{
			_draggingVerticalBar = bar;
			var thumb = bar.Value ? VerticalThumb() : HorizontalThumb();
			_barGrab = bar.Value ? e.Position.Y - thumb.Top : e.Position.X - thumb.Left;
			e.Handled = true;
			return;
		}
		if (Drags(e) && (MaxX > 0 || MaxY > 0))
		{
			BeginDrag(e);
			_dragging = true;
			e.Handled = true;
		}
	}

	protected override void OnPointerMoved(MgPointerEventArgs e)
	{
		if (_draggingVerticalBar is { } vertical)
		{
			if (vertical)
			{
				var track = Height - 2 * BarMargin - VerticalThumb().Height;
				var fraction = track <= 0 ? 0 : (e.Position.Y - _barGrab - BarMargin) / track;
				SetOffset(new Point(ChildrenOffset.X, fraction * MaxY));
			}
			else
			{
				var track = Width - 2 * BarMargin - HorizontalThumb().Width;
				var fraction = track <= 0 ? 0 : (e.Position.X - _barGrab - BarMargin) / track;
				SetOffset(new Point(fraction * MaxX, ChildrenOffset.Y));
			}
			return;
		}

		if (!_dragging)
		{
			if (e.Buttons == MgPointerButtons.None)
				UpdateBarHover(e.Position);
			return;
		}
		var dx = e.WindowPosition.X - _pressStart.X;
		var dy = e.WindowPosition.Y - _pressStart.Y;
		_pressMoved |= Math.Abs(dx) > DragSlop || Math.Abs(dy) > DragSlop;
		SetOffset(new Point(_offsetAtPress.X - (ScrollsHorizontally ? dx : 0), _offsetAtPress.Y - (ScrollsVertically ? dy : 0)));
		_samples = _samples.Append((e.WindowPosition, CurrentTime())).TakeLast(5).ToArray();
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		_draggingVerticalBar = null;
		if (!_dragging)
			return;
		_dragging = false;
		if (!_pressMoved && !_pressStopsScroll && _press?.PointerId == e.PointerId && e.Device != MgPointerDevice.Mouse)
		{
			for (var v = Parent; v is not null && !e.Handled; v = v.Parent)
				v.RaiseTappedThrough(e);
		}
		var now = CurrentTime();
		var first = _samples.FirstOrDefault();
		var elapsed = (now - first.Time).TotalSeconds;
		var velocity = _samples.Length >= 2 && elapsed > 0 && elapsed < 0.3
			? new Vector2(
				ScrollsHorizontally ? -(e.WindowPosition.X - first.Position.X) / elapsed : 0,
				ScrollsVertically ? -(e.WindowPosition.Y - first.Position.Y) / elapsed : 0)
			: Vector2.Zero;
		if (OnDragReleased(velocity))
			return;
		if (velocity != Vector2.Zero)
		{
			_velocity = velocity;
			_flinging = Math.Abs(_velocity.X) > 50 || Math.Abs(_velocity.Y) > 50;
			_lastFrame = TimeSpan.MinValue;
			if (_flinging)
				RequestAnimationFrame(Fling);
		}
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e)
	{
		_dragging = false;
		_draggingVerticalBar = null;
	}

	/// <summary>A touch drag ended with <paramref name="velocity"/> (units per second). Return true to take over (paging snaps instead of flinging).</summary>
	protected virtual bool OnDragReleased(Vector2 velocity) => false;

	/// <summary>True once a drag has moved the content, not for a press that is only held.</summary>
	internal bool ScrollsWithPress => _dragging && _pressMoved;

	/// <summary>True while a touch drag is scrolling.</summary>
	protected bool IsDragging => _dragging;

	readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

	TimeSpan CurrentTime() => _clock.Elapsed;

	void Fling(TimeSpan now)
	{
		if (!_flinging)
			return;
		// The first frame only starts the clock: with no time elapsed the offset can't change, which the check below
		// would take for having stopped (so a touch fling never moved).
		if (_lastFrame == TimeSpan.MinValue)
		{
			_lastFrame = now;
			RequestAnimationFrame(Fling);
			return;
		}
		var dt = Math.Min(0.05, (now - _lastFrame).TotalSeconds);
		_lastFrame = now;
		var before = ChildrenOffset;
		SetOffset(new Point(before.X + _velocity.X * dt, before.Y + _velocity.Y * dt));
		var decay = Math.Pow(0.05, dt); // loses 95% of its speed per second
		_velocity = new Vector2(_velocity.X * decay, _velocity.Y * decay);
		var stopped = ChildrenOffset == before || (Math.Abs(_velocity.X) < 10 && Math.Abs(_velocity.Y) < 10);
		_flinging = !stopped;
		if (_flinging)
			RequestAnimationFrame(Fling);
	}

	// ── Scroll bars ─────────────────────────────────────────────────────────

	bool _barHover;

	void UpdateBarHover(Point position)
	{
		var hover = BarAt(position) is not null;
		if (hover == _barHover)
			return;
		_barHover = hover;
		ShowBars();
	}

	void ShowBars()
	{
		_barsShownAt = CurrentTime();
		_barOpacity = BarOpacity;
		Invalidate();
		if (!_barsFading)
		{
			_barsFading = true;
			RequestAnimationFrame(FadeBars);
		}
	}

	void FadeBars(TimeSpan now)
	{
		// Repaint only while the opacity changes: not every frame the pointer rests on a bar.
		var opacity = BarOpacity;
		if (opacity != _barOpacity)
		{
			_barOpacity = opacity;
			Invalidate();
		}
		if (opacity > 0)
			RequestAnimationFrame(FadeBars);
		else
			_barsFading = false;
	}

	double BarOpacity
	{
		get
		{
			if (_barHover || _draggingVerticalBar is not null || IsPointerOver && _dragging)
				return 1;
			var since = (CurrentTime() - _barsShownAt).TotalMilliseconds;
			return since < 800 ? 1 : since < 1100 ? 1 - (since - 800) / 300 : 0;
		}
	}

	bool ShowsVerticalBar => ScrollsVertically && MaxY > 0 && _verticalBar != ScrollBarVisibility.Never;
	bool ShowsHorizontalBar => ScrollsHorizontally && MaxX > 0 && _horizontalBar != ScrollBarVisibility.Never;

	Rect VerticalThumb()
	{
		var track = Height - 2 * BarMargin;
		var content = Math.Max(ContentSize.Height, Height);
		var length = Math.Max(24, track * Height / content);
		var top = BarMargin + (MaxY <= 0 ? 0 : (track - length) * ChildrenOffset.Y / MaxY);
		return new Rect(Width - BarThickness - BarMargin, top, BarThickness, length);
	}

	Rect HorizontalThumb()
	{
		var track = Width - 2 * BarMargin;
		var content = Math.Max(ContentSize.Width, Width);
		var length = Math.Max(24, track * Width / content);
		var left = BarMargin + (MaxX <= 0 ? 0 : (track - length) * ChildrenOffset.X / MaxX);
		return new Rect(left, Height - BarThickness - BarMargin, length, BarThickness);
	}

	/// <summary>True for the vertical bar, false for the horizontal one, null for neither.</summary>
	bool? BarAt(Point p)
	{
		if (!AllowsUserScroll)
			return null;
		if (ShowsVerticalBar && p.X >= Width - BarThickness - 3 * BarMargin && p.X <= Width)
			return true;
		if (ShowsHorizontalBar && p.Y >= Height - BarThickness - 3 * BarMargin && p.Y <= Height)
			return false;
		return null;
	}

	protected override bool HitTestSelf(Point point) => true;

	protected override void OnDrawOverlay(MgCanvas canvas)
	{
		var always = (_verticalBar == ScrollBarVisibility.Always && ShowsVerticalBar) || (_horizontalBar == ScrollBarVisibility.Always && ShowsHorizontalBar);
		var opacity = always ? 1 : _barOpacity;
		if (opacity <= 0)
			return;
		var paint = new RenderPaint { IsAntialias = true, Color = MgTheme.Current.OnSurface.WithOpacity(0.4 * opacity) };
		if (ShowsVerticalBar)
		{
			var thumb = MgPaints.RoundRect(VerticalThumb(), BarThickness / 2);
			canvas.DrawRoundRect(thumb, paint);
		}
		if (ShowsHorizontalBar)
		{
			var thumb = MgPaints.RoundRect(HorizontalThumb(), BarThickness / 2);
			canvas.DrawRoundRect(thumb, paint);
		}
	}
}
