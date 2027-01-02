using MauiNt.Modern;
using SD = System.Drawing;

namespace MauiNtGallery.Pages;

/// <summary>SceneView with a floor plan that the gallery draws itself (samples/Scenes3D shows a 3D scene).</summary>
public sealed class ScenesPage : ContentView
{
	public ScenesPage()
	{
		var status = new Label { AutomationId = "ScenesStatus", Text = "Drag to move the plan, zoom with the wheel or two fingers, click a room.", Opacity = 0.75 };
		var plan = new FloorPlan();
		var view = new SceneView { AutomationId = "FloorPlan", Scene = plan, HeightRequest = 460 };
		view.ItemClicked += (_, e) =>
		{
			plan.Selected = (Room)e.Item;
			status.Text = $"{plan.Selected.Name}: {plan.Selected.Place.Width * plan.Selected.Place.Height / 10000:0} m².";
		};
		var reset = new Button { AutomationId = "ShowAll", Text = "Show all", HorizontalOptions = LayoutOptions.Start };
		reset.Clicked += (_, _) => view.ResetView();
		Content = new VerticalStackLayout { Spacing = 12, Children = { status, view, reset } };
	}

	sealed record Room(string Name, SD.RectangleF Place, SD.Color Color);

	/// <summary>A scene of an application: what it draws, in centimeters, and what is where.</summary>
	sealed class FloorPlan : SD.Scene
	{
		static readonly Room[] s_rooms =
		[
			new("Reception", new(0, 0, 520, 300), SD.Color.FromArgb(214, 232, 252)),
			new("Meeting", new(520, 0, 380, 300), SD.Color.FromArgb(223, 243, 226)),
			new("Office", new(0, 300, 600, 340), SD.Color.FromArgb(253, 240, 214)),
			new("Kitchen", new(600, 300, 300, 340), SD.Color.FromArgb(248, 224, 228)),
		];

		Room? _selected;

		public Room? Selected
		{
			get => _selected;
			set
			{
				_selected = value;
				Invalidate();
			}
		}

		protected override SD.RectangleF ContentBounds => new(0, 0, 900, 640);

		protected override void Draw(SD.Graphics graphics, SD.RectangleF visible)
		{
			using var font = new SD.Font("Arial", 26, SD.FontStyle.Bold, SD.GraphicsUnit.World);
			using var middle = new SD.StringFormat { Alignment = SD.StringAlignment.Center, LineAlignment = SD.StringAlignment.Center };
			using var wall = new SD.Pen(SD.Color.FromArgb(60, 66, 80), 10);
			foreach (var room in s_rooms)
			{
				using var floor = new SD.SolidBrush(room == _selected ? SD.Color.FromArgb(255, 205, 90) : room.Color);
				graphics.FillRectangle(floor, room.Place);
				graphics.DrawRectangle(wall, room.Place.X, room.Place.Y, room.Place.Width, room.Place.Height);
				graphics.DrawString(room.Name, font, SD.Brushes.Black, room.Place, middle);
			}
		}

		protected override object? HitTest(SD.PointF point) => Array.Find(s_rooms, r => r.Place.Contains(point));
	}
}
