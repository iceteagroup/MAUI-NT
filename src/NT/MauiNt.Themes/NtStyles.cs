// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Theming;

/// <summary>
/// The theme's styles: implicit styles that give the MAUI controls the theme's colors, fonts and metrics, and keyed
/// styles for common roles. Every color is a DynamicResource on an <c>Nt.&lt;Token&gt;</c> key, so the variant switches
/// without new styles.
/// </summary>
/// <remarks>
/// Keyed styles: buttons <c>AccentButtonStyle</c>, <c>SubtleButtonStyle</c>, <c>DangerButtonStyle</c>,
/// <c>OutlineButtonStyle</c>, <c>FloatingButtonStyle</c>; text <c>DisplayTextStyle</c>, <c>TitleLargeTextStyle</c>, <c>TitleTextStyle</c>,
/// <c>SubtitleTextStyle</c>, <c>BodyTextStyle</c>, <c>BodyStrongTextStyle</c>, <c>CaptionTextStyle</c>,
/// <c>MutedTextStyle</c>, <c>LinkTextStyle</c>; containers <c>CardStyle</c>, <c>SurfaceStyle</c>, <c>DividerStyle</c>
/// (BoxView), and <c>FloatingBarStyle</c> and <c>FloatingPanelStyle</c> (Border) for what floats over the content.
/// </remarks>
internal static class NtStyles
{
	internal static void Fill(ResourceDictionary resources, ResolvedTheme theme)
	{
		var fontFamily = NtTheme.Family(theme, "FontFamily");
		var monoFamily = NtTheme.Family(theme, "MonospaceFontFamily");
		var fontSize = theme.Number("FontSize", 14);
		var smallFontSize = theme.Number("SmallFontSize", fontSize - 2);
		var cornerRadius = theme.Number("CornerRadius", 4);
		var largeCornerRadius = theme.Number("LargeCornerRadius", cornerRadius * 2);
		var controlHeight = theme.Number("ControlHeight", 32);
		var headingBold = !theme.Text("HeadingFontWeight", "SemiBold").Equals("Normal", StringComparison.OrdinalIgnoreCase);

		resources["Nt.FontFamily"] = fontFamily;
		resources["Nt.MonospaceFontFamily"] = monoFamily;
		resources["Nt.FontSize"] = fontSize;
		resources["Nt.SmallFontSize"] = smallFontSize;
		foreach (var metric in new[] { "DisplayFontSize", "H1FontSize", "H2FontSize", "H3FontSize", "H4FontSize", "H5FontSize", "H6FontSize", "LeadFontSize", "CheckSize", "ScrollBarSize" })
			resources[$"Nt.{metric}"] = theme.Number(metric, fontSize);
		resources["Nt.CornerRadius"] = cornerRadius;
		resources["Nt.SmallCornerRadius"] = theme.Number("SmallCornerRadius", cornerRadius / 2);
		resources["Nt.LargeCornerRadius"] = largeCornerRadius;
		resources["Nt.MaterialCornerRadius"] = theme.Number("MaterialCornerRadius", largeCornerRadius);
		resources["Nt.BarMaterial"] = SurfaceMaterialConverter.Create(theme.Text("BarMaterial", "None"));
		resources["Nt.PanelMaterial"] = SurfaceMaterialConverter.Create(theme.Text("PanelMaterial", "None"));
		resources["Nt.ControlHeight"] = controlHeight;
		foreach (var metric in new[] { "ButtonPadding", "InputPadding", "ItemPadding", "MenuItemPadding", "TabPadding" })
			resources[$"Nt.{metric}"] = theme.Thickness(metric, new Thickness(8, 4));

		var buttonPadding = theme.Thickness("ButtonPadding", new Thickness(12, 6));
		var bold = headingBold ? FontAttributes.Bold : FontAttributes.None;

		// Pages and navigation.
		Add(resources, Implicit<Page>(derived: true,
			(VisualElement.BackgroundColorProperty, Dyn("WindowBackground"))));
		Add(resources, Implicit<ContentPage>(derived: false,
			(VisualElement.BackgroundColorProperty, Dyn("WindowBackground"))));
		Add(resources, Implicit<NavigationPage>(derived: false,
			(VisualElement.BackgroundColorProperty, Dyn("WindowBackground")),
			(NavigationPage.BarBackgroundColorProperty, Dyn("HeaderBackground")),
			(NavigationPage.BarTextColorProperty, Dyn("HeaderForeground"))));
		Add(resources, Implicit<TabbedPage>(derived: false,
			(VisualElement.BackgroundColorProperty, Dyn("WindowBackground")),
			(TabbedPage.BarBackgroundColorProperty, Dyn("HeaderBackground")),
			(TabbedPage.BarTextColorProperty, Dyn("TabForeground")),
			(TabbedPage.SelectedTabColorProperty, Dyn("Accent")),
			(TabbedPage.UnselectedTabColorProperty, Dyn("TabForeground"))));
		Add(resources, Implicit<Shell>(derived: true,
			(Shell.BackgroundColorProperty, Dyn("HeaderBackground")),
			(Shell.ForegroundColorProperty, Dyn("HeaderForeground")),
			(Shell.DisabledColorProperty, Dyn("DisabledForeground")),
			(Shell.UnselectedColorProperty, Dyn("TabForeground")),
			(Shell.TabBarBackgroundColorProperty, Dyn("HeaderBackground")),
			(Shell.TabBarForegroundColorProperty, Dyn("Accent")),
			(Shell.TabBarTitleColorProperty, Dyn("Accent")),
			(Shell.TabBarUnselectedColorProperty, Dyn("TabForeground")),
			(Shell.FlyoutBackgroundColorProperty, Dyn("ViewBackground"))));

		// Text.
		Add(resources, Implicit<Label>(derived: false,
			(Label.TextColorProperty, Dyn("WindowForeground")),
			(Label.FontFamilyProperty, fontFamily),
			(Label.FontSizeProperty, fontSize)));
		Add(resources, Implicit<Span>(derived: false,
			(Span.FontFamilyProperty, fontFamily)));

		// Buttons: the theme's neutral button; AccentButtonStyle is the default (call to action) button.
		Setters button =
		[
			(Button.TextColorProperty, Dyn("ControlForeground")),
			(VisualElement.BackgroundColorProperty, Dyn("ControlBackground")),
			(Button.BorderColorProperty, Dyn("ControlBorder")),
			(Button.BorderWidthProperty, 1.0),
			(Button.CornerRadiusProperty, (int)Math.Round(cornerRadius)),
			(Button.FontFamilyProperty, fontFamily),
			(Button.FontSizeProperty, fontSize),
			(Button.PaddingProperty, buttonPadding),
			(VisualElement.MinimumHeightRequestProperty, controlHeight),
		];
		Add(resources, Implicit<Button>(derived: false, button));
		Add(resources, "AccentButtonStyle", Keyed<Button>(button,
			(Button.TextColorProperty, Dyn("DefaultForeground")),
			(VisualElement.BackgroundColorProperty, Dyn("DefaultBackground")),
			(Button.BorderColorProperty, Dyn("DefaultBorder"))));
		Add(resources, "SubtleButtonStyle", Keyed<Button>(button,
			(Button.TextColorProperty, Dyn("WindowForeground")),
			(VisualElement.BackgroundColorProperty, Microsoft.Maui.Graphics.Colors.Transparent),
			(Button.BorderWidthProperty, 0.0)));
		Add(resources, "OutlineButtonStyle", Keyed<Button>(button,
			(Button.TextColorProperty, Dyn("Accent")),
			(VisualElement.BackgroundColorProperty, Microsoft.Maui.Graphics.Colors.Transparent),
			(Button.BorderColorProperty, Dyn("Accent"))));
		Add(resources, "DangerButtonStyle", Keyed<Button>(button,
			(Button.TextColorProperty, Dyn("OnDangerFill")),
			(VisualElement.BackgroundColorProperty, Dyn("DangerFill")),
			(Button.BorderColorProperty, Dyn("DangerFill"))));
		Add(resources, Implicit<ImageButton>(derived: false,
			(ImageButton.CornerRadiusProperty, (int)Math.Round(cornerRadius)),
			(ImageButton.BorderColorProperty, Dyn("ControlBorder"))));

		// Text input: the drawn field draws its box with the theme's tokens; the styles set the text.
		Add(resources, Implicit<Entry>(derived: false,
			(Entry.TextColorProperty, Dyn("InputForeground")),
			(Entry.PlaceholderColorProperty, Dyn("MutedForeground")),
			(Entry.FontFamilyProperty, fontFamily),
			(Entry.FontSizeProperty, fontSize),
			(VisualElement.MinimumHeightRequestProperty, controlHeight)));
		Add(resources, Implicit<Editor>(derived: false,
			(Editor.TextColorProperty, Dyn("InputForeground")),
			(Editor.PlaceholderColorProperty, Dyn("MutedForeground")),
			(Editor.FontFamilyProperty, fontFamily),
			(Editor.FontSizeProperty, fontSize)));
		Add(resources, Implicit<SearchBar>(derived: false,
			(SearchBar.TextColorProperty, Dyn("InputForeground")),
			(SearchBar.PlaceholderColorProperty, Dyn("MutedForeground")),
			(SearchBar.CancelButtonColorProperty, Dyn("MutedForeground")),
			(SearchBar.FontFamilyProperty, fontFamily),
			(SearchBar.FontSizeProperty, fontSize)));
		Add(resources, Implicit<Picker>(derived: false,
			(Picker.TextColorProperty, Dyn("InputForeground")),
			(Picker.TitleColorProperty, Dyn("MutedForeground")),
			(Picker.FontFamilyProperty, fontFamily),
			(Picker.FontSizeProperty, fontSize),
			(VisualElement.MinimumHeightRequestProperty, controlHeight)));
		Add(resources, Implicit<DatePicker>(derived: false,
			(DatePicker.TextColorProperty, Dyn("InputForeground")),
			(DatePicker.FontFamilyProperty, fontFamily),
			(DatePicker.FontSizeProperty, fontSize),
			(VisualElement.MinimumHeightRequestProperty, controlHeight)));
		Add(resources, Implicit<TimePicker>(derived: false,
			(TimePicker.TextColorProperty, Dyn("InputForeground")),
			(TimePicker.FontFamilyProperty, fontFamily),
			(TimePicker.FontSizeProperty, fontSize),
			(VisualElement.MinimumHeightRequestProperty, controlHeight)));

		// Toggles and ranges.
		Add(resources, Implicit<CheckBox>(derived: false,
			(CheckBox.ColorProperty, Dyn("Accent"))));
		Add(resources, Implicit<RadioButton>(derived: false,
			(RadioButton.TextColorProperty, Dyn("WindowForeground")),
			(RadioButton.FontFamilyProperty, fontFamily),
			(RadioButton.FontSizeProperty, fontSize)));
		Add(resources, Implicit<Switch>(derived: false,
			(Switch.OnColorProperty, Dyn("SwitchCheckedTrack"))));
		Add(resources, Implicit<Slider>(derived: false,
			(Slider.MinimumTrackColorProperty, Dyn("Accent")),
			(Slider.MaximumTrackColorProperty, Dyn("TrackBackground")),
			(Slider.ThumbColorProperty, Dyn("Accent"))));
		Add(resources, Implicit<Stepper>(derived: false));
		Add(resources, Implicit<ProgressBar>(derived: false,
			(ProgressBar.ProgressColorProperty, Dyn("Accent"))));
		Add(resources, Implicit<ActivityIndicator>(derived: false,
			(ActivityIndicator.ColorProperty, Dyn("Accent"))));
		Add(resources, Implicit<RefreshView>(derived: false,
			(RefreshView.RefreshColorProperty, Dyn("Accent"))));

		// Text roles (the theme's type scale).
		Add(resources, "DisplayTextStyle", Text(fontFamily, theme.Number("DisplayFontSize", 48), bold, "WindowForeground"));
		Add(resources, "TitleLargeTextStyle", Text(fontFamily, theme.Number("H1FontSize", 32), bold, "WindowForeground"));
		Add(resources, "TitleTextStyle", Text(fontFamily, theme.Number("H2FontSize", 24), bold, "WindowForeground"));
		Add(resources, "SubtitleTextStyle", Text(fontFamily, theme.Number("H3FontSize", 20), bold, "WindowForeground"));
		Add(resources, "LeadTextStyle", Text(fontFamily, theme.Number("LeadFontSize", 18), FontAttributes.None, "WindowForeground"));
		Add(resources, "BodyTextStyle", Text(fontFamily, fontSize, FontAttributes.None, "WindowForeground"));
		Add(resources, "BodyStrongTextStyle", Text(fontFamily, fontSize, FontAttributes.Bold, "WindowForeground"));
		Add(resources, "CaptionTextStyle", Text(fontFamily, smallFontSize, FontAttributes.None, "MutedForeground"));
		Add(resources, "MutedTextStyle", Text(fontFamily, fontSize, FontAttributes.None, "MutedForeground"));
		Add(resources, "LinkTextStyle", Text(fontFamily, fontSize, FontAttributes.None, "Link"));
		Add(resources, "MonospaceTextStyle", Text(monoFamily, fontSize, FontAttributes.None, "WindowForeground"));

		// Containers.
		Add(resources, "CardStyle", Keyed<Border>(null,
			(Border.BackgroundColorProperty, Dyn("ViewBackground")),
			(Border.StrokeProperty, Dyn("BorderBrush")),
			(Border.StrokeThicknessProperty, 1.0),
			(Border.StrokeShapeProperty, new RoundRectangle { CornerRadius = new CornerRadius(largeCornerRadius) }),
			(Border.PaddingProperty, new Thickness(16))));
		Add(resources, "SurfaceStyle", Keyed<Border>(null,
			(Border.BackgroundColorProperty, Dyn("ViewAlternate")),
			(Border.StrokeThicknessProperty, 0.0),
			(Border.StrokeShapeProperty, new RoundRectangle { CornerRadius = new CornerRadius(cornerRadius) }),
			(Border.PaddingProperty, new Thickness(12))));
		// Views that float over the content: of the theme's material, or a solid surface with a line around it.
		var floatingRadius = theme.Number("MaterialCornerRadius", largeCornerRadius);
		(BindableProperty, object)[] Floating(string material, double padding) =>
		[
			(Nt.MaterialProperty, Dyn(material)),
			(Border.BackgroundColorProperty, Dyn("PopupBackground")),
			(Border.StrokeProperty, Dyn("BorderBrush")),
			(Border.StrokeThicknessProperty, theme.Text(material, "None") == "None" ? 1.0 : 0.0),
			(Border.StrokeShapeProperty, new RoundRectangle { CornerRadius = new CornerRadius(floatingRadius) }),
			(Border.PaddingProperty, new Thickness(padding)),
		];
		Add(resources, "FloatingBarStyle", Keyed<Border>(null, Floating("BarMaterial", 3)));
		Add(resources, "FloatingPanelStyle", Keyed<Border>(null, Floating("PanelMaterial", 16)));
		Add(resources, "FloatingButtonStyle", Keyed<Button>(button,
			(Nt.MaterialProperty, Dyn("BarMaterial")),
			(Button.TextColorProperty, Dyn("MaterialForeground")),
			(VisualElement.BackgroundColorProperty, Dyn("PopupBackground")),
			(Button.BorderColorProperty, Dyn("Border")),
			(Button.BorderWidthProperty, theme.Text("BarMaterial", "None") == "None" ? 1.0 : 0.0),
			(Button.CornerRadiusProperty, (int)Math.Round(floatingRadius))));
		Add(resources, "DividerStyle", Keyed<BoxView>(null,
			(BoxView.ColorProperty, Dyn("Border")),
			(VisualElement.HeightRequestProperty, 1.0)));
	}

	sealed class Setters : List<(BindableProperty Property, object Value)>
	{
	}

	static DynamicResource Dyn(string token) => new($"Nt.{token}");

	static Style Implicit<T>(bool derived, params (BindableProperty Property, object Value)[] setters) where T : BindableObject
	{
		var style = new Style(typeof(T)) { ApplyToDerivedTypes = derived };
		foreach (var (property, value) in setters)
			style.Setters.Add(new Setter { Property = property, Value = value });
		return style;
	}

	static Style Implicit<T>(bool derived, Setters setters) where T : BindableObject => Implicit<T>(derived, setters.ToArray());

	static Style Keyed<T>(Setters? basis, params (BindableProperty Property, object Value)[] setters) where T : BindableObject
	{
		var values = new List<(BindableProperty Property, object Value)>(basis ?? []);
		foreach (var setter in setters)
		{
			values.RemoveAll(v => v.Property == setter.Property);
			values.Add(setter);
		}
		return Implicit<T>(derived: true, values.ToArray());
	}

	static Style Text(string family, double size, FontAttributes attributes, string color) => Keyed<Label>(null,
		(Label.FontFamilyProperty, family),
		(Label.FontSizeProperty, size),
		(Label.FontAttributesProperty, attributes),
		(Label.TextColorProperty, Dyn(color)));

	static void Add(ResourceDictionary resources, Style style) => resources[style.TargetType.FullName!] = style;

	static void Add(ResourceDictionary resources, string key, Style style) => resources[key] = style;
}
