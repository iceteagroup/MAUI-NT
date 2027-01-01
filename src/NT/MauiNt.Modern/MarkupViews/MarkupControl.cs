// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Runtime.CompilerServices;
using MauiNt.Theming;
using Microsoft.Maui;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;
using SD = System.Drawing;

namespace MauiNt.Modern;

/// <summary>
/// Base of the controls that show formatted text (<see cref="MarkdownView"/>, <see cref="HtmlView"/> and the messages of
/// a <see cref="ChatBox"/>): selection and copying, links, images, and controls of the application inside the text.
/// System.Drawing.Managed reads, lays out and draws the text.
/// </summary>
[Category("Modern")]
public abstract partial class MarkupControl : ContentView
{
	internal const double CopyButtonSize = 26;

	readonly ScrollView _scroll;
	readonly MarkupPanel _panel;
	readonly MarkupCanvas _canvas;
	readonly Dictionary<string, SD.Image?> _images = new(StringComparer.Ordinal);
	MgScrollView? _scrollNode;
	bool _layoutValid;
	bool _inLayout;
	bool _arranged;
	bool _settling;
	double _layoutWidth = -1;
	double _contentHeight;
	double _scrollTo = double.NaN;
	Rect _reveal;
	MarkupLook? _drawnLook;

	/// <summary>Identifies the <see cref="IsTextSelectionEnabled"/> bindable property.</summary>
	public static readonly BindableProperty IsTextSelectionEnabledProperty = Property<MarkupControl, bool>(nameof(IsTextSelectionEnabled), true, c => c.ClearSelection());

	/// <summary>Identifies the <see cref="StyleSheet"/> bindable property.</summary>
	public static readonly BindableProperty StyleSheetProperty = Property<MarkupControl, string?>(nameof(StyleSheet), null);

	/// <summary>Identifies the <see cref="CodeHighlighter"/> bindable property.</summary>
	public static readonly BindableProperty CodeHighlighterProperty = Property<MarkupControl, Func<string, string, IEnumerable<MarkupHighlight>?>?>(nameof(CodeHighlighter), null);

	/// <summary>Identifies the <see cref="TextColor"/> bindable property.</summary>
	public static readonly BindableProperty TextColorProperty = Property<MarkupControl, Color?>(nameof(TextColor), null);

	/// <summary>Identifies the <see cref="FontFamily"/> bindable property.</summary>
	public static readonly BindableProperty FontFamilyProperty = Property<MarkupControl, string?>(nameof(FontFamily), null);

	/// <summary>Identifies the <see cref="FontSize"/> bindable property.</summary>
	public static readonly BindableProperty FontSizeProperty = Property<MarkupControl, double>(nameof(FontSize), 0d);

	private protected MarkupControl()
	{
		_canvas = new MarkupCanvas(this);
		_panel = new MarkupPanel(this) { _canvas };
		_scroll = new ScrollView { Content = _panel };
		_scroll.HandlerChanged += (_, _) => AttachScroll();
		Content = _scroll;
		BlockTemplates = new MarkupTemplateCollection();
		BlockTemplates.CollectionChanged += (_, _) => ResetTexts();
		TagHandlers = new MarkupTagHandlerCollection();
		TagHandlers.Changed += ResetTexts;
	}

	// What the application shows inside the texts changed: they are made again.
	void ResetTexts()
	{
		foreach (var (text, _) in Texts)
			text.ResetHosted();
		UpdateView();
	}

	/// <summary>A bindable property whose changes lay out and draw the control again.</summary>
	private protected static BindableProperty Property<TOwner, T>(string name, T defaultValue, Action<TOwner>? changed = null) where TOwner : MarkupControl =>
		BindableProperty.Create(name, typeof(T), typeof(TOwner), defaultValue, propertyChanged: (b, _, _) =>
		{
			((TOwner)b).UpdateView();
			changed?.Invoke((TOwner)b);
		});

	// Events.

	/// <summary>Occurs when a link is clicked, or activated with Enter. The control does not open it.</summary>
	[Category("Action"), Description("Occurs when a link is clicked. The application decides what opens.")]
	public event EventHandler<MarkupLinkEventArgs>? LinkClick;

	/// <summary>Occurs once for each image source of the text. The control loads nothing by itself.</summary>
	[Category("Behavior"), Description("Occurs when the text contains an image. The application supplies the ones it allows.")]
	public event EventHandler<MarkupImageEventArgs>? ImageLoading;

	/// <summary>Occurs when the selection changes.</summary>
	[Category("Behavior"), Description("Occurs when the selected text changes.")]
	public event EventHandler? SelectionChanged;

	/// <summary>Raises <see cref="LinkClick"/>.</summary>
	/// <param name="e">The link.</param>
	protected virtual void OnLinkClick(MarkupLinkEventArgs e) => LinkClick?.Invoke(this, e);

	/// <summary>Raises <see cref="ImageLoading"/>.</summary>
	/// <param name="e">The image.</param>
	protected virtual void OnImageLoading(MarkupImageEventArgs e) => ImageLoading?.Invoke(this, e);

	/// <summary>Raises <see cref="SelectionChanged"/>.</summary>
	/// <param name="e">Event data.</param>
	protected virtual void OnSelectionChanged(EventArgs e) => SelectionChanged?.Invoke(this, e);

	// Properties.

	/// <summary>
	/// Gets the controls shown inside the text, by the name of the fenced Markdown block (<c>```name</c>) or the HTML
	/// <c>object</c> element they stand for.
	/// </summary>
	[Category("Appearance"), Description("Controls of the application shown inside the text, by the name of the block.")]
	public MarkupTemplateCollection BlockTemplates { get; }

	/// <summary>
	/// Gets the functions that show tags of the application, in HTML and inside Markdown, by the name of the tag.
	/// </summary>
	[Browsable(false), Description("Functions that show tags of the application, by the name of the tag.")]
	public MarkupTagHandlerCollection TagHandlers { get; }

	/// <summary>
	/// Gets or sets the function that colors code, or null. It receives the language (<c>cs</c> for <c>```cs</c>) and the
	/// code of each code block, and returns the look of its parts, or null to leave the block as it is.
	/// </summary>
	/// <remarks>It is called again when the text or the theme changes, and for a block that is still growing.</remarks>
	[Browsable(false), Description("The function that colors code blocks.")]
	public Func<string, string, IEnumerable<MarkupHighlight>?>? CodeHighlighter { get => (Func<string, string, IEnumerable<MarkupHighlight>?>?)GetValue(CodeHighlighterProperty); set => SetValue(CodeHighlighterProperty, value); }

	/// <summary>Gets or sets whether the user can select text. The default is true.</summary>
	[Category("Behavior"), DefaultValue(true), Description("Whether the user can select and copy text.")]
	public bool IsTextSelectionEnabled { get => (bool)GetValue(IsTextSelectionEnabledProperty); set => SetValue(IsTextSelectionEnabledProperty, value); }

	/// <summary>
	/// Gets or sets a CSS style sheet of the application, or null. It comes after the default styles and before those of
	/// an HTML text.
	/// </summary>
	/// <example><code>h1 { font-size: 2em } blockquote { font-style: italic }</code></example>
	[Category("Appearance"), DefaultValue(null), Description("CSS of the application for the text.")]
	public string? StyleSheet { get => (string?)GetValue(StyleSheetProperty); set => SetValue(StyleSheetProperty, value); }

	/// <summary>Gets or sets the color of the text, or null for that of the theme.</summary>
	[Category("Appearance"), DefaultValue(null), Description("The color of the text.")]
	public Color? TextColor { get => (Color?)GetValue(TextColorProperty); set => SetValue(TextColorProperty, value); }

	/// <summary>Gets or sets the font family of the text, or null for that of the theme.</summary>
	[Category("Appearance"), DefaultValue(null), Description("The font family of the text.")]
	public string? FontFamily { get => (string?)GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }

	/// <summary>Gets or sets the size of the text, or 0 (the default) for that of the theme.</summary>
	[Category("Appearance"), DefaultValue(0d), Description("The size of the text; 0 for that of the theme.")]
	public double FontSize { get => (double)GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }

	/// <summary>Gets the selected text, or an empty string. In a chat it can go over several texts, each on lines of its own.</summary>
	[Browsable(false)]
	public string SelectedText => string.Join('\n', _selection.Where(t => t.SelectionLength > 0).Select(t => t.GetText(t.SelectionStart, t.SelectionLength)));

	private protected double TextSize => FontSize > 0 ? FontSize : ModernTheme.FontSize;

	private protected bool IsRightToLeft => ((IVisualElementController)this).EffectiveFlowDirection.HasFlag(EffectiveFlowDirection.RightToLeft);

	// Methods.

	/// <summary>Selects all the text (in a chat, that of all the messages).</summary>
	public void SelectAll()
	{
		if (!IsTextSelectionEnabled)
			return;
		EnsureLayout();
		if (Texts.FirstOrDefault().Text is { } first && Texts.LastOrDefault().Text is { } last)
			SelectBetween(first, 0, last, last.Length);
	}

	/// <summary>Removes the selection.</summary>
	public void ClearSelection()
	{
		if (_anchorText is { } text)
			SelectIn(text, 0, 0);
		_anchorText = _caretText = null;
	}

	/// <summary>Copies the selected text to the clipboard. Does nothing without a selection.</summary>
	public void Copy()
	{
		if (SelectedText is { Length: > 0 } text)
			CopyText(text);
	}

	/// <summary>
	/// Shows an image that was not there when <see cref="ImageLoading"/> occurred, or replaces it. Call it on the thread
	/// of the control.
	/// </summary>
	/// <param name="source">The source, as the event gave it.</param>
	/// <param name="image">The image, or null to show the alternative text.</param>
	public void SetImage(string source, ImageSource? image)
	{
		ArgumentNullException.ThrowIfNull(source);
		var converted = Convert(source, image);
		_images[source] = converted;
		foreach (var (text, _) in Texts)
			text.SetImage(source, converted);
		UpdateView();
	}

	// Text.

	/// <summary>The texts with their place in the content.</summary>
	internal abstract IEnumerable<(MarkupText Text, Point Origin)> Texts { get; }

	/// <summary>Whether code blocks have a button that copies them.</summary>
	internal virtual bool HasCopyButtons => true;

	private protected Color ThemeColor(string name, string light, string dark, string token) => ModernTheme.Get(this, name, light, dark, token);

	private protected virtual Color ActualTextColor => TextColor ?? ThemeColor("Markdown.Text", "#13213B", "#E5E9F2", "ViewForeground");

	private protected Color Fade(Color color) => ModernPaint.Fade(color, IsEnabled);

	// Themes select with the accent under white text; here the text keeps its colors, on a lighter one.
	Color SelectionBackground => ModernTheme.Find(this, "Markdown.Selection")
		?? (NtTheme.Current is { } theme
			? ModernTheme.Mix(theme.Color("ViewBackground", ModernTheme.IsDark).WithAlpha(1), theme.Color("Accent", ModernTheme.IsDark).WithAlpha(1), ModernTheme.IsDark ? 0.4 : 0.28)
			: ModernTheme.Parse(ModernTheme.IsDark ? "#4A4E9C" : "#C9CCFF"));

	/// <summary>The look of the texts now, from the theme and the properties.</summary>
	internal MarkupLook CreateLook() => new()
	{
		Font = MarkupFonts.Get(FontFamily, TextSize),
		MonospaceFamily = MarkupFonts.Monospace,
		ForeColor = Fade(ActualTextColor),
		LinkColor = Fade(ThemeColor("Markdown.Link", "#4946EE", "#A5A8FF", "Link")),
		MutedColor = Fade(ThemeColor("Markdown.MutedText", "#5D6A85", "#A3AEC6", "MutedForeground")),
		CodeBackColor = ThemeColor("Markdown.Code.Background", "#F3F4F8", "#363944", "ViewAlternate"),
		TableHeaderColor = ThemeColor("Markdown.Table.Header", "#F3F4F8", "#363944", "ViewAlternate"),
		BorderColor = ThemeColor("Markdown.Border", "#D7DCE8", "#4A5164", "Border"),
		AccentColor = Fade(ThemeColor("Markdown.Accent", "#4946EE", "#8B8EF9", "Accent")),
		SelectionColor = SelectionBackground,
		StyleSheet = StyleSheet,
		CodeHighlighter = CodeHighlighter,
		TagHandlers = TagHandlers,
		RightToLeft = IsRightToLeft,
		ObjectNames = BlockTemplates.Names,
	};

	/// <summary>The look for drawing: a color can have changed without a layout.</summary>
	private protected MarkupLook LookForDrawing()
	{
		var look = CreateLook();
		return look == _drawnLook ? _drawnLook : _drawnLook = look;
	}

	internal SD.Image? ResolveImage(string source)
	{
		if (!_images.TryGetValue(source, out var image))
		{
			_images[source] = null;
			var e = new MarkupImageEventArgs(source);
			OnImageLoading(e);

			// The handler can have called SetImage.
			image = _images[source] ?? Convert(source, e.Image);
			_images[source] = image;
		}
		return image;
	}

	SD.Image? Convert(string source, ImageSource? image)
	{
		if (image is null)
			return null;
		var loaded = MarkupImages.Get(image, () => SetImage(source, image));
		return loaded.IsDone ? MarkupImages.ToBitmap(loaded) : null;
	}

	/// <summary>A text got a new document: a selection that goes over it is gone.</summary>
	internal void OnDocumentReplaced(MarkupText text)
	{
		if (!_selection.Contains(text) && !ReferenceEquals(text, _anchorText) && !ReferenceEquals(text, _caretText))
			return;
		foreach (var other in _selection)
		{
			if (!ReferenceEquals(other, text))
				other.Select(0, 0);
		}
		_selection.Clear();
		_anchorText = _caretText = null;
		EndDrag();
		Dispatcher.Dispatch(() =>
		{
			Repaint();
			OnSelectionChanged(EventArgs.Empty);
		});
	}

	private protected static void CopyText(string text) => _ = CopyTextAsync(text);

	static async Task CopyTextAsync(string text)
	{
		try
		{
			await Clipboard.Default.SetTextAsync(text);
		}
		catch (Exception e) when (e is System.Runtime.InteropServices.ExternalException or NotSupportedException)
		{
			// Another program holds the clipboard, or there is none.
		}
	}

	// Drawing.

	private protected MarkupCanvasView? Node => _canvas.Handler?.PlatformView as MarkupCanvasView;

	private protected double DeviceScale => Node?.Root?.Host.Scale is double scale and > 0 ? scale : 1;

	/// <summary>Draws again without a new layout (hover, focus, selection).</summary>
	internal void Repaint() => _canvas.Invalidate();

	/// <summary>The part of the content that can be seen, also when a page around the control scrolls it.</summary>
	private protected Rect VisibleContent()
	{
		var view = new Rect(0, ScrollValue, _panel.Width, Viewport);
		if (Node is not { Root: not null, PaintRect: { Width: > 0, Height: > 0 } painted } node)
			return view;
		var from = node.FromRoot(new Point(painted.Left, painted.Top));
		var to = node.FromRoot(new Point(painted.Right, painted.Bottom));
		return new Rect(Math.Min(from.X, to.X), Math.Min(from.Y, to.Y), Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y));
	}

	/// <summary>The nearest point on a whole device pixel.</summary>
	Point Snap(Point point)
	{
		if (Node is not { Root: not null } node)
			return point;
		var scale = DeviceScale;
		Point start = node.ToRoot(point), other = node.ToRoot(point.Offset(1, 1));

		// Not when the control is turned or drawn larger.
		if (Math.Abs(other.X - start.X - 1) > 0.001 || Math.Abs(other.Y - start.Y - 1) > 0.001)
			return point;
		return point.Offset((Math.Round(start.X * scale) / scale) - start.X, (Math.Round(start.Y * scale) / scale) - start.Y);
	}

	internal void DrawCanvas(ICanvas canvas)
	{
		if (_panel.Width <= 0)
			return;
		EnsureLayout();
		RenderContent(canvas, VisibleContent());
	}

	/// <summary>Draws the part of the content that can be seen.</summary>
	internal abstract void RenderContent(ICanvas canvas, Rect visible);

	/// <summary>Draws a text with its copy buttons and focus ring.</summary>
	private protected void RenderText(ICanvas canvas, MarkupText text, Point origin, Rect visible, MarkupLook look)
	{
		text.Restyle(look);
		text.Render(canvas, origin, visible, DeviceScale, Snap, look.BorderColor);
		if (FocusKey is TextPart { Kind: "link" } focused && ReferenceEquals(focused.Text, text) && IsFocusedPart(focused) && focused.Index < text.Links.Count)
		{
			foreach (var line in text.Links[focused.Index].Bounds)
				ModernPaint.Stroke(canvas, look.AccentColor, new Rect(line.X + origin.X - 2, line.Y + origin.Y, line.Width + 4, line.Height), 3);
		}
		if (!HasCopyButtons)
			return;
		for (var i = 0; i < text.CodeBlocks.Count; i++)
		{
			var button = text.CodeBlocks[i].Button.Offset(origin.X, origin.Y);
			if (!button.IntersectsWith(visible))
				continue;
			var key = new TextPart(text, "copy", i, 0);
			ModernPaint.Fill(canvas, IsHot(key) ? ModernTheme.Mix(look.CodeBackColor, look.MutedColor, IsPressedPart(key) ? 0.3 : 0.18) : look.CodeBackColor, button, 5);
			if (IsFocusedPart(key))
				ModernPaint.Stroke(canvas, look.AccentColor, button, 5);
			if (_copied is { } copied && ReferenceEquals(copied.Text, text) && copied.Index == i)
				ModernPaint.Check(canvas, look.AccentColor, new Rect(button.X + 7, button.Y + 8, 12, 10), 1.6);
			else
				ModernPaint.Copy(canvas, look.MutedColor, new Rect(button.X + 5, button.Y + 5, 16, 16));
		}
	}

	// Layout.

	/// <summary>The width of the control where its parent has no limit.</summary>
	internal virtual double DefaultWidth => 400;

	/// <summary>Lays out the content in a width (adding its parts with <see cref="AddPart"/>); returns its height.</summary>
	internal abstract double LayoutContent(double width);

	/// <summary>Positions the controls inside the content.</summary>
	internal virtual void ArrangeHosted()
	{
		foreach (var (text, origin) in Texts)
			text.ArrangeHosted(origin);
	}

	/// <summary>Lays out and draws again.</summary>
	internal void UpdateView()
	{
		_layoutValid = false;
		_arranged = false;
		((IView)_panel).InvalidateMeasure();
		_canvas.Invalidate();
	}

	/// <summary>The layout for the text as it is now, also before the next layout pass.</summary>
	internal void EnsureLayout()
	{
		if (!_layoutValid)
			LayOut(_layoutWidth > 0 ? _layoutWidth : WidthRequest > 0 ? WidthRequest : DefaultWidth);
	}

	void LayOut(double width)
	{
		if (_inLayout)
			return;
		_inLayout = true;
		try
		{
			_parts.Clear();
			_layoutWidth = width;
			_contentHeight = LayoutContent(width);
			_layoutValid = true;
			ForgetLostParts();
		}
		finally
		{
			_inLayout = false;
		}
	}

	internal Size MeasurePanel(double widthConstraint)
	{
		var width = double.IsInfinity(widthConstraint) ? DefaultWidth : widthConstraint;

		// A control inside the text can have changed its size.
		if (!_layoutValid || width != _layoutWidth || _hosted.Count > 0)
			LayOut(width);
		return new Size(width, _contentHeight);
	}

	internal Size ArrangePanel(Rect bounds)
	{
		if (!_layoutValid || Math.Abs(bounds.Width - _layoutWidth) > 0.01)
			LayOut(bounds.Width);
		((IView)_canvas).Arrange(new Rect(0, 0, bounds.Width, Math.Max(bounds.Height, _contentHeight)));
		ArrangeHosted();
		_arranged = true;
		SettleScroll();
		return bounds.Size;
	}

	readonly List<View> _hosted = [];

	/// <summary>Adds a control of the application to the content.</summary>
	internal void Host(View view)
	{
		if (_hosted.Contains(view))
			return;
		if (view.Parent is MarkupPanel other)
			other.Owner.Unhost(view);
		_hosted.Add(view);
		_panel.Add(view);
	}

	internal void Unhost(View view)
	{
		if (_hosted.Remove(view))
			_panel.Remove(view);
	}

	// Scrolling.

	/// <summary>The vertical scroll offset.</summary>
	internal double ScrollValue => _scrollNode?.ScrollOffset.Y ?? 0;

	/// <summary>The visible height of the content.</summary>
	internal double Viewport => Math.Max(1, _scrollNode?.Height ?? Height);

	internal double MaxScroll => _scrollNode is null ? 0 : Math.Max(0, _contentHeight - Viewport);

	void AttachScroll()
	{
		if (_scrollNode is not null)
			_scrollNode.Scrolled -= OnScrolled;
		_scrollNode = _scroll.Handler?.PlatformView as MgScrollView;
		if (_scrollNode is not null)
			_scrollNode.Scrolled += OnScrolled;
	}

	void OnScrolled(object? sender, Point offset)
	{
		if (_settling)
			return;
		HideTip();
		OnScrollChanged();
	}

	internal void SetScroll(double value)
	{
		if (!_arranged || _scrollNode is null)
		{
			// The new content has no place yet.
			_scrollTo = value;
			return;
		}
		value = Math.Clamp(value, 0, MaxScroll);
		if (Math.Abs(value - ScrollValue) >= 0.01)
			_scrollNode.ScrollTo(0, value, false);
	}

	// After a layout: the place the control keeps, then what was asked for in between.
	void SettleScroll()
	{
		if (_scrollNode is null)
			return;
		var offset = Math.Clamp(ScrollAfterLayout(ScrollValue, MaxScroll), 0, MaxScroll);
		if (Math.Abs(offset - ScrollValue) >= 0.01)
		{
			_settling = true;
			_scrollNode.ScrollTo(0, offset, false);
			_settling = false;
		}
		var (to, reveal) = (_scrollTo, _reveal);
		(_scrollTo, _reveal) = (double.NaN, default);
		if (!double.IsNaN(to))
			SetScroll(to);
		if (!reveal.IsEmpty)
			EnsureVisible(reveal);
	}

	/// <summary>
	/// The scroll offset after a layout: the content can have changed above the viewport, or grown at the end a control
	/// follows. The default keeps it.
	/// </summary>
	internal virtual double ScrollAfterLayout(double offset, double maximum) => offset;

	/// <summary>Called after the user or the application scrolled.</summary>
	internal virtual void OnScrollChanged()
	{
	}

	/// <summary>Scrolls a rectangle of the content into view.</summary>
	internal void EnsureVisible(Rect content)
	{
		if (content.IsEmpty)
			return;
		if (!_arranged)
			_reveal = content;
		else if (content.Top < ScrollValue)
			SetScroll(content.Top - 4);
		else if (content.Bottom > ScrollValue + Viewport)
			SetScroll(content.Bottom - Viewport + 4);
	}

	// Theme.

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
		UpdateView();
	}

	ThemeSubscription? _theme;

	ThemeSubscription Theme => _theme ??= new ThemeSubscription(this, static view => ((MarkupControl)view).UpdateView(), fonts: true);

	void OnRequestedThemeChanged(object? sender, AppThemeChangedEventArgs e) => Dispatcher.Dispatch(UpdateView);

	/// <inheritdoc/>
	protected override void OnPropertyChanged([CallerMemberName] string? propertyName = null)
	{
		base.OnPropertyChanged(propertyName);

		// The constructor of the base class sets properties too.
		if (_canvas is not null && propertyName is nameof(IsEnabled) or nameof(FlowDirection))
			UpdateView();
	}
}
