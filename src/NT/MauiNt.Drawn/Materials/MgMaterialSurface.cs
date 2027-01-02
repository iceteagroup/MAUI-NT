using System.Diagnostics;
using System.Drawing.Imaging;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>The material of one view: what it looks like now, and the brightness behind it.</summary>
sealed class MgMaterialSurface
{
	/// <summary>A GPU has to be waited for to measure, so a moving picture is not measured in every frame.</summary>
	static readonly TimeSpan MeasureInterval = TimeSpan.FromMilliseconds(40);

	static readonly TimeSpan FadeTime = TimeSpan.FromMilliseconds(160);

	// The theme's text colors that what is on the material has, and which are the material's there.
	static readonly string[] s_textOnView = [Nt.MaterialForegroundResource, "Nt.WindowForeground"];
	static readonly string[] s_textOfButton = [.. s_textOnView, "Nt.ControlForeground", "Nt.DefaultForeground"];

	readonly MgView _node;
	readonly VisualElement _view;
	long _measured;
	bool _again;
	bool _isDark;
	// How dark the glass is drawn, on its way to what it is.
	double _darkness, _from;
	TimeSpan _fadeStart;
	bool _fading;

	public MgMaterialSurface(MgView node, VisualElement view, SurfaceMaterial material)
	{
		_node = node;
		_view = view;
		Material = material;
		_isDark = Nt.GetIsMaterialDark(view);
		material.Attach(this);
		Update();
	}

	public SurfaceMaterial Material { get; }

	/// <summary>Whether the material shows, and not a solid surface.</summary>
	public bool IsActive => Nt.Shows(Material);

	/// <summary>Whether what is behind the view shows through it.</summary>
	public bool ReadsBackdrop => Material is BackdropMaterial && IsActive;

	/// <summary>How far outside its bounds the view draws and reads the picture: its blur, and its shadow (30).</summary>
	public double Reach { get; private set; }

	bool FollowsPicture => Material is BackdropMaterial { FollowsPicture: true } && IsActive;

	string[] TextKeys => _view is Button ? s_textOfButton : s_textOnView;

	/// <summary>The corners of a view without its own.</summary>
	public double CornerRadius => Nt.GetCornerRadius(_view);

	/// <summary>A property of the material changed.</summary>
	public void OnMaterialChanged()
	{
		if (_node.Material != this)
			return;
		_node.Invalidate();
		Update();
		_node.Invalidate();
	}

	/// <summary>The theme, a setting or the material changed: light or dark, and the color of what is on it.</summary>
	public void Update()
	{
		if (!IsActive)
			_isDark = MgTheme.EffectiveTheme == AppTheme.Dark;
		else if (Material is OpaqueMaterial)
			_isDark = Look(0).Surface is { IsDark: true };
		else if (Material is BackdropMaterial { Appearance: not MaterialAppearance.Automatic and var appearance })
			_isDark = appearance == MaterialAppearance.Dark;
		else if (!FollowsPicture)
			_isDark = MgTheme.EffectiveTheme == AppTheme.Dark;
		_darkness = _isDark ? 1 : 0;
		_fading = false;
		Reach = Math.Max(30, Math.Ceiling(Look(0).Margin) + 4);
		Apply();
	}

	MgMaterialLook Look(double darkness) => Material.CreateLook(darkness, Material is SoftMaterial ? Background() : default);

	/// <summary>The color of what the view lies on, which a soft material has.</summary>
	RenderColor Background()
	{
		for (var at = _view.Parent; at is not null; at = at.Parent)
		{
			if (at is VisualElement element && ((element.Background as SolidColorBrush)?.Color ?? element.BackgroundColor) is { Alpha: 1 } color)
				return color.ToRender();
		}
		return MgTheme.Current.Background;
	}

	void Apply()
	{
		SetText(IsActive ? (_isDark ? Colors.White : Colors.Black) : MgTheme.Current.OnSurface.ToMauiColor());
		Nt.SetState(_view, IsActive, _isDark);
	}

	void SetText(Color color)
	{
		foreach (var key in TextKeys)
		{
			if (!_view.Resources.TryGetValue(key, out var old) || !Equals(old, color))
				_view.Resources[key] = color;
		}
	}

	/// <summary>The view has another material now, or its own background again.</summary>
	public void Remove(bool last)
	{
		Material.Detach(this);
		_fading = false;
		if (!last)
			return;
		foreach (var key in TextKeys)
		{
			// What is on it gets the color of around the view: a removed resource tells nobody.
			if (Around(key) is { } color)
				_view.Resources[key] = color;
			_view.Resources.Remove(key);
		}
		Nt.SetState(_view, false, false);
	}

	object? Around(string key)
	{
		for (var at = _view.Parent; at is not null; at = at.Parent)
		{
			if (at is IResourcesProvider { IsResourcesCreated: true } provider && provider.Resources.TryGetValue(key, out var value))
				return value;
		}
		return Application.Current is { } application && application.Resources.TryGetValue(key, out var shared) ? shared : null;
	}

	public void Draw(MgCanvas canvas, Rect bounds, double radius)
	{
		if (bounds.Width <= 0 || bounds.Height <= 0)
			return;
		radius = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2);
		if (!IsActive)
		{
			DrawSolid(canvas, bounds, radius);
			return;
		}
		canvas.DrawMaterial(bounds.ToRenderRect(), (float)radius, Look(_darkness), NextMeasure());
	}

	static void DrawSolid(MgCanvas canvas, Rect bounds, double radius)
	{
		var theme = MgTheme.Current;
		var contrast = MgAccessibilitySettings.IncreaseContrast;
		var fill = new RenderPaint { IsAntialias = true, Color = theme.Surface.WithAlpha(255) };
		if (!contrast)
			fill.ImageFilter = RenderImageFilter.CreateDropShadow(0, 2, 5, 5, new RenderColor(0, 0, 0, 0x33));
		canvas.DrawRoundRect(MgPaints.RoundRect(bounds, radius), fill);
		var width = contrast ? 2f : 1f;
		var line = new RenderPaint { IsAntialias = true, Style = RenderPaintStyle.Stroke, StrokeWidth = width, Color = contrast ? theme.Outline : theme.Outline.WithOpacity(0.6) };
		canvas.DrawRoundRect(MgPaints.RoundRect(bounds.Inflate(-width / 2, -width / 2), Math.Max(0, radius - width / 2)), line);
	}

	/// <summary>Who wants to know the brightness behind the glass of this frame; null when nobody does.</summary>
	Action<float>? NextMeasure()
	{
		if (!FollowsPicture)
			return null;
		if (_measured != 0 && Stopwatch.GetElapsedTime(_measured) is var since && since < MeasureInterval)
		{
			// The last frame of a movement counts too.
			if (!_again && _view.Dispatcher is { } dispatcher)
			{
				_again = true;
				dispatcher.DispatchDelayed(MeasureInterval - since + TimeSpan.FromMilliseconds(5), () =>
				{
					_again = false;
					_node.Invalidate();
				});
			}
			return null;
		}
		return Measured;
	}

	bool IsDarkOver(float brightness) => GlassStyle.IsDarkOver(brightness, _isDark, ((BackdropMaterial)Material).OwnTint?.ToDrawing() ?? default);

	void Measured(float brightness)
	{
		_measured = Stopwatch.GetTimestamp();
		if (IsDarkOver(brightness) == _isDark)
			return;
		// The frame is being drawn: what changes with the glass is changed after it.
		_view.Dispatcher?.Dispatch(() =>
		{
			if (_node.Material != this || !FollowsPicture || IsDarkOver(brightness) == _isDark)
				return;
			_isDark = !_isDark;
			Apply();
			Fade();
		});
	}

	void Fade()
	{
		if (_node.Root is null || MgAccessibilitySettings.ReduceMotion)
		{
			_darkness = _isDark ? 1 : 0;
			_fading = false;
			_node.Invalidate();
			return;
		}
		_from = _darkness;
		_fadeStart = TimeSpan.MinValue;
		if (_fading)
			return;
		_fading = true;
		_node.RequestAnimationFrame(Step);
	}

	void Step(TimeSpan now)
	{
		if (!_fading)
			return;
		if (_fadeStart == TimeSpan.MinValue)
			_fadeStart = now;
		var t = Math.Clamp((now - _fadeStart) / FadeTime, 0, 1);
		_darkness = _from + ((_isDark ? 1 : 0) - _from) * t;
		_node.Invalidate();
		_fading = t < 1;
		if (_fading)
			_node.RequestAnimationFrame(Step);
	}
}
