using System.ComponentModel;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using Microsoft.Maui.Platform.MauiGraphics.Text;
using MenuItem = Microsoft.Maui.Controls.MenuItem;
using SwipeItem = Microsoft.Maui.Controls.SwipeItem;
using VisualElement = Microsoft.Maui.Controls.VisualElement;

namespace Microsoft.Maui.Platform.MauiGraphics.Handlers;

/// <summary>
/// RefreshView's node: pull down past the threshold while the content is scrolled to the top (touch, pen or mouse
/// drag) to refresh; a spinner shows while refreshing.
/// </summary>
public class MgRefreshView : MgView
{
	const double Threshold = 72;
	const double MaxPull = 110;
	Point _start;
	bool _pulling;
	double _pull;
	bool _isRefreshing;
	double _angle;
	TimeSpan _last = TimeSpan.MinValue;

	public MgRefreshView()
	{
		ClipsToBounds = true;
	}

	public event EventHandler? RefreshRequested;

	public Color? RefreshColor { get; set; }

	public bool IsRefreshing
	{
		get => _isRefreshing;
		set
		{
			if (_isRefreshing == value)
				return;
			_isRefreshing = value;
			_pull = value ? Threshold : 0;
			_last = TimeSpan.MinValue;
			if (value)
				RequestAnimationFrame(Spin);
			Invalidate();
		}
	}

	protected override void OnAttached()
	{
		base.OnAttached();
		// Back in the window (a tab shown again) while it still refreshes
		_last = TimeSpan.MinValue;
		if (_isRefreshing)
			RequestAnimationFrame(Spin);
	}

	void Spin(TimeSpan now)
	{
		if (!_isRefreshing || Root is null)
			return;
		if (_last != TimeSpan.MinValue)
			_angle = (_angle + (now - _last).TotalSeconds * 360) % 360;
		_last = now;
		Invalidate();
		RequestAnimationFrame(Spin);
	}

	/// <summary>True when the scrollable content under the press is at its top (or there is none).</summary>
	bool ContentAtTop(Point windowPoint)
	{
		var hit = Root?.HitTest(Root.FromRoot(windowPoint));
		for (var v = hit; v is not null && v != this; v = v.Parent)
		{
			if (v is MgScrollView scroll)
				return scroll.ScrollOffset.Y <= 0.5;
		}
		return true;
	}

	protected internal override void OnPreviewPointerPressed(MgPointerEventArgs e)
	{
		_start = e.WindowPosition;
		_pulling = false;
	}

	protected internal override bool OnInterceptPointerMoved(MgPointerEventArgs e)
	{
		if (_isRefreshing || !IsEffectivelyEnabled)
			return false;
		var dx = e.WindowPosition.X - _start.X;
		var dy = e.WindowPosition.Y - _start.Y;
		var wants = dy > 10 && dy > Math.Abs(dx) * 1.5 && ContentAtTop(_start);
		_pulling = wants;
		return wants;
	}

	protected override void OnPointerMoved(MgPointerEventArgs e)
	{
		if (!_pulling)
			return;
		var dy = Math.Max(0, e.WindowPosition.Y - _start.Y);
		_pull = Math.Min(MaxPull, dy * 0.6);
		Invalidate();
	}

	protected override void OnPointerReleased(MgPointerEventArgs e) => EndPull();

	protected override void OnPointerCanceled(MgPointerEventArgs e) => EndPull();

	void EndPull()
	{
		if (!_pulling)
			return;
		_pulling = false;
		if (_pull >= Threshold)
		{
			IsRefreshing = true;
			RefreshRequested?.Invoke(this, EventArgs.Empty);
		}
		else
		{
			_pull = 0;
			Invalidate();
		}
	}

	// The pull indicator (a 20-unit circle with its shadow) hangs above the top edge while it slides in.
	protected override Rect PaintBounds => _pull > 0 || _isRefreshing ? new Rect(-PaintMargin, -64, Width + PaintMargin * 2, Height + 64 + PaintMargin) : base.PaintBounds;

	protected override void OnDrawOverlay(MgCanvas canvas)
	{
		if (_pull <= 0 && !_isRefreshing)
			return;
		var theme = MgTheme.Current;
		var y = (float)Math.Min(_pull, Threshold) - 24;
		var center = new RenderPoint((float)Width / 2, y);
		var paint = new RenderPaint { IsAntialias = true, Color = theme.Surface, ImageFilter = RenderImageFilter.CreateDropShadow(0, 2, 4, 4, new RenderColor(0, 0, 0, 0x40)) };
		canvas.DrawCircle(center, 20, paint);
		paint.ImageFilter = null;
		paint.Style = RenderPaintStyle.Stroke;
		paint.StrokeWidth = 3;
		paint.StrokeCap = RenderStrokeCap.Round;
		paint.Color = RefreshColor?.ToRender() ?? theme.Primary;
		var progress = _isRefreshing ? 0.75 : Math.Min(1, _pull / Threshold) * 0.8;
		var start = _isRefreshing ? (float)_angle : (float)(_pull * 3);
		var arc = new RenderPath();
		arc.AddArc(RenderRect.Create(center.X - 10, center.Y - 10, 20, 20), start, (float)(progress * 360));
		canvas.DrawPath(arc, paint);
	}
}

public class RefreshViewHandler : MgViewHandler<IRefreshView, MgRefreshView>
{
	public static IPropertyMapper<IRefreshView, RefreshViewHandler> Mapper =
		new PropertyMapper<IRefreshView, RefreshViewHandler>(MgViewHandler.ViewMapper)
		{
			[nameof(IRefreshView.Content)] = MapContent,
			[nameof(IRefreshView.IsRefreshing)] = (h, v) => h.PlatformView.IsRefreshing = v.IsRefreshing,
			[nameof(IRefreshView.RefreshColor)] = (h, v) => h.PlatformView.RefreshColor = v.RefreshColor.SolidColor(),
		};

	public RefreshViewHandler() : base(Mapper)
	{
	}

	MgView? _content;

	protected override MgRefreshView CreatePlatformView() => new();

	protected override void ConnectHandler(MgRefreshView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.RefreshRequested += OnRefreshRequested;
	}

	protected override void DisconnectHandler(MgRefreshView platformView)
	{
		platformView.RefreshRequested -= OnRefreshRequested;
		base.DisconnectHandler(platformView);
	}

	void OnRefreshRequested(object? sender, EventArgs e)
	{
		if (CurrentView is { } view)
			view.IsRefreshing = true;
	}

	public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
	{
		var (wc, hc) = MgViewHandler.ConstrainToView(VirtualView, widthConstraint, heightConstraint);
		var size = VirtualView.Content?.Measure(wc, hc) ?? Size.Zero;
		size = new Size(double.IsFinite(wc) ? wc : size.Width, double.IsFinite(hc) ? hc : size.Height);
		return MgViewHandler.ApplySizeRequests(VirtualView, widthConstraint, heightConstraint, size);
	}

	public override void PlatformArrange(Rect frame)
	{
		base.PlatformArrange(frame);
		VirtualView.Content?.Arrange(new Rect(0, 0, frame.Width, frame.Height));
	}

	static void MapContent(RefreshViewHandler handler, IRefreshView view)
	{
		var content = view.Content is { } c ? handler.ToPlatform(c) : null;
		if (handler._content == content)
			return;
		if (handler._content is not null)
			handler.PlatformView.Remove(handler._content);
		handler._content = content;
		if (content is not null)
			handler.PlatformView.Insert(0, content);
		handler.PlatformView.InvalidateLayout();
	}
}

/// <summary>
/// SwipeView's node: drag the content sideways to reveal the left or right items behind it. Reveal mode leaves them
/// open to tap; Execute mode runs the first item once the swipe passes the threshold.
/// </summary>
public class MgSwipeView : MgView
{
	public sealed class Item
	{
		public string Text = "";
		public RenderImage? Icon;
		public Color? Background;
		public Color? TextColor;
		public Color? IconColor;
		public bool IsEnabled = true;
		public MgView? Custom;
		public IView? CustomView;
		public double Width = 80;
		public required Action Invoke;
	}

	const double Slop = 8;
	Point _start;
	double _startOffset;
	bool _dragging;
	// The press is on an item, which decides itself whether the items close.
	bool _pressedItem;
	double _offset;
	TimeSpan _animationStart = TimeSpan.MinValue;
	double _animationFrom;
	double _animationTo;

	public MgSwipeView()
	{
		ClipsToBounds = true;
		Add(ItemsLayer);
		Add(ContentHost);
	}

	public MgView ItemsLayer { get; } = new RevealedLayer();
	public MgView ContentHost { get; } = new();

	public IReadOnlyList<Item> LeftItems
	{
		get => _leftItems;
		set
		{
			_leftItems = value;
			if (_offset > 0)
				UpdateOpenWidth(LeftWidth);
			UpdateContentInput();
		}
	}

	public IReadOnlyList<Item> RightItems
	{
		get => _rightItems;
		set
		{
			_rightItems = value;
			if (_offset < 0)
				UpdateOpenWidth(-RightWidth);
			UpdateContentInput();
		}
	}

	IReadOnlyList<Item> _leftItems = [];
	IReadOnlyList<Item> _rightItems = [];

	/// <summary>The items of an open side changed: it stays open, as wide as they are now.</summary>
	void UpdateOpenWidth(double offset)
	{
		if (_open && !_dragging)
			AnimateTo(offset, animated: false);
	}

	/// <summary>
	/// A swipe starts anywhere on the content, also where it has no background and nothing that takes input. An open one is
	/// this view's (see HitTestSelf), so that a tap closes it.
	/// </summary>
	void UpdateContentInput() => ContentHost.HandlesInput = _offset == 0 && _leftItems.Count + _rightItems.Count > 0;

	public bool LeftExecutes { get; set; }
	public bool RightExecutes { get; set; }

	/// <summary>The items stay open after one ran (<see cref="SwipeBehaviorOnInvoked.RemainOpen"/>).</summary>
	public bool LeftRemainsOpen { get; set; }
	public bool RightRemainsOpen { get; set; }

	public double Threshold { get; set; }

	public event EventHandler<bool>? OpenChanged;

	/// <summary>A drag of the content began, in its direction.</summary>
	public event Action<SwipeDirection>? DragStarted;

	/// <summary>The drag moved the content to an offset.</summary>
	public event Action<SwipeDirection, double>? DragMoved;

	/// <summary>The drag ended; the flag says whether it leaves the items open, or ran the first one (Execute mode).</summary>
	public event Action<SwipeDirection, bool>? DragEnded;

	/// <summary>How far the content is moved: positive reveals the left items.</summary>
	public double Offset
	{
		get => _offset;
		private set
		{
			_offset = value;
			ContentHost.TranslationX = value;
			UpdateContentInput();
			ArrangeCustomItems();
			ItemsLayer.Invalidate();
			Invalidate();
		}
	}

	/// <summary>What the moved content uncovers. The items show only there, also when the content is transparent.</summary>
	Rect RevealedBounds => _offset > 0 ? new Rect(0, 0, Math.Min(_offset, Width), Height)
		: new Rect(Math.Max(0, Width + _offset), 0, Math.Min(-_offset, Width), Height);

	/// <summary>Holds the custom items, drawn only where the content has moved away.</summary>
	sealed class RevealedLayer : MgView
	{
		protected override Rect? ChildClipBounds => (Parent as MgSwipeView)?.RevealedBounds;

		protected override void ClipChildren(MgCanvas canvas)
		{
			if (ChildClipBounds is { } bounds)
				canvas.ClipRect(bounds.ToRenderRect());
		}
	}

	double LeftWidth => LeftItems.Sum(i => i.Width);
	double RightWidth => RightItems.Sum(i => i.Width);

	// Assistive technology can't swipe a row open: its items are the row's custom actions instead (VoiceOver's
	// Actions rotor, TalkBack's actions menu), and the row reads as one item with its content's texts.

	IReadOnlyList<Item> AllItems => [.. LeftItems.Concat(RightItems).Where(i => i.IsEnabled)];

	protected internal override bool SemanticMergesDescendants => LeftItems.Count + RightItems.Count > 0;

	protected internal override void AddSemanticCustomActions(List<MgSemanticCustomAction> actions)
		=> actions.AddRange(AllItems.Select((item, i) => new MgSemanticCustomAction(i, item.Text)));

	protected internal override bool OnSemanticCustomAction(int id)
	{
		var items = AllItems;
		if (id < 0 || id >= items.Count)
			return false;
		Close(animated: false);
		items[id].Invoke();
		return true;
	}

	public void Open(bool left, bool animated = true) => AnimateTo(left ? LeftWidth : -RightWidth, animated);

	public void Close(bool animated = true) => AnimateTo(0, animated);

	void AnimateTo(double target, bool animated)
	{
		if (!animated || Root is null || MgAccessibilitySettings.ReduceMotion)
		{
			Offset = target;
			NotifyOpen();
			return;
		}
		_animationFrom = _offset;
		_animationTo = target;
		_animationStart = TimeSpan.MinValue;
		RequestAnimationFrame(Step);

		void Step(TimeSpan now)
		{
			if (_animationStart == TimeSpan.MinValue)
				_animationStart = now;
			var t = Math.Clamp((now - _animationStart).TotalMilliseconds / 180, 0, 1);
			Offset = _animationFrom + (_animationTo - _animationFrom) * (1 - Math.Pow(1 - t, 3));
			if (t < 1)
				RequestAnimationFrame(Step);
			else
				NotifyOpen();
		}
	}

	// The offset before an animation doesn't tell whether the items were open: a drag has moved it already.
	bool _open;

	void NotifyOpen()
	{
		var open = _offset != 0;
		if (open == _open)
			return;
		_open = open;
		OpenChanged?.Invoke(this, open);
	}

	protected internal override void OnPreviewPointerPressed(MgPointerEventArgs e)
	{
		_start = e.WindowPosition;
		_startOffset = _offset;
		_dragging = false;
		_pressedItem = false;
	}

	protected internal override bool OnInterceptPointerMoved(MgPointerEventArgs e)
	{
		if (_dragging || !IsEffectivelyEnabled)
			return false;
		var dx = e.WindowPosition.X - _start.X;
		var dy = e.WindowPosition.Y - _start.Y;
		var wants = Math.Abs(dx) > Slop && Math.Abs(dx) > Math.Abs(dy) * 1.5
			&& ((dx > 0 && (LeftItems.Count > 0 || _offset < 0)) || (dx < 0 && (RightItems.Count > 0 || _offset > 0)));
		_dragging = wants;
		if (wants)
		{
			_direction = dx > 0 ? SwipeDirection.Right : SwipeDirection.Left;
			DragStarted?.Invoke(_direction);
		}
		return wants;
	}

	SwipeDirection _direction;

	protected override void OnPointerMoved(MgPointerEventArgs e)
	{
		if (!_dragging)
			return;
		var dx = e.WindowPosition.X - _start.X;
		var max = LeftItems.Count > 0 ? (LeftExecutes ? Width : LeftWidth * 1.2) : 0;
		var min = RightItems.Count > 0 ? -(RightExecutes ? Width : RightWidth * 1.2) : 0;
		var offset = Math.Clamp(_startOffset + dx, min, max);
		if (offset == _offset)
			return;
		Offset = offset;
		DragMoved?.Invoke(_direction, offset);
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		if (!_dragging)
		{
			// A tap on open content closes it.
			if (_offset != 0 && e.Position.X >= 0 && !_pressedItem)
				Close();
			return;
		}
		_dragging = false;
		var threshold = Threshold > 0 ? Threshold : Width * 0.4;
		if (_offset > 0)
		{
			if (LeftExecutes && _offset >= threshold && LeftItems.Count > 0)
			{
				CloseAfterInvoke(LeftRemainsOpen);
				DragEnded?.Invoke(_direction, true);
				if (LeftItems[0].IsEnabled)
					LeftItems[0].Invoke();
			}
			else
			{
				EndDrag(_offset > LeftWidth / 2 ? LeftWidth : 0);
			}
		}
		else if (_offset < 0)
		{
			if (RightExecutes && -_offset >= threshold && RightItems.Count > 0)
			{
				CloseAfterInvoke(RightRemainsOpen);
				DragEnded?.Invoke(_direction, true);
				if (RightItems[0].IsEnabled)
					RightItems[0].Invoke();
			}
			else
			{
				EndDrag(-_offset > RightWidth / 2 ? -RightWidth : 0);
			}
		}
		else
		{
			EndDrag(0);
		}
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e)
	{
		var dragging = _dragging;
		_dragging = false;
		if (dragging)
			EndDrag(0);
		else
			AnimateTo(0, true);
	}

	/// <summary>An item runs: its side closes, or stays open as wide as its items.</summary>
	void CloseAfterInvoke(bool remainsOpen)
	{
		if (remainsOpen)
			Open(_offset > 0);
		else
			Close();
	}

	void EndDrag(double target)
	{
		AnimateTo(target, true);
		DragEnded?.Invoke(_direction, target != 0);
	}

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		// A press on a revealed item invokes it (one of the app's own views too, where nothing in the view took the press).
		if (ItemAt(e.Position) is not { } item)
			return;
		e.Handled = true;
		_pressedItem = true;
		if (!item.IsEnabled)
			return;
		CloseAfterInvoke(_offset > 0 ? LeftRemainsOpen : RightRemainsOpen);
		item.Invoke();
	}

	protected override bool HitTestSelf(Point point) => _offset != 0;

	/// <summary>The revealed items' rectangles, left items from the left edge, right items from the right edge.</summary>
	IEnumerable<(Item Item, Rect Bounds)> Layout()
	{
		if (_offset > 0)
		{
			var x = 0.0;
			var scale = Math.Max(1, _offset / Math.Max(1, LeftWidth));
			foreach (var item in LeftItems)
			{
				var w = item.Width * scale;
				yield return (item, new Rect(x, 0, w, Height));
				x += w;
			}
		}
		else if (_offset < 0)
		{
			var x = Width;
			var scale = Math.Max(1, -_offset / Math.Max(1, RightWidth));
			foreach (var item in RightItems)
			{
				var w = item.Width * scale;
				x -= w;
				yield return (item, new Rect(x, 0, w, Height));
			}
		}
	}

	Item? ItemAt(Point p)
	{
		var contentLeft = _offset;
		var contentRight = Width + _offset;
		if (p.X >= contentLeft && p.X <= contentRight)
			return null;
		return Layout().FirstOrDefault(l => l.Bounds.Contains(p)).Item;
	}

	/// <summary>Places custom SwipeItemViews (MAUI views) where they're revealed.</summary>
	public void ArrangeCustomItems()
	{
		foreach (var item in LeftItems.Concat(RightItems).Where(i => i.CustomView is not null))
		{
			var bounds = Layout().FirstOrDefault(l => l.Item == item).Bounds;
			item.Custom!.IsVisible = bounds.Width > 0;
			if (bounds.Width > 0)
			{
				item.CustomView!.Measure(bounds.Width, bounds.Height);
				item.CustomView.Arrange(bounds);
			}
		}
	}

	protected override void OnDraw(MgCanvas canvas)
	{
		if (_offset == 0)
			return;
		var theme = MgTheme.Current;
		var paint = new RenderPaint { IsAntialias = true };
		var save = canvas.Save();
		canvas.ClipRect(RevealedBounds.ToRenderRect());
		foreach (var (item, bounds) in Layout().Where(l => l.Item.Custom is null))
		{
			paint.Color = item.Background?.ToRender() ?? theme.Primary;
			canvas.DrawRect(bounds.ToRenderRect(), paint);
			var textColor = item.TextColor?.ToRender() ?? (item.Background is { } bg && bg.GetLuminosity() > 0.6 ? RenderColors.Black : RenderColors.White);
			if (!item.IsEnabled)
				textColor = textColor.WithAlpha((byte)(textColor.Alpha * DisabledOpacity));
			var text = new TextLayout(item.Text, new TextStyle { FontSize = 13, FontWeight = 600, Color = textColor }, new TextLayoutOptions { LineBreakMode = LineBreakMode.TailTruncation, MaxWidth = (float)bounds.Width - 8, Alignment = TextAlignment.Center });
			var iconHeight = item.Icon is null ? 0 : 22.0;
			var total = iconHeight + (iconHeight > 0 && item.Text.Length > 0 ? 4 : 0) + text.Size.Height;
			var y = bounds.Center.Y - total / 2;
			if (item.Icon is { } icon)
			{
				var rect = MgImages.AspectRect(Aspect.AspectFit, new Size(icon.Width, icon.Height), new Rect(bounds.Center.X - 11, y, 22, 22));
				canvas.DrawImage(icon, rect.ToRenderRect(), new RenderSamplingOptions(RenderFilterMode.Linear, RenderMipmapMode.Linear), IconPaint(item));
				y += iconHeight + 4;
			}
			text.Draw(canvas, (float)bounds.X + 4, (float)y, (float)bounds.Width - 8);
		}
		canvas.RestoreToCount(save);
	}

	const double DisabledOpacity = 0.38;

	static RenderPaint? IconPaint(Item item)
	{
		if (item.IconColor is null && item.IsEnabled)
			return null;
		var paint = new RenderPaint { IsAntialias = true };
		if (item.IconColor is { } color)
			paint.ColorFilter = RenderColorFilter.CreateBlendMode(color.ToRender(), RenderBlendMode.SrcIn);
		if (!item.IsEnabled)
			paint.Color = RenderColors.White.WithAlpha((byte)(255 * DisabledOpacity));
		return paint;
	}
}

public class SwipeViewHandler : MgViewHandler<ISwipeView, MgSwipeView>
{
	public static IPropertyMapper<ISwipeView, SwipeViewHandler> Mapper =
		new PropertyMapper<ISwipeView, SwipeViewHandler>(MgViewHandler.ViewMapper)
		{
			[nameof(ISwipeView.Content)] = MapContent,
			[nameof(ISwipeView.LeftItems)] = MapItems,
			[nameof(ISwipeView.RightItems)] = MapItems,
			[nameof(ISwipeView.Threshold)] = (h, v) => h.PlatformView.Threshold = v.Threshold,
		};

	public static CommandMapper<ISwipeView, SwipeViewHandler> CommandMapper = new(MgViewHandler.ViewCommandMapper)
	{
		[nameof(ISwipeView.RequestOpen)] = (h, _, args) =>
		{
			if (args is SwipeViewOpenRequest request)
				h.PlatformView.Open(request.OpenSwipeItem == OpenSwipeItem.LeftItems, request.Animated);
		},
		[nameof(ISwipeView.RequestClose)] = (h, _, args) => h.PlatformView.Close((args as SwipeViewCloseRequest)?.Animated ?? true),
	};

	public SwipeViewHandler() : base(Mapper, CommandMapper)
	{
	}

	MgView? _content;
	readonly List<MgView> _customNodes = new();

	protected override MgSwipeView CreatePlatformView() => new();

	protected override void ConnectHandler(MgSwipeView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.OpenChanged += OnOpenChanged;
		platformView.DragStarted += OnDragStarted;
		platformView.DragMoved += OnDragMoved;
		platformView.DragEnded += OnDragEnded;
	}

	protected override void DisconnectHandler(MgSwipeView platformView)
	{
		foreach (var (item, handler) in _watchedItems)
			item.PropertyChanged -= handler;
		_watchedItems.Clear();
		platformView.OpenChanged -= OnOpenChanged;
		platformView.DragStarted -= OnDragStarted;
		platformView.DragMoved -= OnDragMoved;
		platformView.DragEnded -= OnDragEnded;
		base.DisconnectHandler(platformView);
	}

	void OnDragStarted(SwipeDirection direction) => CurrentView?.SwipeStarted(new SwipeViewSwipeStarted(direction));

	void OnDragMoved(SwipeDirection direction, double offset) => CurrentView?.SwipeChanging(new SwipeViewSwipeChanging(direction, offset));

	void OnDragEnded(SwipeDirection direction, bool open) => CurrentView?.SwipeEnded(new SwipeViewSwipeEnded(direction, open));

	void OnOpenChanged(object? sender, bool open)
	{
		if (CurrentView is { } view)
			view.IsOpen = open;
	}

	public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
	{
		var (wc, hc) = MgViewHandler.ConstrainToView(VirtualView, widthConstraint, heightConstraint);
		var size = VirtualView.PresentedContent?.Measure(wc, hc) ?? Size.Zero;
		size = new Size(double.IsFinite(wc) ? wc : size.Width, size.Height);
		return MgViewHandler.ApplySizeRequests(VirtualView, widthConstraint, heightConstraint, size);
	}

	public override void PlatformArrange(Rect frame)
	{
		base.PlatformArrange(frame);
		PlatformView.ItemsLayer.Frame = new Rect(0, 0, frame.Width, frame.Height);
		PlatformView.ContentHost.Frame = new Rect(0, 0, frame.Width, frame.Height);
		VirtualView.PresentedContent?.Arrange(new Rect(0, 0, frame.Width, frame.Height));
		PlatformView.ArrangeCustomItems();
	}

	static void MapContent(SwipeViewHandler handler, ISwipeView view)
	{
		var content = view.PresentedContent is { } c ? handler.ToPlatform(c) : null;
		if (handler._content == content)
			return;
		if (handler._content is not null)
			handler.PlatformView.ContentHost.Remove(handler._content);
		handler._content = content;
		if (content is not null)
			handler.PlatformView.ContentHost.Add(content);
		handler.PlatformView.InvalidateLayout();
	}

	static void MapItems(SwipeViewHandler handler, ISwipeView view)
	{
		handler.ClearItems();
		var node = handler.PlatformView;
		node.LeftExecutes = view.LeftItems?.Mode == SwipeMode.Execute;
		node.RightExecutes = view.RightItems?.Mode == SwipeMode.Execute;
		node.LeftRemainsOpen = view.LeftItems?.SwipeBehaviorOnInvoked == SwipeBehaviorOnInvoked.RemainOpen;
		node.RightRemainsOpen = view.RightItems?.SwipeBehaviorOnInvoked == SwipeBehaviorOnInvoked.RemainOpen;
		node.LeftItems = handler.Items(view.LeftItems);
		node.RightItems = handler.Items(view.RightItems);
		node.InvalidateLayout();
	}

	void ClearItems()
	{
		foreach (var node in _customNodes)
			PlatformView.ItemsLayer.Remove(node);
		_customNodes.Clear();
		foreach (var (item, handler) in _watchedItems)
			item.PropertyChanged -= handler;
		_watchedItems.Clear();
	}

	readonly List<(INotifyPropertyChanged Item, PropertyChangedEventHandler Handler)> _watchedItems = new();

	void Watch(ISwipeItem item, PropertyChangedEventHandler handler)
	{
		if (item is not INotifyPropertyChanged observable)
			return;
		observable.PropertyChanged += handler;
		_watchedItems.Add((observable, handler));
	}

	/// <summary>The items that are shown. An item that changes while its SwipeView is shown is updated, or comes and goes.</summary>
	List<MgSwipeView.Item> Items(ISwipeItems? items)
	{
		var result = new List<MgSwipeView.Item>();
		if (items is null)
			return result;
		foreach (var item in items)
		{
			var captured = item;
			if (item is ISwipeItemView custom && MauiContext is not null)
			{
				var entry = new MgSwipeView.Item { IsEnabled = custom.IsEnabled, CustomView = custom, Invoke = () => captured.OnInvoked() };
				Watch(item, (_, e) =>
				{
					if (e.PropertyName == VisualElement.IsVisibleProperty.PropertyName)
						UpdateItems();
					else if (e.PropertyName == VisualElement.IsEnabledProperty.PropertyName)
						entry.IsEnabled = custom.IsEnabled;
				});
				if (custom.Visibility == Visibility.Collapsed)
					continue;
				var node = ToPlatform(custom);
				node.IsVisible = false;
				PlatformView.ItemsLayer.Add(node);
				_customNodes.Add(node);
				var size = custom.Measure(double.PositiveInfinity, double.PositiveInfinity);
				entry.Custom = node;
				entry.Width = Math.Max(60, size.Width);
				result.Add(entry);
			}
			else if (item is ISwipeItemMenuItem menu)
			{
				var entry = new MgSwipeView.Item { Invoke = () => captured.OnInvoked() };
				Watch(item, (_, e) =>
				{
					if (e.PropertyName == SwipeItem.IsVisibleProperty.PropertyName)
						UpdateItems();
					else
						Update(entry, menu, iconChanged: e.PropertyName == MenuItem.IconImageSourceProperty.PropertyName);
				});
				if (menu.Visibility != Visibility.Visible)
					continue;
				Update(entry, menu, iconChanged: true);
				result.Add(entry);
			}
		}
		return result;
	}

	void UpdateItems()
	{
		if (CurrentView is { } view)
			MapItems(this, view);
	}

	void Update(MgSwipeView.Item entry, ISwipeItemMenuItem menu, bool iconChanged)
	{
		entry.Text = menu.Text ?? "";
		entry.Background = menu.Background.SolidColor();
		entry.TextColor = (menu as ITextStyle)?.TextColor;
		entry.IconColor = (menu as ISwipeItemMenuItemIconColor)?.IconColor;
		entry.IsEnabled = menu.IsEnabled;
		if (iconChanged && menu.Source is { } source)
			_ = LoadIconAsync(entry, source);
		else if (iconChanged)
			entry.Icon = null;
		PlatformView.Invalidate();
	}

	async Task LoadIconAsync(MgSwipeView.Item item, IImageSource source)
	{
		var (image, _) = await MgImages.LoadAsync(source);
		if (CurrentView is null)
			return;
		item.Icon = image;
		PlatformView.Invalidate();
	}
}
