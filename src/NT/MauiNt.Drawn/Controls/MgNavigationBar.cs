using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

public enum MgBarButtonKind
{
	None,
	Back,
	Menu,
	More,
	Search,
	Clear,
}

/// <summary>A round icon button for bars: back chevron, menu (hamburger), overflow (⋮), search, clear (×), or an image.</summary>
public class MgIconButton : MgView
{
	// It draws its own focus indicator.
	protected internal override bool DrawsDefaultFocusRing => false;

	MgBarButtonKind _kind;
	RenderImage? _image;

	public MgIconButton()
	{
		HandlesInput = true;
		IsFocusable = true;
		Cursor = MgCursor.Hand;
		Semantics.Role = MgSemanticRole.Button;
	}

	public event EventHandler? Clicked;

	public MgBarButtonKind Kind
	{
		get => _kind;
		set
		{
			_kind = value;
			Invalidate();
		}
	}

	public RenderImage? Image { get => _image; set => SetRef(ref _image, value); }

	/// <summary>Draws the image in the button's color. Off, it has its own colors.</summary>
	public bool TintsImage { get; set; } = true;

	/// <summary>A badge over the image's top corner: null hides it, an empty string shows a dot, anything else is the text.</summary>
	public string? Badge
	{
		get => _badge;
		set
		{
			_badge = value;
			Invalidate();
		}
	}

	string? _badge;

	/// <summary>The badge's color, or null for the theme's.</summary>
	public Color? BadgeColor { get; set; }

	/// <summary>The color of the badge's text, or null for white.</summary>
	public Color? BadgeTextColor { get; set; }

	/// <summary>For the menu button: whether the flyout it opens is open (null: the button doesn't open one).</summary>
	public Func<bool>? FlyoutOpen { get; set; }

	protected internal override bool? SemanticExpanded => _kind == MgBarButtonKind.Menu && FlyoutOpen is { } open ? open() : null;

	protected internal override string? SemanticText => _kind switch
	{
		MgBarButtonKind.Back => "Back",
		MgBarButtonKind.Menu => "Menu",
		MgBarButtonKind.More => "More options",
		MgBarButtonKind.Search => "Search",
		MgBarButtonKind.Clear => "Clear",
		_ => null,
	};

	public Color? Color { get; set; }

	public override Size Measure(double widthConstraint, double heightConstraint) => new(48, 48);

	protected override void OnDraw(MgCanvas canvas)
	{
		var theme = MgTheme.Current;
		var color = (Color?.ToRender() ?? theme.OnSurface).WithOpacity(IsEffectivelyEnabled ? 1 : theme.DisabledOpacity);
		var c = new RenderPoint((float)Width / 2, (float)Height / 2);
		var radius = (float)Math.Min(20, Math.Min(Width, Height) / 2);
		var state = !IsEffectivelyEnabled ? 0 : IsPressed ? 0.16 : IsPointerOver ? 0.08 : 0;
		var paint = new RenderPaint { IsAntialias = true };
		if (state > 0)
		{
			paint.Color = color.WithOpacity(state);
			canvas.DrawCircle(c, radius, paint);
		}

		if (_image is not null)
		{
			const float size = 22;
			var tint = new RenderPaint { IsAntialias = true };
			if (TintsImage)
				tint.ColorFilter = RenderColorFilter.CreateBlendMode(color, RenderBlendMode.SrcIn);
			canvas.DrawImage(_image, new RenderRect(c.X - size / 2, c.Y - size / 2, c.X + size / 2, c.Y + size / 2), new RenderSamplingOptions(RenderFilterMode.Linear, RenderMipmapMode.Linear), tint);
		}
		else
		{
			paint.Color = color;
			paint.Style = RenderPaintStyle.Stroke;
			paint.StrokeWidth = 2;
			paint.StrokeCap = RenderStrokeCap.Round;
			paint.StrokeJoin = RenderStrokeJoin.Round;
			var flip = IsRightToLeft ? -1 : 1;
			var path = new RenderPath();
			switch (_kind)
			{
				case MgBarButtonKind.Back:
					path.MoveTo(c.X + 4 * flip, c.Y - 7);
					path.LineTo(c.X - 3 * flip, c.Y);
					path.LineTo(c.X + 4 * flip, c.Y + 7);
					break;
				case MgBarButtonKind.Menu:
					for (var i = -1; i <= 1; i++)
					{
						path.MoveTo(c.X - 8, c.Y + i * 6);
						path.LineTo(c.X + 8, c.Y + i * 6);
					}
					break;
				case MgBarButtonKind.More:
					paint.Style = RenderPaintStyle.Fill;
					for (var i = -1; i <= 1; i++)
						canvas.DrawCircle(c.X, c.Y + i * 6, 2, paint);
					break;
				case MgBarButtonKind.Search:
					MgSearchRow.DrawMagnifier(canvas, c, paint);
					break;
				case MgBarButtonKind.Clear:
					path.MoveTo(c.X - 5, c.Y - 5);
					path.LineTo(c.X + 5, c.Y + 5);
					path.MoveTo(c.X + 5, c.Y - 5);
					path.LineTo(c.X - 5, c.Y + 5);
					break;
			}
			canvas.DrawPath(path, paint);
		}
		MgBadge.DrawOver(canvas, _badge, BadgeColor, BadgeTextColor, new Size(Width, Height), Width / 2 + 5, Height / 2 - 10, IsRightToLeft);

		if (IsFocused && Root?.ShowFocusRings == true)
			MgControlChrome.DrawFocusRing(canvas, new Rect(c.X - radius, c.Y - radius, radius * 2, radius * 2), radius);
	}

	protected override void OnPointerPressed(MgPointerEventArgs e) => e.Handled = true;

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		if (e.Position.X >= 0 && e.Position.Y >= 0 && e.Position.X <= Width && e.Position.Y <= Height && IsEffectivelyEnabled)
			Clicked?.Invoke(this, EventArgs.Empty);
	}

	protected override void OnKeyDown(MgKeyEventArgs e)
	{
		if (e.Key is " " or "Enter")
		{
			e.Handled = true;
			Clicked?.Invoke(this, EventArgs.Empty);
		}
	}
}

/// <summary>A text button for bars (a toolbar item without an icon).</summary>
public class MgTextBarButton : MgView
{
	// It draws its own focus indicator.
	protected internal override bool DrawsDefaultFocusRing => false;

	string _text = "";
	TextLayout? _layout;

	public MgTextBarButton()
	{
		HandlesInput = true;
		IsFocusable = true;
		Cursor = MgCursor.Hand;
		Semantics.Role = MgSemanticRole.Button;
	}

	protected internal override string? SemanticText => MgBadge.Describe(_text, _badge);

	public event EventHandler? Clicked;

	/// <summary>A badge over the text's top corner: null hides it, an empty string shows a dot, anything else is the text.</summary>
	public string? Badge
	{
		get => _badge;
		set
		{
			_badge = value;
			Invalidate();
		}
	}

	string? _badge;

	/// <summary>The badge's color, or null for the theme's.</summary>
	public Color? BadgeColor { get; set; }

	/// <summary>The color of the badge's text, or null for white.</summary>
	public Color? BadgeTextColor { get; set; }

	public Color? Color
	{
		get => _color;
		set
		{
			_color = value;
			_layout = null;
			Invalidate();
		}
	}

	Color? _color;

	public string Text
	{
		get => _text;
		set
		{
			_text = value ?? "";
			_layout = null;
			Invalidate();
		}
	}

	TextLayout Layout => _layout ??= new TextLayout(_text, new TextStyle { FontSize = 14, FontWeight = 600, Color = Color?.ToRender() ?? MgTheme.Current.Primary }, new TextLayoutOptions { LineBreakMode = LineBreakMode.NoWrap });

	protected override void OnThemeChanged()
	{
		_layout = null;
		base.OnThemeChanged();
	}

	public override Size Measure(double widthConstraint, double heightConstraint) => new(Layout.Size.Width + 24, 40);

	protected override void OnDraw(MgCanvas canvas)
	{
		var state = !IsEffectivelyEnabled ? 0 : IsPressed ? 0.16 : IsPointerOver ? 0.08 : 0;
		if (state > 0)
		{
			var wash = new RenderPaint { IsAntialias = true, Color = (Color?.ToRender() ?? MgTheme.Current.Primary).WithOpacity(state) };
			var shape = MgPaints.RoundRect(Bounds, Height / 2);
			canvas.DrawRoundRect(shape, wash);
		}
		var layout = Layout;
		layout.Draw(canvas, 12, (float)(Height - layout.Size.Height) / 2, (float)layout.Size.Width, IsEffectivelyEnabled ? 1 : MgTheme.Current.DisabledOpacity);
		MgBadge.DrawOver(canvas, _badge, BadgeColor, BadgeTextColor, new Size(Width, Height), Width - 14, 8, IsRightToLeft);
		if (IsFocused && Root?.ShowFocusRings == true)
			MgControlChrome.DrawFocusRing(canvas, Bounds, Height / 2);
	}

	protected override void OnPointerPressed(MgPointerEventArgs e) => e.Handled = true;

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		if (e.Position.X >= 0 && e.Position.Y >= 0 && e.Position.X <= Width && e.Position.Y <= Height && IsEffectivelyEnabled)
			Clicked?.Invoke(this, EventArgs.Empty);
	}

	protected override void OnKeyDown(MgKeyEventArgs e)
	{
		if (e.Key is " " or "Enter")
		{
			e.Handled = true;
			Clicked?.Invoke(this, EventArgs.Empty);
		}
	}
}

/// <summary>
/// A page's navigation bar, shared by NavigationPage, Shell and TabbedPage: a leading back or menu button, the title
/// (or a MAUI TitleView), and the page's toolbar items (primary ones as buttons, secondary ones in an overflow menu).
/// </summary>
public class MgNavigationBar : MgView
{
	public const double DefaultHeight = 56;
	readonly MgLabelView _title = new();
	readonly List<MgView> _items = new();
	readonly List<ToolbarItem> _itemSources = new();
	readonly MgIconButton _more = new() { Kind = MgBarButtonKind.More, IsVisible = false };
	List<ToolbarItem> _secondary = new();
	MgView? _titleView;
	IView? _titleViewVirtual;
	string? _titleText;
	int _toolbarGeneration;

	public MgNavigationBar()
	{
		Add(Leading);
		Add(_title);
		Add(SearchButton);
		Add(_more);
		_title.Semantics.Role = MgSemanticRole.Header;
		_more.Clicked += (_, _) => ShowOverflow();
		// A toolbar holding the back / menu button, the title and the toolbar items.
		Semantics.Role = MgSemanticRole.Toolbar;
	}

	public MgIconButton Leading { get; } = new() { IsVisible = false };

	/// <summary>Opens a collapsed search box (Shell.SearchHandler).</summary>
	public MgIconButton SearchButton { get; } = new() { Kind = MgBarButtonKind.Search, IsVisible = false };

	public Color? BarBackgroundColor { get; set; }
	public Paint? BarBackground { get; set; }

	/// <summary>The title's color, when it differs from <see cref="BarTextColor"/>, the color of the buttons and items.</summary>
	public Color? TitleColor
	{
		get => _titleColor;
		set
		{
			_titleColor = value;
			UpdateTitle();
		}
	}

	Color? _titleColor;

	public Color? BarTextColor
	{
		get => _barTextColor;
		set
		{
			_barTextColor = value;
			Leading.Color = value;
			_more.Color = value;
			SearchButton.Color = value;
			foreach (var item in _items)
			{
				if (item is MgIconButton icon)
					icon.Color = value;
				else if (item is MgTextBarButton text)
					text.Color = value;
			}
			UpdateTitle();
		}
	}

	Color? _barTextColor;

	/// <summary>Draws the hairline under the bar.</summary>
	public bool ShowSeparator { get; set; } = true;

	protected override bool HitTestSelf(Point point) => true;

	protected override void OnThemeChanged()
	{
		base.OnThemeChanged();
		UpdateTitle();
	}

	public void SetTitle(string? title)
	{
		_titleText = title;
		UpdateTitle();
	}

	void UpdateTitle()
	{
		var color = (_titleColor ?? _barTextColor)?.ToRender() ?? MgTheme.Current.OnSurface;
		_title.SetText(_titleText ?? "", new TextStyle { FontSize = 20, FontWeight = 500, Color = color });
		_title.Options = new TextLayoutOptions { LineBreakMode = LineBreakMode.TailTruncation };
		InvalidateLayout();
	}

	/// <summary>A MAUI view shown instead of the title (NavigationPage.TitleView, Shell.TitleView).</summary>
	public void SetTitleView(IView? view, IMauiContext? context)
	{
		if (_titleView is not null)
			Remove(_titleView);
		_titleViewVirtual = view;
		_titleView = view is null || context is null ? null : (MgView)Microsoft.Maui.Platform.ElementExtensions.ToPlatform(view, context);
		if (_titleView is not null)
			Insert(1, _titleView);
		_title.IsVisible = _titleView is null;
		InvalidateLayout();
	}

	/// <summary>Shows a page's toolbar items: primary ones in the bar, secondary ones behind the overflow button.</summary>
	public void SetToolbarItems(IEnumerable<ToolbarItem> items)
	{
		foreach (var item in _watchedItems)
			item.PropertyChanged -= OnToolbarItemPropertyChanged;
		_toolbarItems = items;
		_watchedItems = items.ToList();
		foreach (var item in _watchedItems)
			item.PropertyChanged += OnToolbarItemPropertyChanged;

		foreach (var item in _items)
			Remove(item);
		_items.Clear();
		_itemSources.Clear();
		var generation = ++_toolbarGeneration;
		var all = items.OrderBy(i => i.Priority).ToList();
		_secondary = all.Where(i => i.Order == ToolbarItemOrder.Secondary).ToList();
		foreach (var item in all.Where(i => i.Order != ToolbarItemOrder.Secondary))
		{
			var toolbarItem = item;
			MgView button;
			if (item.IconImageSource is { } source && !source.IsEmpty)
			{
				var icon = new MgIconButton { Color = _barTextColor, IsEnabled = item.IsEnabled };
				icon.Clicked += (_, _) => ((IMenuItemController)toolbarItem).Activate();
				_ = LoadIconAsync(icon, source, generation);
				button = icon;
			}
			else
			{
				var text = new MgTextBarButton { Text = item.Text ?? "", Color = _barTextColor, IsEnabled = item.IsEnabled };
				text.Clicked += (_, _) => ((IMenuItemController)toolbarItem).Activate();
				button = text;
			}
			button.AutomationId = item.AutomationId;
			UpdateBadge(button, item);
			_items.Add(button);
			_itemSources.Add(item);
			Add(button);
		}
		_more.IsVisible = _secondary.Count > 0;
		InvalidateLayout();
	}

	IEnumerable<ToolbarItem> _toolbarItems = [];
	List<ToolbarItem> _watchedItems = new();

	void OnToolbarItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (sender is not ToolbarItem item)
			return;
		if (e.PropertyName == nameof(ToolbarItem.Order) || e.PropertyName == nameof(ToolbarItem.Priority)
			|| e.PropertyName == MenuItem.IconImageSourceProperty.PropertyName)
		{
			SetToolbarItems(_toolbarItems);
			return;
		}
		// (the overflow menu reads its items when it opens)
		var index = _itemSources.IndexOf(item);
		if (index < 0)
			return;
		var button = _items[index];
		if (e.PropertyName == MenuItem.IsEnabledProperty.PropertyName)
		{
			button.IsEnabled = item.IsEnabled;
		}
		else if (e.PropertyName == MenuItem.TextProperty.PropertyName)
		{
			if (button is MgTextBarButton text)
				text.Text = item.Text ?? "";
			else
				UpdateBadge(button, item);
			InvalidateLayout();
		}
		else if (e.PropertyName is nameof(ToolbarItem.BadgeText) or nameof(ToolbarItem.BadgeColor) or nameof(ToolbarItem.BadgeTextColor))
		{
			UpdateBadge(button, item);
		}
	}

	// (items in the overflow menu have no badge, as BadgeText's documentation says)
	static void UpdateBadge(MgView button, ToolbarItem item)
	{
		if (button is MgIconButton icon)
		{
			(icon.BadgeColor, icon.BadgeTextColor, icon.Badge) = (item.BadgeColor, item.BadgeTextColor, item.BadgeText);
			// (the image says nothing: its name does)
			icon.Semantics.Description = MgBadge.Describe(item.Text, item.BadgeText);
		}
		else if (button is MgTextBarButton text)
		{
			(text.BadgeColor, text.BadgeTextColor, text.Badge) = (item.BadgeColor, item.BadgeTextColor, item.BadgeText);
		}
	}

	/// <summary>
	/// The view a toolbar item is shown by: its button for a primary item, the overflow button for a secondary one, or
	/// null when the bar does not show it (the designer selects the item behind a button).
	/// </summary>
	public MgView? ToolbarItemView(ToolbarItem item)
	{
		var index = _itemSources.IndexOf(item);
		if (index >= 0)
			return _items[index];
		return _secondary.Contains(item) && _more.IsVisible ? _more : null;
	}

	/// <summary>The MAUI view shown in place of the title (TitleView), or null.</summary>
	public IView? TitleView => _titleViewVirtual;

	async Task LoadIconAsync(MgIconButton button, ImageSource source, int generation)
	{
		var (image, _) = await MgImages.LoadAsync(source);
		if (generation == _toolbarGeneration)
			button.Image = image;
	}

	void ShowOverflow()
	{
		if (Root is not { } root)
			return;
		var entries = _secondary.Select(item => new MgMenuEntry
		{
			Text = item.Text ?? "",
			IsEnabled = item.IsEnabled,
			Invoked = () => ((IMenuItemController)item).Activate(),
		}).ToList();
		MgMenu.ShowBelow(root, entries, _more.BoundsInRoot(), alignEnd: true);
	}

	/// <summary>
	/// The part of the bar under the system's UI (the status bar, a landscape notch): the background covers it, the
	/// buttons and title stay out of it, as UIKit's and Material's bars do. The bar's frame includes it.
	/// </summary>
	public Thickness SafeInsets { get; set; }

	/// <summary>Places the children in a bar <paramref name="frameWidth"/> wide (its <see cref="SafeInsets"/> included).</summary>
	public void LayoutBar(double frameWidth)
	{
		var safe = SafeInsets;
		var top = safe.Top;
		var height = Math.Max(0, (Height > 0 ? Height : DefaultHeight + top) - top);
		var width = Math.Max(0, frameWidth - safe.HorizontalThickness);
		var rtl = IsRightToLeft;
		double Place(double x, double w) => safe.Left + (rtl ? width - x - w : x);

		var left = 4.0;
		if (Leading.IsVisible)
		{
			Leading.Frame = new Rect(Place(left, 48), top + (height - 48) / 2, 48, 48);
			left += 52;
		}
		else
		{
			left = 16;
		}

		var right = 4.0;
		if (_more.IsVisible)
		{
			_more.Frame = new Rect(Place(width - right - 48, 48), top + (height - 48) / 2, 48, 48);
			right += 48;
		}
		foreach (var item in Enumerable.Reverse(_items))
		{
			var size = item.Measure(double.PositiveInfinity, height);
			item.Frame = new Rect(Place(width - right - size.Width, size.Width), top + (height - size.Height) / 2, size.Width, size.Height);
			right += size.Width + 4;
		}
		if (SearchButton.IsVisible)
		{
			SearchButton.Frame = new Rect(Place(width - right - 48, 48), top + (height - 48) / 2, 48, 48);
			right += 48;
		}
		right = Math.Max(right, 16);

		var titleWidth = Math.Max(0, width - left - right);
		if (_titleView is not null && _titleViewVirtual is not null)
		{
			var size = _titleViewVirtual.Measure(titleWidth, height);
			var h = Math.Min(height, size.Height > 0 ? size.Height : height);
			_titleViewVirtual.Arrange(new Rect(Place(left, titleWidth), top + (height - h) / 2, titleWidth, h));
		}
		else
		{
			var size = _title.Measure(titleWidth, height);
			_title.Frame = new Rect(Place(left, titleWidth), top + (height - size.Height) / 2, titleWidth, size.Height);
		}
	}

	protected override void DrawBackground(MgCanvas canvas)
	{
		var theme = MgTheme.Current;
		var paint = MgPaints.Fill(BarBackground, Bounds) ?? new RenderPaint { Color = BarBackgroundColor?.ToRender() ?? theme.Background };
		if (BarBackground is null && BarBackgroundColor is not null)
			paint.Color = BarBackgroundColor.ToRender();
		canvas.DrawRect(Bounds.ToRenderRect(), paint);
		if (ShowSeparator)
		{
			var line = new RenderPaint { Color = theme.Outline.WithOpacity(0.6) };
			canvas.DrawRect(0, (float)Height - 1, (float)Width, 1, line);
		}
	}
}
