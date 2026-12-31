// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui.Controls.Shapes;
using Anim = Microsoft.Maui.Controls.Animation;

namespace AnimatedDialog;

/// <summary>
/// A page with a button that opens a pairing dialog. Everything that moves uses .NET MAUI's own animation API.
/// </summary>
public sealed class PairingPage : ContentPage
{
	const double W = 380, H = 490;
	readonly Stage _stage = new();
	readonly GraphicsView _view;
	readonly Border _card;
	readonly Label _title, _subtitle;
	readonly Label[] _levels;
	readonly Grid _noise;
	readonly GraphicsView _spinner = new() { WidthRequest = 50, HeightRequest = 50, Opacity = 0, InputTransparent = true, Drawable = new Arc(), HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
	readonly Button _open = new() { Text = "Pair earbuds…", HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
	readonly Button _connect;
	readonly Switch _noiseSwitch = new() { VerticalOptions = LayoutOptions.Center };
	bool _busy, _paired;

	public PairingPage()
	{
		Padding = 0;
		_view = new GraphicsView { Drawable = _stage, InputTransparent = true };
		_title = Text("Northwind Buds", 25, FontAttributes.Bold, Colors.White);
		_subtitle = Text("Nearby and ready to pair", 14, FontAttributes.None, Color.FromArgb("#98989F"));
		_levels = [Level(), Level(), Level()];
		_connect = new Button { Text = "Connect", FontSize = 16, FontAttributes = FontAttributes.Bold, TextColor = Colors.White, BackgroundColor = Color.FromArgb("#0A84FF"), CornerRadius = 25, HeightRequest = 50, WidthRequest = 316, Padding = 0, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
		_connect.Clicked += async (_, _) =>
		{
			if (_busy) return;
			_busy = true;
			if (_paired) await CloseAsync(); else await PairAsync();
			_busy = false;
		};
		_open.Clicked += async (_, _) => await OpenAsync();
		_noiseSwitch.Toggled += (_, e) => new Anim(v => { _stage.Calm = (float)v; _view.Invalidate(); }, e.Value ? 0 : 1, e.Value ? 1 : 0, Easing.CubicInOut).Commit(this, "calm", 16, 700);

		Label noiseText = Text("Noise cancellation", 15, FontAttributes.None, Colors.White);
		noiseText.HorizontalOptions = LayoutOptions.Start; noiseText.VerticalOptions = LayoutOptions.Center;
		_noiseSwitch.HorizontalOptions = LayoutOptions.End;
		_noise = new Grid { Opacity = 0, Children = { noiseText, _noiseSwitch } };

		AbsoluteLayout inside = new() { WidthRequest = W, HeightRequest = H };
		void Place(View v, double x, double y, double w, double h) { AbsoluteLayout.SetLayoutBounds(v, new Rect(x, y, w, h)); inside.Children.Add(v); }
		Place(_view, 0, 0, W, H);
		Place(_title, 0, 28, W, 34);
		Place(_subtitle, 0, 63, W, 22);
		for (int i = 0; i < 3; i++) Place(_levels[i], 75 + 115 * i - 50, 252, 100, 24);
		Place(_noise, 32, 350, 316, 40);
		Place(new Grid { Children = { _connect, _spinner } }, 0, 412, W, 54);
		_card = new Border
		{
			Content = inside, WidthRequest = W, HeightRequest = H, Padding = 0, StrokeThickness = 1, Stroke = Color.FromArgb("#38FFFFFF"), StrokeShape = new RoundRectangle { CornerRadius = 30 },
			Background = new LinearGradientBrush([new GradientStop(Color.FromArgb("#2A2A33"), 0), new GradientStop(Color.FromArgb("#17171D"), 1)], new Point(0, 0), new Point(0, 1)),
			Shadow = new Shadow { Brush = Colors.Black, Radius = 40, Offset = new Point(0, 18), Opacity = .5f },
			HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, IsVisible = false,
		};
		Background = new LinearGradientBrush([new GradientStop(Color.FromArgb("#1B2A4A"), 0), new GradientStop(Color.FromArgb("#3B1F4F"), 1)], new Point(0, 0), new Point(1, 1));
		Content = new Grid { Children = { _open, _card } };
	}

	static Label Text(string t, double size, FontAttributes a, Color c) => new() { Text = t, FontSize = size, FontAttributes = a, TextColor = c, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center };
	static Label Level() { Label l = Text("0%", 15, FontAttributes.Bold, Colors.White); l.Opacity = 0; return l; }

	void Run(string name, Action<float> set, double from, double to, uint ms, Easing easing) => new Anim(v => { set((float)v); _view.Invalidate(); }, from, to, easing).Commit(this, name, 16, ms);

	/// <summary>A soft spring: overshoots a little, then settles.</summary>
	static readonly Easing Spring = new(t => 1 - Math.Exp(-6.5 * t) * Math.Cos(9.5 * t) * (1 - t));

	/// <summary>Slides the dialog in from below, as it was before the pairing.</summary>
	async Task OpenAsync()
	{
		_open.IsVisible = false;
		Reset();
		_card.IsVisible = true;
		new Anim(v => { _stage.Time = (float)v; _view.Invalidate(); }, 0, 3600).Commit(this, "time", 16, 3_600_000);
		_ = _card.ScaleToAsync(1, 900, Spring);
		await _card.TranslateToAsync(0, 0, 900, Spring);
	}

	async Task PairAsync()
	{
		// The button shrinks into a spinner while the case opens and the earbuds rise.
		_connect.Text = "";
		new Anim(v => _connect.WidthRequest = v, 316, 50, Easing.CubicInOut).Commit(this, "button", 16, 380);
		_ = _spinner.FadeToAsync(1, 300);
		_ = _spinner.RotateToAsync(360 * 4, 2600);
		_ = Swap(_subtitle, "Connecting…");
		Run("lid", v => _stage.Lid = v, 0, 1, 520, Easing.CubicInOut);
		await Task.WhenAll(_spinner.ScaleToAsync(1, 380));
		Run("rise", v => _stage.Rise = v, 0, 1, 900, Spring);
		await _title.ScaleToAsync(1, 1250);

		// Connected: a burst of light, then the pieces fly apart into three battery rings.
		Run("flash", v => _stage.Flash = v, 0, 1, 900, Easing.CubicOut);
		Run("lid2", v => _stage.Lid = v, 1, 0, 420, Easing.CubicInOut);
		Run("spread", v => _stage.Spread = v, 0, 1, 950, Spring);
		_ = Swap(_subtitle, "Connected", Color.FromArgb("#30D158"));
		await _title.ScaleToAsync(1.06, 160, Easing.CubicOut);
		_ = _title.ScaleToAsync(1, 260, Easing.CubicIn);
		double[] full = [.92, .64, .88];
		for (int n = 0; n < 3; n++)
		{
			int i = n;
			Label l = _levels[i];
			l.TranslationY = 14; _ = l.FadeToAsync(1, 300); _ = l.TranslateToAsync(0, 0, 420, Easing.CubicOut);
			new Anim(v => { _stage.Battery[i] = (float)v; l.Text = $"{v * 100:0}%"; }, 0, full[i], Easing.CubicOut).Commit(this, "battery" + i, 16, 1100);
			await l.ScaleToAsync(1, 110);
		}
		Run("wave", v => _stage.Wave = v, 0, 1, 500, Easing.CubicOut);
		_noise.TranslationY = 16; _ = _noise.TranslateToAsync(0, 0, 420, Easing.CubicOut); await _noise.FadeToAsync(1, 420); _noise.InputTransparent = false;
		await _spinner.FadeToAsync(0, 160);
		_paired = true;
		new Anim(v => _connect.WidthRequest = v, 50, 316, Spring).Commit(this, "button", 16, 620);
		await _spinner.ScaleToAsync(1, 120);
		_connect.Text = "Done";
	}

	void Reset()
	{
		_paired = false;
		_stage.Reset();
		_card.TranslationY = Math.Max(Height, H) / 2 + H / 2 + 60; _card.Scale = .9;
		_subtitle.Text = "Nearby and ready to pair"; _subtitle.TextColor = Color.FromArgb("#98989F");
		foreach (Label level in _levels) { level.Text = "0%"; level.Opacity = 0; }
		_noiseSwitch.IsToggled = false; _noise.Opacity = 0; _noise.InputTransparent = true;
		_spinner.Rotation = 0; _spinner.Opacity = 0;
		_connect.Text = "Connect"; _connect.WidthRequest = 316;
	}

	async Task CloseAsync()
	{
		_ = _card.ScaleToAsync(.86, 420, Easing.CubicIn);
		await _card.TranslateToAsync(0, Height / 2 + H / 2 + 60, 420, Easing.CubicIn);
		this.AbortAnimation("time");
		_card.IsVisible = false;
		_open.IsVisible = true;
	}

	static async Task Swap(Label l, string text, Color? color = null)
	{
		await l.FadeToAsync(0, 130);
		l.Text = text; if (color != null) l.TextColor = color;
		l.TranslationY = 8; _ = l.TranslateToAsync(0, 0, 220, Easing.CubicOut);
		await l.FadeToAsync(1, 220);
	}

	sealed class Arc : IDrawable
	{
		public void Draw(ICanvas c, RectF r) { c.StrokeColor = Colors.White; c.StrokeSize = 3; c.StrokeLineCap = LineCap.Round; c.DrawArc(13, 13, 24, 24, 90, 180, false, false); }
	}
}

/// <summary>Draws the charging case, the earbuds, the radar rings, the battery rings and the sound wave.</summary>
sealed class Stage : IDrawable
{
	public float Time, Lid, Rise, Spread, Flash, Wave, Calm;
	public readonly float[] Battery = new float[3];
	static readonly Color Blue = Color.FromArgb("#0A84FF"), Green = Color.FromArgb("#30D158"), Cyan = Color.FromArgb("#64D2FF");

	public void Reset()
	{
		Time = Lid = Rise = Spread = Flash = Wave = Calm = 0;
		Array.Clear(Battery);
	}

	static float Mix(float a, float b, float t) => a + (b - a) * t;
	static LinearGradientPaint Down(string a, string b) => new() { StartPoint = new(0, 0), EndPoint = new(0, 1), StartColor = Color.FromArgb(a), EndColor = Color.FromArgb(b) };

	public void Draw(ICanvas c, RectF r)
	{
		c.Antialias = true;
		float cx = 190, bob = MathF.Sin(Time * 2.2f) * 4 * (1 - Math.Clamp(Spread, 0, 1)), cy = Mix(236, 185, Spread) + bob;

		// Radar rings, until connected.
		float radar = 1 - Math.Clamp(Spread * 2, 0, 1);
		if (radar > 0)
			for (int i = 0; i < 4; i++)
			{
				float p = (Time * .42f + i / 4f) % 1, rad = 62 + p * 88;
				c.StrokeSize = 2; c.StrokeColor = Blue.WithAlpha(MathF.Sin(p * MathF.PI) * .55f * radar);
				c.DrawCircle(cx, 242, rad);
			}

		if (Flash is > 0 and < 1)
		{
			c.StrokeSize = 14 * (1 - Flash); c.StrokeColor = Green.WithAlpha(.8f * (1 - Flash));
			c.DrawCircle(cx, 215, 40 + Flash * 150);
		}

		// Battery rings.
		for (int i = 0; i < 3; i++)
		{
			float a = Math.Clamp((Spread - .5f) * 2, 0, 1); if (a <= 0) break;
			float x = 75 + 115 * i;
			c.StrokeSize = 6; c.StrokeLineCap = LineCap.Round;
			c.StrokeColor = Colors.White.WithAlpha(.1f * a); c.DrawCircle(x, 185, 44);
			if (Battery[i] > .01f) { c.StrokeColor = Green; c.DrawArc(x - 44, 141, 88, 88, 90, 90 - 360 * Battery[i], true, false); }
		}

		float k = Mix(1, .4f, Spread);
		float rise = Rise * 62 * (1 - Math.Clamp(Spread * 1.6f, 0, 1));
		// Behind the case: the lid. It tips back as it opens.
		c.SaveState(); c.Translate(cx, cy); c.Scale(k, k);
		float open = Lid;
		float lidH = Mix(44, 26, open);
		c.SetFillPaint(open > .5f ? Down("#C9CCD6", "#9DA1AE") : Down("#FFFFFF", "#EEF0F5"), new RectF(-76, -52 - lidH * (open > 0 ? 1 : 0), 152, 60));
		PathF lid = new(); float top = -8 - Mix(44, 66, open);
		lid.MoveTo(-76, -8); lid.LineTo(-76, top + 34); lid.QuadTo(-76, top, -40, top); lid.LineTo(40, top); lid.QuadTo(76, top, 76, top + 34); lid.LineTo(76, -8); lid.Close();
		c.FillPath(lid);
		if (open > .05f) { c.FillColor = Color.FromArgb("#3A3D48").WithAlpha(open); c.FillRoundedRectangle(-66, -8 - 54 * open, 132, 54 * open + 6, 20); }
		c.RestoreState();

		// The earbuds: in the case, then up, then away to the sides.
		for (int side = -1; side <= 1; side += 2)
		{
			float x = Mix(cx + side * 32, 190 + side * 115, Spread), y = Mix(cy - 14 - rise, 185, Spread), s = Mix(.72f, .82f, Spread);
			c.SaveState(); c.Translate(x, y); c.Rotate(side * Mix(0, -8, Rise)); c.Scale(side * s, s);
			if (Rise > .01f || Lid > .3f) Bud(c);
			c.RestoreState();
		}

		// The case's body, in front of the earbuds.
		c.SaveState(); c.Translate(cx, cy); c.Scale(k, k);
		PathF body = new();
		body.MoveTo(-76, -6); body.LineTo(76, -6); body.LineTo(76, 34); body.QuadTo(76, 70, 40, 70); body.LineTo(-40, 70); body.QuadTo(-76, 70, -76, 34); body.Close();
		c.SetFillPaint(Down("#FFFFFF", "#C8CCD8"), new RectF(-76, -6, 152, 76)); c.FillPath(body);
		c.FillColor = Color.FromArgb("#22000000"); c.FillRectangle(-76, -7, 152, 1.5f);
		bool on = Spread > .1f; float blink = on ? 1 : .45f + .55f * MathF.Abs(MathF.Sin(Time * 3.2f));
		c.FillColor = (on ? Green : Lid > 0 ? Color.FromArgb("#FF9F0A") : Blue).WithAlpha(blink); c.FillCircle(0, 16, 4.5f);
		c.RestoreState();

		// The sound wave: calms down with noise cancellation.
		if (Wave > 0)
			for (int i = 0; i < 45; i++)
			{
				float u = (i - 22) / 22f, env = 1 - u * u * .75f;
				float n = MathF.Abs(MathF.Sin(i * .9f + Time * 7.5f) * .55f + MathF.Sin(i * 2.3f - Time * 11) * .3f + MathF.Sin(i * .37f + Time * 4) * .35f);
				float calm = .1f + .05f * MathF.Sin(i * .5f + Time * 3);
				float h = 3 + 46 * env * Mix(n, calm, Calm) * Wave;
				Color a = Mix3(Color.FromArgb("#FF375F"), Color.FromArgb("#FF9F0A"), i / 44f), b = Mix3(Blue, Cyan, i / 44f);
				c.FillColor = Mix3(a, b, Calm).WithAlpha(Wave);
				c.FillRoundedRectangle(190 + (i - 22) * 7 - 2, 314 - h / 2, 4, h, 2);
			}
	}

	static Color Mix3(Color a, Color b, float t) => new(Mix(a.Red, b.Red, t), Mix(a.Green, b.Green, t), Mix(a.Blue, b.Blue, t));

	/// <summary>One earbud (the right one; mirrored for the left).</summary>
	static void Bud(ICanvas c)
	{
		c.SetFillPaint(Down("#FFFFFF", "#BFC4D2"), new RectF(2, -6, 14, 52)); c.FillRoundedRectangle(2, -10, 14, 56, 7);
		c.FillColor = Color.FromArgb("#8A90A2"); c.FillRoundedRectangle(4.5f, 41, 9, 3, 1.5f);
		c.SaveState(); c.Rotate(-24); c.SetFillPaint(Down("#E3E6EE", "#A9AFBF"), new RectF(-27, -20, 18, 22)); c.FillEllipse(-26, -22, 17, 23); c.RestoreState();
		c.SetFillPaint(Down("#FFFFFF", "#D5D9E4"), new RectF(-18, -32, 38, 36)); c.FillEllipse(-18, -32, 36, 35);
		c.FillColor = Color.FromArgb("#4A4E5C"); c.FillRoundedRectangle(3, -22, 5, 12, 2.5f);
	}
}
