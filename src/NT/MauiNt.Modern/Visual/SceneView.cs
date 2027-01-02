// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using SD = System.Drawing;

namespace MauiNt.Modern;

/// <summary>Raised when an item of a <see cref="SceneView"/>'s scene is clicked or tapped.</summary>
public sealed class SceneItemEventArgs(SD.SceneHit hit, Point position) : EventArgs
{
	/// <summary>What was clicked. In a Scene3D it is a HitTestResult3D, with the point of the surface.</summary>
	public SD.SceneHit Hit { get; } = hit;

	/// <summary>The clicked item, such as the Mesh3D of a 3D scene.</summary>
	public object Item => Hit.Item;

	/// <summary>Where the pointer was, in the control's coordinates.</summary>
	public Point Position { get; } = position;
}

/// <summary>
/// Shows a <see cref="SD.Scene"/>, such as a 3D model or a plan, that the user moves, turns and zooms with the mouse, the
/// fingers and the keys. Dragging with the left button or one finger turns a 3D scene and moves a flat one; the right or
/// the middle button, or Shift with the left one, moves both; the wheel zooms to the mouse, and two fingers move and zoom.
/// The arrow keys turn or move, + and - zoom, and Home shows the whole scene again.
/// </summary>
/// <remarks>
/// An application derives its own scene from <see cref="SD.Scene"/>. The package IceTeaGroup.SystemDrawing-NT.3D has
/// Scene3D, which reads glTF, OBJ, STL, 3MF and USDZ files. The control looks at the scene through a
/// <see cref="SceneView.View"/> of its own, so that one scene can be in several controls. It does not dispose the scene.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
/// var view = new SceneView { Scene = Scene3D.Load("chair.glb"), HeightRequest = 360 };
/// view.ItemClicked += (s, e) => status.Text = ((Mesh3D)e.Item).Name;
/// ]]>
/// </code>
/// </example>
[Category("Modern")]
[ToolboxItem(true)]
public partial class SceneView : ModernView, IMgDrawableViewSource
{
	public static readonly BindableProperty SceneProperty = Prop<SceneView, SD.Scene?>(nameof(Scene), null, changed: static (view, _, scene) => view.ShowScene(scene));
	public static readonly BindableProperty AllowTurnProperty = Prop<SceneView, bool>(nameof(AllowTurn), true, changed: static (view, _, _) => view.ApplyAllowed());
	public static readonly BindableProperty AllowPanProperty = Prop<SceneView, bool>(nameof(AllowPan), true, changed: static (view, _, _) => view.ApplyAllowed());
	public static readonly BindableProperty AllowZoomProperty = Prop<SceneView, bool>(nameof(AllowZoom), true, changed: static (view, _, _) => view.ApplyAllowed());

	const int MouseId = -1;

	// What one step of a wheel scrolls, in the units of MgPointerEventArgs.WheelDelta.
	const double WheelStep = 48;

	SD.Scene.View? _view;
	SD.Bitmap? _bitmap;
	RenderImage? _image;
	double _imageScale;
	bool _imageIsOld;
	MgPointerButtons _button;
	object? _frame;
	TimeSpan? _frameAt;

	public SceneView() => Loaded += (_, _) => RequestFrame();

	/// <summary>Gets or sets the scene. After the application changed the scene itself, it calls <see cref="SD.Scene.Invalidate"/>.</summary>
	public SD.Scene? Scene { get => (SD.Scene?)GetValue(SceneProperty); set => SetValue(SceneProperty, value); }

	/// <summary>Gets or sets whether the user can turn the scene.</summary>
	public bool AllowTurn { get => (bool)GetValue(AllowTurnProperty); set => SetValue(AllowTurnProperty, value); }

	/// <summary>Gets or sets whether the user can move the scene sideways.</summary>
	public bool AllowPan { get => (bool)GetValue(AllowPanProperty); set => SetValue(AllowPanProperty, value); }

	/// <summary>Gets or sets whether the user can make the scene larger and smaller.</summary>
	public bool AllowZoom { get => (bool)GetValue(AllowZoomProperty); set => SetValue(AllowZoomProperty, value); }

	/// <summary>
	/// Gets how the control looks at the scene, or null without a scene. That of a Scene3D is a Scene3D.View, with the
	/// camera and the animation. Another <see cref="Scene"/> gets another view, and the control disposes the one before.
	/// </summary>
	public SD.Scene.View? View => _view;

	/// <summary>Raised when the user clicks or taps an item of the scene.</summary>
	public event EventHandler<SceneItemEventArgs>? ItemClicked;

	/// <summary>Raised when the scene was moved, turned or zoomed.</summary>
	public event EventHandler? ViewMoved;

	/// <summary>Shows the whole scene, as at first.</summary>
	public void ResetView() => _view?.ResetView();

	/// <summary>What is at a place of the control, or null. In a Scene3D it is a HitTestResult3D, with the point of the surface.</summary>
	public SD.SceneHit? HitTest(Point point) => _view?.HitTest(ToDrawing(point));

	protected override bool TracksHover => false;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) =>
		new(double.IsInfinity(widthConstraint) ? 320 : widthConstraint, double.IsInfinity(heightConstraint) || HeightRequest < 0 ? 240 : heightConstraint);

	static SD.PointF ToDrawing(Point point) => new((float)point.X, (float)point.Y);

	void ShowScene(SD.Scene? scene)
	{
		if (_view is { } old)
		{
			old.Invalidated -= OnViewInvalidated;
			old.Moved -= OnViewMoved;
			old.Dispose();
			_view = null;
		}
		_button = MgPointerButtons.None;
		_image = null;
		if (scene is not null)
		{
			_view = scene.CreateView();
			ApplyAllowed();
			_view.Invalidated += OnViewInvalidated;
			_view.Moved += OnViewMoved;
		}
		else
		{
			_bitmap?.Dispose();
			_bitmap = null;
		}
		RequestFrame();
	}

	void ApplyAllowed()
	{
		if (_view is { } view)
			(view.AllowTurn, view.AllowPan, view.AllowZoom) = (AllowTurn, AllowPan, AllowZoom);
	}

	void OnViewInvalidated(object? sender, EventArgs e)
	{
		_imageIsOld = true;
		Invalidate();
		RequestFrame();
	}

	void OnViewMoved(object? sender, EventArgs e) => ViewMoved?.Invoke(this, EventArgs.Empty);

	// ── Drawing ─

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		if (_view is null)
			return;
		var node = Handler?.PlatformView as MgView;
		var scale = node?.Root?.Host.Scale is double s and > 0 ? s : 1;
		var (width, height) = (Math.Max(1, (int)Math.Ceiling((bounds.Width * scale) - 0.01)), Math.Max(1, (int)Math.Ceiling((bounds.Height * scale) - 0.01)));
		if (_image is null || _imageIsOld || _imageScale != scale || _image.Width != width || _image.Height != height)
		{
			_imageIsOld = false;
			DrawScene(_view, bounds, width, height, scale);
			_imageScale = scale;
			RequestFrame();
		}
		var at = Snap(node, scale);
		canvas.DrawImage(new MgGraphicsImage(_image), (float)at.X, (float)at.Y, (float)(width / scale), (float)(height / scale));
	}

	/// <summary>The control's corner on a whole pixel of the screen, so that the picture stays sharp.</summary>
	static Point Snap(MgView? node, double scale)
	{
		if (node is not { Root: not null })
			return Point.Zero;
		Point start = node.ToRoot(Point.Zero), other = node.ToRoot(new Point(1, 1));

		// Not when the control is turned or drawn larger.
		return Math.Abs(other.X - start.X - 1) > 0.001 || Math.Abs(other.Y - start.Y - 1) > 0.001
			? Point.Zero
			: new Point((Math.Round(start.X * scale) / scale) - start.X, (Math.Round(start.Y * scale) / scale) - start.Y);
	}

	/// <summary>Draws the scene with one pixel of the bitmap for each of the screen.</summary>
	[MemberNotNull(nameof(_image))]
	void DrawScene(SD.Scene.View view, RectF bounds, int width, int height, double scale)
	{
		if (_bitmap is null || _bitmap.Width != width || _bitmap.Height != height)
		{
			_bitmap?.Dispose();
			_bitmap = new SD.Bitmap(width, height, SD.Imaging.PixelFormat.Format32bppPArgb);
		}
		using (var graphics = SD.Graphics.FromImage(_bitmap))
		{
			graphics.Clear(SD.Color.Transparent);
			graphics.TextRenderingHint = SD.Text.TextRenderingHint.AntiAlias;
			graphics.ScaleTransform((float)scale, (float)scale);
			view.Draw(graphics, new SD.RectangleF(0, 0, bounds.Width, bounds.Height));
		}

		// Frame after frame into the same image, as a video does.
		if (_image is null || _image.Width != width || _image.Height != height)
			_image = RenderImage.FromPixels(width, height, new byte[width * height * 4]);
		MarkupImages.CopyPixels(_bitmap, _image.Bitmap!.Pixels);
		_image.PixelsChanged();
	}

	// Movements (inertia, animations) need frames; they are requested only while there are some.
	void RequestFrame()
	{
		if (_frame is not null || _view?.NeedsFrames != true || Handler?.PlatformView is not MgView { Root: not null } node)
			return;
		var frame = _frame = new object();
		node.RequestAnimationFrame(now =>
		{
			if (_frame != frame)
				return;
			_frame = null;
			var seconds = _frameAt is { } last ? (float)Math.Clamp((now - last).TotalSeconds, 0, 0.25) : 0;
			_frameAt = now;
			_view?.Advance(seconds);
			RequestFrame();
			if (_frame is null)
				_frameAt = null;
		});
	}

	// ── Pointer and keyboard ─

	MgDrawableView IMgDrawableViewSource.CreateDrawableView() => new Node(this);

	void OnPointerPressed(MgPointerEventArgs e)
	{
		if (_view is null)
			return;
		if (e.Device == MgPointerDevice.Touch)
		{
			_view.PointerPressed(IdOf(e), ToDrawing(e.Position));
			return;
		}

		// With a menu, the right button is the menu's.
		var pan = e.Buttons == MgPointerButtons.Middle
			|| (e.Buttons == MgPointerButtons.Secondary && FlyoutBase.GetContextFlyout(this) is null)
			|| (e.Buttons == MgPointerButtons.Primary && e.Modifiers.HasFlag(MgKeyModifiers.Shift));
		if (_button == MgPointerButtons.None && (pan || e.Buttons == MgPointerButtons.Primary))
		{
			_button = e.Buttons;
			_view.PointerPressed(MouseId, ToDrawing(e.Position), pan);
		}
	}

	void OnPointerReleased(MgPointerEventArgs e)
	{
		var touch = e.Device == MgPointerDevice.Touch;
		if (!touch && e.Buttons != _button)
			return;
		_button = touch ? _button : MgPointerButtons.None;
		if (_view?.PointerReleased(touch ? IdOf(e) : MouseId, ToDrawing(e.Position)) == true && (touch || e.Buttons == MgPointerButtons.Primary))
			ClickItem(e.Position);
	}

	void OnPointerCanceled()
	{
		_button = MgPointerButtons.None;
		_view?.PointersCanceled();
	}

	static int IdOf(MgPointerEventArgs e) => e.Device == MgPointerDevice.Touch ? unchecked((int)e.PointerId) & int.MaxValue : MouseId;

	void ClickItem(Point point)
	{
		if (HitTest(point) is { } hit)
			ItemClicked?.Invoke(this, new SceneItemEventArgs(hit, point));
	}

	bool OnKey(MgKeyEventArgs e)
	{
		SD.SceneKey? key = e.Key switch
		{
			"ArrowLeft" => SD.SceneKey.Left,
			"ArrowRight" => SD.SceneKey.Right,
			"ArrowUp" => SD.SceneKey.Up,
			"ArrowDown" => SD.SceneKey.Down,
			"+" or "=" => SD.SceneKey.ZoomIn,
			"-" => SD.SceneKey.ZoomOut,
			"Home" => SD.SceneKey.Home,
			_ => null,
		};
		return key is { } pressed && (e.Modifiers & ~MgKeyModifiers.Shift) == 0 && _view?.KeyPressed(pressed, e.Shift) == true;
	}

	/// <summary>The node of the scene: every button, all fingers, the wheel and the keys.</summary>
	sealed class Node : MgDrawableView
	{
		readonly SceneView _owner;

		internal Node(SceneView owner)
		{
			_owner = owner;
			IsFocusable = true;
			Semantics.Role = MgSemanticRole.Image;
			PointerPressed += (_, e) => owner.OnPointerPressed(e);
			PointerMoved += (_, e) => owner._view?.PointerMoved(IdOf(e), ToDrawing(e.Position));
			PointerReleased += (_, e) => owner.OnPointerReleased(e);
			PointerCanceled += (_, _) => owner.OnPointerCanceled();
			PointerWheel += (_, e) =>
			{
				if (IsEffectivelyEnabled && e.WheelDelta.Y != 0 && owner._view?.Wheel((float)(-e.WheelDelta.Y / WheelStep), ToDrawing(e.Position)) == true)
					e.Handled = true;
			};
			KeyDown += (_, e) =>
			{
				if (IsEffectivelyEnabled && owner.OnKey(e))
					e.Handled = true;
			};
		}

		// The fingers are the scene's: nothing around it scrolls.
		protected internal override bool KeepsDrag => _owner._view is not null && (_owner.AllowTurn || _owner.AllowPan || _owner.AllowZoom);

		protected internal override string? SemanticText => ModernText.Scene;
	}

	// ── Automation ─

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("turn", "Turns the scene, as dragging does (only a scene that turns, such as a 3D one).", Param("right", typeof(double), "The degrees to the right.", required: false), Param("down", typeof(double), "The degrees down.", required: false));
		yield return Action("pan", "Moves the scene sideways.", Param("x", typeof(double), "The units to the right.", required: false), Param("y", typeof(double), "The units down.", required: false));
		yield return Action("zoom", "Makes the scene larger or smaller around its middle.", Param("factor", typeof(double), "How much larger it gets: 2 is twice as large, 0.5 half."));
		yield return Action("reset_view", "Shows the whole scene, as the Home key does.");
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		float Number(string name, float fallback) => arguments.GetValueOrDefault(name) is { } v ? Convert.ToSingle(v, CultureInfo.InvariantCulture) : fallback;
		var view = _view ?? throw new AutomationException("the control has no scene");
		switch (action)
		{
			case "turn":
				view.Turn(Number("right", 0), Number("down", 0));
				return null;
			case "pan":
				view.Pan(Number("x", 0), Number("y", 0));
				return null;
			case "zoom":
				var factor = Number("factor", 1);
				if (!(factor > 0) || float.IsInfinity(factor))
					throw new AutomationException($"the factor {factor} is not positive");
				view.Zoom(factor);
				return null;
			case "reset_view":
				view.ResetView();
				return null;
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}
}
