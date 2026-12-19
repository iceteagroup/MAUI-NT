using System.Globalization;
using MauiNt.Modern;
using MauiNt.Theming;


namespace MauiNtThemeBuilder;

/// <summary>
/// The theme builder: a base theme, quick edits (accent, corners, type size, density), every token's light and dark
/// color, the metrics, and the JSON it saves, with the whole window as the live preview.
/// </summary>
public sealed class BuilderPage : ContentPage
{
	static readonly (string Name, string Color)[] s_accents =
	[
		("Blue", "#0D6EFD"), ("Indigo", "#4F46E5"), ("Violet", "#7C3AED"), ("Pink", "#DB2777"), ("Red", "#DC2626"),
		("Orange", "#EA580C"), ("Green", "#15803D"), ("Teal", "#0F766E"), ("Cyan", "#0891B2"), ("Slate", "#334155"),
	];

	readonly BuilderModel _model = new();
	readonly ContentView _editor = new();
	readonly ContentView _preview = new() { Padding = new Thickness(24, 20) };
	readonly SegmentedButton _tabs = new() { Items = "Quick,Colors,Metrics,JSON", Stretch = true };
	readonly SegmentedButton _variant = new() { Items = "Light,Dark", SelectedIndex = 0 };
	readonly SegmentedButton _previewPicker = new() { Items = "Controls,Visual,Dashboard,Charts", SelectedIndex = 0, Appearance = SegmentAppearance.Pill };
	readonly Picker _base = new() { WidthRequest = 150 };
	readonly Entry _name = new() { WidthRequest = 160 };
	readonly Entry _path = new() { HorizontalOptions = LayoutOptions.Fill };
	readonly Label _status = new();
	readonly Dictionary<string, (BoxView Light, BoxView Dark)> _swatches = new();
	bool _applyPending;

	public BuilderPage()
	{
		foreach (var family in ThemeFamilies.BuiltIn)
			_base.Items.Add(family);
		ParseArguments();
		_base.SelectedIndex = Math.Max(0, _base.Items.IndexOf(_model.BaseFamily));
		_name.Text = _model.Name;
		_path.Text = System.IO.Path.Combine(Environment.CurrentDirectory, $"{_model.Name}.theme.json");
		_status.SetDynamicResource(StyleProperty, "CaptionTextStyle");

		_base.SelectedIndexChanged += (_, _) =>
		{
			_model.BaseFamily = (string)_base.SelectedItem;
			_model.Palette.Clear();
			_model.Tokens.Clear();
			_model.Metrics.Clear();
			_model.RaiseChanged();
			ShowTab();
		};
		_name.TextChanged += (_, _) =>
		{
			_model.Name = string.IsNullOrWhiteSpace(_name.Text) ? "Custom" : _name.Text.Trim();
			_model.RaiseChanged();
		};
		_tabs.SelectedIndexChanged += (_, _) => ShowTab();
		_variant.SelectedIndexChanged += (_, _) => ScheduleApply();
		_previewPicker.SelectedIndexChanged += (_, _) => ShowPreview();
		_model.Changed += (_, _) => ScheduleApply();

		var save = new Button { Text = "Save" };
		save.SetDynamicResource(StyleProperty, "AccentButtonStyle");
		save.Clicked += (_, _) => Save();
		var load = new Button { Text = "Open" };
		load.Clicked += (_, _) => Load();
		var reset = new Button { Text = "Reset" };
		reset.SetDynamicResource(StyleProperty, "SubtleButtonStyle");
		reset.Clicked += (_, _) =>
		{
			_model.Palette.Clear();
			_model.Tokens.Clear();
			_model.Metrics.Clear();
			_model.RaiseChanged();
			ShowTab();
		};

		var title = new Label { Text = "Theme Builder" };
		title.SetDynamicResource(StyleProperty, "SubtitleTextStyle");
		var header = new Grid
		{
			ColumnDefinitions = Columns("Auto,Auto,*"),
			ColumnSpacing = 10,
			Children = { Labeled("Name", _name), Column(Labeled("Based on", _base), 1) },
		};

		var left = new Grid
		{
			RowDefinitions = Rows("Auto,Auto,Auto,*,Auto,Auto"),
			RowSpacing = 14,
			Padding = new Thickness(20),
		};
		left.SetDynamicResource(BackgroundColorProperty, "Nt.ViewAlternate");
		left.Add(title, 0, 0);
		left.Add(header, 0, 1);
		left.Add(_tabs, 0, 2);
		left.Add(new ScrollView { Content = _editor }, 0, 3);
		left.Add(new Grid { ColumnDefinitions = Columns("*,Auto,Auto,Auto"), ColumnSpacing = 8, Children = { _path, Column(load, 1), Column(save, 2), Column(reset, 3) } }, 0, 4);
		left.Add(_status, 0, 5);

		var previewHeader = new Grid
		{
			ColumnDefinitions = Columns("*,Auto,Auto"),
			ColumnSpacing = 12,
			Padding = new Thickness(24, 14),
			Children =
			{
				new Label { Text = "Live preview", VerticalOptions = LayoutOptions.Center },
				Column(_previewPicker, 1),
				Column(_variant, 2),
			},
		};
		previewHeader.SetDynamicResource(BackgroundColorProperty, "Nt.HeaderBackground");
		var right = new Grid { RowDefinitions = Rows("Auto,*") };
		right.Add(previewHeader, 0, 0);
		right.Add(new ScrollView { Content = _preview }, 0, 1);

		var root = new Grid { ColumnDefinitions = Columns("440,*") };
		root.Add(left, 0, 0);
		root.Add(right, 1, 0);
		Content = root;

		ShowTab();
		ShowPreview();
		Apply();
	}

	/// <summary>Command line: <c>--base Material --accent #DB2777 --dark --tab Colors --preview Dashboard --open file</c>.</summary>
	void ParseArguments()
	{
		var args = MauiProgram.Arguments;
		for (var i = 0; i < args.Length; i++)
		{
			string Next() => i + 1 < args.Length ? args[++i] : "";
			switch (args[i])
			{
				case "--base":
					_model.BaseFamily = Next();
					break;
				case "--open":
					_model.Load(ThemeFamilies.Load(Next()));
					break;
				case "--accent" when ResolvedTheme.ParseHex(Next()) is { } accent:
					_model.SetAccent(accent);
					break;
				case "--dark":
					_variant.SelectedIndex = 1;
					break;
				case "--tab":
					_tabs.SelectedIndex = Math.Max(0, Array.IndexOf(["quick", "colors", "metrics", "json"], Next().ToLowerInvariant()));
					break;
				case "--preview":
					_previewPicker.SelectedIndex = Math.Max(0, Array.IndexOf(["controls", "visual", "dashboard", "charts"], Next().ToLowerInvariant()));
					break;
				case "--radius":
					_model.Metrics["CornerRadius"] = Next();
					break;
			}
		}
	}

	void ScheduleApply()
	{
		if (_applyPending)
			return;
		_applyPending = true;
		Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(80), () =>
		{
			_applyPending = false;
			Apply();
		});
	}

	/// <summary>The family the builder previews the theme being edited as.</summary>
	const string PreviewFamily = "ThemeBuilder.Preview";

	void Apply()
	{
		try
		{
			var theme = _model.Resolve();
			// The preview is a registered family of its own, selected with ThemeMode as an app selects a theme;
			// registering it again (every edit) applies it again.
			var preview = _model.ToDefinition();
			preview.Name = PreviewFamily;
			ThemeFamilies.Register(preview);
			Application.Current!.ThemeMode = PreviewFamily + (_variant.SelectedIndex == 1 ? ".Dark" : ".Light");
			UpdateSwatches(theme);
			if (_tabs.SelectedIndex == 3)
				ShowTab();
		}
		catch (Exception ex)
		{
			_status.Text = ex.Message;
		}
	}

	void ShowPreview()
	{
		_preview.Content = _previewPicker.SelectedIndex switch
		{
			1 => new MauiNtGallery.Pages.VisualPage(),
			2 => new MauiNtGallery.Pages.DashboardPage(),
			3 => new MauiNtGallery.Pages.ChartsPage(),
			_ => new MauiNtGallery.Pages.ControlsPage(),
		};
	}

	void ShowTab()
	{
		_swatches.Clear();
		_editor.Content = _tabs.SelectedIndex switch
		{
			1 => ColorsTab(),
			2 => MetricsTab(),
			3 => JsonTab(),
			_ => QuickTab(),
		};
		UpdateSwatches(_model.Resolve());
	}

	View QuickTab()
	{
		var stack = new VerticalStackLayout { Spacing = 14 };
		stack.Add(Section("Accent"));
		var swatches = new HorizontalStackLayout { Padding = new Thickness(2, 2, 0, 0) };
		foreach (var (name, color) in s_accents)
		{
			var c = Color.FromArgb(color);
			var dot = new Border
			{
				WidthRequest = 30,
				HeightRequest = 30,
				Margin = new Thickness(0, 0, 8, 8),
				BackgroundColor = c,
				StrokeThickness = 0,
				StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
			};
			ToolTipProperties.SetText(dot, name);
			var tap = new TapGestureRecognizer();
			tap.Tapped += (_, _) => _model.SetAccent(c);
			dot.GestureRecognizers.Add(tap);
			swatches.Add(dot);
		}
		stack.Add(swatches);
		var accent = new Entry { Placeholder = "#RRGGBB", Text = _model.TokenReference("Accent").Light.StartsWith('#') ? _model.TokenReference("Accent").Light : "" };
		accent.Completed += (_, _) =>
		{
			if (ResolvedTheme.ParseHex(accent.Text ?? "") is { } c)
				_model.SetAccent(c);
		};
		stack.Add(Labeled("Custom accent", accent));

		stack.Add(Section("Shape and type"));
		stack.Add(MetricSlider("Corner radius", "CornerRadius", 0, 16, v =>
		{
			_model.Metrics["SmallCornerRadius"] = Fmt(Math.Round(v / 2));
			_model.Metrics["LargeCornerRadius"] = Fmt(Math.Round(v * 2));
		}));
		stack.Add(MetricSlider("Font size", "FontSize", 11, 18, v =>
		{
			_model.Metrics["SmallFontSize"] = Fmt(v - 2);
			_model.Metrics["H3FontSize"] = Fmt(Math.Round(v * 1.43));
			_model.Metrics["H2FontSize"] = Fmt(Math.Round(v * 2));
			_model.Metrics["H1FontSize"] = Fmt(Math.Round(v * 2.86));
		}));
		stack.Add(MetricSlider("Control height (density)", "ControlHeight", 24, 48, null));

		stack.Add(Section("Surfaces"));
		foreach (var token in new[] { "WindowBackground", "ViewBackground", "WindowForeground", "Border" })
			stack.Add(ColorRow(token));
		var hint = new Label { Text = "Every token is on the Colors page. Apps select a saved theme with ThemeMode=\"path/Name.theme.json\" in App.xaml." };
		hint.SetDynamicResource(StyleProperty, "CaptionTextStyle");
		stack.Add(hint);
		return stack;
	}

	View MetricSlider(string title, string metric, double min, double max, Action<double>? derived)
	{
		var theme = _model.Resolve();
		var value = theme.Number(metric, (min + max) / 2);
		var label = new Label { Text = $"{title}: {Fmt(value)}" };
		var slider = new Slider { Minimum = min, Maximum = max, Value = value };
		slider.ValueChanged += (_, e) =>
		{
			var v = Math.Round(e.NewValue * 2) / 2;
			label.Text = $"{title}: {Fmt(v)}";
			_model.Metrics[metric] = Fmt(v);
			derived?.Invoke(v);
			_model.RaiseChanged();
		};
		return new VerticalStackLayout { Spacing = 2, Children = { label, slider } };
	}

	View ColorsTab()
	{
		var stack = new VerticalStackLayout { Spacing = 6 };
		foreach (var (group, tokens) in ThemeTokens.Groups)
		{
			stack.Add(Section(group));
			foreach (var token in tokens)
				stack.Add(ColorRow(token));
		}
		return stack;
	}

	View ColorRow(string token)
	{
		var reference = _model.TokenReference(token);
		var theme = _model.Resolve();
		BoxView Swatch(Color c) => new() { Color = c, WidthRequest = 22, HeightRequest = 22, CornerRadius = 4, VerticalOptions = LayoutOptions.Center };
		var light = Swatch(theme.Color(token, false));
		var dark = Swatch(theme.Color(token, true));
		_swatches[token] = (light, dark);
		var lightEntry = new Entry { Text = reference.Light, FontSize = 12, Placeholder = "light" };
		var darkEntry = new Entry { Text = reference.Dark, FontSize = 12, Placeholder = "dark" };
		void Commit()
		{
			_model.Tokens[token] = new ColorReference(lightEntry.Text?.Trim() ?? "", darkEntry.Text?.Trim() ?? "");
			_model.RaiseChanged();
		}
		lightEntry.Completed += (_, _) => Commit();
		darkEntry.Completed += (_, _) => Commit();
		var name = new Label { Text = token, VerticalOptions = LayoutOptions.Center, FontSize = 12.5 };
		ToolTipProperties.SetText(name, _model.Tokens.ContainsKey(token) ? "Changed in this theme" : $"From {_model.BaseFamily}");
		if (_model.Tokens.ContainsKey(token))
			name.SetDynamicResource(Label.TextColorProperty, "Nt.Accent");
		return new Grid
		{
			ColumnDefinitions = Columns("150,Auto,*,Auto,*"),
			ColumnSpacing = 6,
			Children = { name, Column(light, 1), Column(lightEntry, 2), Column(dark, 3), Column(darkEntry, 4) },
		};
	}

	void UpdateSwatches(ResolvedTheme theme)
	{
		foreach (var (token, (light, dark)) in _swatches)
		{
			light.Color = theme.Color(token, false);
			dark.Color = theme.Color(token, true);
		}
	}

	View MetricsTab()
	{
		var stack = new VerticalStackLayout { Spacing = 6 };
		var merged = _model.Resolve().Definition;
		foreach (var (key, value) in merged.Metrics)
		{
			var entry = new Entry { Text = value, FontSize = 12.5 };
			entry.Completed += (_, _) =>
			{
				_model.Metrics[key] = entry.Text?.Trim() ?? "";
				_model.RaiseChanged();
			};
			var label = new Label { Text = key, VerticalOptions = LayoutOptions.Center, FontSize = 12.5 };
			if (_model.Metrics.ContainsKey(key))
				label.SetDynamicResource(Label.TextColorProperty, "Nt.Accent");
			stack.Add(new Grid { ColumnDefinitions = Columns("170,*"), ColumnSpacing = 8, Children = { label, Column(entry, 1) } });
		}
		return stack;
	}

	View JsonTab()
	{
		var json = _model.ToDefinition().ToJson();
		var editor = new Editor { Text = json, IsReadOnly = true, HeightRequest = 520, FontSize = 12 };
		editor.SetDynamicResource(Editor.FontFamilyProperty, "Nt.MonospaceFontFamily");
		var copy = new Button { Text = "Copy JSON", HorizontalOptions = LayoutOptions.Start };
		copy.Clicked += async (_, _) =>
		{
			await Clipboard.Default.SetTextAsync(json);
			_status.Text = "Copied the theme definition.";
		};
		return new VerticalStackLayout { Spacing = 10, Children = { editor, copy } };
	}

	void Save()
	{
		try
		{
			var path = _path.Text?.Trim() ?? "";
			File.WriteAllText(path, _model.ToDefinition().ToJson());
			ThemeFamilies.Register(_model.ToDefinition());
			_status.Text = $"Saved {path}. Select it with ThemeMode=\"{System.IO.Path.GetFileName(path)}\" in App.xaml, or register it with ThemeFamilies.Load and use ThemeMode=\"{_model.Name}\".";
		}
		catch (Exception ex)
		{
			_status.Text = ex.Message;
		}
	}

	void Load()
	{
		try
		{
			_model.Load(ThemeDefinition.Parse(File.ReadAllText(_path.Text?.Trim() ?? "")));
			_name.Text = _model.Name;
			_base.SelectedIndex = Math.Max(0, _base.Items.IndexOf(_model.BaseFamily));
			ShowTab();
			_status.Text = $"Opened {_model.Name}.";
		}
		catch (Exception ex)
		{
			_status.Text = ex.Message;
		}
	}

	static string Fmt(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

	static Label Section(string text)
	{
		var label = new Label { Text = text, Margin = new Thickness(0, 6, 0, 0) };
		label.SetDynamicResource(StyleProperty, "BodyStrongTextStyle");
		return label;
	}

	static View Labeled(string text, View view)
	{
		var label = new Label { Text = text };
		label.SetDynamicResource(StyleProperty, "CaptionTextStyle");
		return new VerticalStackLayout { Spacing = 4, Children = { label, view } };
	}

	static T Column<T>(T view, int column) where T : BindableObject
	{
		Grid.SetColumn(view, column);
		return view;
	}

	static ColumnDefinitionCollection Columns(string spec) => (ColumnDefinitionCollection)new ColumnDefinitionCollectionTypeConverter().ConvertFromInvariantString(spec)!;

	static RowDefinitionCollection Rows(string spec) => (RowDefinitionCollection)new RowDefinitionCollectionTypeConverter().ConvertFromInvariantString(spec)!;
}
