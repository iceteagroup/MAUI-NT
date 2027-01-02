using System.Diagnostics;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Handlers;

namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>What a view that floats over the content is made of (<see cref="MgGlass.MaterialProperty"/>).</summary>
public enum MgGlassMaterial
{
	/// <summary>The view draws its own background.</summary>
	None,

	/// <summary>Clear glass for toolbars and buttons: it turns dark over something dark and light over something bright.</summary>
	Bar,

	/// <summary>Thicker, frosted glass for panels and sheets with text: light or dark with the theme.</summary>
	Sheet,
}

/// <summary>Whether glass is light or dark (<see cref="MgGlass.AppearanceProperty"/>).</summary>
public enum MgGlassAppearance
{
	/// <summary>A bar follows what is behind it, a sheet the theme.</summary>
	Automatic,
	Light,
	Dark,
}

/// <summary>
/// Glass for views that float over the content: it blurs and bends what is behind them. An attached property makes a
/// Border, a Button or a layout of glass in place of its background
/// (<c>MgGlass.SetMaterial(bar, MgGlassMaterial.Bar)</c>). Glass shows when the theme has it (<see cref="MgTheme.Glass"/>:
/// the metric <c>Glass</c> of a theme, on in the iOS theme); otherwise, and under the system's reduced transparency and
/// increased contrast, and where <see cref="PreferSolid"/> asks for it, the same view is a solid surface.
/// </summary>
/// <remarks>
/// What is on the glass reads its color from the dynamic resource <see cref="ForegroundResource"/>, which every glass
/// view sets for its content: black or white with the glass, or the theme's text color on a solid surface.
/// </remarks>
public static class MgGlass
{
	/// <summary>The key of the color for text and symbols on glass, in the resources of each glass view.</summary>
	public const string ForegroundResource = "Nt.GlassForeground";

	public static readonly BindableProperty MaterialProperty =
		BindableProperty.CreateAttached("MgGlassMaterial", typeof(MgGlassMaterial), typeof(MgGlass), MgGlassMaterial.None);

	public static readonly BindableProperty AppearanceProperty =
		BindableProperty.CreateAttached("MgGlassAppearance", typeof(MgGlassAppearance), typeof(MgGlass), MgGlassAppearance.Automatic);

	static readonly BindablePropertyKey IsDarkPropertyKey =
		BindableProperty.CreateAttachedReadOnly("MgGlassIsDark", typeof(bool), typeof(MgGlass), false);

	/// <summary>Whether the surface is dark now, so that what is on it has to be light.</summary>
	public static readonly BindableProperty IsDarkProperty = IsDarkPropertyKey.BindableProperty;

	static bool s_preferSolid;

	public static MgGlassMaterial GetMaterial(BindableObject view) => (MgGlassMaterial)view.GetValue(MaterialProperty);
	public static void SetMaterial(BindableObject view, MgGlassMaterial value) => view.SetValue(MaterialProperty, value);

	public static MgGlassAppearance GetAppearance(BindableObject view) => (MgGlassAppearance)view.GetValue(AppearanceProperty);
	public static void SetAppearance(BindableObject view, MgGlassAppearance value) => view.SetValue(AppearanceProperty, value);

	public static bool GetIsDark(BindableObject view) => (bool)view.GetValue(IsDarkProperty);

	/// <summary>
	/// Draws solid surfaces although the theme has glass. On by default over a remote connection, where everything that
	/// moves behind glass has to be sent again with the glass. Set on the UI thread.
	/// </summary>
	public static bool PreferSolid
	{
		get => s_preferSolid;
		set
		{
			if (s_preferSolid == value)
				return;
			s_preferSolid = value;
			MgTheme.RaiseChanged();
		}
	}

	/// <summary>Whether glass views show glass now, and not a solid surface.</summary>
	public static bool IsActive => MgTheme.Current.Glass && !s_preferSolid && !MgAccessibilitySettings.ReduceTransparency && !MgAccessibilitySettings.IncreaseContrast;

	/// <summary>The brightness (0 to 1) a bar turns dark below, and light above; between the two it stays as it is, so it does not flicker.</summary>
	internal const float DarkBelow = 0.36f, LightAbove = 0.5f;

	internal static bool IsDarkOver(float brightness, bool isDark) => isDark ? brightness < LightAbove : brightness < DarkBelow;

	internal static void SetIsDark(BindableObject view, bool value) => view.SetValue(IsDarkPropertyKey, value);

	internal static void Map(IViewHandler handler, IView view)
	{
		if (handler is not IMgViewHandler { Node: { } node } || view is not VisualElement element)
			return;
		var material = GetMaterial(element);
		if (material == MgGlassMaterial.None)
		{
			if (node.Glass is null)
				return;
			node.Glass = null;
			element.Resources.Remove(ForegroundResource);
			SetIsDark(element, false);
			return;
		}
		if (node.Glass is { } glass && glass.Material == material && glass.Appearance == GetAppearance(element))
			return;
		node.Glass = new MgGlassSurface(node, element, material, GetAppearance(element), GetIsDark(element));
	}
}

/// <summary>The glass of one view: what it looks like now, and the brightness behind it.</summary>
sealed class MgGlassSurface
{
	/// <summary>A GPU has to be waited for to measure, so a moving picture is not measured in every frame.</summary>
	static readonly TimeSpan MeasureInterval = TimeSpan.FromMilliseconds(40);

	static readonly TimeSpan FadeTime = TimeSpan.FromMilliseconds(160);

	readonly MgView _node;
	readonly VisualElement _view;
	long _measured;
	bool _again;
	bool _isDark;
	// How dark the glass is drawn, on its way to what it is.
	double _darkness, _from;
	TimeSpan _fadeStart;
	bool _fading;

	public MgGlassSurface(MgView node, VisualElement view, MgGlassMaterial material, MgGlassAppearance appearance, bool isDark)
	{
		_node = node;
		_view = view;
		Material = material;
		Appearance = appearance;
		_isDark = isDark;
		Update();
	}

	public MgGlassMaterial Material { get; }

	public MgGlassAppearance Appearance { get; }

	/// <summary>How far outside its bounds the view draws and reads the picture.</summary>
	public double Reach => Material == MgGlassMaterial.Sheet ? 42 : 30;

	bool FollowsPicture => Material == MgGlassMaterial.Bar && Appearance == MgGlassAppearance.Automatic && MgGlass.IsActive;

	/// <summary>The theme, a setting or the brightness changed: light or dark, and the color on the glass.</summary>
	public void Update()
	{
		if (!MgGlass.IsActive)
			_isDark = MgTheme.EffectiveTheme == AppTheme.Dark;
		else if (Appearance != MgGlassAppearance.Automatic)
			_isDark = Appearance == MgGlassAppearance.Dark;
		else if (Material == MgGlassMaterial.Sheet)
			_isDark = MgTheme.EffectiveTheme == AppTheme.Dark;
		_darkness = _isDark ? 1 : 0;
		_fading = false;
		Apply();
	}

	void Apply()
	{
		var color = MgGlass.IsActive ? (_isDark ? Colors.White : Colors.Black) : MgTheme.Current.OnSurface.ToMauiColor();
		if (!_view.Resources.TryGetValue(MgGlass.ForegroundResource, out var old) || !Equals(old, color))
			_view.Resources[MgGlass.ForegroundResource] = color;
		MgGlass.SetIsDark(_view, _isDark);
	}

	public void Draw(MgCanvas canvas, Rect bounds, double radius)
	{
		if (bounds.Width <= 0 || bounds.Height <= 0)
			return;
		radius = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2);
		if (!MgGlass.IsActive)
		{
			DrawSolid(canvas, bounds, radius);
			return;
		}
		var look = new MgGlassLook { Sheet = Material == MgGlassMaterial.Sheet, Darkness = (float)_darkness };
		canvas.DrawGlass(bounds.ToRenderRect(), (float)radius, look, NextMeasure());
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

	void Measured(float brightness)
	{
		_measured = Stopwatch.GetTimestamp();
		if (MgGlass.IsDarkOver(brightness, _isDark) == _isDark)
			return;
		// The frame is being drawn: what changes with the glass is changed after it.
		_view.Dispatcher?.Dispatch(() =>
		{
			if (_node.Glass != this || !FollowsPicture || MgGlass.IsDarkOver(brightness, _isDark) == _isDark)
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
