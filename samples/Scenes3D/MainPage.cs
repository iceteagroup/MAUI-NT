using System.Drawing;
using System.Drawing.Drawing3D;
using System.Numerics;
using MauiNt.Modern;

namespace Scenes3D;

/// <summary>A 3D scene that the user turns, moves and zooms; a click tells the part. An argument names a file to show.</summary>
public sealed class MainPage : ContentPage
{
	public MainPage()
	{
		var file = Environment.GetCommandLineArgs().Skip(1).FirstOrDefault(File.Exists);
		var status = new Label { AutomationId = "Status", Text = "Drag to turn, the wheel or two fingers to zoom, click a part.", VerticalOptions = LayoutOptions.Center };
		var view = new SceneView { AutomationId = "Scene", Scene = file is null ? Materials() : Scene3D.Load(file) };
		view.ItemClicked += (_, e) => status.Text = ((Mesh3D)e.Item).Name is { Length: > 0 } name ? name : "A part without a name";

		var turn = new CheckBox { AutomationId = "Turn", VerticalOptions = LayoutOptions.Center };
		turn.CheckedChanged += (_, e) => ((Scene3D.View)view.View!).AutoTurnSpeed = e.Value ? 20 : 0;
		var reset = new Button { AutomationId = "Reset", Text = "Show all" };
		reset.Clicked += (_, _) => view.ResetView();

		var bar = new HorizontalStackLayout { Spacing = 10, Padding = new Thickness(12, 8), Children = { reset, turn, new Label { Text = "Turn", VerticalOptions = LayoutOptions.Center }, status } };
		var grid = new Grid { RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
		grid.Add(bar, 0, 0);
		grid.Add(view, 0, 1);
		Content = grid;
	}

	static Scene3D Materials()
	{
		var scene = new Scene3D();
		(string Name, Geometry3D Shape, Material3D Material)[] parts =
		[
			("Wood", Geometry3D.Box(0.9f, 0.9f, 0.9f, 0.06f), Material3D.Wood()),
			("Marble", Geometry3D.Sphere(0.5f), Material3D.Marble()),
			("Leather", Geometry3D.Box(0.9f, 0.9f, 0.9f, 0.2f), Material3D.Leather()),
			("Steel", Geometry3D.Cylinder(0.42f, 0.95f), Material3D.BrushedMetal()),
			("Carbon fiber", Geometry3D.Sphere(0.5f), Material3D.CarbonFiber()),
		];
		for (var i = 0; i < parts.Length; i++)
		{
			var angle = i * MathF.Tau / parts.Length;
			scene.Add(new Mesh3D(parts[i].Shape, parts[i].Material)
			{
				Name = parts[i].Name,
				Position = new Vector3(MathF.Sin(angle) * 1.25f, 0.48f, MathF.Cos(angle) * 1.25f),
				Rotation = new Vector3(0, 20 + (angle * 57.3f), 0),
			});
		}
		scene.Add(new Mesh3D(Geometry3D.Cylinder(2.1f, 0.1f, 96), Material3D.Slate()) { Name = "Table", Position = new Vector3(0, -0.07f, 0) });
		scene.Add(new SunLight());
		return scene;
	}
}
