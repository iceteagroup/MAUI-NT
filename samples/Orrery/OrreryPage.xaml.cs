using System.Globalization;
using Microsoft.Maui.Controls.Shapes;

namespace Orrery;

public partial class OrreryPage : ContentPage
{
	const double Rim = 448, Au = 149.597871, LightMinutes = 8.316746;
	const string PlayShape = "M5,2 L20,11 L5,20 Z", PauseShape = "M4,2 H9 V20 H4 Z M13,2 H18 V20 H13 Z";
	static readonly (string Text, double Days)[] s_speeds = [("1 week a second", 7), ("1 month a second", 30.44), ("1 year a second", 365.25)];

	readonly Body[] _planets;
	readonly List<(Border Plate, double Radius)> _plates = [];
	readonly MonthScale _months = new();
	IDispatcherTimer? _timer;
	long _last;
	Body _chosen;
	DateTime _date = DateTime.UtcNow;
	(DateTime From, DateTime To, double At)? _flight;
	int _speed;
	bool _playing = true, _setting;
	double _k = 1, _cx, _cy, _hero, _pop = 1, _heroShown;
	Point _lens, _lensFrom;
	bool? _lensPlaced;
	double _lensSize = 148;
	int _arranged;
	Body? _shown;
	double _sinceText;

	public OrreryPage()
	{
		InitializeComponent();
		_planets = [Mercury, Venus, Earth, Mars, Jupiter, Saturn, Uranus, Neptune];
		_chosen = Jupiter;

		// The plates, from the rim in: dark steel, a little lighter and warmer with each step toward the sun.
		double[] edges = [Rim, 388, 343, 290, 212, 166, 126, 90];
		for (var i = 0; i < edges.Length; i++)
		{
			var t = i / (double)(edges.Length - 1);
			var plate = new Border { StrokeThickness = 1, Stroke = new SolidColorBrush(Color.FromArgb("#55D8B36A")) };
			Nt.SetMaterial(plate, new MetalMaterial { Color = Color.FromRgb(.085 + .10 * t, .105 + .085 * t, .155 + .06 * t), Highlight = .5 });
			_plates.Add((plate, edges[i]));
			Dial.Children.Add(plate);
		}
		MonthMarks.Drawable = _months;
		Glow.Fill = new RadialGradientBrush([new(Color.FromArgb("#B0FFC24A"), 0), new(Color.FromArgb("#48FF9A3C"), .38f), new(Color.FromArgb("#00FF8A30"), 1)], .5);

		foreach (var body in _planets.Concat([Sun, Moon]))
		{
			var tap = new TapGestureRecognizer();
			tap.Tapped += (_, _) => Choose(body);
			body.Disc.GestureRecognizers.Add(tap);
			SemanticProperties.SetDescription(body.Disc, $"{body.Title}, made of {body.Made}");
		}
		Speed.Text = s_speeds[0].Text;
		Choose(Jupiter);
		ShowPlaying();
		Stage.SizeChanged += (_, _) => Arrange();
	}

	/// <summary>Whether the page keeps its own time; off to step it with <see cref="Advance"/>.</summary>
	public static bool RunsByItself { get; set; } = true;

	public DateTime Date
	{
		get => _date;
		set { _date = Clamp(value); _flight = null; Advance(0); }
	}

	protected override void OnAppearing()
	{
		base.OnAppearing();
		if (!RunsByItself || _timer is not null)
			return;
		_last = Environment.TickCount64;
		_timer = Dispatcher.CreateTimer();
		_timer.Interval = TimeSpan.FromMilliseconds(16);
		_timer.Tick += (_, _) =>
		{
			var now = Environment.TickCount64;
			Advance(Math.Min(.1, (now - _last) / 1000.0));
			_last = now;
		};
		_timer.Start();
	}

	protected override void OnDisappearing()
	{
		_timer?.Stop();
		_timer = null;
		base.OnDisappearing();
	}

	/// <summary>Moves everything on by a time in seconds.</summary>
	public void Advance(double seconds)
	{
		if (_flight is { } flight)
		{
			var at = Math.Min(1, flight.At + seconds / 2.6);
			var eased = at < .5 ? 4 * at * at * at : 1 - Math.Pow(-2 * at + 2, 3) / 2;
			_date = flight.From + (flight.To - flight.From) * eased;
			_flight = at < 1 ? (flight.From, flight.To, at) : null;
			if (at >= 1)
				SetPlaying(false);
		}
		else if (_playing)
			_date = Clamp(_date.AddDays(seconds * s_speeds[_speed].Days));
		_sinceText += seconds;
		if (_pop < 1)
			_pop = Math.Min(1, _pop + seconds / .55);
		if (_k > 0 && Stage.Width > 0)
			Show();
	}

	void Arrange()
	{
		double w = Stage.Width, h = Stage.Height;
		if (w <= 0 || h <= 0)
			return;
		var wide = w > h * 1.15;
		_lensSize = wide ? 148 : 108;
		Resources["FigureSize"] = wide ? 25.0 : 20.0;
		NameText.FontSize = wide ? 68 : 50;
		DateText.FontSize = wide ? 21 : 17;
		DateText.WidthRequest = wide ? 128 : 104;
		Speed.IsVisible = wide || w > 560;
		Jumps.IsVisible = wide || h > 1000;
		if (wide)
		{
			// The dial at the left and the panel over its edge.
			_k = Math.Min((h - 24) / 2 / Rim, w * .625 / 2 / Rim);
			_cx = Math.Max(_k * Rim + 12, w * .33);
			_cy = h / 2;
			var panel = Math.Min(530, w * .38);
			var tall = Panel.Measure(panel, h - 72).Height;
			Place(Panel, w - panel - 36, h - tall - 30, panel, tall);
			_hero = Math.Min(380, h * .42);
			Place(Hero, w - 36 - panel * .36 - _hero * 1.1, h - tall - 30 - _hero * (1.1 + .30), _hero * 2.2, _hero * 2.2);
			var bar = Math.Min(660, _k * Rim * 1.5);
			Place(Bar, _cx - bar / 2, h - 72 - 30, bar, 72);
		}
		else
		{
			_k = Math.Min(w * .96 / 2 / Rim, h * .5 / 2 / Rim);
			_cx = w / 2;
			_cy = _k * Rim + 44;
			var panel = Math.Min(560, w - 24);
			var tall = Panel.Measure(panel, h).Height;
			var top = h - 72 - 32 - tall;
			Place(Bar, (w - panel) / 2, h - 72 - 20, panel, 72);
			Place(Panel, (w - panel) / 2, top, panel, tall);
			_hero = Math.Min(190, w * .44);
			Place(Hero, (w + panel) / 2 - _hero * 1.72, top - _hero * 1.22, _hero * 2.2, _hero * 2.2);
		}
		Place(Still, 0, 0, w, h);
		Place(Picture, 0, 0, w, h);
		Place(Floor, -40, -40, w + 80, h + 80);
		Place(Dial, _cx - Rim * _k, _cy - Rim * _k, 2 * Rim * _k, 2 * Rim * _k);
		foreach (var (plate, radius) in _plates)
		{
			plate.StrokeShape = new RoundRectangle { CornerRadius = radius * _k };
			Place(plate, (Rim - radius) * _k, (Rim - radius) * _k, 2 * radius * _k, 2 * radius * _k);
		}
		_months.Scale = _k;
		Place(MonthMarks, _cx - Rim * _k, _cy - Rim * _k, 2 * Rim * _k, 2 * Rim * _k);
		MonthMarks.Invalidate();
		Place(Glow, _cx - 190 * _k, _cy - 190 * _k, 380 * _k, 380 * _k);
		foreach (var body in _planets.Concat([Sun, Moon]))
		{
			// Small planets stay large enough to see and touch on a phone.
			body.Diameter = body.Size * Math.Max(_k, body == Moon ? .6 : .5);
			Place(body, 0, 0, body.WidthRequest, body.HeightRequest);
		}
		Place(Marker, 0, 0, 10, 10);
		_lens = new(Math.Min(_lens.X, w), Math.Min(_lens.Y, h));
		if (_lensPlaced != wide)
		{
			_lensPlaced = wide;
			_lens = new(_cx - 210 * _k, _cy + 190 * _k);
		}
		_heroShown = 0;
		Show();
		_ = TakePicture();
	}

	// While the window changes size the plates themselves show; the picture comes when it has stayed the same for a moment.
	async Task TakePicture()
	{
		var mine = ++_arranged;
		Still.IsVisible = true;
		Picture.IsVisible = false;
		await Task.Delay(250);
		if (mine != _arranged || await Still.CaptureAsync() is not { } shot)
			return;
		using var memory = new MemoryStream();
		await shot.CopyToAsync(memory);
		if (mine != _arranged)
			return;
		var data = memory.ToArray();
		Picture.Source = ImageSource.FromStream(() => new MemoryStream(data));
		Picture.IsVisible = true;
		await Task.Delay(250);
		if (mine == _arranged)
			Still.IsVisible = false;
	}

	void Show()
	{
		var earth = Sky.Place("Earth", _date);
		MoveTo(Sun, _cx, _cy);
		Sun.Light(-Math.PI * .7);
		foreach (var planet in _planets)
		{
			var p = Sky.Place(planet.Title, _date);
			// Seen from the north of the sun, as orreries show it: the planets go around counterclockwise.
			var angle = -Math.Atan2(p.Y, p.X);
			MoveTo(planet, _cx + planet.Orbit * _k * Math.Cos(angle), _cy + planet.Orbit * _k * Math.Sin(angle));
			planet.Light(angle + Math.PI);
		}
		var moon = -Sky.Moon(_date);
		var around = (Earth.Diameter + Moon.Diameter) / 2 + 5 * _k;
		MoveTo(Moon, Center(Earth).X + around * Math.Cos(moon), Center(Earth).Y + around * Math.Sin(moon));
		Moon.Light(-Math.Atan2(earth.Y, earth.X) + Math.PI);

		var ring = _chosen.Diameter * (_chosen.HasRing ? 2.25 : 1) + 12 + 26 * (1 - EaseOut(_pop));
		if (Math.Abs(Marker.WidthRequest - ring) > .01)
		{
			AbsoluteLayout.SetLayoutBounds(Marker, new(0, 0, ring, ring));
			Marker.WidthRequest = Marker.HeightRequest = ring;
		}
		var c = Center(_chosen);
		Marker.TranslationX = c.X - ring / 2;
		Marker.TranslationY = c.Y - ring / 2;
		Marker.Opacity = .35 + .6 * EaseOut(_pop);

		var size = _hero * (_chosen.HasRing ? .58 : 1) * Math.Round(.72 + .28 * EaseOutBack(_pop), 3);
		if (Math.Abs(size - _heroShown) > .01)
			Hero.Diameter = _heroShown = size;

		MoveLens();
		// The figures change a few times a second: they can be read then, and the glass under them is drawn less often.
		if (_shown == _chosen && _sinceText < .12 && (_playing || _flight is not null))
			return;
		(_shown, _sinceText) = (_chosen, 0);
		_setting = true;
		Time.Value = 2000 + (_date - Sky.J2000).TotalDays / 365.25;
		_setting = false;
		Set(DateText, _date.ToString("d MMM yyyy", CultureInfo.InvariantCulture));
		Figures(earth);
	}

	void Figures((double X, double Y, double Z) earth)
	{
		var here = _chosen == Moon ? earth : Sky.Place(_chosen.Title, _date);
		var sun = Sky.Distance(here, default);
		var toEarth = _chosen == Moon ? .3844 / Au : Sky.Distance(here, earth);
		if (_chosen == Sun)
			(sun, toEarth) = (0, Sky.Distance(earth, default));
		if (_chosen == Earth)
			toEarth = 0;
		Set(SunText, _chosen == Sun ? "5,500 °C" : Million(sun));
		Set(SunLabel, _chosen == Sun ? "at the surface" : "from the sun");
		Set(EarthText, _chosen == Earth ? "107,000 km/h" : Million(toEarth));
		Set(EarthLabel, _chosen == Earth ? "around the sun" : "from us");
		var light = (_chosen == Earth ? sun : toEarth) * LightMinutes;
		Set(LightText, light < 1 ? $"{light * 60:0.0} s" : light < 100 ? $"{Math.Floor(light):0} min {light * 60 % 60:00} s" : $"{Math.Floor(light / 60):0} h {light % 60:00} min");
		Set(LightLabel, _chosen == Earth ? "for sunlight to get here" : "for its light to reach us");
		var year = _chosen.Year;
		Set(YearText, _chosen == Sun ? "8" : _chosen == Moon ? "27.3 days" : year < 1 ? $"{year * 365.25:0} days" : year == 1 ? "365.26 days" : $"{year:0.0} years");
		Set(YearLabel, _chosen == Sun ? "planets on the dial" : _chosen == Moon ? "around the earth" : "around the sun");
	}

	static string Million(double au) => au * Au is < 1 and var near ? $"{near * 1e6:#,0} km" : (au * Au).ToString(au * Au < 1000 ? "0.0" : "#,0", CultureInfo.InvariantCulture) + " million km";

	static void Set(Label label, string text)
	{
		if (label.Text != text)
			label.Text = text;
	}

	public void Choose(Body body)
	{
		if (_chosen == body && Hero.Surface is not null)
			return;
		_chosen = body;
		_pop = 0;
		NameText.Text = body.Title;
		MadeText.Text = $"Made of {body.Made}";
		WhyText.Text = body.Why;
		// Views can share a material: the large planet and the play button are made of what the chosen one is.
		Hero.Surface = body.Surface;
		Hero.HasRing = body.HasRing;
		Nt.SetMaterial(Play, body.Surface);
		MadeText.TextColor = Time.MinimumTrackColor = body.Accent;
		Marker.Stroke = new SolidColorBrush(body.Accent);
	}

	public void FlyTo(DateTime date) => _flight = (_date, Clamp(date), 0);

	static DateTime Clamp(DateTime date) =>
		date.Year < 1900 ? new(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc) : date.Year >= 2050 ? new(2049, 12, 31, 0, 0, 0, DateTimeKind.Utc) : date;

	void OnToday(object? sender, EventArgs e) => FlyTo(DateTime.UtcNow);

	void OnJump(object? sender, EventArgs e)
	{
		var to = ((Button)sender!).ClassId.Split('|');
		Choose(_planets.Append(Moon).First(p => p.Title == to[1]));
		FlyTo(DateTime.Parse(to[0], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal));
	}

	void OnPlay(object? sender, EventArgs e) => SetPlaying(!_playing);

	void OnSpeed(object? sender, EventArgs e)
	{
		_speed = (_speed + 1) % s_speeds.Length;
		Speed.Text = s_speeds[_speed].Text;
		SetPlaying(true);
	}

	void OnTime(object? sender, ValueChangedEventArgs e)
	{
		if (_setting)
			return;
		_flight = null;
		_date = Clamp(Sky.J2000.AddDays((e.NewValue - 2000) * 365.25));
		SetPlaying(false);
		if (Stage.Width > 0)
			Show();
	}

	void SetPlaying(bool playing)
	{
		if (_playing == playing)
			return;
		_playing = playing;
		ShowPlaying();
	}

	void ShowPlaying() => PlayIcon.Data = (Geometry)new PathGeometryConverter().ConvertFromInvariantString(_playing ? PauseShape : PlayShape)!;

	void OnLens(object? sender, PanUpdatedEventArgs e)
	{
		if (e.StatusType == GestureStatus.Started)
			_lensFrom = _lens;
		else if (e.StatusType == GestureStatus.Running)
			DragLens(new(_lensFrom.X + e.TotalX, _lensFrom.Y + e.TotalY));
	}

	/// <summary>Moves the lens, and chooses the planet under its middle.</summary>
	internal void DragLens(Point to)
	{
		_lens = new(Math.Clamp(to.X, 0, Stage.Width), Math.Clamp(to.Y, 0, Stage.Height));
		MoveLens();
		var (near, distance) = _planets.Append(Sun).Select(p => (p, Center(p).Distance(_lens))).MinBy(p => p.Item2);
		if (distance < near.Diameter / 2 + 14)
			Choose(near);
	}

	void MoveLens()
	{
		var size = _lensSize;
		if (Lens.WidthRequest != size)
		{
			Place(Lens, 0, 0, size, size);
			Lens.WidthRequest = Lens.HeightRequest = size;
			Lens.StrokeShape = new RoundRectangle { CornerRadius = size / 2 };
		}
		Lens.TranslationX = _lens.X - size / 2;
		Lens.TranslationY = _lens.Y - size / 2;
	}

	static void Place(View view, double x, double y, double width, double height) => AbsoluteLayout.SetLayoutBounds(view, new(x, y, width, height));

	static void MoveTo(Body body, double x, double y)
	{
		body.TranslationX = x - body.WidthRequest / 2;
		body.TranslationY = y - body.HeightRequest / 2;
	}

	internal static Point Center(Body body) => new(body.TranslationX + body.WidthRequest / 2, body.TranslationY + body.HeightRequest / 2);

	static double EaseOut(double t) => 1 - Math.Pow(1 - t, 3);

	static double EaseOutBack(double t) => 1 + 2.4 * Math.Pow(t - 1, 3) + 1.4 * Math.Pow(t - 1, 2);

	/// <summary>The rim: a mark for each degree, and the month that the earth is in there.</summary>
	sealed class MonthScale : IDrawable
	{
		static readonly string[] s_names = ["JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC"];

		public double Scale { get; set; } = 1;

		public void Draw(ICanvas canvas, RectF bounds)
		{
			var k = (float)Scale;
			canvas.Translate(bounds.Center.X, bounds.Center.Y);
			canvas.StrokeColor = Color.FromArgb("#9AD8B36A");
			for (var i = 0; i < 180; i++)
			{
				var (s, c) = MathF.SinCos(i * MathF.PI / 90);
				var inner = (i % 15 == 0 ? 431 : i % 5 == 0 ? 436 : 440) * k;
				canvas.StrokeSize = (i % 15 == 0 ? 1.6f : .8f) * k;
				canvas.DrawLine(c * inner, s * inner, c * 445 * k, s * 445 * k);
			}
			canvas.Font = new Microsoft.Maui.Graphics.Font("TextBold");
			canvas.FontSize = 10 * Math.Max(k, .8f);
			canvas.FontColor = Color.FromArgb("#D9C08A");
			for (var m = 0; m < 12; m++)
			{
				var p = Sky.Place("Earth", new DateTime(2026, m + 1, 15, 0, 0, 0, DateTimeKind.Utc));
				var angle = -Math.Atan2(p.Y, p.X) * 180 / Math.PI;
				var under = Math.Sin(angle * Math.PI / 180) > 0;
				canvas.SaveState();
				canvas.Rotate((float)(under ? angle - 90 : angle + 90));
				canvas.DrawString(s_names[m], -30 * k, (under ? 419 : -431) * k, 60 * k, 12 * k, HorizontalAlignment.Center, VerticalAlignment.Center);
				canvas.RestoreState();
			}
		}
	}
}
