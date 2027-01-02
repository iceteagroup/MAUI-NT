using Microsoft.Maui.Dispatching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Layouts;
using MauiControls = Microsoft.Maui.Controls;

namespace Microsoft.Maui.Platform.MauiGraphics.Handlers;

/// <summary>Implemented by every Mg handler so shared mappers can reach the node.</summary>
public interface IMgViewHandler : IViewHandler
{
	MgView? Node { get; }

	/// <summary>Discards cached measurements after a change that affects natural size.</summary>
	void InvalidateNativeMeasure();
}

/// <summary>Mappers shared by all Mg handlers for the common <see cref="IView"/> properties.</summary>
public static class MgViewHandler
{
	/// <summary>
	/// Narrows measure constraints to a view's explicit size and maximum, so wrapping content measures against the
	/// size it will get (as Android's measure specs do).
	/// </summary>
	public static (double Width, double Height) ConstrainToView(IView view, double widthConstraint, double heightConstraint)
	{
		var width = Primitives.Dimension.IsExplicitSet(view.Width) ? Math.Min(view.Width, widthConstraint) : widthConstraint;
		var height = Primitives.Dimension.IsExplicitSet(view.Height) ? Math.Min(view.Height, heightConstraint) : heightConstraint;
		return (Math.Min(width, view.MaximumWidth), Math.Min(height, view.MaximumHeight));
	}

	/// <summary>The desired size of a view that measured <paramref name="size"/>: its size requests and its minimum and maximum apply.</summary>
	public static Size ApplySizeRequests(IView view, double widthConstraint, double heightConstraint, Size size) => new(
		LayoutManager.ResolveConstraints(widthConstraint, view.Width, size.Width, view.MinimumWidth, view.MaximumWidth),
		LayoutManager.ResolveConstraints(heightConstraint, view.Height, size.Height, view.MinimumHeight, view.MaximumHeight));

	public static IPropertyMapper<IView, IViewHandler> ViewMapper = new PropertyMapper<IView, IViewHandler>(ViewHandler.ViewMapper)
	{
		[nameof(IView.Background)] = MapBackground,
		// The materials (Nt): of a Border and a Button "CornerRadius" is their own, mapped there.
		["Material"] = Nt.Map,
		["CornerRadius"] = Nt.Map,
		[nameof(IView.Opacity)] = MapOpacity,
		[nameof(IView.Visibility)] = MapVisibility,
		[nameof(IView.IsEnabled)] = MapIsEnabled,
		[nameof(IView.Semantics)] = MapSemantics,
		// The older AutomationProperties (attached properties: Controls raises them by name).
		["Name"] = MapSemantics,
		["HelpText"] = MapSemantics,
		["LabeledBy"] = MapSemantics,
		["IsInAccessibleTree"] = MapSemantics,
		["ExcludedWithChildren"] = MapSemantics,
		// The backend's own accessibility attached properties (MgSemanticProperties).
		["MgLiveSetting"] = MapSemantics,
		["MgLandmark"] = MapSemantics,
		["MgSemanticRole"] = MapSemantics,
		["MgIsExpanded"] = MapSemantics,
		["MgIsRequired"] = MapSemantics,
		["MgErrorText"] = MapSemantics,
		// Keyboard Tab order (MgSemanticProperties.TabIndex / IsTabStop: MAUI 11 has no TabIndex of its own).
		["MgTabIndex"] = MapTabOrder,
		["MgIsTabStop"] = MapTabOrder,
		[nameof(IView.AutomationId)] = MapAutomationId,
		[nameof(IView.Shadow)] = MapShadow,
		[nameof(IView.InputTransparent)] = MapInputTransparent,
		[nameof(Microsoft.Maui.Controls.Page.BackgroundImageSource)] = MapBackgroundImage,
		[nameof(IView.Clip)] = MapClip,
		[nameof(IView.FlowDirection)] = MapFlowDirection,
		[nameof(IView.ZIndex)] = MapZIndex,
		[nameof(IView.TranslationX)] = MapTransform,
		[nameof(IView.TranslationY)] = MapTransform,
		[nameof(IView.Scale)] = MapTransform,
		[nameof(IView.ScaleX)] = MapTransform,
		[nameof(IView.ScaleY)] = MapTransform,
		[nameof(IView.Rotation)] = MapTransform,
		[nameof(IView.RotationX)] = MapTransform,
		[nameof(IView.RotationY)] = MapTransform,
		[nameof(IView.AnchorX)] = MapTransform,
		[nameof(IView.AnchorY)] = MapTransform,
		[nameof(IContextFlyoutElement.ContextFlyout)] = MapPointerExtras,
		[nameof(IToolTipElement.ToolTip)] = MapPointerExtras,
		// Sizes are resolved by the cross-platform layout; nothing to push to the node.
		[nameof(IView.Width)] = MapSize,
		[nameof(IView.Height)] = MapSize,
		[nameof(IView.MinimumWidth)] = MapSize,
		[nameof(IView.MinimumHeight)] = MapSize,
		[nameof(IView.MaximumWidth)] = MapSize,
		[nameof(IView.MaximumHeight)] = MapSize,
	};

	public static CommandMapper<IView, IViewHandler> ViewCommandMapper = new(ViewHandler.ViewCommandMapper)
	{
		[nameof(IView.InvalidateMeasure)] = MapInvalidateMeasure,
		[nameof(IView.Focus)] = MapFocus,
		[nameof(IView.Unfocus)] = MapUnfocus,
		// Not raised by MAUI today (its SetSemanticFocus wants a native view); here for a handler-based path.
		["SetSemanticFocus"] = MapSetSemanticFocus,
	};

	public static void MapSetSemanticFocus(IViewHandler handler, IView view, object? args)
	{
		if (Node(handler) is { Root: { } root } node)
			root.RequestSemanticFocus(node);
	}

	public static void MapTabOrder(IViewHandler handler, IView view)
	{
		if (Node(handler) is not { } node || view is not BindableObject bindable)
			return;
		node.TabIndex = MgSemanticProperties.GetTabIndex(bindable);
		node.IsTabStop = MgSemanticProperties.GetIsTabStop(bindable);
	}

	static MgView? Node(IViewHandler handler) => (handler as IMgViewHandler)?.Node;

	public static void MapBackground(IViewHandler handler, IView view)
	{
		if (Node(handler) is { } node)
			node.Background = view.Background;
	}

	public static void MapOpacity(IViewHandler handler, IView view)
	{
		if (Node(handler) is { } node)
			node.Opacity = Math.Clamp(view.Opacity, 0, 1);
	}

	public static void MapVisibility(IViewHandler handler, IView view)
	{
		if (Node(handler) is { } node)
			node.IsVisible = view.Visibility == Visibility.Visible;
	}

	public static void MapIsEnabled(IViewHandler handler, IView view)
	{
		if (Node(handler) is { } node)
			node.IsEnabled = view.IsEnabled;
	}

	public static void MapSemantics(IViewHandler handler, IView view)
	{
		if (Node(handler) is not { } node)
			return;
		var semantics = node.Semantics;
		semantics.Description = view.Semantics?.Description;
		semantics.Hint = view.Semantics?.Hint;
		semantics.HeadingLevel = (int)(view.Semantics?.HeadingLevel ?? SemanticHeadingLevel.None);
		semantics.IsHidden = false;
		semantics.IsExcluded = false;
		semantics.LabeledBy = null;
		if (view is not Microsoft.Maui.Controls.BindableObject bindable)
			return;
#pragma warning disable CS0618 // Name, HelpText and LabeledBy are obsolete but still honored on every MAUI platform.
		semantics.Description ??= Microsoft.Maui.Controls.AutomationProperties.GetName(bindable);
		semantics.Hint ??= Microsoft.Maui.Controls.AutomationProperties.GetHelpText(bindable);
		var labeledBy = Microsoft.Maui.Controls.AutomationProperties.GetLabeledBy(bindable);
#pragma warning restore CS0618
		if (labeledBy is not null)
			semantics.LabeledBy = () => labeledBy.Handler?.PlatformView as MgView;
		semantics.IsHidden = Microsoft.Maui.Controls.AutomationProperties.GetIsInAccessibleTree(bindable) == false;
		semantics.IsExcluded = Microsoft.Maui.Controls.AutomationProperties.GetExcludedWithChildren(bindable) == true;
		semantics.LiveSetting = MgSemanticProperties.GetLiveSetting(bindable);
		semantics.Landmark = MgSemanticProperties.GetLandmark(bindable) is var landmark && landmark != MgLandmark.None ? landmark : semantics.Landmark;
		semantics.RoleOverride = MgSemanticProperties.GetRole(bindable);
		semantics.Expanded = MgSemanticProperties.GetIsExpanded(bindable);
		semantics.IsRequired = MgSemanticProperties.GetIsRequired(bindable);
		semantics.ErrorText = MgSemanticProperties.GetErrorText(bindable);
	}

	public static void MapAutomationId(IViewHandler handler, IView view)
	{
		if (Node(handler) is { } node)
			node.AutomationId = view.AutomationId;
	}

	public static void MapShadow(IViewHandler handler, IView view)
	{
		if (Node(handler) is { } node)
			node.Shadow = view.Shadow;
	}

	public static void MapInputTransparent(IViewHandler handler, IView view)
	{
		if (Node(handler) is { } node)
			node.InputTransparent = view.InputTransparent;
	}

	public static void MapBackgroundImage(IViewHandler handler, IView view)
	{
		if (view is Microsoft.Maui.Controls.Page page && Node(handler) is { } node && (page.BackgroundImageSource is not null || node.BackgroundImage is not null))
			_ = LoadBackgroundImageAsync(page, node);
	}

	static async Task LoadBackgroundImageAsync(Microsoft.Maui.Controls.Page page, MgView node)
	{
		var source = page.BackgroundImageSource;
		var image = source is { IsEmpty: false } ? (await Controls.MgImages.LoadAsync(source)).Image : null;
		if (page.BackgroundImageSource == source)
			node.BackgroundImage = image;
	}

	public static void MapClip(IViewHandler handler, IView view)
	{
		if (Node(handler) is { } node)
			node.Clip = view.Clip;
	}

	public static void MapFlowDirection(IViewHandler handler, IView view)
	{
		if (Node(handler) is { } node)
			node.FlowDirection = view.FlowDirection;
	}

	public static void MapZIndex(IViewHandler handler, IView view)
	{
		if (Node(handler) is { } node)
			node.ZIndex = view.ZIndex;
	}

	public static void MapTransform(IViewHandler handler, IView view)
	{
		if (Node(handler) is not { } node)
			return;
		node.TranslationX = view.TranslationX;
		node.TranslationY = view.TranslationY;
		node.ScaleX = view.Scale * view.ScaleX;
		node.ScaleY = view.Scale * view.ScaleY;
		node.Rotation = view.Rotation;
		node.RotationX = view.RotationX;
		node.RotationY = view.RotationY;
		node.AnchorX = view.AnchorX;
		node.AnchorY = view.AnchorY;
	}

	static readonly System.Runtime.CompilerServices.ConditionalWeakTable<MgView, MgPointerExtras> Extras = new();

	/// <summary>FlyoutBase.ContextFlyout (MgContextFlyouts: long press, secondary click, keyboard) and ToolTipProperties.Text (hover).</summary>
	public static void MapPointerExtras(IViewHandler handler, IView view)
	{
		if (Node(handler) is not { } node)
			return;
		MgContextFlyouts.Register(node, view);
		var menu = MgContextFlyouts.AreEnabled ? (view as IContextFlyoutElement)?.ContextFlyout as IMenuFlyout : null;
		var tip = (view as IToolTipElement)?.ToolTip?.Content?.ToString();
		node.Semantics.HasContextMenu = menu is not null;
		// The menu's entries are custom actions too (VoiceOver's Actions rotor, TalkBack's actions menu, UIA).
		node.Semantics.ContextActions = menu is null ? [] : menu.OfType<IMenuFlyoutItem>()
			.Where(i => i.IsEnabled && i is not IMenuFlyoutSubItem && !string.IsNullOrEmpty(i.Text))
			.Select(i => (i.Text, (Action)i.Clicked))
			.ToArray();
		if (string.IsNullOrEmpty(tip))
		{
			if (Extras.TryGetValue(node, out var existing))
			{
				existing.Dispose();
				Extras.Remove(node);
			}
			return;
		}
		var extras = Extras.GetValue(node, static n => new MgPointerExtras(n));
		extras.ToolTip = tip;
	}

	static void MapSize(IViewHandler handler, IView view) => (handler as IMgViewHandler)?.InvalidateNativeMeasure();

	public static void MapInvalidateMeasure(IViewHandler handler, IView view, object? args)
	{
		(handler as IMgViewHandler)?.InvalidateNativeMeasure();
		Node(handler)?.InvalidateLayout();
	}

	public static void MapFocus(IViewHandler handler, IView view, object? args)
	{
		var node = Node(handler);
		node?.Root?.Focus(node);
		if (args is FocusRequest request)
			request.TrySetResult(node?.IsFocused ?? false);
	}

	public static void MapUnfocus(IViewHandler handler, IView view, object? args)
	{
		if (Node(handler) is { IsFocused: true } node)
			node.Root?.Focus(null);
	}
}

/// <summary>
/// Base class for handlers whose platform view is a <see cref="MgView"/>. MAUI's cross-platform layout computes
/// every frame; this class measures the node's natural content and applies frames.
/// </summary>
public abstract class MgViewHandler<TVirtualView, TPlatformView> : ViewHandler<TVirtualView, TPlatformView>, IMgViewHandler
	where TVirtualView : class, IView
	where TPlatformView : MgView
{
	readonly (double W, double H, Size Size)[] _measureCache = new (double, double, Size)[2];
	int _measureCacheCount;
	int _fontGeneration = -1;
	MgGestureManager? _gestures;
	readonly IPropertyMapper _propertyMapper;

	protected MgViewHandler(IPropertyMapper mapper, CommandMapper? commandMapper = null)
		: base(mapper, commandMapper ?? MgViewHandler.ViewCommandMapper)
	{
		_propertyMapper = mapper;
	}

	public MgView? Node => ((IElementHandler)this).PlatformView as MgView;

	/// <summary>The virtual view, or null once the handler has been disconnected.</summary>
	protected TVirtualView? CurrentView => ((IElementHandler)this).VirtualView as TVirtualView;

	public override void SetVirtualView(IView view)
	{
		InvalidateNativeMeasure();
		base.SetVirtualView(view);
	}

	public override void UpdateValue(string property)
	{
		// Disconnecting: a popup that closes with its view still changes the view's properties
		if (Node is null)
			return;
		InvalidateNativeMeasure();
		base.UpdateValue(property);
		// Mapped properties often land in plain node properties that don't invalidate (colors, strokes): repaint the
		// node so a partial frame shows the change. Properties nothing maps (IsPointerOver, IsFocused) damage nothing.
		if (_propertyMapper.GetProperty(property) is not null)
			(PlatformView as MgView)?.Invalidate();
	}

	public void InvalidateNativeMeasure() => _measureCacheCount = 0;

	protected override void ConnectHandler(TPlatformView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.VirtualView = VirtualView;
		if (VirtualView is MauiControls.VisualElement)
		{
			platformView.PointerEntered += OnPointerEntered;
			platformView.PointerExited += OnPointerExited;
			platformView.FocusChanged += OnNodeFocusChanged;
		}
		if (VirtualView is MauiControls.View view)
			_gestures = new MgGestureManager(view, platformView);
	}

	protected override void DisconnectHandler(TPlatformView platformView)
	{
		platformView.PointerEntered -= OnPointerEntered;
		platformView.PointerExited -= OnPointerExited;
		platformView.FocusChanged -= OnNodeFocusChanged;
		_gestures?.Dispose();
		_gestures = null;
		platformView.VirtualView = null;
		base.DisconnectHandler(platformView);
	}

	void OnPointerEntered(object? sender, MgPointerEventArgs e)
	{
		if (VirtualView is MauiControls.VisualElement { IsEnabled: true } ve && !IsSelected(ve))
			MauiControls.VisualStateManager.GoToState(ve, MauiControls.VisualStateManager.CommonStates.PointerOver);
	}

	void OnPointerExited(object? sender, MgPointerEventArgs e)
	{
		if (VirtualView is MauiControls.VisualElement ve && !IsSelected(ve))
		{
			MauiControls.VisualStateManager.GoToState(ve,
				!ve.IsEnabled ? MauiControls.VisualStateManager.CommonStates.Disabled
				: ve.IsFocused ? MauiControls.VisualStateManager.CommonStates.Focused
				: MauiControls.VisualStateManager.CommonStates.Normal);
		}
	}

	// A selected item owns its CommonStates state: hovering in and out must not drop it back to Normal.
	static bool IsSelected(MauiControls.VisualElement ve)
		=> MauiControls.VisualStateManager.HasVisualStateGroups(ve)
			&& MauiControls.VisualStateManager.GetVisualStateGroups(ve).Any(g =>
				g.CurrentState?.Name == MauiControls.VisualStateManager.CommonStates.Selected);

	void OnNodeFocusChanged(object? sender, bool focused)
	{
		if (CurrentView is { } view && view.IsFocused != focused)
			view.IsFocused = focused;
	}

	public override Size GetDesiredSize(double widthConstraint, double heightConstraint)
	{
		var view = VirtualView;
		if (view is null || Node is null)
			return Size.Zero;

		var (wc, hc) = MgViewHandler.ConstrainToView(view, widthConstraint, heightConstraint);
		var native = MeasureCached(wc, hc);

		return new Size(
			LayoutManager.ResolveConstraints(widthConstraint, view.Width, native.Width, view.MinimumWidth, view.MaximumWidth),
			LayoutManager.ResolveConstraints(heightConstraint, view.Height, native.Height, view.MinimumHeight, view.MaximumHeight));
	}

	Size MeasureCached(double widthConstraint, double heightConstraint)
	{
		if (_fontGeneration != MgFonts.Generation)
		{
			_fontGeneration = MgFonts.Generation;
			_measureCacheCount = 0;
		}

		for (var i = 0; i < _measureCacheCount; i++)
		{
			var entry = _measureCache[i];
			if (entry.W.Equals(widthConstraint) && entry.H.Equals(heightConstraint))
				return entry.Size;
		}

		var size = MeasureNative(widthConstraint, heightConstraint);
		_measureCache[1] = _measureCache[0];
		_measureCache[0] = (widthConstraint, heightConstraint, size);
		_measureCacheCount = Math.Min(_measureCacheCount + 1, _measureCache.Length);
		return size;
	}

	/// <summary>The node's natural size. Override for controls with a fixed or computed size.</summary>
	protected virtual Size MeasureNative(double widthConstraint, double heightConstraint)
		=> PlatformView.Measure(widthConstraint, heightConstraint);

	public override void PlatformArrange(Rect frame)
	{
		ArrangedFrame = frame;
		PlatformView.Frame = frame;
	}

	/// <summary>The last frame applied by <see cref="PlatformArrange"/>.</summary>
	protected Rect ArrangedFrame { get; private set; }

	/// <summary>Converts a child view to its node.</summary>
	protected MgView ToPlatform(IElement view)
	{
		_ = MauiContext ?? throw new InvalidOperationException("MauiContext not set.");
		return (MgView)Microsoft.Maui.Platform.ElementExtensions.ToPlatform(view, MauiContext);
	}

	/// <summary>The font manager, for sizes the app leaves unset.</summary>
	protected IFontManager? FontManager => MauiContext?.Services.GetService<IFontManager>();
}

/// <summary>A node's tooltip: hovering with the mouse shows it (context menus: <see cref="MgContextFlyouts"/>).</summary>
internal sealed class MgPointerExtras : IDisposable
{
	readonly MgView _node;
	IDispatcherTimer? _timer;
	Point _pointer;
	Controls.MgToolTip? _shown;

	public MgPointerExtras(MgView node)
	{
		_node = node;
		node.HandlesInput = true;
		node.PointerPressed += OnPressed;
		node.PointerReleased += OnReleased;
		node.PointerMoved += OnMoved;
		node.PointerEntered += OnEntered;
		node.PointerExited += OnExited;
		node.PointerCanceled += OnCanceled;
		node.Detached += OnDetached;
	}

	public string? ToolTip { get; set; }

	void OnPressed(object? sender, MgPointerEventArgs e)
	{
		_timer?.Stop();
		HideTip();
	}

	void OnReleased(object? sender, MgPointerEventArgs e) => _timer?.Stop();

	void OnMoved(object? sender, MgPointerEventArgs e) => _pointer = e.WindowPosition;

	void OnCanceled(object? sender, MgPointerEventArgs e) => _timer?.Stop();

	void OnEntered(object? sender, MgPointerEventArgs e)
	{
		_pointer = e.WindowPosition;
		if (!string.IsNullOrEmpty(ToolTip) && e.Device == MgPointerDevice.Mouse)
			Start(TimeSpan.FromMilliseconds(600), ShowTip);
	}

	void OnExited(object? sender, MgPointerEventArgs e)
	{
		_timer?.Stop();
		HideTip();
	}

	// A view that is taken out of the window under the pointer (a list that was built again) is not told that the pointer left it. The tooltip goes a
	// moment later: the window's views are being changed now.
	void OnDetached(object? sender, EventArgs e)
	{
		_timer?.Stop();
		if (_shown is not { } shown)
			return;
		_shown = null;
		Microsoft.Maui.Dispatching.Dispatcher.GetForCurrentThread()?.Dispatch(() => shown.Root?.HideOverlay(shown));
	}

	void Start(TimeSpan delay, Action action)
	{
		_timer?.Stop();
		_timer = Microsoft.Maui.Dispatching.Dispatcher.GetForCurrentThread()?.CreateTimer();
		if (_timer is null)
			return;
		_timer.Interval = delay;
		_timer.IsRepeating = false;
		_timer.Tick += (_, _) => action();
		_timer.Start();
	}

	void ShowTip()
	{
		if (string.IsNullOrEmpty(ToolTip) || _node.Root is not { } root || !_node.IsPointerOver)
			return;
		HideTip();
		_shown = new Controls.MgToolTip(ToolTip, _pointer);
		root.ShowOverlay(_shown);
	}

	void HideTip()
	{
		// (through the window the tooltip is in, which the node may have left)
		if (_shown is not null)
			_shown.Root?.HideOverlay(_shown);
		_shown = null;
	}

	public void Dispose()
	{
		_timer?.Stop();
		HideTip();
		_node.PointerPressed -= OnPressed;
		_node.PointerReleased -= OnReleased;
		_node.PointerMoved -= OnMoved;
		_node.PointerEntered -= OnEntered;
		_node.PointerExited -= OnExited;
		_node.PointerCanceled -= OnCanceled;
		_node.Detached -= OnDetached;
	}
}
