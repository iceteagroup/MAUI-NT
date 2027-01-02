using Microsoft.Maui.Controls.Shapes;
using Path = Microsoft.Maui.Controls.Shapes.Path;

namespace Orrery;

/// <summary>A planet: a round view made of a material, with the night side away from the sun.</summary>
public sealed class Body : Grid
{
	static readonly Color s_night = Color.FromArgb("#05070C");

	readonly Border _disc = new() { StrokeThickness = 0 };
	readonly Ellipse _shade = new() { InputTransparent = true };
	readonly RadialGradientBrush _night = new() { Radius = .86 };
	readonly Path _ringBack = Ring(), _ringFront = Ring();
	double _size;

	public Body()
	{
		// Only the disc takes clicks: the square around it lies over other planets when they are near.
		InputTransparent = true;
		CascadeInputTransparent = false;
		foreach (var (alpha, offset) in new[] { (0f, .0f), (.02f, .40f), (.5f, .74f), (.92f, 1f) })
			_night.GradientStops.Add(new(s_night.WithAlpha(alpha), offset));
		_shade.Fill = _night;
		Light(-Math.PI * .75);
		foreach (var view in new View[] { _ringBack, _disc, _shade, _ringFront })
		{
			view.HorizontalOptions = view.VerticalOptions = LayoutOptions.Center;
			Children.Add(view);
		}
	}

	/// <summary>The round part, for clicks.</summary>
	public View Disc => _disc;

	public string Title { get; set; } = "";

	/// <summary>What it is made of, in words.</summary>
	public string Made { get; set; } = "";

	public string Why { get; set; } = "";

	/// <summary>The radius of its orbit on the dial.</summary>
	public double Orbit { get; set; }

	/// <summary>The diameter on the dial.</summary>
	public double Size { get; set; }

	/// <summary>Its year, in years of ours.</summary>
	public double Year { get; set; }

	public Color Accent { get; set; } = Colors.White;

	public SurfaceMaterial? Surface
	{
		get => Nt.GetMaterial(_disc);
		set => Nt.SetMaterial(_disc, value);
	}

	public bool HasRing
	{
		get => _ringBack.IsVisible;
		set => _ringBack.IsVisible = _ringFront.IsVisible = value;
	}

	public double Diameter
	{
		get => _size;
		set
		{
			if (Math.Abs(_size - value) < .01)
				return;
			_size = value;
			_disc.WidthRequest = _disc.HeightRequest = _shade.WidthRequest = _shade.HeightRequest = value;
			_disc.StrokeShape = new RoundRectangle { CornerRadius = value / 2 };
			SetRing(_ringBack, value, SweepDirection.Clockwise);
			SetRing(_ringFront, value, SweepDirection.CounterClockwise);
			WidthRequest = HeightRequest = value * 2.2;
		}
	}

	/// <summary>Turns the lit side to the sun; the angle is that of the screen.</summary>
	public void Light(double angle) => _night.Center = new(.5 + .33 * Math.Cos(angle), .5 + .33 * Math.Sin(angle));

	// Half of a ring: the far half goes behind the planet, the near one over it. Two bands, with a gap between them.
	static void SetRing(Path ring, double size, SweepDirection direction)
	{
		var c = size * 1.1;
		// The far half reaches a little under the near one, so no line shows where they meet.
		var y = direction == SweepDirection.Clockwise ? c + 1 : c;
		ring.Data = new PathGeometry { Figures = { Band(c, y, size * .80, size * .68, direction), Band(c, y, size * 1.02, size * .835, direction) } };
		ring.WidthRequest = ring.HeightRequest = c * 2;
	}

	static PathFigure Band(double c, double y, double outer, double inner, SweepDirection direction)
	{
		const double Tilt = .27;
		var back = direction == SweepDirection.Clockwise ? SweepDirection.CounterClockwise : SweepDirection.Clockwise;
		var band = new PathFigure { StartPoint = new(c - outer, y), IsClosed = true, IsFilled = true };
		band.Segments.Add(new ArcSegment { Point = new(c + outer, y), Size = new(outer, outer * Tilt), SweepDirection = direction });
		band.Segments.Add(new LineSegment(new(c + inner, y)));
		band.Segments.Add(new ArcSegment { Point = new(c - inner, y), Size = new(inner, inner * Tilt), SweepDirection = back });
		return band;
	}

	static Path Ring() => new()
	{
		Fill = new LinearGradientBrush([new(Color.FromArgb("#7C5D2C"), 0), new(Color.FromArgb("#FFF0CC"), .3f), new(Color.FromArgb("#D2A65F"), .6f), new(Color.FromArgb("#5E4520"), 1)], new(0, 0), new(1, 0)),
		StrokeThickness = 0, Aspect = Stretch.None, IsVisible = false, InputTransparent = true, Rotation = -18,
	};
}
