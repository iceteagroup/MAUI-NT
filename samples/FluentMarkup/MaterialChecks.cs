// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>Glass, metal, wood and the others on any view (docs/MATERIALS.md), and the floating styles of the themes.</summary>
static class MaterialChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var page = (ContentPage)new ContentPage().LoadFromXaml("""
			<ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui" xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml" BackgroundColor="SteelBlue">
				<ContentPage.Resources>
					<MetalMaterial x:Key="Gold" Color="Gold" Finish="Polished" />
				</ContentPage.Resources>
				<VerticalStackLayout Padding="30" Spacing="20">
					<Border Nt.Material="Glass" HeightRequest="40" StrokeThickness="0" StrokeShape="RoundRectangle 20"><Label Text="A" /></Border>
					<Grid HeightRequest="40" Nt.CornerRadius="12">
						<Nt.Material><AcrylicMaterial Blur="12" Tint="#8000FF00" /></Nt.Material>
					</Grid>
					<Button Nt.Material="{StaticResource Gold}" Text="B" />
					<Border Nt.Material="Metal" HeightRequest="40" StrokeThickness="0"><Label Text="C" /></Border>
					<Border Nt.Material="FrostedGlass" HeightRequest="40" StrokeThickness="0" />
				</VerticalStackLayout>
			</ContentPage>
			""");
		var window = app.Show(page);
		var views = ((Layout)page.Content!).Children.Cast<View>().ToArray();
		var (glass, acrylic, button, metal, frosted) = ((Border)views[0], (Grid)views[1], (Button)views[2], (Border)views[3], (Border)views[4]);
		System.Drawing.Color At(View view, double x = 40, double y = 20)
		{
			using var picture = new System.Drawing.Bitmap(new MemoryStream(app.Screenshot(window)));
			var scale = picture.Width / page.Width;
			return picture.GetPixel((int)((view.X + x) * scale), (int)((view.Y + y) * scale));
		}

		check("XAML sets materials by name and as elements, without a prefix",
			glass.Material is GlassMaterial { Blur: 3 } and not FrostedGlassMaterial && acrylic.Material is AcrylicMaterial { Blur: 12 } &&
			button.Material is MetalMaterial { Finish: MetalFinish.Polished } && frosted.Material is FrostedGlassMaterial { Blur: 8 });
		check("every view shows its material, in a theme without glass", views.All(Nt.GetIsMaterialActive));
		var green = At(acrylic);
		check("acrylic has its tint", green.G > green.B && green.G > green.R + 40);
		check("the corners of a layout are round", At(acrylic, 1, 1).B > At(acrylic, 1, 1).G);
		var gold = At(button);
		check("metal has its color, on a button too", gold.R > 200 && gold.B < 120 && Equals(button.TextColor, Colors.Black));
		check("frosted glass is lighter than what is behind it", At(frosted).R > 70 + 40);

		var label = (Label)metal.Content!;
		check("text on steel is black", Equals(label.TextColor, Colors.Black));
		((MetalMaterial)metal.Material!).Color = Colors.DarkSlateGray;
		check("a changed property shows, and the text changes with it", At(metal).R < 120 && Equals(label.TextColor, Colors.White));
		var gray = label.TextColor;
		metal.Material = null;
		app.DoEvents();
		check("without a material the view has its own background, and the text the theme's color", At(metal).B > At(metal).R + 60 && !Equals(label.TextColor, gray) && !Nt.GetIsMaterialActive(metal));

		var wrong = new List<string>();
		foreach (var name in new SurfaceMaterialConverter().GetStandardValues(null).Cast<string>())
		{
			if (new SurfaceMaterialConverter().ConvertFromInvariantString(name) is not OpaqueMaterial material)
				continue;
			metal.Material = material;
			foreach (var color in new[] { Color.FromRgb(40, 60, 90), Color.FromRgb(220, 210, 190) })
			{
				material.Color = color;
				var (at, dark) = (At(metal, 200, 24), color.Red < 0.5);
				if (Math.Abs((at.R + at.G + at.B) / 3.0 - (color.Red + color.Green + color.Blue) * 85) > 75 || !Equals(label.TextColor, dark ? Colors.White : Colors.Black))
					wrong.Add($"{name} {at}");
			}
		}
		check($"the materials nothing shows through have their color, and text that can be read {string.Join(", ", wrong)}", wrong.Count == 0);
		metal.Material = new SoftMaterial { Pressed = true };
		check("a soft surface has the color of what it lies on", Math.Abs(At(metal, 200, 24).R - 70) < 25 && Math.Abs(At(metal, 200, 24).B - 180) < 25);
		metal.Material = null;

		// Materials from outside the library: samples/CustomMaterials.
		var brick = new CustomMaterials.BrickMaterial();
		metal.Material = brick;
		bool Any(Func<System.Drawing.Color, bool> match) => Enumerable.Range(20, 80).Any(x => match(At(metal, x, 21)));
		check("bricks of an application's own", Nt.GetIsMaterialActive(metal) && Any(c => c.R > c.B + 50));
		brick.Mortar = Colors.Lime;
		check("a property of its own shows when it changes", Any(c => c.G > c.R + 60));
		metal.Material = new CustomMaterials.RibbedGlassMaterial();
		check("glass of an application's own shows what is behind it", Nt.GetIsMaterialActive(metal) && Any(c => c.B > c.R + 50));
		page.BackgroundColor = Colors.Orange;
		app.DoEvents();
		check("and follows it", Any(c => c.R > c.B + 50));
		page.BackgroundColor = Colors.SteelBlue;
		metal.Material = null;

		page.BackgroundColor = Colors.Black;
		app.WaitUntil(() => { app.Screenshot(window); return Nt.GetIsMaterialDark(glass); }, TimeSpan.FromSeconds(5));
		check("glass over black is dark, with white text", Equals(((Label)glass.Content!).TextColor, Colors.White));
		((GlassMaterial)glass.Material!).Tint = Color.FromRgba(1.0, 1.0, 1.0, 0.9);
		app.WaitUntil(() => { app.Screenshot(window); return !Nt.GetIsMaterialDark(glass); }, TimeSpan.FromSeconds(5));
		check("a bright tint of its own makes it light", Equals(((Label)glass.Content!).TextColor, Colors.Black));

		page.BackgroundColor = Colors.Red;
		MgAccessibilitySettings.IncreaseContrast = true;
		var solid = At(glass);
		check("with increased contrast every material is solid", Math.Abs(solid.R - solid.G) < 20 && !views.Any(Nt.GetIsMaterialActive));
		MgAccessibilitySettings.IncreaseContrast = false;
		Nt.PreferSolid = true;
		check("PreferSolid is for what shows the picture, not for metal", !Nt.GetIsMaterialActive(frosted) && Nt.GetIsMaterialActive(button));
		Nt.PreferSolid = false;

		// What the floating styles are made of is the theme's choice.
		var mode = Application.Current!.ThemeMode;
		var bar = new Border { HeightRequest = 40, Content = new Label { Text = "D" } };
		bar.SetDynamicResource(VisualElement.StyleProperty, "FloatingBarStyle");
		var panel = new Border { HeightRequest = 40 };
		panel.SetDynamicResource(VisualElement.StyleProperty, "FloatingPanelStyle");
		var share = new Button { Text = "E" };
		share.SetDynamicResource(VisualElement.StyleProperty, "FloatingButtonStyle");
		page.Content = new VerticalStackLayout { Padding = 30, Spacing = 20, Children = { bar, panel, share } };
		app.DoEvents();
		bool Solid() => bar.Material is null && panel.Material is null && share.Material is null && Math.Abs(At(bar).R - At(bar).G) < 20;
		var before = Solid();
		Application.Current.ThemeMode = "iOS.Light";
		app.DoEvents();
		var ios = bar.Material is GlassMaterial and not FrostedGlassMaterial && panel.Material is FrostedGlassMaterial && share.Material is GlassMaterial;
		Application.Current.ThemeMode = "Bootstrap.Light";
		app.DoEvents();
		check("the floating styles are glass in the iOS theme and solid in the others", before && ios && Solid());
		Application.Current.Resources["Nt.BarMaterial"] = new MetalMaterial();
		app.DoEvents();
		check("an application can choose the material of the floating styles", bar.Material is MetalMaterial && share.Material is MetalMaterial);
		Application.Current.Resources.Remove("Nt.BarMaterial");
		Application.Current.ThemeMode = mode;
		Application.Current.CloseWindow(window);
		app.DoEvents();
	}
}
