// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>
/// Base of the views of one formatted text (<see cref="MarkdownView"/> and <see cref="HtmlView"/>). The view is as high
/// as its text, and scrolls when it has less room.
/// </summary>
public abstract partial class MarkupView : MarkupControl
{
	readonly MarkupText _content;

	private protected MarkupView(bool html) => _content = new MarkupText(this, html ? MarkupTextFormat.Html : MarkupTextFormat.Markdown);

	/// <summary>Gets the text the view shows, without the markup.</summary>
	[Browsable(false)]
	public string PlainText
	{
		get
		{
			EnsureLayout();
			return _content.Text;
		}
	}

	/// <summary>Selects a part of <see cref="PlainText"/>.</summary>
	/// <param name="start">The start.</param>
	/// <param name="length">The length.</param>
	public void Select(int start, int length)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(start);
		ArgumentOutOfRangeException.ThrowIfNegative(length);
		EnsureLayout();
		SelectIn(_content, start, length);
	}

	// The constructor of the base class asks before there is a text.
	internal override IEnumerable<(MarkupText Text, Point Origin)> Texts => _content is null ? [] : [(_content, Point.Zero)];

	private protected void SetSource(string? source)
	{
		if (_content.SetSource(source))
			UpdateView();
	}

	internal override double LayoutContent(double width)
	{
		_content.Layout(width, CreateLook());
		AddTextParts(_content, Point.Zero);
		return _content.Size.Height;
	}

	internal override void RenderContent(ICanvas canvas, Rect visible) => RenderText(canvas, _content, Point.Zero, visible, LookForDrawing());
}

/// <summary>
/// Shows Markdown: headings, lists, tables, quotes, links, images and code, in the colors of the theme.
/// </summary>
/// <remarks>
/// <para>
/// The text is CommonMark with the tables, task lists, strikethrough and bare links of GitHub. HTML in it is shown as
/// text. It can arrive in parts: <see cref="AppendText"/>, or a <see cref="Text"/> that got longer, only reads and lays
/// out what is new.
/// </para>
/// <para>
/// The control loads and opens nothing: the application answers <see cref="MarkupControl.ImageLoading"/> and
/// <see cref="MarkupControl.LinkClick"/>.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
///    var view = new MarkdownView { Text = "Door 3 was **open** for 12 minutes. See the [log](https://example.com)." };
///    view.LinkClick += (sender, e) => OpenLog(e.Url);
///    view.BlockTemplates["chart"] = block => new ChartView { Series = Read(block.Text) };
/// ]]>
/// </code>
/// </example>
[DefaultProperty(nameof(Text)), DefaultEvent(nameof(LinkClick))]
[Description("Shows Markdown with selection, links, images and controls of the application.")]
[ContentProperty(nameof(Text))]
[Category("Modern")]
[ToolboxItem(true)]
public partial class MarkdownView : MarkupView
{
	readonly StringBuilder _pending = new();

	/// <summary>Identifies the <see cref="Text"/> bindable property.</summary>
	public static readonly BindableProperty TextProperty = BindableProperty.Create(nameof(Text), typeof(string), typeof(MarkdownView), string.Empty,
		propertyChanged: (b, _, n) => ((MarkdownView)b).SetSource((string?)n), coerceValue: (_, v) => v ?? string.Empty);

	/// <summary>Identifies the <see cref="ShowCopyButton"/> bindable property.</summary>
	public static readonly BindableProperty ShowCopyButtonProperty = Property<MarkdownView, bool>(nameof(ShowCopyButton), true);

	/// <summary>Initializes an empty view.</summary>
	public MarkdownView()
		: base(html: false)
	{
	}

	/// <summary>Gets or sets the Markdown text.</summary>
	[Category("Appearance"), DefaultValue(""), Description("The Markdown text."), AllowNull]
	public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

	/// <summary>Gets or sets whether code blocks have a button that copies them. The default is true.</summary>
	[Category("Appearance"), DefaultValue(true), Description("Whether code blocks have a button that copies them.")]
	public bool ShowCopyButton { get => (bool)GetValue(ShowCopyButtonProperty); set => SetValue(ShowCopyButtonProperty, value); }

	internal override bool HasCopyButtons => ShowCopyButton;

	/// <summary>
	/// Adds text at the end. It can be called from any thread and as often as text arrives: the view reads and draws it
	/// at most once per frame.
	/// </summary>
	/// <param name="text">The text to add.</param>
	public void AppendText(string? text)
	{
		if (string.IsNullOrEmpty(text))
			return;
		bool first;
		lock (_pending)
		{
			first = _pending.Length == 0;
			_pending.Append(text);
		}
		if (!Dispatcher.IsDispatchRequired)
			AppendPending();
		else if (first)
			Dispatcher.Dispatch(AppendPending);
	}

	void AppendPending()
	{
		string text;
		lock (_pending)
		{
			text = _pending.ToString();
			_pending.Clear();
		}
		if (text.Length > 0)
			Text += text;
	}
}

/// <summary>
/// Shows simple HTML with CSS: formatted text, tables, lists, images and links. It is for formatted content and is not a
/// browser: there are no scripts, forms, floats, flexbox, grid or positioning.
/// </summary>
/// <remarks>
/// Text without colors or a font of its own has those of the control and its theme; what the HTML sets stays. The control
/// loads and opens nothing: the application answers <see cref="MarkupControl.ImageLoading"/> and
/// <see cref="MarkupControl.LinkClick"/>.
/// </remarks>
/// <example>
/// <code>
/// <![CDATA[
///    var view = new HtmlView { Html = "<h2>Invoice 2041</h2><p style='color: gray'>Pavlova, Ltd.</p>" };
///    view.ImageLoading += (sender, e) => e.Image = Logo(e.Source);
/// ]]>
/// </code>
/// </example>
[DefaultProperty(nameof(Html)), DefaultEvent(nameof(LinkClick))]
[Description("Shows simple HTML with CSS, with selection, links and images.")]
[ContentProperty(nameof(Html))]
[Category("Modern")]
[ToolboxItem(true)]
public partial class HtmlView : MarkupView
{
	/// <summary>Identifies the <see cref="Html"/> bindable property.</summary>
	public static readonly BindableProperty HtmlProperty = BindableProperty.Create(nameof(Html), typeof(string), typeof(HtmlView), string.Empty,
		propertyChanged: (b, _, n) => ((HtmlView)b).SetSource((string?)n), coerceValue: (_, v) => v ?? string.Empty);

	/// <summary>Initializes an empty view.</summary>
	public HtmlView()
		: base(html: true)
	{
	}

	/// <summary>Gets or sets the HTML: a page or a part of one, with its <c>style</c> elements.</summary>
	[Category("Appearance"), DefaultValue(""), Description("The HTML: a page or a part of one."), AllowNull]
	public string Html { get => (string)GetValue(HtmlProperty); set => SetValue(HtmlProperty, value); }
}
