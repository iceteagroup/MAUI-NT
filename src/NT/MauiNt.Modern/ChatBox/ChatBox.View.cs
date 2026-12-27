// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.CompilerServices;
using MauiNt.Theming;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Modern;

/// <summary>The colors of the parts around the messages.</summary>
internal enum ChatBoxColor
{
	Background,
	Border,
	Line,
	MutedText,
	Accent,
	AccentText,
	Hover,
	Input,
	InputBorder,
	Danger,
}

// The view of the ChatBox: the header, the messages (ChatBoxMessageList, which draws itself) and the input. The colors
// are those of ModernTheme.
public partial class ChatBox
{
	const string AttachIcon = "<svg viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='1.8' stroke-linecap='round'><path d='M12 5v14M5 12h14'/></svg>";
	const string SendIcon = "<svg viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2.2' stroke-linecap='round' stroke-linejoin='round'><path d='M12 19V5M6 11l6-6 6 6'/></svg>";
	const string StopIcon = "<svg viewBox='0 0 16 16' fill='currentColor'><rect x='3' y='3' width='10' height='10' rx='1.5'/></svg>";

	Border _root = null!;
	Grid _header = null!;
	BoxView _headerLine = null!;
	Label _title = null!;
	Label _subtitle = null!;
	ChatBoxPanel _headerTools = null!;
	ContentView _headerContent = null!;
	Label _empty = null!;
	ContentView _emptyContent = null!;
	ContentView _inputContent = null!;
	VerticalStackLayout _footer = null!;
	Border _inputFrame = null!;
	Editor _input = null!;
	MgTextBoxView? _inputNode;
	ChatBoxPanel _suggestionPanel = null!;
	ChatBoxPanel _attachmentPanel = null!;
	ChatBoxPanel _inputTools = null!;
	ChatBoxButton _attach = null!;
	ChatBoxButton _send = null!;
	Grid _dropHint = null!;
	BoxView _dropBack = null!;
	Border _dropFrame = null!;
	Label _dropText = null!;
	string? _describedAs;
	readonly Dictionary<ContentView, (object? Content, DataTemplate? Template)> _regions = [];

	internal double TextSize => FontSize > 0 ? FontSize : ModernTheme.FontSize;

	internal double ButtonRadius => Math.Clamp(BubbleRadius - 4, 0, 20);

	/// <summary>The color of message texts: one set on the control comes before the palette.</summary>
	internal Color ActualTextColor => TextColor ?? ModernTheme.Get(this, "ChatBox.Text", "#13213B", "#E5E9F2", "ViewForeground");

	internal Color AccentColor => Color(ChatBoxColor.Accent);

	internal Color Color(ChatBoxColor color) => color switch
	{
		ChatBoxColor.Background => ModernTheme.Get(this, "ChatBox.Background", "#FFFFFF", "#23252B", "ViewBackground"),
		ChatBoxColor.Border => ModernTheme.Get(this, "ChatBox.Border", "#D7DCE8", "#4A5164", "Border"),
		ChatBoxColor.Line => ModernTheme.Get(this, "ChatBox.Line", "#E1E5EF", "#3B4256", "Border"),
		ChatBoxColor.MutedText => ModernTheme.Get(this, "ChatBox.MutedText", "#5D6A85", "#A3AEC6", "MutedForeground"),
		ChatBoxColor.Accent => ModernTheme.Get(this, "ChatBox.Accent", "#4946EE", "#8B8EF9", "Accent"),
		ChatBoxColor.AccentText => ModernTheme.Get(this, "ChatBox.Accent.Text", "#FFFFFF", "#14162B", "OnAccent"),
		ChatBoxColor.Hover => ModernTheme.Get(this, "ChatBox.Hover", "#F0F1FC", "#33363F", "HoverBackground"),
		ChatBoxColor.Input => ModernTheme.Get(this, "ChatBox.Input", "#FFFFFF", "#2B2D33", "ViewBackground"),
		ChatBoxColor.InputBorder => ModernTheme.Get(this, "ChatBox.Input.Border", "#8390AA", "#6C7791", "ControlBorder"),
		_ => ModernTheme.Get(this, "ChatBox.Danger", "#C4162C", "#FB7185", "Danger"),
	};

	void BuildView()
	{
		MinimumWidthRequest = 200;
		_title = new Label { FontAttributes = FontAttributes.Bold, FontSize = 15, LineBreakMode = LineBreakMode.TailTruncation };
		_subtitle = new Label { FontSize = 12, LineBreakMode = LineBreakMode.TailTruncation };
		_headerTools = new ChatBoxPanel { VerticalOptions = LayoutOptions.Center };
		var titles = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Children = { _title, _subtitle } };
		_headerLine = new BoxView { HeightRequest = 1, VerticalOptions = LayoutOptions.End };
		_header = new Grid
		{
			MinimumHeightRequest = 56,
			Children = { new ChatBoxPanel { Fill = titles, Padding = new Thickness(16, 6, 8, 7), Children = { titles, _headerTools } }, _headerLine },
		};
		_headerContent = new ContentView();

		_empty = new Label
		{
			Text = ModernText.Empty, FontSize = 18, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, Margin = 16,
			HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center, InputTransparent = true,
		};
		_emptyContent = new ContentView();

		_input = new Editor { AutoSize = EditorAutoSizeOption.TextChanges, MaximumHeightRequest = 160, Margin = new Thickness(8, 8, 8, 6) };
		_input.TextChanged += (_, e) => InputText = e.NewTextValue ?? "";
		_input.HandlerChanged += (_, _) => AttachInput();
		_input.Focused += (_, _) => UpdateColors();
		_input.Unfocused += (_, _) => UpdateColors();
		_attach = new ChatBoxButton(this, ChatBoxButtonKind.Tool);
		_attach.Show(AttachIcon, ModernText.Attach);
		_attach.Clicked += () => _ = PickFilesAsync();
		_inputTools = new ChatBoxPanel { Wraps = true, VerticalOptions = LayoutOptions.Center };
		_send = new ChatBoxButton(this, ChatBoxButtonKind.Send);
		_send.Clicked += OnSendClick;
		_attachmentPanel = new ChatBoxPanel { Wraps = true, Gap = 6, Margin = new Thickness(1, 1, 1, 6) };
		_inputFrame = new Border
		{
			Padding = 7, StrokeThickness = 1,
			Content = new VerticalStackLayout
			{
				Children = { _attachmentPanel, _input, new ChatBoxPanel { Fill = _inputTools, Children = { _attach, _inputTools, _send } } },
			},
		};
		_suggestionPanel = new ChatBoxPanel { Wraps = true, Gap = 8, Margin = new Thickness(0, 0, 0, 10) };
		_footer = new VerticalStackLayout { MaximumWidthRequest = 792, Margin = new Thickness(16, 6, 16, 14), Children = { _suggestionPanel, _inputFrame } };
		_inputContent = new ContentView();

		_dropBack = new BoxView { Opacity = 0.9 };
		_dropText = new Label
		{
			Text = ModernText.AttachDrop, FontSize = 18, FontAttributes = FontAttributes.Bold, Margin = 16,
			HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center,
		};
		_dropFrame = new Border { StrokeThickness = 2, Margin = 8, Content = _dropText };
		_dropHint = new Grid { InputTransparent = true, CascadeInputTransparent = true, IsVisible = false, Children = { _dropBack, _dropFrame } };

		var grid = new Grid { RowDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
		grid.Add(_header);
		grid.Add(_headerContent);
		grid.Add(_list, 0, 1);
		grid.Add(_empty, 0, 1);
		grid.Add(_emptyContent, 0, 1);
		grid.Add(_footer, 0, 2);
		grid.Add(_inputContent, 0, 2);
		grid.Add(_dropHint);
		Grid.SetRowSpan(_dropHint, 3);
		_root = new Border { StrokeThickness = 1, Content = grid };
		Content = _root;
		OnRadiusChanged();
		OnLookChanged();
		UpdateAttachments();
	}

	// Look.

	void OnRadiusChanged()
	{
		var bubble = new CornerRadius(Math.Max(0, BubbleRadius));
		_root.StrokeShape = new RoundRectangle { CornerRadius = CornerRadius };
		_inputFrame.StrokeShape = new RoundRectangle { CornerRadius = bubble };
		_dropFrame.StrokeShape = new RoundRectangle { CornerRadius = bubble };
		RefreshButtons();
		_list.UpdateView();
	}

	void OnLookChanged()
	{
		var family = string.IsNullOrEmpty(FontFamily) ? ModernTheme.FontFamily : FontFamily;
		foreach (var label in new[] { _title, _subtitle, _empty, _dropText })
			label.FontFamily = family;
		_input.FontFamily = family;
		_input.FontSize = TextSize;
		_list.FontFamily = FontFamily;
		_list.FontSize = FontSize;
		_list.UpdateView();
		RefreshButtons();
		UpdateColors();
	}

	void UpdateColors()
	{
		var text = ActualTextColor;
		var muted = Color(ChatBoxColor.MutedText);
		_root.BackgroundColor = Color(ChatBoxColor.Background);
		_root.Stroke = Color(ChatBoxColor.Border);
		_headerLine.Color = Color(ChatBoxColor.Line);
		_title.TextColor = _empty.TextColor = _dropText.TextColor = _input.TextColor = text;
		_subtitle.TextColor = _input.PlaceholderColor = muted;
		_inputFrame.BackgroundColor = Color(ChatBoxColor.Input);
		_inputFrame.Stroke = Color(_input.IsFocused ? ChatBoxColor.Accent : ChatBoxColor.InputBorder);
		_dropBack.Color = Color(ChatBoxColor.Background);
		_dropFrame.Stroke = Color(ChatBoxColor.Accent);
	}

	void RefreshButtons()
	{
		foreach (var button in _headerTools.Children.Concat(_inputTools.Children).Concat(_suggestionPanel.Children).Append(_attach).Append(_send).OfType<ModernView>())
			button.Refresh();
		foreach (var chip in _chips.Values)
			chip.Update();
	}

	/// <inheritdoc/>
	protected override void OnParentSet()
	{
		base.OnParentSet();
		Theme.Active = false;
		if (Application.Current is { } app)
			app.RequestedThemeChanged -= OnRequestedThemeChanged;
		if (Parent is null)
			return;
		Theme.Active = true;
		if (Application.Current is { } current)
			current.RequestedThemeChanged += OnRequestedThemeChanged;
		OnLookChanged();
	}

	ThemeSubscription? _theme;

	ThemeSubscription Theme => _theme ??= new ThemeSubscription(this, static view => ((ChatBox)view).OnLookChanged());

	void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e) => Dispatcher.Dispatch(OnLookChanged);

	// Header, input and empty view of the application.

	// An object is shown as its text, a template makes the view.
	bool ShowRegion(ContentView region, object? content, DataTemplate? template, bool visible)
	{
		if (!_regions.TryGetValue(region, out var shown) || !ReferenceEquals(shown.Content, content) || !ReferenceEquals(shown.Template, template))
		{
			_regions[region] = (content, template);
			region.Content = template is not null ? template.CreateView(content!)
				: content is View view ? view
				: content is null ? null : new Label { Text = content.ToString() };
		}
		region.IsVisible = visible && region.Content is not null;
		return region.Content is not null;
	}

	void UpdateHeader()
	{
		var own = ShowRegion(_headerContent, Header, HeaderTemplate, true);
		var tools = Tools.Any(t => t.Placement == ChatBoxToolPlacement.Header && t.IsVisible);
		_header.IsVisible = !own && (tools || !string.IsNullOrEmpty(Title) || !string.IsNullOrEmpty(Subtitle));
		_title.Text = Title;
		_title.IsVisible = !string.IsNullOrEmpty(Title);
		_subtitle.Text = Subtitle;
		_subtitle.IsVisible = !string.IsNullOrEmpty(Subtitle);

		// A name the application gave stays.
		if (SemanticProperties.GetDescription(this) == _describedAs)
			SemanticProperties.SetDescription(this, _describedAs = string.IsNullOrEmpty(Title) ? ModernText.Conversation : Title);
	}

	void UpdateEmpty()
	{
		var empty = Messages is not { Count: > 0 };
		var own = ShowRegion(_emptyContent, EmptyView, EmptyViewTemplate, empty);
		_empty.IsVisible = empty && !own;
	}

	// Tools.

	void UpdateTools()
	{
		Fill(_headerTools, ChatBoxToolPlacement.Header);
		Fill(_inputTools, ChatBoxToolPlacement.Input);
		UpdateHeader();
	}

	void Fill(ChatBoxPanel panel, ChatBoxToolPlacement placement)
	{
		var tools = Tools.Where(t => t.Placement == placement && t.IsVisible).ToArray();

		// The buttons of the tools that stay are kept, with the keyboard focus.
		var buttons = panel.Children.OfType<ChatBoxButton>().ToList();
		if (!buttons.Select(b => (b.Tag, b.Kind == ChatBoxButtonKind.Toggle)).SequenceEqual(tools.Select(t => ((object?)t, t.Kind == ChatBoxToolKind.Toggle))))
		{
			panel.Clear();
			buttons.Clear();
			foreach (var tool in tools)
			{
				var button = new ChatBoxButton(this, tool.Kind == ChatBoxToolKind.Toggle ? ChatBoxButtonKind.Toggle : ChatBoxButtonKind.Tool) { Tag = tool };
				button.Clicked += () => ClickToolButton(button, tool);
				panel.Add(button);
				buttons.Add(button);
			}
		}
		foreach (var button in buttons)
		{
			var tool = (ChatBoxTool)button.Tag!;
			button.Show(tool.Icon, tool.Text);
			button.IsEnabled = tool.IsEnabled;
			button.IsChecked = tool.IsChecked;
		}
	}

	void ClickToolButton(ChatBoxButton button, ChatBoxTool tool)
	{
		if (tool.Kind == ChatBoxToolKind.Menu)
		{
			if (button.Handler?.PlatformView is MgView { Root: { } root } node)
				MgMenu.ShowBelow(root, CreateMenu(tool, null), new Rect(node.ToRoot(Point.Zero), node.Bounds.Size), ChatBoxPanel.IsRightToLeft(this));
			return;
		}
		if (tool.Kind == ChatBoxToolKind.Toggle)
			tool.IsChecked = button.IsChecked;
		ClickTool(tool, null);
	}

	/// <summary>The menu of a tool. Its items raise <see cref="ToolClick"/>.</summary>
	internal IReadOnlyList<MgMenuEntry> CreateMenu(ChatBoxTool tool, ChatBoxMessage? message) => tool.Items.Where(i => i.IsVisible).Select(item => new MgMenuEntry
	{
		Text = item.Text,
		IsEnabled = item.IsEnabled,
		IsChecked = item.Kind == ChatBoxToolKind.Toggle && (message is null ? item.IsChecked : message.CheckedTools.Contains(item.Name)),
		Icon = ModernIcon.Image(item.Icon, Color(ChatBoxColor.MutedText)),
		Children = item.Kind == ChatBoxToolKind.Menu ? CreateMenu(item, message) : null,
		Invoked = item.Kind == ChatBoxToolKind.Menu ? null : () => ClickMenuItem(item, message),
	}).ToArray();

	void ClickMenuItem(ChatBoxTool item, ChatBoxMessage? message)
	{
		if (item.Kind == ChatBoxToolKind.Toggle)
		{
			if (message is null)
				item.IsChecked = !item.IsChecked;
			else if (!message.CheckedTools.Remove(item.Name))
				message.CheckedTools.Add(item.Name);
		}
		ClickTool(item, message);
	}

	// Suggestions.

	void UpdateSuggestions()
	{
		_suggestionPanel.Clear();
		foreach (var text in Suggestions)
		{
			var button = new ChatBoxButton(this, ChatBoxButtonKind.Suggestion);
			button.Show(null, text);
			button.Clicked += () => Send(text);
			_suggestionPanel.Add(button);
		}
		_suggestionPanel.IsVisible = _suggestionPanel.Count > 0;
	}

	// Input.

	void AttachInput()
	{
		if (_inputNode is not null)
		{
			_inputNode.KeyDown -= OnInputKeyDown;
			_inputNode.PasteOverride = null;
		}
		_inputNode = _input.Handler?.PlatformView as MgTextBoxView;
		if (_inputNode is null)
			return;
		_inputNode.ShowFrame = false;
		_inputNode.Padding = default;
		_inputNode.KeyDown += OnInputKeyDown;
		_inputNode.PasteOverride = PasteFilesAsync;
	}

	void UpdateInput()
	{
		var own = ShowRegion(_inputContent, InputArea, InputAreaTemplate, !IsReadOnly);
		_footer.IsVisible = !own && !IsReadOnly;
		_attach.IsVisible = CanAttach;
		var placeholder = Placeholder ?? ModernText.Placeholder;
		var text = InputText ?? "";
		if (_input.Text != text && !(text.Length == 0 && _input.Text is null))
		{
			_input.Text = text;
			_input.CursorPosition = text.Length;
		}
		_input.Placeholder = placeholder;
		SemanticProperties.SetDescription(_input, placeholder.Length == 0 ? ModernText.Message : placeholder);
		_send.Show(IsBusy ? StopIcon : SendIcon, IsBusy ? ModernText.Stop : ModernText.Send);
		_send.IsEnabled = IsBusy || ((text.Trim().Length > 0 || Attachments.Count > 0) && AttachmentsReady);
	}

	void OnInputKeyDown(object? sender, MgKeyEventArgs e)
	{
		if (e.Key != "Enter" || e.Handled || e.Shift || e.Modifiers.HasFlag(MgKeyModifiers.Alt) || _inputNode is { IsComposing: true })
			return;
		if (!SendOnEnter && !e.Command)
			return;
		e.Handled = true;
		if (!e.IsRepeat)
			Send();
	}

	void OnSendClick()
	{
		if (IsBusy)
			OnStopClick(EventArgs.Empty);
		else
		{
			Send();
			FocusInput();
		}
	}

	/// <inheritdoc/>
	protected override void OnPropertyChanged([CallerMemberName] string? propertyName = null)
	{
		base.OnPropertyChanged(propertyName);

		// The constructor of the base class sets properties too.
		if (_root is not null && propertyName is nameof(FlowDirection))
			RefreshButtons();
	}
}
