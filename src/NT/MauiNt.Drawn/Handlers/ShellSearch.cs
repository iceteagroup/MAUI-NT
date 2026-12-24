using System.Collections.Specialized;
using System.ComponentModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace Microsoft.Maui.Platform.MauiGraphics.Handlers;

/// <summary>
/// Shell's search box: shows the SearchHandler of the current page in the row below the navigation bar, or behind the
/// bar's search button (SearchBoxVisibility.Collapsible), with its suggestions in a list over the page.
/// </summary>
sealed class ShellSearch : IDisposable
{
	const double MaximumResultsHeight = 320;

	readonly Shell _shell;
	readonly MgShellView _view;
	readonly IMauiContext _context;
	SearchHandler? _handler;
	INotifyCollectionChanged? _watchedItems;
	CollectionView? _list;
	MgItemsView? _listNode;
	DataTemplate? _defaultTemplate;
	(ImageSource? Query, ImageSource? Clear, ImageSource? Placeholder) _icons;
	bool _expanded;
	// The list was closed (Escape, a confirmed query) until the user types again.
	bool _dismissed;

	public ShellSearch(Shell shell, MgShellView view, IMauiContext context)
	{
		_shell = shell;
		_view = view;
		_context = context;
		TextBox.TextEdited += OnTextEdited;
		TextBox.Completed += OnCompleted;
		TextBox.FocusChanged += OnFocusChanged;
		TextBox.KeyDown += OnKeyDown;
		Row.ClearButton.Clicked += OnClear;
		Row.PlaceholderButton.Clicked += OnPlaceholderButton;
		view.Bar.SearchButton.Clicked += OnSearchButton;
	}

	MgSearchRow Row => _view.SearchRow;
	MgTextBoxView TextBox => _view.SearchRow.TextBox;

	public void Dispose()
	{
		Show(null);
		TextBox.TextEdited -= OnTextEdited;
		TextBox.Completed -= OnCompleted;
		TextBox.FocusChanged -= OnFocusChanged;
		TextBox.KeyDown -= OnKeyDown;
		Row.ClearButton.Clicked -= OnClear;
		Row.PlaceholderButton.Clicked -= OnPlaceholderButton;
		_view.Bar.SearchButton.Clicked -= OnSearchButton;
	}

	/// <summary>Shows a handler's search box; null for none. Also called when the bar's colors change.</summary>
	public void Show(SearchHandler? handler)
	{
		if (handler != _handler)
		{
			if (_handler is { } old)
			{
				if (TextBox.IsFocused)
					Unfocus();
				old.PropertyChanged -= OnPropertyChanged;
				old.FocusChangeRequested -= OnFocusChangeRequested;
				old.ShowSoftInputRequested -= OnShowSoftInputRequested;
				old.HideSoftInputRequested -= OnHideSoftInputRequested;
				((ISearchHandlerController)old).ListProxyChanged -= OnListProxyChanged;
			}
			RemoveList();
			_handler = handler;
			_expanded = false;
			_dismissed = false;
			if (handler is not null)
			{
				handler.PropertyChanged += OnPropertyChanged;
				handler.FocusChangeRequested += OnFocusChangeRequested;
				handler.ShowSoftInputRequested += OnShowSoftInputRequested;
				handler.HideSoftInputRequested += OnHideSoftInputRequested;
				((ISearchHandlerController)handler).ListProxyChanged += OnListProxyChanged;
			}
			WatchItems();
		}
		Update();
	}

	void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(SearchHandler.IsFocused) || e.PropertyName == nameof(SearchHandler.SelectedItem))
			return;
#pragma warning disable CS0618 // DisplayMemberName is obsolete, and still works
		if (e.PropertyName is nameof(SearchHandler.ItemTemplate) or nameof(SearchHandler.DisplayMemberName))
			RemoveList();
#pragma warning restore CS0618
		Update();
	}

	void Update()
	{
		var handler = _handler;
		var visibility = handler?.SearchBoxVisibility ?? SearchBoxVisibility.Hidden;
		// A collapsed box that has a query stays open: the query applies to what the page shows.
		var open = visibility == SearchBoxVisibility.Expanded
			|| visibility == SearchBoxVisibility.Collapsible && (_expanded || !string.IsNullOrEmpty(handler!.Query));
		var bar = _view.Bar;
		Row.IsVisible = open;
		bar.ShowSeparator = !open;
		bar.SearchButton.IsVisible = visibility == SearchBoxVisibility.Collapsible && !open;
		if (handler is null)
		{
			_icons = default;
			UpdateResults();
			_view.InvalidateLayout();
			return;
		}

		TextBox.Text = handler.UpdateFormsText(handler.Query, handler.TextTransform) ?? "";
		TextBox.Placeholder = handler.Placeholder ?? "";
		TextBox.PlaceholderColor = handler.PlaceholderColor;
		TextBox.TextColor = handler.TextColor;
		TextBox.Font = ((ITextStyle)handler).Font;
		TextBox.CharacterSpacing = handler.CharacterSpacing;
		TextBox.HorizontalTextAlignment = handler.HorizontalTextAlignment;
		TextBox.VerticalTextAlignment = handler.VerticalTextAlignment;
		TextBox.Keyboard = handler.Keyboard;
		TextBox.IsEnabled = handler.IsSearchEnabled;
		TextBox.AutomationId = handler.AutomationId;
		TextBox.Semantics.Description = handler.QueryIconName;
		TextBox.Semantics.Hint = handler.QueryIconHelpText;
		bar.SearchButton.IsEnabled = handler.IsSearchEnabled;

		Row.BarBackgroundColor = bar.BarBackgroundColor;
		Row.BoxColor = handler.BackgroundColor;
		Row.IconColor = handler.TextColor;
		var hasText = TextBox.Text.Length > 0;
		var clear = Row.ClearButton;
		clear.IsVisible = hasText;
		clear.IsEnabled = handler.IsSearchEnabled;
		clear.Color = handler.CancelButtonColor ?? handler.TextColor;
		clear.TintsImage = clear.Color is not null;
		clear.Semantics.Description = handler.ClearIconName;
		clear.Semantics.Hint = handler.ClearIconHelpText;
		var placeholder = Row.PlaceholderButton;
		placeholder.IsVisible = !hasText && handler.ClearPlaceholderIcon is { IsEmpty: false } && handler.ClearPlaceholderEnabled;
		placeholder.Color = handler.TextColor;
		placeholder.TintsImage = handler.TextColor is not null;
		placeholder.Semantics.Description = handler.ClearPlaceholderName;
		placeholder.Semantics.Hint = handler.ClearPlaceholderHelpText;
		LoadIcons(handler);

		Row.Invalidate();
		UpdateResults();
		_view.InvalidateLayout();
	}

	void LoadIcons(SearchHandler handler)
	{
		if (handler.QueryIcon != _icons.Query)
		{
			_icons.Query = handler.QueryIcon;
			Load(handler.QueryIcon, () => _icons.Query, image => Row.QueryIcon = image);
		}
		if (handler.ClearIcon != _icons.Clear)
		{
			_icons.Clear = handler.ClearIcon;
			Load(handler.ClearIcon, () => _icons.Clear, image => Row.ClearButton.Image = image);
		}
		if (handler.ClearPlaceholderIcon != _icons.Placeholder)
		{
			_icons.Placeholder = handler.ClearPlaceholderIcon;
			Load(handler.ClearPlaceholderIcon, () => _icons.Placeholder, image => Row.PlaceholderButton.Image = image);
		}

		static async void Load(ImageSource? source, Func<ImageSource?> current, Action<RenderImage?> show)
		{
			show(null);
			if (source is null or { IsEmpty: true })
				return;
			var (image, _) = await MgImages.LoadAsync(source);
			if (current() == source)
				show(image);
		}
	}

	// ── The search box ──────────────────────────────────────────────────────

	void OnTextEdited(object? sender, string text)
	{
		_dismissed = false;
		SetQuery(text);
	}

	void SetQuery(string text)
	{
		if (_handler is not { } handler)
			return;
		handler.Query = handler.UpdateFormsText(text, handler.TextTransform);
		// (also when the query is the same: the text as typed isn't the transformed one)
		if (handler == _handler)
			Update();
	}

	void OnCompleted(object? sender, EventArgs e)
	{
		if (_list is { SelectedItem: { } item } && _view.SearchResults.IsVisible)
		{
			Pick(item);
			return;
		}
		_dismissed = true;
		UpdateResults();
		((ISearchHandlerController?)_handler)?.QueryConfirmed();
	}

	void OnClear(object? sender, EventArgs e)
	{
		SetQuery("");
		Focus();
	}

	void OnPlaceholderButton(object? sender, EventArgs e) => ((ISearchHandlerController?)_handler)?.ClearPlaceholderClicked();

	void OnSearchButton(object? sender, EventArgs e) => Focus();

	void OnFocusChanged(object? sender, bool focused)
	{
		if (_handler is not { } handler)
			return;
		_expanded = focused;
		_dismissed = false;
		handler.SetIsFocused(focused);
		if (handler == _handler)
			Update();
	}

	bool Focus()
	{
		if (_handler is not { SearchBoxVisibility: not SearchBoxVisibility.Hidden } || _view.Root is not { } root)
			return false;
		_expanded = true;
		Update();
		root.Focus(TextBox);
		if (!TextBox.IsFocused)
		{
			_expanded = false;
			Update();
		}
		return TextBox.IsFocused;
	}

	void Unfocus()
	{
		if (TextBox.IsFocused)
			_view.Root?.Focus(null);
	}

	void OnFocusChangeRequested(object? sender, VisualElement.FocusRequestArgs e)
	{
		if (e.Focus)
		{
			e.Result = Focus();
		}
		else
		{
			Unfocus();
			e.Result = true;
		}
	}

	void OnShowSoftInputRequested(object? sender, EventArgs e) => Focus();

	void OnHideSoftInputRequested(object? sender, EventArgs e) => Unfocus();

	void OnKeyDown(object? sender, MgKeyEventArgs e)
	{
		if (TextBox.IsComposing || e.Modifiers != MgKeyModifiers.None)
			return;
		var shown = _view.SearchResults.IsVisible;
		switch (e.Key)
		{
			case "ArrowDown" when shown:
				MoveSelection(1);
				e.Handled = true;
				break;
			case "ArrowUp" when shown:
				MoveSelection(-1);
				e.Handled = true;
				break;
			case "Escape" when shown:
				_dismissed = true;
				UpdateResults();
				e.Handled = true;
				break;
			case "Escape" when TextBox.Text.Length > 0:
				SetQuery("");
				e.Handled = true;
				break;
			case "Escape" when _handler?.SearchBoxVisibility == SearchBoxVisibility.Collapsible:
				Unfocus();
				e.Handled = true;
				break;
		}
	}

	// ── Suggestions ─────────────────────────────────────────────────────────

	IReadOnlyList<object>? Items => ((ISearchHandlerController?)_handler)?.ListProxy;

	void OnListProxyChanged(object? sender, ListProxyChangedEventArgs e)
	{
		WatchItems();
		UpdateResults();
	}

	void WatchItems()
	{
		if (_watchedItems is not null)
			_watchedItems.CollectionChanged -= OnItemsChanged;
		_watchedItems = Items as INotifyCollectionChanged;
		if (_watchedItems is not null)
			_watchedItems.CollectionChanged += OnItemsChanged;
	}

	void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateResults();

	void UpdateResults()
	{
		var results = _view.SearchResults;
		var show = _handler is { ShowsResults: true } && !_dismissed && Row.IsVisible && TextBox.IsFocused && TextBox.Text.Length > 0 && Items is { Count: > 0 };
		if (show)
		{
			CreateList(_handler!);
			if (_list!.ItemsSource != _handler!.ItemsSource)
			{
				_list.SelectedItem = null;
				_list.ItemsSource = _handler.ItemsSource;
			}
		}
		else if (_list is not null)
		{
			_list.SelectedItem = null;
		}
		results.IsVisible = show;
		_view.InvalidateLayout();
	}

	void CreateList(SearchHandler handler)
	{
		if (_list is not null)
			return;
		_list = new CollectionView
		{
			SelectionMode = SelectionMode.Single,
			ItemTemplate = handler.ItemTemplate ?? (_defaultTemplate ??= new DataTemplate(CreateDefaultItem)),
		};
		_shell.AddLogicalChild(_list);
		_listNode = (MgItemsView)Microsoft.Maui.Platform.ElementExtensions.ToPlatform(_list, _context);
		_listNode.ItemTapped += OnItemTapped;
		_view.SearchResults.Add(_listNode);
	}

	void RemoveList()
	{
		if (_list is null)
			return;
		_listNode!.ItemTapped -= OnItemTapped;
		_view.SearchResults.Remove(_listNode);
		_view.SearchResults.IsVisible = false;
		_shell.RemoveLogicalChild(_list);
		_list.Handler?.DisconnectHandler();
		_list = null;
		_listNode = null;
	}

	/// <summary>A line of text: the item's DisplayMemberName, or the item itself.</summary>
	Label CreateDefaultItem()
	{
		var label = new Label { Padding = new Thickness(16, 12), LineBreakMode = LineBreakMode.TailTruncation };
#pragma warning disable CS0618 // DisplayMemberName is obsolete, and still works
		label.SetBinding(Label.TextProperty, string.IsNullOrEmpty(_handler?.DisplayMemberName) ? Binding.SelfPath : _handler.DisplayMemberName);
#pragma warning restore CS0618
		return label;
	}

	void MoveSelection(int by)
	{
		if (_list is null || Items is not { Count: > 0 } items)
			return;
		var current = -1;
		for (var i = 0; i < items.Count && current < 0; i++)
		{
			if (Equals(items[i], _list.SelectedItem))
				current = i;
		}
		// Up from the first one goes back to the text
		var next = current < 0 && by < 0 ? items.Count - 1 : Math.Min(current + by, items.Count - 1);
		_list.SelectedItem = next < 0 ? null : items[next];
		if (next >= 0)
			_list.ScrollTo(next, position: ScrollToPosition.MakeVisible, animate: false);
	}

	void OnItemTapped(object? item)
	{
		if (item is not null)
			Pick(item);
	}

	/// <summary>Takes a suggestion: as on every platform of .NET MAUI, the text is cleared.</summary>
	void Pick(object item)
	{
		if (_handler is not { } handler)
			return;
		Unfocus();
		SetQuery("");
		((ISearchHandlerController)handler).ItemSelected(item);
		// The controller leaves this to the Windows search box, which confirms the query after its choice.
		if (DeviceInfo.Platform == DevicePlatform.WinUI)
			((ISearchHandlerController)handler).QueryConfirmed();
	}

	/// <summary>Places the suggestions below the search box, as high as they are and as there is room for.</summary>
	public void ArrangeResults(double viewHeight)
	{
		var results = _view.SearchResults;
		if (!results.IsVisible || _list is not IView list)
			return;
		var box = Row.BoxBounds;
		var top = Row.Frame.Y + box.Bottom + 4;
		var height = Math.Max(0, Math.Min(MaximumResultsHeight, viewHeight - top - 8));
		const double inset = 6;
		var maximum = Math.Max(0, height - inset * 2);
		list.Measure(box.Width - 2, maximum);
		height = Math.Min(height, ((CollectionViewHandler)list.Handler!).Engine.ContentHeight(box.Width - 2, maximum) + inset * 2);
		results.Frame = new Rect(box.X, top, box.Width, height);
		list.Arrange(new Rect(1, inset, box.Width - 2, Math.Max(0, height - inset * 2)));
	}
}
