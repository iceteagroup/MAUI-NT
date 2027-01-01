// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.
// Parts are ported from Tiny Clips, Copyright (c) 2026 James Montemagno, MIT (samples/PhotoEditor.Engine/TinyClips/LICENSE).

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
	static readonly Dictionary<string, ImageSource> Thumbnails = [];

	void BuildPanel()
	{
		// A panel made again after a choice stays where it was scrolled.
		var offset = _panel is not null && _shown == _side ? Math.Max(_restore, _scroll!.ScrollY) : 0;
		Unfloat(ref _panel);
		_shown = _side;
		if (_side == Side.None) return;
		_fields = new VerticalStackLayout { Spacing = 6, Padding = new Thickness(16, 0, 16, 14) };
		switch (_side)
		{
			case Side.Style: StyleFields(Mark!); break;
			case Side.Background: BackgroundFields(); break;
			case Side.Layers: LayerFields(); break;
			case Side.Tools: ToolFields(); break;
			case Side.Export: ExportFields(); break;
		}
		var title = Ui.Text(_side switch { Side.Style => Name(Mark!.Tool), Side.Tools => "All tools", var side => side.ToString() }, 18, true);
		title.Margin = new Thickness(16, 0, 0, 0);
		var panel = new Grid { RowDefinitions = [new(50), new(GridLength.Star)], ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto)] };
		panel.Add(title);
		panel.Add(new IconButton("Close", "Close the panel", () => { Flush(); Open(Side.None); }), 1);
		var scroll = _scroll = new ScrollView { Content = _fields };
		_restore = offset;
		_fields.SizeChanged += (_, _) => Dispatcher.Dispatch(() =>
		{
			if (_scroll != scroll || _restore <= 0 || scroll.Height <= 0) return;
			_ = scroll.ScrollToAsync(0, _restore, false);
			_restore = 0;
		});
		panel.Add(scroll, 0, 1);
		panel.SetColumnSpan(scroll, 2);
		_panel = Float(panel, LayoutOptions.Fill, LayoutOptions.End, new(10, 0, 10, 10), 24, material: MgGlassMaterial.Sheet);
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

	void Choice<T>(string title, IEnumerable<T> values, T current, Func<T, string> name, Action<T> change)
	{
		Heading(title);
		_fields.Add(Ui.Choices(values, current, name, change));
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

	void Inks(string title, InkColor current, Action<InkColor> change, bool none = false)
	{
		Heading(title);
		var row = Ui.Wrap();
		if (none)
		{
			var button = Ui.Button("None", () => change(default), current.A == 0, title + " None");
			button.Margin = new Thickness(3, 0, 8, 6);
			row.Add(button);
		}
		foreach (var (name, color) in ScreenshotPalette.Inks)
			row.Add(Ui.Swatch($"{title} {name}", new SolidColorBrush(color.Maui()), null, color == current, () => change(color), 32));
		_fields.Add(row);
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
			Flush();
			Refresh();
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
				Inks("Color", mark.Gradient is null && mark.StrokeGradient is null ? mark.Color : default, c => Set(m => m with { Color = c, Gradient = null, StrokeGradient = null }));
				Number("Width", mark.Thickness, 1, 40, "0 px", n => Live(m => m with { Thickness = n }));
				if (mark.Tool.UsesFill(mark.Shape))
				{
					Inks("Fill", mark.FillColor, c => Set(m => m with { FillColor = c, FillGradient = null }), none: true);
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
				Inks("Color", mark.Color, c => Set(m => m with { Color = c, TextBoxStyle = m.TextBoxStyle.WithExplicitForeground() }));
				Number("Size", mark.FontSize, 8, Math.Max(120, SmallSide / 3), "0 px", n => Reflow(m => m with { FontSize = n }, settle: false));
				Switch("Bold", mark.Bold, v => Reflow(m => m with { Bold = v }));
				Switch("Italic", mark.Italic, v => Reflow(m => m with { Italic = v }));
				break;
			case EditTool.Counter:
				Inks("Color", mark.Color, c => Set(m => m with { Color = c }));
				Inks("Number", mark.TextColor, c => Set(m => m with { TextColor = c }));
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
				Inks("Color", pointer.Fill, c => Set(m => m with { Pointer = (m.Pointer ?? pointer) with { Fill = c } }));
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
	}

	static Label Note(string text)
	{
		var label = Ui.Text(text, 13, false, Ui.Muted);
		label.LineBreakMode = LineBreakMode.WordWrap;
		return label;
	}

	// ── The background ────────────────────────────────────────────────────

	void BackgroundFields()
	{
		var canvas = Scene.Style.Canvas;
		void Use(Action<PhotoBackgroundEdit> change)
		{
			var edit = new PhotoBackgroundEdit(Scene);
			change(edit);
			var preview = edit.Preview;
			if (canvas.Backdrop == LookBackdrop.None && canvas.Corners == 0 && canvas.Shadow == 0 && preview.Style.Canvas.Backdrop != LookBackdrop.None)
				preview = preview with { Style = preview.Style with { Canvas = preview.Style.Canvas with { Padding = Math.Clamp(Math.Round(SmallSide / 9), 24, 160), Corners = 24, Shadow = 24 } } };
			Commit(preview, EditTool.Select, Selected?.Id);
		}
		void Live(Func<ScreenshotLookCanvas, ScreenshotLookCanvas> change) =>
			Stage(Scene with { Style = Scene.Style with { Canvas = change(Scene.Style.Canvas) } });

		Heading("Pictures");
		var pictures = Ui.Wrap();
		foreach (var (name, create) in SamplePictures.Backdrops)
		{
			if (!Thumbnails.TryGetValue(name, out var thumbnail))
			{
				var png = PhotoRenderer.Encode(PhotoScene.Open(create()), new(Percent: 20));
				Thumbnails[name] = thumbnail = ImageSource.FromStream(() => new MemoryStream(png));
			}
			pictures.Add(Ui.Swatch(name, null, thumbnail, Scene.GalleryId == name, () => Use(e => e.Use(create(), name)), 54));
		}
		_fields.Add(pictures);
		var own = Ui.Wrap();
		own.Add(Ui.Button("Your own…", () => Run(async () =>
		{
			if (await Files.OpenAsync((Scene with { Backdrop = null }).RemainingPixels) is { } asset) Use(e => e.Use(asset));
		})));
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
				row.Add(Ui.Swatch(title + " " + preset.Label, paint, null, canvas.Primary == preset.Primary && canvas.Secondary == preset.Secondary, () => Use(e => e.Use(preset))));
			}
			_fields.Add(row);
		}
		Presets("Gradients", ScreenshotPalette.Gradients);
		Presets("Colors", ScreenshotPalette.Solids);
		Number("Padding", canvas.Padding, 0, 160, "0 px", n => Live(c => c with { Padding = n }));
		Number("Corners", canvas.Corners, 0, 60, "0 px", n => Live(c => c with { Corners = n }));
		Number("Shadow", canvas.Shadow, 0, 40, "0", n => Live(c => c with { Shadow = n }));
		Choice("Frame", Enum.GetValues<ExportFramePreset>(), canvas.Frame.Preset, p => p switch
		{
			ExportFramePreset.Square => "1:1", ExportFramePreset.LandscapeFourByThree => "4:3", ExportFramePreset.LandscapeSixteenByNine => "16:9",
			ExportFramePreset.PortraitThreeByFour => "3:4", ExportFramePreset.PortraitNineBySixteen => "9:16", _ => "Original",
		}, p =>
		{
			Live(c => c with { Frame = c.Frame with { Preset = p } });
			Canvas.Fit();
			Flush();
			Refresh();
		});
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
				grid.Add(Row(tool.ToString(), Name(tool), tool == Canvas.Tool, () => Run(() => Choose(tool))), i % 2, i / 2);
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
	}

	async Task Export()
	{
		Flush();
		var (scene, output) = (_session.Scene, _output);
		if (output.Format == PhotoFormat.Jpeg && scene.Style.Canvas.Backdrop == LookBackdrop.None) output = output with { Matte = InkColor.White };
		var data = OperatingSystem.IsBrowser() ? PhotoRenderer.Encode(scene, output) : await Task.Run(() => PhotoRenderer.Encode(scene, output));
		await Files.SaveAsync(data, output);
	}
}
