// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.CompilerServices;
using MauiNt.Theming;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

/// <summary>
/// Base of the self-drawn modern controls: a <see cref="GraphicsView"/> that is its own drawable, redraws when a
/// property, the theme or the light/dark variant changes, measures itself, and tracks the pointer over its parts
/// (<see cref="HitTest"/>) for hover looks and clicks.
/// </summary>
public abstract partial class ModernView : GraphicsView, IDrawable
{
	PointF? _pointer;
	string? _hoverPart;
	string? _pressedPart;
	readonly Dictionary<string, RectF> _parts = new(StringComparer.Ordinal);

	protected ModernView()
	{
		Drawable = this;
		BackgroundColor = Colors.Transparent;
		StartHoverInteraction += (_, e) => OnPointerMoved(e.Touches.FirstOrDefault());
		MoveHoverInteraction += (_, e) => OnPointerMoved(e.Touches.FirstOrDefault());
		EndHoverInteraction += (_, _) => OnPointerExited();
		StartInteraction += (_, e) =>
		{
			var point = e.Touches.FirstOrDefault();
			_pressedPart = HitTest(point);
			OnPressed(point, _pressedPart);
			Invalidate();
		};
		DragInteraction += (_, e) =>
		{
			if (_pressedPart is not null || DragsWithoutPart)
				OnDragged(e.Touches.FirstOrDefault(), _pressedPart);
		};
		EndInteraction += (_, e) =>
		{
			var point = e.Touches.FirstOrDefault();
			var part = HitTest(point);
			var pressed = _pressedPart;
			_pressedPart = null;
			if (OnReleased(point, pressed, part))
			{
				Invalidate();
				return;
			}
			if (e.IsInsideBounds && part == pressed)
			{
				_clickedAt = point;
				OnClicked(point, part);
			}
			Invalidate();
		};
		CancelInteraction += (_, _) =>
		{
			_pressedPart = null;
			Invalidate();
		};
	}

	/// <summary>Gets the part under the pointer (a name <see cref="HitTest"/> returns), or null.</summary>
	protected string? HoverPart => _hoverPart;

	/// <summary>Gets the part being pressed, or null.</summary>
	protected string? PressedPart => _pressedPart;

	/// <summary>Gets the pointer position while the pointer is over the control.</summary>
	protected PointF? PointerPosition => _pointer;

	/// <summary>Gets whether the variant drawn now is the dark one.</summary>
	protected static bool IsDark => ModernTheme.IsDark;

	/// <summary>A palette color (<see cref="ModernTheme.Get"/>) for this control.</summary>
	protected Color Palette(string name, string light, string dark, string? token = null) => ModernTheme.Get(this, name, light, dark, token);

	/// <summary>Registers a part's rectangle while drawing; <see cref="HitTest"/> finds it.</summary>
	protected void SetPart(string name, RectF bounds) => _parts[name] = bounds;

	/// <summary>Forgets the parts (call at the start of drawing when the parts change).</summary>
	protected void ClearParts() => _parts.Clear();

	/// <summary>The part at <paramref name="point"/>: the last registered part that contains it, or null.</summary>
	protected virtual string? HitTest(PointF point)
	{
		string? hit = null;
		foreach (var (name, bounds) in _parts)
		{
			if (bounds.Contains(point))
				hit = name;
		}
		return hit;
	}

	/// <summary>Whether the pointer moving over parts changes the drawing.</summary>
	protected virtual bool TracksHover => true;

	void OnPointerMoved(PointF point)
	{
		_pointer = point;
		var part = HitTest(point);
		if (part != _hoverPart || TracksPointer)
		{
			_hoverPart = part;
			OnHoverChanged(point);
			if (TracksHover)
				Invalidate();
		}
	}

	void OnPointerExited()
	{
		_pointer = null;
		_hoverPart = null;
		OnHoverChanged(null);
		if (TracksHover)
			Invalidate();
	}

	/// <summary>The pointer is over another part, or left (null).</summary>
	private protected virtual void OnHoverChanged(PointF? point)
	{
	}

	/// <summary>Whether every pointer move redraws (tooltips that follow the pointer).</summary>
	protected virtual bool TracksPointer => false;

	/// <summary>The pointer went down on <paramref name="part"/>.</summary>
	protected virtual void OnPressed(PointF point, string? part)
	{
	}

	/// <summary>Whether a drag that started outside every part reaches <see cref="OnDragged"/>.</summary>
	protected virtual bool DragsWithoutPart => false;

	/// <summary>The pointer moved while pressed (a drag), from a press on <paramref name="pressedPart"/>.</summary>
	protected virtual void OnDragged(PointF point, string? pressedPart)
	{
	}

	/// <summary>The pointer was released over <paramref name="part"/> after a press on <paramref name="pressedPart"/>; true when it ended a drag (no click).</summary>
	protected virtual bool OnReleased(PointF point, string? pressedPart, string? part) => false;

	/// <summary>A click (press and release) on <paramref name="part"/>.</summary>
	protected virtual void OnClicked(PointF point, string? part)
	{
	}

	void IDrawable.Draw(ICanvas canvas, RectF dirtyRect)
	{
		var bounds = new RectF(0, 0, (float)Width, (float)Height);
		if (bounds.Width <= 0 || bounds.Height <= 0)
			return;
		canvas.SaveState();
		if (!IsEnabled)
			canvas.Alpha = 0.45f;
		Draw(canvas, bounds);
		_partsOf = bounds.Size;
		canvas.RestoreState();
	}

	/// <summary>Draws the control in <paramref name="bounds"/> (its own coordinates).</summary>
	protected abstract void Draw(ICanvas canvas, RectF bounds);

	/// <summary>The size the control wants for <paramref name="widthConstraint"/>.</summary>
	protected abstract Size MeasureContent(double widthConstraint, double heightConstraint);

	protected override Size MeasureOverride(double widthConstraint, double heightConstraint)
	{
		var margin = Margin;
		var availableWidth = Math.Max(0, widthConstraint - margin.HorizontalThickness);
		var availableHeight = Math.Max(0, heightConstraint - margin.VerticalThickness);
		var desired = MeasureContent(availableWidth, availableHeight);
		var width = WidthRequest >= 0 ? WidthRequest : desired.Width;
		var height = HeightRequest >= 0 ? HeightRequest : desired.Height;
		if (!double.IsInfinity(availableWidth) && HorizontalOptions.Alignment == LayoutAlignment.Fill && WidthRequest < 0)
			width = Math.Max(width, availableWidth);
		width = Math.Max(MinimumWidthRequest >= 0 ? MinimumWidthRequest : 0, Math.Min(width, availableWidth));
		height = Math.Max(MinimumHeightRequest >= 0 ? MinimumHeightRequest : 0, Math.Min(height, availableHeight));
		return new Size(width + margin.HorizontalThickness, height + margin.VerticalThickness);
	}

	protected override void OnParentSet()
	{
		base.OnParentSet();
		if (Parent is not null)
		{
			Theme.Active = true;
			if (Application.Current is { } app)
				app.RequestedThemeChanged += OnRequestedThemeChanged;
		}
		else
		{
			Theme.Active = false;
			if (Application.Current is { } app)
				app.RequestedThemeChanged -= OnRequestedThemeChanged;
		}
	}

	ThemeSubscription? _theme;

	ThemeSubscription Theme => _theme ??= new ThemeSubscription(this, static view => ((ModernView)view).Refresh());

	void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e) => Dispatcher.Dispatch(Refresh);

	/// <summary>Redraws and measures again (after a theme or palette change).</summary>
	public void Refresh()
	{
		_partsOf = null;
		InvalidateMeasure();
		Invalidate();
	}

	/// <summary>Creates a bindable property that redraws, and optionally measures again, when it changes.</summary>
	protected static BindableProperty Prop<TOwner, T>(string name, T defaultValue, bool measure = false, BindingMode mode = BindingMode.OneWay, Action<TOwner, T, T>? changed = null)
		where TOwner : ModernView
		=> BindableProperty.Create(name, typeof(T), typeof(TOwner), defaultValue, mode, propertyChanged: (b, o, n) =>
		{
			var view = (TOwner)b;
			changed?.Invoke(view, (T)o!, (T)n!);
			view._partsOf = null;
			if (measure)
				view.InvalidateMeasure();
			view.Invalidate();
		});

	/// <summary>Watches a collection: redraws and measures again when it changes.</summary>
	protected void Watch(System.Collections.Specialized.INotifyCollectionChanged? collection)
	{
		if (collection is not null)
			collection.CollectionChanged += (_, _) => Refresh();
	}

	// Text helpers.

	/// <summary>A font of the theme's family.</summary>
	protected static IFont Font(int weight = FontWeights.Regular, bool monospace = false) =>
		new Microsoft.Maui.Graphics.Font(monospace ? ModernTheme.MonospaceFontFamily : ModernTheme.FontFamily, weight);

	/// <summary>Measures single-line text.</summary>
	protected static SizeF MeasureText(string? text, float size, int weight = FontWeights.Regular, bool monospace = false) =>
		string.IsNullOrEmpty(text) ? new SizeF(0, size * 1.25f) : MgGraphicsCanvas.Measure(text, Font(weight, monospace), size, float.PositiveInfinity);

	/// <summary>Draws single-line text with its top-left at (x, y), or aligned in a box when <paramref name="width"/> is set.</summary>
	protected static void DrawText(ICanvas canvas, string? text, float x, float y, float size, Color color, int weight = FontWeights.Regular,
		HorizontalAlignment align = HorizontalAlignment.Left, float width = 0, float height = 0, bool monospace = false)
	{
		if (string.IsNullOrEmpty(text))
			return;
		canvas.Font = Font(weight, monospace);
		canvas.FontSize = size;
		canvas.FontColor = color;
		var measured = MeasureText(text, size, weight, monospace);
		if (width <= 0)
			width = measured.Width + 2;
		if (height <= 0)
			height = measured.Height;
		if (align == HorizontalAlignment.Left && measured.Width > width)
			text = Ellipsize(text, size, weight, width, monospace);
		canvas.DrawString(text, x, y, width, height, align, VerticalAlignment.Center);
	}

	/// <summary>Breaks text into lines that fit <paramref name="width"/> (at spaces, and at line breaks).</summary>
	protected static List<string> WrapText(string? text, float size, float width, int weight = FontWeights.Regular, int maxLines = int.MaxValue)
	{
		var lines = new List<string>();
		if (string.IsNullOrEmpty(text))
			return lines;
		foreach (var paragraph in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
		{
			var line = "";
			foreach (var word in paragraph.Split(' '))
			{
				var candidate = line.Length == 0 ? word : line + " " + word;
				if (line.Length > 0 && MeasureText(candidate, size, weight).Width > width)
				{
					lines.Add(line);
					line = word;
				}
				else
					line = candidate;
			}
			lines.Add(line);
		}
		if (lines.Count > maxLines)
		{
			lines = lines.Take(maxLines).ToList();
			lines[^1] = Ellipsize(lines[^1] + "…", size, weight, width);
		}
		return lines;
	}

	/// <summary>Shortens text with an ellipsis to fit <paramref name="width"/>.</summary>
	protected static string Ellipsize(string text, float size, int weight, float width, bool monospace = false)
	{
		if (MeasureText(text, size, weight, monospace).Width <= width)
			return text;
		var low = 0;
		var high = text.Length;
		while (low < high)
		{
			var mid = (low + high + 1) / 2;
			if (MeasureText(text[..mid] + "…", size, weight, monospace).Width <= width)
				low = mid;
			else
				high = mid - 1;
		}
		return low == 0 ? "…" : text[..low].TrimEnd() + "…";
	}

	/// <summary>Points of an arc (degrees, 0 at 12 o'clock, clockwise).</summary>
	protected static PathF ArcPath(float cx, float cy, float radius, double startDegrees, double sweepDegrees)
	{
		var path = new PathF();
		var steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(sweepDegrees) / 3));
		for (var i = 0; i <= steps; i++)
		{
			var a = (startDegrees + sweepDegrees * i / steps - 90) * Math.PI / 180;
			var p = new PointF(cx + (float)(radius * Math.Cos(a)), cy + (float)(radius * Math.Sin(a)));
			if (i == 0)
				path.MoveTo(p);
			else
				path.LineTo(p);
		}
		return path;
	}

	/// <summary>A point on a circle (degrees, 0 at 12 o'clock, clockwise).</summary>
	protected static PointF OnCircle(float cx, float cy, float radius, double degrees)
	{
		var a = (degrees - 90) * Math.PI / 180;
		return new PointF(cx + (float)(radius * Math.Cos(a)), cy + (float)(radius * Math.Sin(a)));
	}

	/// <summary>Initials of a name ("Freya Lindqvist" → "FL").</summary>
	protected static string InitialsOf(string? name)
	{
		if (string.IsNullOrWhiteSpace(name))
			return "";
		var words = name.Split([' ', '-', '_', '.'], StringSplitOptions.RemoveEmptyEntries);
		return words.Length == 1
			? words[0][..Math.Min(2, words[0].Length)].ToUpperInvariant()
			: string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[^1][0]));
	}

	/// <summary>A stable index for a text (the avatar color of a name).</summary>
	protected static int StableHash(string? text)
	{
		var h = 17;
		foreach (var c in text ?? "")
			h = unchecked(h * 31 + c);
		return h & 0x7FFFFFFF;
	}
}

/// <summary>Font weights.</summary>
public static class FontWeights
{
	public const int Regular = 400;
	public const int Medium = 500;
	public const int SemiBold = 600;
	public const int Bold = 700;
}

/// <summary>The tone of a modern control's accent.</summary>
public enum ModernTone
{
	Primary,
	Neutral,
	Success,
	Warning,
	Danger,
	Info,
}

/// <summary>Tone colors shared by the controls.</summary>
public static class ModernTones
{
	/// <summary>The strong color of a tone for <paramref name="element"/> under the control's palette prefix.</summary>
	public static Color Strong(Element element, string prefix, ModernTone tone) => tone switch
	{
		ModernTone.Neutral => ModernTheme.Get(element, $"{prefix}.Neutral", "#94A3B8", "#8A96AB", "MutedForeground"),
		ModernTone.Success => ModernTheme.Get(element, $"{prefix}.Success", "#00AE60", "#22C77F", "Success"),
		ModernTone.Warning => ModernTheme.Get(element, $"{prefix}.Warning", "#F59A23", "#F5A83F", "Warning"),
		ModernTone.Danger => ModernTheme.Get(element, $"{prefix}.Danger", "#EF3340", "#F25C6A", "Danger"),
		ModernTone.Info => ModernTheme.Get(element, $"{prefix}.Info", "#0EA5E9", "#38BDF8", "Info"),
		_ => ModernTheme.Get(element, $"{prefix}.Primary", "#4F46E5", "#7C75FF", "Accent"),
	};

	/// <summary>The soft (tinted background) color of a tone.</summary>
	public static Color Soft(Element element, string prefix, ModernTone tone) => tone switch
	{
		ModernTone.Neutral => ModernTheme.Get(element, $"{prefix}.NeutralSoft", "#EEF0F5", "#2C313C", "ViewAlternate"),
		ModernTone.Success => ModernTheme.Get(element, $"{prefix}.SuccessSoft", "#DEF6E9", "#173B2A", "SuccessSoft"),
		ModernTone.Warning => ModernTheme.Get(element, $"{prefix}.WarningSoft", "#FFF1E0", "#43301A", "WarningSoft"),
		ModernTone.Danger => ModernTheme.Get(element, $"{prefix}.DangerSoft", "#FFE5E9", "#4A1E25", "DangerSoft"),
		ModernTone.Info => ModernTheme.Get(element, $"{prefix}.InfoSoft", "#E0F2FE", "#163447", "InfoSoft"),
		_ => ModernTheme.Get(element, $"{prefix}.PrimarySoft", "#ECEBFF", "#2D2A5A", "AccentSoft"),
	};

	/// <summary>The panel text color.</summary>
	public static Color Text(Element element, string prefix) => ModernTheme.Get(element, $"{prefix}.Text", "#14213A", "#E6EAF2", "WindowForeground");

	/// <summary>The muted text color.</summary>
	public static Color Muted(Element element, string prefix) => ModernTheme.Get(element, $"{prefix}.Muted", "#8390A8", "#8D99AE", "MutedForeground");

	/// <summary>The track color (meters, gauges).</summary>
	public static Color Track(Element element, string prefix) => ModernTheme.SoftTrack(element, $"{prefix}.Track", "#E4E7EF", "#343A46");

	/// <summary>The panel background.</summary>
	public static Color Background(Element element, string prefix) => ModernTheme.Get(element, $"{prefix}.Background", "#FFFFFF", "#1E222A", "ViewBackground");

	/// <summary>The panel border.</summary>
	public static Color Border(Element element, string prefix) => ModernTheme.Get(element, $"{prefix}.Border", "#DDE3EF", "#353B48", "Border");
}
