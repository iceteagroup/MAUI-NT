using MauiNt.Modern;
using MauiNt.Theming;

namespace MauiNtGallery;

public partial class MainPage : ContentPage
{
	readonly (string Title, Func<View> Create)[] _pages =
	[
		("Visual", () => new Pages.VisualPage()),
		("Charts", () => new Pages.ChartsPage()),
		("Dashboard", () => new Pages.DashboardPage()),
		("Workflow", () => new Pages.WorkflowPage()),
		("Planning", () => new Pages.PlanningPage()),
		("Inputs", () => new Pages.InputsPage()),
		("Business", () => new Pages.BusinessPage()),
		("Scenes", () => new Pages.ScenesPage()),
		("Chat", () => new Pages.ChatPage()),
		("Standard controls", () => new Pages.ControlsPage()),
		("Device", () => new Pages.DevicePage()),
	];

	readonly List<Button> _buttons = new();
	bool _ready;
	bool? _compact;
	int _current;

	/// <summary>The width (logical units) under which the gallery uses its compact (phone) layout.</summary>
	const double CompactWidth = 720;

	public MainPage()
	{
		InitializeComponent();
		foreach (var name in ThemeFamilies.Names)
			ThemePicker.Items.Add(name);
		var (family, variant) = ParseThemeMode(Application.Current?.ThemeMode);
		ThemePicker.SelectedIndex = Math.Max(0, ThemePicker.Items.IndexOf(family));
		VariantPicker.SelectedIndex = variant;
		for (var i = 0; i < _pages.Length; i++)
		{
			var index = i;
			var button = new Button { Text = _pages[i].Title, HorizontalOptions = LayoutOptions.Fill };
			button.SetDynamicResource(StyleProperty, "SubtleButtonStyle");
			button.Clicked += (_, _) => Show(index);
			_buttons.Add(button);
			Navigation.Children.Add(button);
		}
		var start = Environment.GetEnvironmentVariable("MAUINT_GALLERY_PAGE");
		Show(Math.Max(0, Array.FindIndex(_pages, p => p.Title.Equals(start, StringComparison.OrdinalIgnoreCase))));
		_ready = true;
	}

	void Show(int index)
	{
		_current = index;
		PageTitle.Text = _pages[index].Title;
		var page = _pages[index].Create();
		if (_compact == true)
			PhoneLayout.Apply(page);
		Host.Content = page;
		for (var i = 0; i < _buttons.Count; i++)
		{
			_buttons[i].SetDynamicResource(Button.BackgroundColorProperty, i == index ? "Nt.AccentSoft" : "Nt.ViewAlternate");
			_buttons[i].SetDynamicResource(Button.TextColorProperty, i == index ? "Nt.OnAccentSoft" : "Nt.WindowForeground");
		}
	}

	protected override void OnSizeAllocated(double width, double height)
	{
		base.OnSizeAllocated(width, height);
		if (width > 0)
			ApplyLayout(width < CompactWidth);
	}

	// Wide: the navigation pane on the left of the page. Compact: the header on two lines, the navigation as a strip.
	void ApplyLayout(bool compact)
	{
		if (_compact == compact)
			return;
		_compact = compact;
		Root.ColumnDefinitions = compact ? [new ColumnDefinition(GridLength.Star)] : [new ColumnDefinition(220), new ColumnDefinition(GridLength.Star)];
		Root.RowDefinitions = compact
			? [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star)]
			: [new RowDefinition(56), new RowDefinition(0), new RowDefinition(GridLength.Star)];
		Grid.SetColumnSpan(Header, compact ? 1 : 2);
		Grid.SetColumnSpan(HeaderDivider, compact ? 1 : 2);
		Grid.SetColumnSpan(NavStripScroll, compact ? 1 : 2);
		Grid.SetColumn(ContentScroll, compact ? 0 : 1);
		Header.Padding = compact ? new Thickness(16, 10) : new Thickness(20, 0);
		Header.ColumnDefinitions = compact
			? [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)]
			: [new ColumnDefinition(220), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto)];
		Header.RowDefinitions = compact ? [new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto)] : [new RowDefinition(GridLength.Star)];
		Place(AppTitle, 0, 0);
		Grid.SetColumnSpan(AppTitle, compact ? 2 : 1);
		Place(PageTitle, compact ? 1 : 0, compact ? 0 : 1);
		PageTitle.IsVisible = !compact;
		Place(ThemePicker, compact ? 1 : 0, compact ? 0 : 2);
		ThemePicker.WidthRequest = compact ? -1 : 160;
		Place(VariantPicker, compact ? 1 : 0, compact ? 1 : 3);
		Navigation.IsVisible = !compact;
		NavStripScroll.IsVisible = compact;
		Host.Padding = compact ? new Thickness(16, 16) : new Thickness(28, 24);
		var from = compact ? (Layout)Navigation : NavStrip;
		var to = compact ? (Layout)NavStrip : Navigation;
		foreach (var button in _buttons)
		{
			if (to.Children.Contains(button))
				continue;
			from.Children.Remove(button);
			button.HorizontalOptions = compact ? LayoutOptions.Start : LayoutOptions.Fill;
			to.Children.Add(button);
		}
		// The page is created again for the new mode (PhoneLayout reflows a new page only).
		if (_ready)
			Show(_current);
	}

	static void Place(View view, int row, int column)
	{
		Grid.SetRow(view, row);
		Grid.SetColumn(view, column);
	}

	void ApplyTheme()
	{
		if (!_ready || ThemePicker.SelectedIndex < 0)
			return;
		var family = (string)ThemePicker.Items[ThemePicker.SelectedIndex];
		var mode = VariantPicker.SelectedIndex switch { 1 => $"{family}.Light", 2 => $"{family}.Dark", _ => family };
		Application.Current!.ThemeMode = mode;
	}

	/// <summary>The family and the variant (0 follows the system, 1 light, 2 dark) of a theme mode.</summary>
	static (string Family, int Variant) ParseThemeMode(string? mode)
	{
		var family = mode?.Trim() ?? "";
		if (family.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
			family = ThemeFamilies.Load(family).Name;
		var variant = 0;
		foreach (var (suffix, value) in new[] { ("Light", 1), ("Dark", 2) })
		{
			if (family.Equals(suffix, StringComparison.OrdinalIgnoreCase))
				(family, variant) = ("", value);
			else if (family.EndsWith("." + suffix, StringComparison.OrdinalIgnoreCase))
				(family, variant) = (family[..^(suffix.Length + 1)], value);
		}
		if (family.Length == 0 || family.Equals("Native", StringComparison.OrdinalIgnoreCase) || family.Equals("System", StringComparison.OrdinalIgnoreCase))
			family = ThemeFamilies.NativeFamily;
		return (family, variant);
	}

	void OnThemePicked(object? sender, EventArgs e) => ApplyTheme();

	void OnVariantPicked(object? sender, EventArgs e) => ApplyTheme();
}
