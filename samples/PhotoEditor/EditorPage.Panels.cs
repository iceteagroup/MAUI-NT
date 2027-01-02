// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.
// Parts are ported from Tiny Clips, Copyright (c) 2026 James Montemagno, MIT (samples/PhotoEditor.Engine/TinyClips/LICENSE).

using MauiNt.Modern;
using Microsoft.Maui.Platform.MauiGraphics;
using TinyClips.Core.Capture;
using TinyClips.Core.Editing;
using TinyClips.Photo;

namespace PhotoEditor;

sealed partial class EditorPage
{
	const double PanelWidth = 320;

	PhotoOutput _output = new();
	VerticalStackLayout _fields = new();
	ScrollView? _scroll;
	Side _shown;
	double _restore;

	/// <summary>The color whose picker is open.</summary>
	string? _well;
	View? _reveal;
	string? _opened;
	static readonly Dictionary<string, ImageSource> Thumbnails = [];

	void BuildPanel()
	{
		// A panel made again after a choice stays where it was scrolled.
		var offset = _panel is not null && _shown == _side ? Math.Max(_restore, _scroll!.ScrollY) : 0;
		Unfloat(ref _panel);
		_shown = _side;
		if (_side == Side.None) return;
		_reveal = null;
		_fields = new VerticalStackLayout { Spacing = 6, Padding = new Thickness(16, 0, 16, 14) };
		switch (_side)
		{
			case Side.Open: OpenFields(); break;
			case Side.Style: StyleFields(Mark!); break;
			case Side.Background: BackgroundFields(); break;
			case Side.Layers: LayerFields(); break;
			case Side.Tools: ToolFields(); break;
			case Side.Export when _session.NeedsReview: ReviewFields(); break;
			case Side.Export: ExportFields(); break;
		}
		var title = Ui.Text(_side switch { Side.Style => Name(Mark!.Tool), Side.Tools => "All tools", Side.Export when _session.NeedsReview => "Check the picture",
			Side.Open => _purpose switch { Purpose.Place => "Place a picture", Purpose.Backdrop => "Background picture", _ => "Open a picture" }, var side => side.ToString() }, 18, true);
		title.Margin = new Thickness(16, 0, 0, 0);
		var panel = new Grid { RowDefinitions = [new(50), new(GridLength.Star)], ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
		panel.Add(title);
		panel.Add(new IconButton("Close", "Close the panel", () => { Flush(); Open(Side.None); }), 1);
		var scroll = _scroll = new ScrollView { Content = _fields };
		_restore = offset;
		_fields.SizeChanged += (_, _) => Dispatcher.Dispatch(() =>
		{
			if (_scroll != scroll || scroll.Height <= 0) return;
			if (_reveal is { } picker)
			{
				_reveal = null;
				_restore = 0;
				_ = scroll.ScrollToAsync(0, Math.Max(0, picker.Y + picker.Height + 12 - scroll.Height), false);
				return;
			}
			if (_restore <= 0) return;
			_ = scroll.ScrollToAsync(0, _restore, false);
			_restore = 0;
		});
		panel.Add(scroll, 0, 1);
		panel.SetColumnSpan(scroll, 2);
		_panel = Float(panel, LayoutOptions.Fill, LayoutOptions.End, new(10, 0, 10, 10), 24, material: new FrostedGlassMaterial());
		PlacePanel(_panel);
	}

	void PlacePanel(View panel)
	{
		if (_wide)
		{
			(panel.HorizontalOptions, panel.VerticalOptions, panel.Margin) = (LayoutOptions.End, LayoutOptions.Start, new(0, 72, 12, 12));
			panel.WidthRequest = PanelWidth;
		}
		else
		{
			(panel.HorizontalOptions, panel.VerticalOptions, panel.Margin) = (LayoutOptions.Fill, LayoutOptions.End, new(10, 0, 10, 10));
			panel.WidthRequest = -1;
			panel.MaximumHeightRequest = Math.Max(160, Height * .46);
		}
	}

	// ── Fields ────────────────────────────────────────────────────────────

	internal ScrollView? PanelScroll => _scroll;

	void Heading(string text)
	{
		var label = Ui.Text(text, 13, true, Ui.Muted);
		label.Margin = new Thickness(0, 6, 0, 2);
		_fields.Add(label);
	}

	void Choice<T>(string title, IEnumerable<T> values, T current, Func<T, string> name, Action<T> change, string id = "")
	{
		Heading(title);
		_fields.Add(Ui.Choices(values, current, name, change, id));
	}

	/// <summary>A number: it changes the picture while it moves.</summary>
	void Number(string title, double value, double minimum, double maximum, string format, Action<double> change, double step = 1)
	{
		var row = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], Margin = new Thickness(0, 6, 0, 0) };
		var text = Ui.Text(value.ToString(format), 13, false, Ui.Muted);
		row.Add(Ui.Text(title, 13, true, Ui.Muted));
		row.Add(text, 1);
		var slider = new Slider(minimum, maximum, Math.Clamp(value, minimum, maximum))
		{
			AutomationId = title, MinimumTrackColor = Ui.Accent, MaximumTrackColor = Color.FromArgb("#30203A66"), ThumbColor = Colors.White, HeightRequest = 32,
		};
		SemanticProperties.SetDescription(slider, title);
		var last = value;
		slider.ValueChanged += (_, e) =>
		{
			var next = Math.Round(e.NewValue / step) * step;
			if (next == last) return;
			last = next;
			text.Text = next.ToString(format);
			change(next);
		};
		slider.DragCompleted += (_, _) => Flush();
		_fields.Add(row);
		_fields.Add(slider);
	}

	void Switch(string title, bool value, Action<bool> change)
	{
		var row = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)], HeightRequest = 42 };
		var toggle = new Switch { IsToggled = value, AutomationId = title, OnColor = Ui.Accent, VerticalOptions = LayoutOptions.Center };
		SemanticProperties.SetDescription(toggle, title);
		toggle.Toggled += (_, e) => { change(e.Value); Flush(); };
		row.Add(Ui.Text(title));
		row.Add(toggle, 1);
		_fields.Add(row);
	}

	/// <summary>The palette, and a picker for every other color. The change shows at once; <see cref="Settle"/> makes it a step.</summary>
	void Inks(string title, InkColor current, Action<InkColor> change, bool none = false)
	{
		void Settled(InkColor color)
		{
			change(color);
			Settle();
		}
		Heading(title);
		var row = Ui.Wrap();
		if (none)
		{
			var button = Ui.Button("None", () => Settled(default), current.A == 0, title + " None");
			button.Margin = new Thickness(3, 0, 8, 6);
			row.Add(button);
		}
		foreach (var (name, color) in ScreenshotPalette.Inks)
			row.Add(Ui.Swatch($"{title} {name}", new SolidColorBrush(color.Maui()), null, color == current, () => Settled(color), 32));
		var other = current.A > 0 && !ScreenshotPalette.Inks.Any(i => i.Color == current);
		row.Add(Well(title + " Other", other ? current : null));
		_fields.Add(row);
		Picker(title + " Other", current, change);
	}

	void Settle()
	{
		Flush();
		Refresh();
	}

	static readonly Brush Rainbow = new LinearGradientBrush([.. Enumerable.Range(0, 7).Select(i => new GradientStop(Color.FromHsv(i / 6f % 1, .8f, 1), i / 6f))], new(0, 0), new(1, 1));

	/// <summary>A swatch that opens and closes the picker of its color.</summary>
	View Well(string id, InkColor? color) => Ui.Swatch(id, color is { } c ? new SolidColorBrush(c.Maui()) : Rainbow, null, _well == id || color is not null, () =>
	{
		Flush();
		_opened = _well = _well == id ? null : id;
		Refresh();
	}, 32);

	/// <summary>The picker and the code of a color, when its well is open.</summary>
	void Picker(string id, InkColor current, Action<InkColor> change)
	{
		if (_well != id) return;
		if (current.A == 0) current = InkColor.White;
		var picker = new ColorPicker { Color = current.Maui(), ShowAlpha = true, Presets = [], AutomationId = id + " picker" };
		var code = Field(id + " code", "#RRGGBB", current.Maui().ToHex());
		picker.ColorChanged += (_, e) =>
		{
			code.Text = e.NewColor.ToHex();
			change(e.NewColor.ToInk());
		};
		void Typed()
		{
			if (Color.TryParse(code.Text, out var color) && color.ToInk() != picker.Color.ToInk()) picker.Color = color;
		}
		code.Completed += (_, _) => Typed();
		code.Unfocused += (_, _) => Typed();
		_fields.Add(picker);
		_fields.Add(code);
		if (_opened == id) _reveal = code;
		_opened = null;
	}

	static Entry Field(string id, string hint, string text, bool number = false)
	{
		var entry = new Entry
		{
			Text = text, Placeholder = hint, AutomationId = id, FontSize = 15, TextColor = Ui.Ink, BackgroundColor = Color.FromArgb("#B0FFFFFF"),
			Keyboard = number ? Keyboard.Numeric : Keyboard.Plain, IsSpellCheckEnabled = false, IsTextPredictionEnabled = false,
		};
		SemanticProperties.SetDescription(entry, id);
		return entry;
	}

	/// <summary>A gradient: one of the palette's, and then its two colors and its direction.</summary>
	/// <param name="along">Whether the gradient can follow the line it is on, instead of an angle.</param>
	void Gradients(string title, AnnotationGradient? current, Action<AnnotationGradient?> change, bool along = false)
	{
		var now = current;
		void Live(AnnotationGradient? next)
		{
			now = next;
			change(next);
		}
		Heading(title);
		var row = Ui.Wrap();
		var none = Ui.Button("None", () => { Live(null); Settle(); }, current is null, title + " None");
		none.Margin = new Thickness(3, 0, 8, 6);
		row.Add(none);
		foreach (var preset in ScreenshotPalette.Gradients)
		{
			var (start, end) = (preset.Primary, preset.Secondary!.Value);
			row.Add(Ui.Swatch($"{title} {preset.Label}", new LinearGradientBrush([new(start.Maui(), 0), new(end.Maui(), 1)], new(0, 0), new(1, 1)), null,
				current?.Start == start && current.End == end, () => { Live(new(start, end, now?.Angle)); Settle(); }, 32));
		}
		_fields.Add(row);
		if (current is null) return;
		Ends(title, current.Start, current.End, c => Live(now! with { Start = c }), c => Live(now! with { End = c }));
		if (along) Switch(title + " along the line", current.Angle is null, v => { Live(now! with { Angle = v ? null : 45 }); Settle(); });
		if (!along || current.Angle is not null) Number(title + " direction", current.Angle ?? 45, 0, 360, "0°", n => Live(now! with { Angle = n }));
	}

	void Ends(string title, InkColor from, InkColor to, Action<InkColor> start, Action<InkColor> end)
	{
		var wells = new HorizontalStackLayout { Spacing = 8 };
		foreach (var (name, color) in new[] { ("from", from), ("to", to) })
		{
			wells.Add(Ui.Text(name == "from" ? "From" : "To", 13, false, Ui.Muted));
			wells.Add(Well($"{title} {name}", color));
		}
		_fields.Add(wells);
		Picker(title + " from", from, start);
		Picker(title + " to", to, end);
	}

	/// <summary>Where the selected mark is, in pixels from the top left corner of the visible photo, and its size and angle.</summary>
	void PositionFields()
	{
		if (Selected is null) return;
		Heading("Position and size");
		var grid = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = 8, RowSpacing = 6 };
		var fields = new List<(Entry Entry, Func<AnnotationSnapshot, double> Read)>();
		void Show()
		{
			if (Mark is { } mark)
				foreach (var (entry, read) in fields) entry.Text = read(mark).ToString("0.#");
		}
		void Add(string name, Func<AnnotationSnapshot, double> read, Func<AnnotationSnapshot, double, AnnotationSnapshot> write)
		{
			var entry = Field(name, name, "", number: true);
			void Typed()
			{
				if (Selected is not { Mark: var mark } layer || entry.Text == read(mark).ToString("0.#")) return;
				if (double.TryParse(entry.Text, out var value) && double.IsFinite(value))
				{
					try
					{
						Stage(Scene.Put(layer with { Mark = write(mark, Math.Clamp(value, -PhotoAsset.MaximumEdge, PhotoAsset.MaximumEdge)) }));
						Flush();
					}
					catch (TextFitException)
					{
						// The text has no room at this size.
					}
				}
				Show();
			}
			entry.Completed += (_, _) => Typed();
			entry.Unfocused += (_, _) => Typed();
			var (row, column) = (fields.Count / 2, fields.Count % 2 * 2);
			if (column == 0) grid.RowDefinitions.Add(new(GridLength.Auto));
			grid.Add(Ui.Text(name, 13, false, Ui.Muted), column, row);
			grid.Add(entry, column + 1, row);
			fields.Add((entry, read));
		}
		AnnotationSnapshot Move(AnnotationSnapshot mark, double dx, double dy) =>
			Hold(ScreenshotCropFrame.Translate(mark, (int)Math.Round(dx), (int)Math.Round(dy)));
		AnnotationSnapshot Size(AnnotationSnapshot mark, double width, double height) =>
			PhotoTools.Resize(mark, Hold(mark with { Bounds = mark.Bounds with { Width = Math.Max(1, width), Height = Math.Max(1, height) } }).Bounds);
		// A mask stays on the photo.
		AnnotationSnapshot Hold(AnnotationSnapshot mark) => mark.Tool == EditTool.Redact ? mark with { Bounds = PhotoTools.Clip(mark.Bounds, Scene.Image) } : mark;
		double Ratio(AnnotationSnapshot mark) => Canvas.KeepsRatio(mark) ? mark.Bounds.Height / Math.Max(1, mark.Bounds.Width) : 0;
		Add("X", m => m.Bounds.X - Scene.Visible.X, (m, v) => Move(m, v - (m.Bounds.X - Scene.Visible.X), 0));
		Add("Y", m => m.Bounds.Y - Scene.Visible.Y, (m, v) => Move(m, 0, v - (m.Bounds.Y - Scene.Visible.Y)));
		Add("Width", m => m.Bounds.Width, (m, v) => Size(m, v, Ratio(m) is > 0 and var r ? v * r : m.Bounds.Height));
		Add("Height", m => m.Bounds.Height, (m, v) => Size(m, Ratio(m) is > 0 and var r ? v / r : m.Bounds.Width, v));
		if (Mark!.Tool.StoresRotation()) Add("Angle", m => m.Rotation, (m, v) => PhotoTools.Rotate(m, v));
		Show();
		_fields.Add(grid);
	}

	// ── The look of a mark ────────────────────────────────────────────────

	void StyleFields(AnnotationSnapshot mark)
	{
		// The mark as it is when a field changes, not when the panel was made.
		AnnotationSnapshot Now() => Mark ?? mark;
		void Live(Func<AnnotationSnapshot, AnnotationSnapshot> change) => Change(change(Now()));
		void Set(Func<AnnotationSnapshot, AnnotationSnapshot> change)
		{
			Live(change);
			Settle();
		}
		void Reflow(Func<AnnotationSnapshot, AnnotationSnapshot> change, bool settle = true)
		{
			var before = Now();
			try
			{
				Change(PhotoText.Edit(before, change(before), Scene));
			}
			catch (TextFitException)
			{
				return; // It would not fit the picture: the text stays as it was.
			}
			if (!settle) return;
			Flush();
			Refresh();
		}
		switch (mark.Tool)
		{
			case EditTool.Arrow or EditTool.Line or EditTool.Pen or EditTool.Shape:
				if (mark.Tool == EditTool.Shape)
				{
					Choice("Shape", Enum.GetValues<ShapeKind>(), mark.Shape, Name, s => Set(m => m with { Shape = s }));
					Switch("Keep the proportions", Canvas.LockShape, v => Canvas.LockShape = v);
				}
				if (mark.Tool == EditTool.Arrow)
					Choice("Style", [ArrowPreset.Classic, ArrowPreset.Tapered], mark.Arrow.Preset, s => s.ToString(),
						s => Set(m => m with { Arrow = ArrowShapeOptions.For(s) with { Bend = m.Arrow.Bend } }));
				Inks("Color", mark.Gradient is null && mark.StrokeGradient is null ? mark.Color : default, c => Live(m => m with { Color = c, Gradient = null, StrokeGradient = null }));
				if (mark.Tool.UsesGradient())
					Gradients("Gradient", mark.StrokeGradient ?? (mark.Gradient is { } named ? AnnotationGradient.For(named) : null),
						g => Live(m => m with { Gradient = null, StrokeGradient = g }), along: mark.Tool is EditTool.Arrow or EditTool.Line);
				Number("Thickness", mark.Thickness, 1, 40, "0 px", n => Live(m => m with { Thickness = n }));
				if (mark.Tool.UsesFill(mark.Shape))
				{
					Inks("Fill", mark.FillGradient is null ? mark.FillColor : default, c => Live(m => m with { FillColor = c, FillGradient = null }), none: true);
					Gradients("Fill gradient", mark.FillGradient, g => Live(m => m with { FillGradient = g, FillColor = g is not null && m.FillColor.A == 0 ? g.Start : m.FillColor }));
					if (mark.Shape == ShapeKind.Rectangle) Number("Corners", mark.CornerRadius, 0, 100, "0 px", n => Live(m => m with { CornerRadius = n }));
				}
				if (mark.Tool == EditTool.Arrow) Number("Bend", mark.Arrow.Bend, -1, 1, "0.00", n => Live(m => m with { Arrow = m.Arrow with { Bend = n } }), .01);
				if (mark.Tool.UsesOutline())
				{
					Number("Outline", mark.OutlineWidth, 0, 20, "0 px", n => Live(m => m with { OutlineWidth = n, OutlineColor = m.OutlineColor.A == 0 ? InkColor.White : m.OutlineColor }));
				}
				break;
			case EditTool.Text or EditTool.Callout:
				var editor = new Editor { Text = mark.Text, AutomationId = "Words", HeightRequest = 76, FontSize = 16, MaxLength = 2000, TextColor = Ui.Ink, BackgroundColor = Color.FromArgb("#B0FFFFFF") };
				SemanticProperties.SetDescription(editor, "Words");
				editor.TextChanged += (_, e) =>
				{
					if (!string.IsNullOrWhiteSpace(e.NewTextValue)) Reflow(m => m with { Text = e.NewTextValue }, settle: false);
				};
				_fields.Add(editor);
				if (mark.Tool == EditTool.Callout)
					Choice("Bubble", Enum.GetValues<CalloutShape>(), mark.CalloutShape, s => s.ToString(), s => Reflow(m =>
					{
						var (box, color) = CalloutAppearance.ForShape(s, m.TextBoxStyle, m.Color, CalloutAppearance.AgentKey, m.FontSize, m.CalloutShape);
						return m with { CalloutShape = s, TextBoxStyle = box, Color = color };
					}));
				Choice("Box", Enum.GetValues<TextBoxPreset>().Where(p => p != TextBoxPreset.Custom), mark.TextBoxStyle.Preset, p => p.ToString(), p => Reflow(m =>
				{
					var (box, color) = TextBoxStyle.Resolve(p, CalloutAppearance.AgentKey, m.FontSize);
					return m with { TextBoxStyle = box, Color = color };
				}));
				Inks("Color", mark.Color, c => Live(m => m with { Color = c, TextBoxStyle = m.TextBoxStyle.WithExplicitForeground() }));
				Number("Size", mark.FontSize, 8, Math.Max(120, SmallSide / 3), "0 px", n => Reflow(m => m with { FontSize = n }, settle: false));
				Switch("Bold", mark.Bold, v => Reflow(m => m with { Bold = v }));
				Switch("Italic", mark.Italic, v => Reflow(m => m with { Italic = v }));
				break;
			case EditTool.Counter:
				Inks("Color", mark.Color, c => Live(m => m with { Color = c }));
				Inks("Number", mark.TextColor, c => Live(m => m with { TextColor = c }));
				break;
			case EditTool.Magnify:
				Number("Magnification", mark.Lens.Zoom, 1, 5, "0.0×", n => Live(m => m with { Lens = m.Lens with { Zoom = n } }), .1);
				Switch("Glass", mark.Lens.GlassOptics, v => Live(m => m with { Lens = m.Lens with { GlassOptics = v } }));
				break;
			case EditTool.Redact:
				Choice("Style", [RedactionStyle.Solid, RedactionStyle.Pixelate, RedactionStyle.Blur], mark.RedactStyle, s => s.ToString(), s => Set(m => m with { RedactStyle = s }));
				if (mark.RedactStyle != RedactionStyle.Solid)
				{
					Choice("Strength", Enum.GetValues<RedactionLevel>(), mark.Redaction, s => s.ToString(), s => Set(m => m with { Redaction = s }));
					_fields.Add(Note("Short text can sometimes be guessed through a blur or pixels. Solid leaves nothing behind."));
				}
				break;
			case EditTool.Spotlight:
				Choice("Shape", Enum.GetValues<SpotlightShape>(), mark.Spotlight.Shape, s => s.ToString(), s => Set(m => m with { Spotlight = m.Spotlight with { Shape = s } }));
				Number("Darkness", mark.Spotlight.Opacity, 0, 1, "P0", n => Live(m => m with { Spotlight = m.Spotlight with { Opacity = n } }), .01);
				Switch("Also over the background", mark.Spotlight.IncludeBackground, v => Live(m => m with { Spotlight = m.Spotlight with { IncludeBackground = v } }));
				break;
			case EditTool.Pointer:
				var pointer = mark.Pointer ?? PointerAppearance.Default;
				Choice("Style", Enum.GetValues<PointerStyle>(), pointer.Style, s => s.ToString(), s => Set(m => m with { Pointer = (m.Pointer ?? pointer) with { Style = s } }));
				Inks("Color", pointer.Fill, c => Live(m => m with { Pointer = (m.Pointer ?? pointer) with { Fill = c } }));
				break;
			case EditTool.Emoji:
				var emojis = Ui.Wrap();
				foreach (var emoji in EmojiAnnotationMath.Common)
				{
					var button = Ui.Button(emoji, () => Set(m => m with { Text = emoji }), emoji == mark.Text);
					(button.WidthRequest, button.HeightRequest, button.FontSize, button.Padding, button.Margin) = (44, 44, 22, 0, new Thickness(0, 0, 6, 6));
					emojis.Add(button);
				}
				_fields.Add(emojis);
				break;
			case EditTool.Image:
				Number("Corners", mark.ImageAppearance.CornerRadius, 0, 100, "0 px", n => Live(m => m with { ImageAppearance = m.ImageAppearance with { CornerRadius = n } }));
				Number("Opacity", mark.ImageAppearance.Opacity, 0, 1, "P0", n => Live(m => m with { ImageAppearance = m.ImageAppearance with { Opacity = n } }), .01);
				Switch("Shadow", mark.ImageAppearance.DropShadow.Enabled, v => Live(m => m with
				{
					ImageAppearance = m.ImageAppearance with { DropShadow = m.ImageAppearance.DropShadow with { Enabled = v } },
				}));
				break;
		}
		PositionFields();
	}

	static Label Note(string text)
	{
		var label = Ui.Text(text, 13, false, Ui.Muted);
		label.LineBreakMode = LineBreakMode.WordWrap;
		return label;
	}

	// ── The background ────────────────────────────────────────────────────

	void UseBackground(Action<PhotoBackgroundEdit> change)
	{
		var canvas = Scene.Style.Canvas;
		var edit = new PhotoBackgroundEdit(Scene);
		change(edit);
		var preview = edit.Preview;
		if (canvas.Backdrop == LookBackdrop.None && canvas.Corners == 0 && canvas.Shadow == 0 && preview.Style.Canvas.Backdrop != LookBackdrop.None)
			preview = preview with { Style = preview.Style with { Canvas = preview.Style.Canvas with { Padding = Math.Clamp(Math.Round(SmallSide / 9), 24, 160), Corners = 24, Shadow = 24 } } };
		Commit(preview, EditTool.Select, Selected?.Id);
	}

	void BackgroundFields()
	{
		var canvas = Scene.Style.Canvas;
		void Live(Func<ScreenshotLookCanvas, ScreenshotLookCanvas> change) =>
			Stage(Scene with { Style = Scene.Style with { Canvas = change(Scene.Style.Canvas) } });

		LookFields();
		void Framed(Func<LookFrame, LookFrame> change)
		{
			Live(c => c with { Frame = change(c.Frame) });
			Canvas.Fit();
			Settle();
		}

		Heading("Pictures");
		var pictures = Ui.Wrap();
		foreach (var (name, create) in SamplePictures.Backdrops)
		{
			if (!Thumbnails.TryGetValue(name, out var thumbnail))
			{
				var png = PhotoRenderer.Encode(PhotoScene.Open(create()), new(Percent: 20));
				Thumbnails[name] = thumbnail = ImageSource.FromStream(() => new MemoryStream(png));
			}
			pictures.Add(Ui.Swatch(name, null, thumbnail, Scene.GalleryId == name, () => UseBackground(e => e.Use(create(), name)), 54));
		}
		_fields.Add(pictures);
		var own = Ui.Wrap();
		own.Add(Ui.Button("Your own…", () => Pick(Purpose.Backdrop)));
		var none = Ui.Button("None", () => Commit(Scene with
		{
			Backdrop = null, GalleryId = null,
			Style = Scene.Style with { Canvas = canvas with { Backdrop = LookBackdrop.None, Primary = null, Secondary = null, Direction = null, Padding = 0, Corners = 0, Shadow = 0 } },
		}, EditTool.Select, Selected?.Id), canvas.Backdrop == LookBackdrop.None, "No background");
		none.Margin = new Thickness(8, 0, 0, 0);
		own.Add(none);
		_fields.Add(own);

		void Presets(string title, IEnumerable<BackgroundPreset> presets)
		{
			Heading(title);
			var row = Ui.Wrap();
			foreach (var preset in presets)
			{
				Brush paint = preset.Secondary is { } second
					? new LinearGradientBrush([new(preset.Primary.Maui(), 0), new(second.Maui(), 1)], new(0, 0), new(1, 1))
					: new SolidColorBrush(preset.Primary.Maui());
				row.Add(Ui.Swatch(title + " " + preset.Label, paint, null, canvas.Primary == preset.Primary && canvas.Secondary == preset.Secondary, () => UseBackground(e => e.Use(preset))));
			}
			if (title == "Colors")
				row.Add(Ui.Swatch("Colors Other", Rainbow, null, _well == "Background color", () =>
				{
					_opened = _well = "Background color";
					if (canvas.Backdrop == LookBackdrop.Solid) Settle();
					else UseBackground(e => e.Select(LookBackdrop.Solid));
				}));
			_fields.Add(row);
		}
		if (canvas.Backdrop == LookBackdrop.Keep)
			Choice("Placement", Enum.GetValues<BackgroundImagePlacement>(), canvas.Frame.Placement, p => p.ToString(), p => Framed(f => f with { Placement = p }));
		Presets("Gradients", ScreenshotPalette.Gradients);
		if (canvas is { Backdrop: LookBackdrop.Gradient, Primary: { } first, Secondary: { } last })
		{
			Ends("Background", first, last, c => Live(s => s with { Primary = c }), c => Live(s => s with { Secondary = c }));
			Number("Direction", canvas.Direction ?? 45, 0, 360, "0°", n => Live(c => c with { Direction = n }));
		}
		Presets("Colors", ScreenshotPalette.Solids);
		if (canvas is { Backdrop: LookBackdrop.Solid, Primary: { } solid }) Picker("Background color", solid, c => Live(s => s with { Primary = c }));
		Number("Padding", canvas.Padding, 0, 160, "0 px", n => Live(c => c with { Padding = n }));
		Number("Corners", canvas.Corners, 0, 60, "0 px", n => Live(c => c with { Corners = n }));
		Number("Shadow", canvas.Shadow, 0, 40, "0", n => Live(c => c with { Shadow = n }));
		Choice("Frame", Enum.GetValues<ExportFramePreset>(), canvas.Frame.Preset, p => p switch
		{
			ExportFramePreset.Square => "1:1", ExportFramePreset.LandscapeFourByThree => "4:3", ExportFramePreset.LandscapeSixteenByNine => "16:9",
			ExportFramePreset.PortraitThreeByFour => "3:4", ExportFramePreset.PortraitNineBySixteen => "9:16", _ => "Original",
		}, p => Framed(f => f with { Preset = p }));
		if (canvas.Frame.Preset == ExportFramePreset.Original) return;
		Choice("Photo across", Enum.GetValues<ExportHorizontalAlignment>(), canvas.Frame.Horizontal, a => a.ToString(), a => Framed(f => f with { Horizontal = a }), "Across ");
		Choice("Photo down", Enum.GetValues<ExportVerticalAlignment>(), canvas.Frame.Vertical, a => a.ToString(), a => Framed(f => f with { Vertical = a }), "Down ");
	}

	// ── Layers, tools and export ──────────────────────────────────────────

	static Grid Row(string icon, string text, bool selected, Action action)
	{
		var row = new Grid { ColumnDefinitions = [new(40), new(GridLength.Star)], HeightRequest = 46, BackgroundColor = selected ? Ui.Chip : Colors.Transparent };
		row.Add(Ui.Icon(icon));
		var label = Ui.Text(text, 15);
		label.InputTransparent = true;
		row.Add(label, 1);
		var button = Ui.Invisible(text, action);
		row.Add(button);
		row.SetColumnSpan(button, 2);
		return row;
	}

	void LayerFields()
	{
		if (Scene.Layers.IsEmpty) _fields.Add(Note("Nothing is drawn on the picture yet."));
		for (var i = Scene.Layers.Length - 1; i >= 0; i--)
		{
			var (layer, index) = (Scene.Layers[i], i);
			var row = Row(layer.Mark.Tool.ToString(), Name(layer.Mark), layer.Id == Selected?.Id, () => Present(EditTool.Select, layer.Id));
			if (index < Scene.Layers.Length - 1)
			{
				row.ColumnDefinitions.Add(new(GridLength.Auto));
				row.Add(new IconButton("Up", "Bring forward " + Name(layer.Mark), () =>
					Commit(Scene with { Layers = Scene.Layers.RemoveAt(index).Insert(index + 1, layer) }, EditTool.Select, layer.Id)), 2);
			}
			_fields.Add(row);
		}
	}

	void ToolFields()
	{
		foreach (var (title, tools) in new[] { ("Draw", DrawingTools), ("Point out and hide", FocusTools), ("Frame", [EditTool.Crop]) })
		{
			Heading(title);
			var grid = new Grid { ColumnDefinitions = [new(GridLength.Star), new(GridLength.Star)] };
			for (var i = 0; i < tools.Length; i++)
			{
				var tool = tools[i];
				if (i % 2 == 0) grid.RowDefinitions.Add(new(46));
				grid.Add(Row(tool.ToString(), Name(tool), tool == Canvas.Tool, () => Choose(tool)), i % 2, i / 2);
			}
			_fields.Add(grid);
		}
	}

	void ExportFields()
	{
		void Set(PhotoOutput next)
		{
			_output = next;
			Refresh();
		}
		Choice("Format", Enum.GetValues<PhotoFormat>(), _output.Format, f => f.ToString().ToUpperInvariant(), f => Set(_output with { Format = f }));
		var frame = Scene.Layout().FrameSize;
		Choice("Size", [100, 75, 50, 25], _output.Percent, p => $"{p}%", p => Set(_output with { Percent = p }));
		var size = ScreenshotExportSize.Create(frame, _output.Percent);
		_fields.Add(Note($"{size.Width} × {size.Height} pixels"));
		if (_output.Format != PhotoFormat.Png) Number("Quality", _output.Quality, 40, 100, "0", n => _output = _output with { Quality = (int)n });
		var save = Ui.Button(Files.IsPhone ? "Share" : "Save", () => Run(Export), selected: true, id: "Save");
		save.HeightRequest = 46;
		save.Margin = new Thickness(0, 10, 0, 0);
		_fields.Add(save);
		if (!Files.HasClipboard) return;
		var copy = Ui.Button("Copy", () => Run(Copy), id: "Copy the picture");
		copy.HeightRequest = 46;
		_fields.Add(copy);
	}
}
