// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.
// Parts are ported from Tiny Clips, Copyright (c) 2026 James Montemagno, MIT (samples/PhotoEditor.Engine/TinyClips/LICENSE).

using System.ComponentModel;
using TinyClips.Core.Capture;
using TinyClips.Core.Editing;
using TinyClips.Photo;

namespace PhotoEditor;

/// <summary>The editor: the canvas under floating toolbars, and one panel at a time (a sheet on a phone, a card at the right otherwise).</summary>
sealed partial class EditorPage : ContentPage
{
	enum Side { None, Open, Style, Background, Layers, Tools, Export }

	static readonly EditTool[] DrawingTools = [EditTool.Arrow, EditTool.Line, EditTool.Pen, EditTool.Shape, EditTool.Text, EditTool.Callout,
		EditTool.Counter, EditTool.Pointer, EditTool.Image, .. OperatingSystem.IsBrowser() ? Array.Empty<EditTool>() : [EditTool.Emoji]]; // The browser's fonts have no emoji.
	static readonly EditTool[] FocusTools = [EditTool.Redact, EditTool.Magnify, EditTool.Spotlight];
	static readonly EditTool[] PhoneTools = [EditTool.Select, EditTool.Crop, EditTool.Arrow, EditTool.Pen, EditTool.Text, EditTool.Redact, EditTool.Magnify];

	readonly Grid _overlay = new() { SafeAreaEdges = SafeAreaEdges.All, InputTransparent = true, CascadeInputTransparent = false };
	readonly List<(View View, double Radius)> _floats = [];
	readonly Dictionary<EditTool, IconButton> _toolButtons = [];
	readonly Dictionary<EditTool, AnnotationSnapshot> _templates = [];
	readonly IconButton _open, _undo, _redo, _background, _export;
	readonly View _start, _end;
	View? _dock, _context, _panel;
	Button? _zoom;
	PhotoSession _session;
	PhotoScene? _staged;
	IDispatcherTimer? _settle;
	Side _side;
	bool _wide, _busy, _glassQueued;

	/// <summary>The scene as it was opened or last saved: what is not in it would be lost.</summary>
	PhotoScene _kept;
	bool _leaving;

	internal PhotoCanvas Canvas { get; }

	/// <summary>The scene as it shows: with the change of a slider that has not settled yet.</summary>
	internal PhotoScene Scene => _staged ?? _session.Scene;
	internal PhotoSession Session => _session;
	Layer? Selected => Canvas.Selected;
	AnnotationSnapshot? Mark => Selected?.Mark ?? Canvas.Template;
	double SmallSide => Math.Min(Scene.Visible.Width, Scene.Visible.Height);

	public EditorPage(PhotoSession session)
	{
		_session = session;
		_kept = session.Scene;
		SafeAreaEdges = SafeAreaEdges.None;
		BackgroundColor = Color.FromArgb("#E8EBF2");
		Canvas = new PhotoCanvas(session.Scene);
		Canvas.Edited += Drawn;
		Canvas.Picked += layer => Present(Canvas.Tool, layer?.Id);
		Canvas.Opened += layer => { Present(EditTool.Select, layer.Id); Open(Side.Style); };
		Canvas.Zoomed += RefreshZoom;
		Canvas.CropChanged += RefreshZoom;
		Canvas.KeyPressed += Key;
		Content = new Grid { Canvas, _overlay };

		_start = Float(new HorizontalStackLayout
		{
			(_open = new("Open", "Open a picture", () => Pick(Purpose.Open))),
			(_undo = new("Undo", "Undo", () => History(false))),
			(_redo = new("Redo", "Redo", () => History(true))),
		}, LayoutOptions.Start, LayoutOptions.Start, new(12, 10, 0, 0));
		_end = Float(new HorizontalStackLayout
		{
			(_background = new("Background", "Background", () => Toggle(Side.Background))),
			(_export = new("Export", "Export", () => Toggle(Side.Export))),
		}, LayoutOptions.End, LayoutOptions.Start, new(0, 10, 12, 0));
		BuildDock();
		Present(EditTool.Select);
		SizeChanged += (_, _) => Adapt();
	}

	// ── Layout ────────────────────────────────────────────────────────────

	/// <summary>Puts a view over the canvas, which draws the glass behind it.</summary>
	View Float(View view, LayoutOptions horizontal, LayoutOptions vertical, Thickness margin, double radius = 20, double padding = 3)
	{
		var host = new Grid { Padding = padding, Margin = margin, HorizontalOptions = horizontal, VerticalOptions = vertical };
		host.Add(view);
		host.PropertyChanged += Moved;
		_floats.Add((host, radius));
		_overlay.Add(host);
		return host;
	}

	void Unfloat(ref View? view)
	{
		if (view is not { } old) return;
		view = null;
		old.PropertyChanged -= Moved;
		_floats.RemoveAll(f => f.View == old);
		_overlay.Remove(old);
		QueueGlass();
	}

	void Moved(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName is nameof(X) or nameof(Y) or nameof(Width) or nameof(Height) or nameof(IsVisible)) QueueGlass();
	}

	void QueueGlass()
	{
		if (_glassQueued) return;
		_glassQueued = true;
		Dispatcher.Dispatch(() =>
		{
			_glassQueued = false;
			var panes = new List<GlassPane>();
			foreach (var (view, radius) in _floats)
				if (view is { IsVisible: true, Width: > 0, Height: > 0 })
					panes.Add(new(new(view.X + _overlay.X, view.Y + _overlay.Y, view.Width, view.Height), radius));
			if (!panes.SequenceEqual(Canvas.Glass)) Canvas.Glass = panes;
			Canvas.Insets = Clearance();
		});
	}

	/// <summary>What the picture stays clear of: the toolbars, and the panel where there is room for both.</summary>
	Thickness Clearance()
	{
		double top = 16, bottom = 16, right = 16;
		if (_start.IsVisible) top = Math.Max(top, _start.Y + _start.Height + 12);
		foreach (var view in new[] { _dock, _context })
			if (view is { IsVisible: true, Height: > 0 }) bottom = Math.Max(bottom, Height - view.Y + 12);
		if (_panel is { Height: > 0 } panel)
		{
			if (_wide) right = Width - panel.X + 16;
			else bottom = Math.Max(bottom, Height - panel.Y + 12);
		}
		return new(16, top, right, bottom);
	}

	void Adapt()
	{
		if (Width <= 0) return;
		var wide = Width >= 760;
		if (wide != _wide)
		{
			_wide = wide;
			BuildDock();
			Refresh();
		}
		else if (_panel is { } panel) PlacePanel(panel);
		PlaceBars();
		QueueGlass();
	}

	/// <summary>The bottom bars move over for a panel at the right, or it ends above them.</summary>
	void PlaceBars()
	{
		var room = _wide && _panel is not null && Width - PanelWidth - 24 >= _toolButtons.Count * Ui.Target + 30;
		var right = room ? PanelWidth + 12 : 0;
		if (_dock is { } dock) dock.Margin = new(0, 0, right, 12);
		if (_context is { } context) context.Margin = new(0, 0, _wide && _panel is not null ? PanelWidth + 12 : 0, Canvas.Cropping ? 12 : 72);
		if (_wide && _panel is { } panel) panel.MaximumHeightRequest = Math.Max(160, Height - 84 - (room ? 0 : 64));
	}

	void BuildDock()
	{
		Unfloat(ref _dock);
		_toolButtons.Clear();
		var row = new HorizontalStackLayout();
		foreach (var tool in _wide ? [EditTool.Select, EditTool.Crop, .. DrawingTools, .. FocusTools] : PhoneTools)
		{
			var button = new IconButton(tool.ToString(), Name(tool), () => Choose(tool));
			_toolButtons.Add(tool, button);
			row.Add(button);
		}
		if (!_wide) row.Add(new IconButton("Tools", "All tools", () => Toggle(Side.Tools)));
		_dock = Float(row, LayoutOptions.Center, LayoutOptions.End, new(0, 0, 0, 12));
	}

	/// <summary>The bar above the tools: about the crop, the selected mark or the tool, or the view.</summary>
	void BuildContext()
	{
		Unfloat(ref _context);
		_zoom = null;
		if (_panel is not null && !_wide) return;
		var row = new HorizontalStackLayout();
		Button Words(string text, Action action, string id)
		{
			var button = Ui.Button(text, action, id: id);
			button.BackgroundColor = Colors.Transparent;
			button.VerticalOptions = LayoutOptions.Center;
			button.FontAttributes = FontAttributes.Bold;
			return button;
		}
		if (Canvas.Cropping)
		{
			row.Add(new IconButton("Close", "Cancel the crop", () => Present(EditTool.Select)));
			row.Add(new IconButton("Reset", "Whole picture", () => { Canvas.ProposedCrop = null; RefreshZoom(); }));
			row.Add(_zoom = Words("", () => { }, "Crop size"));
			row.Add(new IconButton("Apply", "Apply the crop", ApplyCrop, primary: true));
		}
		else if (Mark is { } mark)
		{
			row.Add(new IconButton("Style", "Style", () => Toggle(Side.Style)) { IsSelected = _side == Side.Style });
			row.Add(Words(Name(mark), () => Toggle(Side.Style), "Mark"));
			if (Selected is not null)
			{
				if (mark.Tool != EditTool.Spotlight) row.Add(new IconButton("Duplicate", "Duplicate", Duplicate));
				row.Add(new IconButton("Delete", "Delete", Delete));
			}
			else row.Add(new IconButton("Close", "Put the tool away", () => Present(EditTool.Select)));
		}
		else
		{
			row.Add(_zoom = Words("", SwitchZoom, "Zoom"));
			row.Add(new IconButton("Layers", "Layers", () => Toggle(Side.Layers)) { IsSelected = _side == Side.Layers });
		}
		_context = Float(row, LayoutOptions.Center, LayoutOptions.End, new(0, 0, 0, Canvas.Cropping ? 12 : 72));
		RefreshZoom();
	}

	void RefreshZoom()
	{
		if (_zoom is null) return;
		var crop = Canvas.ProposedCrop ?? Scene.Source.Extent;
		_zoom.Text = Canvas.Cropping ? $"{crop.Width} × {crop.Height}" : $"{Canvas.PixelScale * 100:0}%";
	}

	void SwitchZoom()
	{
		if (Canvas.IsFit) Canvas.ActualSize(); else Canvas.Fit();
	}

	// ── State ─────────────────────────────────────────────────────────────

	void Present(EditTool tool, Guid? selected = null)
	{
		Flush();
		if (tool == EditTool.Crop) _side = Side.None;
		Canvas.Show(_session.Scene, tool, selected);
		Canvas.Template = tool is EditTool.Select or EditTool.Crop ? null : Template(tool);
		if (_side == Side.Style && Mark is null) _side = Side.None;
		Refresh();
		// The keys work right after a button or a panel that is gone now.
		if (_side == Side.None) Canvas.Focus();
	}

	/// <summary>The toolbars and the panel, after any change of state.</summary>
	void Refresh()
	{
		_undo.IsAvailable = _session.CanUndo;
		_redo.IsAvailable = _session.CanRedo;
		_open.IsSelected = _side == Side.Open;
		_background.IsSelected = _side == Side.Background;
		_export.IsSelected = _side == Side.Export;
		foreach (var (tool, button) in _toolButtons) button.IsSelected = tool == Canvas.Tool;
		_start.IsVisible = _end.IsVisible = _dock!.IsVisible = !Canvas.Cropping;
		BuildPanel();
		BuildContext();
		if (_panel is not null && !_wide) _dock.IsVisible = false;
		PlaceBars();
		QueueGlass();
	}

	void Toggle(Side side)
	{
		Flush();
		_well = null;
		_side = _side == side ? Side.None : side;
		Refresh();
	}

	void Open(Side side)
	{
		_side = side;
		Refresh();
	}

	/// <summary>The marks of a tool look as the last one did.</summary>
	AnnotationSnapshot Template(EditTool tool)
	{
		if (!_templates.TryGetValue(tool, out var mark))
		{
			mark = PhotoTools.Template(_session.Scene, tool);
			if (tool is EditTool.Text or EditTool.Callout && _session.Scene.Style.Tools.Labels == PhotoTools.DefaultStyle(_session.Scene.Source).Tools.Labels)
			{
				// Words to read on a phone, where the picture is small.
				var size = Math.Clamp(Math.Round(SmallSide / 12), 12, 240);
				var (box, color) = CalloutAppearance.Starter(tool == EditTool.Callout ? mark.CalloutShape : null, CalloutAppearance.AgentKey, size);
				mark = mark with { FontSize = size, TextBoxStyle = box, Color = color, PointerWidth = CalloutAppearance.InitialPointerWidth(size) };
			}
			_templates[tool] = mark;
		}
		return tool == EditTool.Counter ? mark with { Number = _session.Scene.NextNumber } : mark;
	}

	void Remember(AnnotationSnapshot mark) => _templates[mark.Tool] = mark with { Rotation = 0, Arrow = mark.Arrow with { Bend = PhotoTools.Template(_session.Scene, EditTool.Arrow).Arrow.Bend } };

	void Commit(PhotoScene next, EditTool tool, Guid? selected = null)
	{
		_staged = null;
		try
		{
			_session.Commit(next);
		}
		catch (PhotoLimitException)
		{
			_ = DisplayAlertAsync("Photo editor", "This is more than the editor can hold: 32 megapixels in all, and 1000 marks.", "OK");
		}
		Present(tool, selected);
	}

	/// <summary>Shows a change while a slider moves or a text is typed; what it settles on is one step to undo.</summary>
	void Stage(PhotoScene next)
	{
		_staged = next;
		Canvas.Show(next, Canvas.Tool, Selected?.Id);
		if (_settle is null)
		{
			_settle = Dispatcher.CreateTimer();
			_settle.Interval = TimeSpan.FromMilliseconds(700);
			_settle.IsRepeating = false;
			_settle.Tick += (_, _) => Flush();
		}
		_settle.Stop();
		_settle.Start();
	}

	void Flush()
	{
		_settle?.Stop();
		if (_staged is not { } next) return;
		_staged = null;
		_session.Commit(next);
		_undo.IsAvailable = _session.CanUndo;
		_redo.IsAvailable = _session.CanRedo;
	}

	/// <summary>Changes the selected mark, or what the tool draws next.</summary>
	void Change(AnnotationSnapshot next)
	{
		Remember(next);
		if (Selected is not { } layer)
		{
			Canvas.Template = next;
			return;
		}
		Stage(Scene.Put(layer with { Mark = next }));
	}

	void Drawn(Layer layer)
	{
		var tool = layer.Mark.Tool;
		var again = Canvas.Tool == tool && tool is EditTool.Pen or EditTool.Arrow or EditTool.Line or EditTool.Shape or EditTool.Redact or EditTool.Counter;
		Commit(Scene.Put(layer), again ? tool : EditTool.Select, layer.Id);
	}

	void History(bool forward)
	{
		if (Canvas.Cropping) return;
		Flush();
		if (!(forward ? _session.CanRedo : _session.CanUndo)) return;
		var selected = Selected?.Id;
		if (forward) _session.Redo(); else _session.Undo();
		Present(Canvas.Tool, selected);
	}

	void Duplicate()
	{
		if (Selected is not { } layer || layer.Mark.Tool == EditTool.Spotlight) return;
		var next = Scene.Duplicate(layer, out var copy);
		Commit(next, EditTool.Select, copy);
	}

	void Delete()
	{
		if (Selected is { } layer) Commit(Scene with { Layers = Scene.Layers.Remove(layer) }, EditTool.Select);
	}

	void ApplyCrop() => Commit(Scene with { Crop = Canvas.ProposedCrop }, EditTool.Select);

	void Key(string key)
	{
		switch (key)
		{
			case "Ctrl+z": History(false); break;
			case "Ctrl+y": History(true); break;
			case "Ctrl+d": Duplicate(); break;
			case "Ctrl+c" when Files.HasClipboard: Run(Copy); break;
			case "Ctrl+v" when Files.HasClipboard && !Canvas.Cropping: Run(() => Use(PictureSource.Clipboard, Purpose.Place)); break;
			case "Delete" or "Backspace": Delete(); break;
			case "Enter" when Canvas.Cropping: ApplyCrop(); break;
			case "Escape": _side = Side.None; Present(EditTool.Select); break;
		}
	}

	void Choose(EditTool tool)
	{
		if (_side == Side.Tools) _side = Side.None;
		_well = null;
		var center = Scene.Image.Center;
		switch (tool)
		{
			case EditTool.Image:
				Pick(Purpose.Place);
				break;
			case EditTool.Text or EditTool.Callout or EditTool.Emoji:
				var text = Template(tool);
				if (tool != EditTool.Emoji) text = text with { Text = tool == EditTool.Text ? "Text" : "Callout" };
				var label = Layer.Create(PhotoTools.Place(Scene, text, center, center));
				_side = Side.Style;
				Commit(Scene.Put(label), EditTool.Select, label.Id);
				break;
			default: Present(tool); break;
		}
	}

	internal void Load(PhotoScene scene)
	{
		Flush();
		_session = new(scene);
		_kept = scene;
		_templates.Clear();
		_side = Side.None;
		Present(EditTool.Select);
	}

	internal async void Run(Func<Task> action)
	{
		if (_busy) return;
		_busy = true;
		try
		{
			await action();
		}
		catch (PhotoLimitException)
		{
			await DisplayAlertAsync("Photo editor", "This picture is too large: the editor holds 32 megapixels.", "OK");
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or TextFitException or NotSupportedException or FeatureNotSupportedException or PermissionException)
		{
			await DisplayAlertAsync("Photo editor", e.Message, "OK");
		}
		finally
		{
			_busy = false;
		}
	}

	static string Name(EditTool tool) => tool switch
	{
		EditTool.Counter => "Step", EditTool.Magnify => "Magnifier", EditTool.Image => "Picture", EditTool.Emoji => "Emoji", _ => tool.ToString(),
	};

	static string Name(AnnotationSnapshot mark) => mark.Tool switch
	{
		EditTool.Shape => Name(mark.Shape),
		EditTool.Text or EditTool.Callout when mark.Text.Length > 0 => mark.Text.ReplaceLineEndings(" ") is { Length: > 16 } text ? text[..15] + "…" : mark.Text.ReplaceLineEndings(" "),
		EditTool.Counter => $"Step {mark.Number}",
		_ => Name(mark.Tool),
	};

	static string Name(ShapeKind shape) => shape switch { ShapeKind.Checkmark => "Check", ShapeKind.XMark => "Cross", _ => shape.ToString() };
}
