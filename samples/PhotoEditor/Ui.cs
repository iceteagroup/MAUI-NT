// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Platform.MauiGraphics;
using TinyClips.Core.Editing;
using ShapePath = Microsoft.Maui.Controls.Shapes.Path;

namespace PhotoEditor;

/// <summary>The controls of the toolbars and panels.</summary>
static class Ui
{
	public const double Target = 46;
	public static readonly Color Ink = Color.FromArgb("#17203A"), Muted = Color.FromArgb("#5B6478"), Accent = Color.FromArgb("#075CC7"), Chip = Color.FromArgb("#14203A66");

	// 24 by 24, drawn with a 1.8 stroke.
	static readonly Dictionary<string, string> Icons = new()
	{
		["Open"] = "M4,6 H9 L11,8 H20 V19 H4 Z M12,16 V11 M9.5,13.2 L12,10.8 L14.5,13.2",
		["Photos"] = "M7,4 H20 V16 H7 Z M7,13 L11,9 L14,12 L16,10 L20,13.5 M4,8 V20 H16",
		["Camera"] = "M4,8 H8 L9.5,5.5 H14.5 L16,8 H20 V19 H4 Z M12,10 A3.3,3.3 0 1 0 12,16.6 A3.3,3.3 0 1 0 12,10",
		["Files"] = "M4,6 H9 L11,8 H20 V19 H4 Z",
		["Clipboard"] = "M8,5 H5 V20 H19 V5 H16 M8,3.5 H16 V7 H8 Z",
		["Undo"] = "M8,5 L4,9 L8,13 M4,9 H14 A5,5 0 0 1 14,19 H9",
		["Redo"] = "M16,5 L20,9 L16,13 M20,9 H10 A5,5 0 0 0 10,19 H15",
		["Background"] = "M4,4 H20 V20 H4 Z M8,8 H16 V16 H8 Z",
		["Export"] = "M12,15 V4 M8,8 L12,4 L16,8 M5,13 V20 H19 V13",
		["Layers"] = "M12,4 L20,8.5 L12,13 L4,8.5 Z M4,12.5 L12,17 L20,12.5 M4,16 L12,20.5 L20,16",
		["Style"] = "M4,7 H13 M17,7 H20 M4,17 H7 M11,17 H20 M15,5 A2,2 0 1 0 15,9 A2,2 0 1 0 15,5 M9,15 A2,2 0 1 0 9,19 A2,2 0 1 0 9,15",
		["Duplicate"] = "M9,9 H20 V20 H9 Z M15,9 V4 H4 V15 H9",
		["Delete"] = "M4,7 H20 M9,7 V4 H15 V7 M6,7 L7,20 H17 L18,7 M10,11 V16 M14,11 V16",
		["Close"] = "M6,6 L18,18 M18,6 L6,18",
		["Apply"] = "M5,12.5 L10,17.5 L19,7",
		["Reset"] = "M5,5 V10 H10 M5.5,10 A7.5,7.5 0 1 1 5,14",
		["Up"] = "M6,14 L12,8 L18,14",
		["Tools"] = "M5,5 H10 V10 H5 Z M14,5 H19 V10 H14 Z M5,14 H10 V19 H5 Z M14,14 H19 V19 H14 Z",
		["Select"] = "M6,4 L18,12.5 L12.5,13.5 L9.5,19 Z",
		["Crop"] = "M7,3 V17 H21 M3,7 H17 V21",
		["Arrow"] = "M5,19 C6,11 11,7 18,7 M13,3 L18.5,7 L14,12",
		["Line"] = "M5,19 L19,5",
		["Pen"] = "M4,20 L5,15.5 L16,4.5 L19.5,8 L8.5,19 Z M13.5,7 L17,10.5",
		["Shape"] = "M4,4 H14 V14 H4 Z M14,10 A5,5 0 1 1 10,14",
		["Text"] = "M3,18 L8,6 L13,18 M4.7,14 H11.3 M20.5,11 V18 M20.5,14.5 A3,3.4 0 1 0 20.5,14.6",
		["Callout"] = "M4,5 H20 V16 H12 L7,20 V16 H4 Z",
		["Counter"] = "M12,3.5 A8.5,8.5 0 1 0 12,20.5 A8.5,8.5 0 1 0 12,3.5 M10,9.5 L12.5,8 V16",
		["Redact"] = "M3,12 C7,6 17,6 21,12 C17,18 7,18 3,12 M12,9.5 A2.5,2.5 0 1 0 12,14.5 A2.5,2.5 0 1 0 12,9.5 M5,20 L19,4",
		["Magnify"] = "M10.5,4 A6.5,6.5 0 1 0 10.5,17 A6.5,6.5 0 1 0 10.5,4 M15.5,15.5 L20.5,20.5 M10.5,8 V13 M8,10.5 H13",
		["Spotlight"] = "M12,8 A4,4 0 1 0 12,16 A4,4 0 1 0 12,8 M12,2.5 V4.5 M12,19.5 V21.5 M2.5,12 H4.5 M19.5,12 H21.5 M5.3,5.3 L6.7,6.7 M17.3,17.3 L18.7,18.7 M18.7,5.3 L17.3,6.7 M6.7,17.3 L5.3,18.7",
		["Pointer"] = "M7,3.5 L18,14 H12.5 L9.8,19.5 Z",
		["Image"] = "M4,5 H20 V19 H4 Z M4,16 L9,11 L13,15 L15.5,12.5 L20,17 M15,8 A1.3,1.3 0 1 0 15,10.6 A1.3,1.3 0 1 0 15,8",
		["Emoji"] = "M12,3.5 A8.5,8.5 0 1 0 12,20.5 A8.5,8.5 0 1 0 12,3.5 M9,9 V10.5 M15,9 V10.5 M8,14 C9.5,17 14.5,17 16,14",
	};

	static readonly Dictionary<string, Geometry> Geometries = [];

	public static ShapePath Icon(string name, Color? color = null)
	{
		if (!Geometries.TryGetValue(name, out var geometry))
			Geometries[name] = geometry = (Geometry)new PathGeometryConverter().ConvertFromInvariantString(Icons[name])!;
		return new()
		{
			Data = geometry, Stroke = new SolidColorBrush(color ?? Ink), StrokeThickness = 1.8, StrokeLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
			WidthRequest = 24, HeightRequest = 24, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, InputTransparent = true,
		};
	}

	public static Color Maui(this InkColor c) => Color.FromRgba(c.R, c.G, c.B, c.A);

	public static InkColor ToInk(this Color c) => new((byte)Math.Round(c.Alpha * 255), (byte)Math.Round(c.Red * 255), (byte)Math.Round(c.Green * 255), (byte)Math.Round(c.Blue * 255));

	public static Label Text(string text, double size = 14, bool bold = false, Color? color = null) => new()
	{
		Text = text, FontSize = size, TextColor = color ?? Ink, FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None, VerticalTextAlignment = TextAlignment.Center,
	};

	/// <summary>A button with text. <paramref name="id"/> is what the checks and screen readers find it by.</summary>
	public static Button Button(string text, Action action, bool selected = false, string? id = null)
	{
		var button = new Button
		{
			Text = text, AutomationId = id ?? text, FontSize = 14, Padding = new Thickness(14, 0), HeightRequest = 38, MinimumHeightRequest = 38, MinimumWidthRequest = 38, CornerRadius = 12,
			BackgroundColor = selected ? Accent : Chip, TextColor = selected ? Colors.White : Ink, BorderWidth = 0, LineBreakMode = LineBreakMode.NoWrap,
		};
		button.Clicked += (_, _) => action();
		return button;
	}

	public static FlexLayout Wrap() => new() { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center };

	/// <summary>One button for each value, with the current one marked.</summary>
	public static FlexLayout Choices<T>(IEnumerable<T> values, T current, Func<T, string> name, Action<T> change, string id = "")
	{
		var row = Wrap();
		foreach (var value in values)
		{
			var button = Button(name(value), () => change(value), EqualityComparer<T>.Default.Equals(value, current), id + name(value));
			button.Margin = new Thickness(0, 0, 8, 8);
			row.Add(button);
		}
		return row;
	}

	/// <summary>A colour, gradient or picture to pick.</summary>
	public static View Swatch(string id, Brush? paint, ImageSource? picture, bool selected, Action action, double side = 38)
	{
		var cell = new Grid { WidthRequest = side + 6, HeightRequest = side + 6, Margin = new Thickness(0, 0, 5, 6) };
		cell.Add(new Border
		{
			StrokeShape = new RoundRectangle { CornerRadius = 13 }, Stroke = selected ? Accent : Color.FromArgb("#30203A66"), StrokeThickness = selected ? 3 : 1,
			Background = paint, Margin = selected ? 0 : 3, InputTransparent = true,
			Content = picture is null ? null : new Image { Source = picture, Aspect = Aspect.AspectFill },
		});
		var button = Invisible(id, action);
		cell.Add(button);
		return cell;
	}

	public static Button Invisible(string id, Action action)
	{
		var button = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0, CornerRadius = 13, Padding = 0, MinimumHeightRequest = 0, MinimumWidthRequest = 0, AutomationId = id };
		SemanticProperties.SetDescription(button, id);
		ToolTipProperties.SetText(button, id);
		button.Clicked += (_, _) => action();
		return button;
	}
}

/// <summary>An icon that is a button, 46 by 46.</summary>
sealed class IconButton : Grid
{
	readonly Border _back;
	readonly Microsoft.Maui.Controls.Shapes.Path _icon;
	readonly Button _button;
	readonly bool _primary;

	/// <summary>The color of the symbol on the glass, which changes with the picture behind it.</summary>
	static readonly BindableProperty InkProperty = BindableProperty.Create("Ink", typeof(Color), typeof(IconButton), Ui.Ink, propertyChanged: (b, _, _) => ((IconButton)b).Paint());

	public IconButton(string icon, string name, Action action, bool primary = false)
	{
		_primary = primary;
		WidthRequest = HeightRequest = Ui.Target;
		_back = new Border { StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 15 }, Margin = 3, InputTransparent = true };
		_icon = Ui.Icon(icon);
		_button = Ui.Invisible(name, action);
		_button.CornerRadius = 15;
		Add(_back);
		Add(_icon);
		Add(_button);
		SetDynamicResource(InkProperty, Nt.MaterialForegroundResource);
		Paint();
	}

	public bool IsSelected
	{
		get;
		set
		{
			field = value;
			Paint();
		}
	}

	void Paint()
	{
		var filled = IsSelected || _primary;
		_back.BackgroundColor = filled ? Ui.Accent : Colors.Transparent;
		_icon.Stroke = new SolidColorBrush(filled ? Colors.White : (Color)GetValue(InkProperty));
	}

	public bool IsAvailable
	{
		get => _button.IsEnabled;
		set
		{
			_button.IsEnabled = value;
			_icon.Opacity = value ? 1 : .32;
		}
	}
}
