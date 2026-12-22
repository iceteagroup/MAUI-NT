// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Layouts;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Modern;

/// <summary>What a <see cref="ChatBoxButton"/> looks like.</summary>
internal enum ChatBoxButtonKind
{
	Tool,
	Toggle,
	Suggestion,
	Send,
	Remove,
}

/// <summary>A button of the <see cref="ChatBox"/> around the messages: an icon or a text in the colors of the chat.</summary>
internal sealed class ChatBoxButton : ModernView, IMgDrawableViewSource
{
	readonly ChatBox _chat;
	string? _icon;
	string _text = "";
	bool _isChecked;

	internal ChatBoxButton(ChatBox chat, ChatBoxButtonKind kind)
	{
		_chat = chat;
		Kind = kind;
		HorizontalOptions = LayoutOptions.Start;
		VerticalOptions = LayoutOptions.Center;
	}

	internal ChatBoxButtonKind Kind { get; }

	/// <summary>What the button does, for a <see cref="ChatBoxTool"/> its tool.</summary>
	internal object? Tag { get; init; }

	internal event Action? Clicked;

	internal bool IsChecked { get => _isChecked; set { _isChecked = value; Invalidate(); } }

	/// <summary>Sets the icon and the text: the text is the tooltip of a button with an icon.</summary>
	internal void Show(string? icon, string text)
	{
		if (icon == _icon && text == _text)
			return;
		(_icon, _text) = (icon, text);
		SemanticProperties.SetDescription(this, text);
		ToolTipProperties.SetText(this, HasIcon ? text : null);
		Refresh();
	}

	bool HasIcon => ModernIcon.Has(_icon, Refresh);

	internal void Click()
	{
		if (!IsEnabled)
			return;
		if (Kind == ChatBoxButtonKind.Toggle)
			IsChecked = !IsChecked;
		Clicked?.Invoke();
	}

	protected override void OnClicked(PointF point, string? part) => Click();

	MgDrawableView IMgDrawableViewSource.CreateDrawableView() => new ChatBoxButtonView(this);

	const double Side = 12;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		switch (Kind)
		{
			case ChatBoxButtonKind.Send:
				return new Size(38, 38);
			case ChatBoxButtonKind.Remove:
				return new Size(28, 28);
			case ChatBoxButtonKind.Suggestion:
				var text = ModernPaint.Measure(_text, _chat.FontFamily, _chat.TextSize, maxWidth: widthConstraint - (2 * Side) - 2);
				return new Size(text.Width + (2 * Side) + 2, text.Height + 14);
			default:
				return new Size(HasIcon ? 36 : Math.Max(36, ModernPaint.Measure(_text, _chat.FontFamily, _chat.TextSize).Width + 18), 36);
		}
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		Rect r = bounds;
		bool hover = PointerPosition is not null, focused = Handler?.PlatformView is MgView { IsFocused: true, Root.ShowFocusRings: true };
		var radius = _chat.ButtonRadius;
		var color = _chat.Color(ChatBoxColor.MutedText);
		var iconSize = 18.0;
		switch (Kind)
		{
			case ChatBoxButtonKind.Suggestion:
				radius = Math.Max(0, _chat.BubbleRadius);
				ModernPaint.Fill(canvas, _chat.Color(hover ? ChatBoxColor.Hover : ChatBoxColor.Background), r, radius);
				ModernPaint.Stroke(canvas, _chat.Color(focused ? ChatBoxColor.Accent : ChatBoxColor.Border), r, radius, focused ? 2 : 1);
				ModernPaint.Paragraph(canvas, _text, _chat.FontFamily, _chat.TextSize, new Rect(Side + 1, 0, r.Width - (2 * Side) - 2, r.Height), _chat.ActualTextColor, HorizontalAlignment.Center);
				return;
			case ChatBoxButtonKind.Send:
				var accent = _chat.Color(ChatBoxColor.Accent);
				ModernPaint.Fill(canvas, hover ? ModernTheme.WithOpacity(accent, 0.9) : accent, r.Inflate(-3, -3), radius);
				if (focused)
					ModernPaint.Stroke(canvas, accent, r, Math.Max(0, _chat.BubbleRadius), 2);
				color = _chat.Color(ChatBoxColor.AccentText);
				break;
			default:
				if (_isChecked)
					color = _chat.Color(ChatBoxColor.Accent);
				if (hover || _isChecked)
					ModernPaint.Fill(canvas, _chat.Color(ChatBoxColor.Hover), r, radius);
				if (focused)
					ModernPaint.Stroke(canvas, _chat.Color(ChatBoxColor.Accent), r, radius, 2);
				if (Kind == ChatBoxButtonKind.Remove)
					iconSize = 16;
				break;
		}
		if (!HasIcon || !ModernIcon.Draw(canvas, _icon, new Rect((r.Width - iconSize) / 2, (r.Height - iconSize) / 2, iconSize, iconSize), color))
			ModernPaint.Text(canvas, _text, _chat.FontFamily, _chat.TextSize, r.Inflate(-8, 0), color, align: HorizontalAlignment.Center);
	}
}

/// <summary>The node of a <see cref="ChatBoxButton"/>: it takes the keyboard.</summary>
internal sealed class ChatBoxButtonView : MgDrawableView
{
	readonly ChatBoxButton _button;

	internal ChatBoxButtonView(ChatBoxButton button)
	{
		_button = button;
		IsFocusable = true;
		Semantics.Role = MgSemanticRole.Button;
		FocusChanged += (_, _) => Invalidate();
		KeyDown += (_, e) =>
		{
			if (e.Key is not ("Enter" or " "))
				return;
			e.Handled = true;
			if (!e.IsRepeat)
				button.Click();
		};
	}

	protected internal override bool DrawsDefaultFocusRing => false;

	protected internal override bool? SemanticChecked => _button.Kind == ChatBoxButtonKind.Toggle ? _button.IsChecked : null;
}

/// <summary>A pending attachment: its picture or a document, its name, its size or error, its progress and a remove button.</summary>
internal sealed class ChatBoxAttachmentChip : Layout
{
	const string RemoveIcon = "<svg viewBox='0 0 16 16' fill='none' stroke='currentColor' stroke-width='1.4' stroke-linecap='round'><path d='M5 5l6 6M11 5l-6 6'/></svg>";

	readonly ChatBoxAttachmentPart _file;
	readonly Face _face;

	internal ChatBoxAttachmentChip(ChatBox chat, ChatBoxAttachmentPart file, Action remove)
	{
		_file = file;
		_face = new Face(chat, file);
		RemoveButton = new ChatBoxButton(chat, ChatBoxButtonKind.Remove);
		RemoveButton.Clicked += remove;
		Add(_face);
		Add(RemoveButton);
	}

	internal ChatBoxButton RemoveButton { get; }

	internal void Update()
	{
		RemoveButton.Show(RemoveIcon, string.Format(CultureInfo.CurrentCulture, ModernText.RemoveAttachment, _file.Name));
		var text = _file.Error is { } error ? _file.Name + "\n" + error : _file.Name;
		ToolTipProperties.SetText(_face, text);
		SemanticProperties.SetDescription(_face, _face.Detail is { Length: > 0 } detail ? _file.Name + ", " + detail : _file.Name);
		_face.Refresh();
		((IView)this).InvalidateMeasure();
	}

	protected override ILayoutManager CreateLayoutManager() => new Manager(this);

	sealed class Manager(ChatBoxAttachmentChip chip) : ILayoutManager
	{
		public Size Measure(double widthConstraint, double heightConstraint)
		{
			((IView)chip.RemoveButton).Measure(double.PositiveInfinity, double.PositiveInfinity);
			return ((IView)chip._face).Measure(Math.Min(260, widthConstraint), Face.FaceHeight);
		}

		public Size ArrangeChildren(Rect bounds)
		{
			((IView)chip._face).Arrange(bounds);
			var x = ChatBoxPanel.IsRightToLeft(chip) ? bounds.X + 5 : bounds.Right - 33;
			((IView)chip.RemoveButton).Arrange(new Rect(x, bounds.Y + ((bounds.Height - 28) / 2), 28, 28));
			return bounds.Size;
		}
	}

	sealed class Face : ModernView
	{
		internal const double FaceHeight = 46;
		const double PictureSize = 34;
		const double Before = 48;
		const double After = 36;

		readonly ChatBox _chat;
		readonly ChatBoxAttachmentPart _file;

		internal Face(ChatBox chat, ChatBoxAttachmentPart file)
		{
			_chat = chat;
			_file = file;
			HorizontalOptions = LayoutOptions.Start;
		}

		bool IsLoading => _file.Error is null && _file.Progress is < 1;

		internal string? Detail => _file.Error ?? (!IsLoading && _file.Length is long length ? ChatBoxMessageList.SizeText(length) : null);

		protected override Size MeasureContent(double widthConstraint, double heightConstraint)
		{
			var width = Math.Max(ModernPaint.Measure(_file.Name, _chat.FontFamily, _chat.TextSize).Width, ModernPaint.Measure(Detail, _chat.FontFamily, 12).Width);
			return new Size(Math.Min(widthConstraint, Before + Math.Max(width, 40) + After), FaceHeight);
		}

		protected override void Draw(ICanvas canvas, RectF bounds)
		{
			Rect r = bounds;
			var failed = _file.Error is not null;
			var rtl = ChatBoxPanel.IsRightToLeft(this);
			var align = rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
			ModernPaint.Stroke(canvas, _chat.Color(failed ? ChatBoxColor.Danger : ChatBoxColor.Border), r, _chat.ButtonRadius);
			var picture = new Rect(rtl ? r.Right - 6 - PictureSize : 6, (r.Height - PictureSize) / 2, PictureSize, PictureSize);
			ModernPaint.Fill(canvas, _chat.Color(ChatBoxColor.Hover), picture, 4);
			if (_file.Image is { } source && MarkupImages.Get(source, Refresh).Image is { } image)
				ModernPaint.ImageCover(canvas, image, picture, 4);
			else
				ModernPaint.Document(canvas, _chat.Color(ChatBoxColor.MutedText), new Rect(picture.X + 10, picture.Y + 8.5, 14, 17), 1.2);
			double x = rtl ? After : Before, width = r.Width - Before - After;
			var name = ModernPaint.Measure(_file.Name, _chat.FontFamily, _chat.TextSize).Height;
			var second = IsLoading ? 6 : Detail is null ? 0 : ModernPaint.Measure(Detail, _chat.FontFamily, 12).Height;
			var y = (r.Height - name - second) / 2;
			ModernPaint.Text(canvas, _file.Name, _chat.FontFamily, _chat.TextSize, new Rect(x, y, width, name), _chat.ActualTextColor, align: align);
			y += name;
			if (IsLoading)
				ModernPaint.Progress(canvas, new Rect(x, y + 3, width, 3), _file.Progress ?? 0, _chat.Color(ChatBoxColor.Line), _chat.Color(ChatBoxColor.Accent), rtl);
			else
				ModernPaint.Text(canvas, Detail, _chat.FontFamily, 12, new Rect(x, y, width, second), _chat.Color(failed ? ChatBoxColor.Danger : ChatBoxColor.MutedText), align: align);
		}
	}
}

/// <summary>
/// The panels around the messages. <see cref="Wraps"/>: children one after another, on as many lines as they need.
/// Otherwise one line, where the child <see cref="Fill"/> takes the room between those before and after it. Both begin
/// on the right where text does.
/// </summary>
internal sealed class ChatBoxPanel : Layout
{
	internal bool Wraps { get; init; }

	internal View? Fill { get; init; }

	/// <summary>The room between the children, and between the lines.</summary>
	internal double Gap { get; init; }

	internal static bool IsRightToLeft(VisualElement view) => ((IVisualElementController)view).EffectiveFlowDirection.HasFlag(EffectiveFlowDirection.RightToLeft);

	protected override ILayoutManager CreateLayoutManager() => new Manager(this);

	sealed class Manager(ChatBoxPanel panel) : ILayoutManager
	{
		IEnumerable<IView> Shown => panel.Children.Where(c => c.Visibility != Microsoft.Maui.Visibility.Collapsed);

		public Size Measure(double widthConstraint, double heightConstraint)
		{
			var width = widthConstraint - panel.Padding.HorizontalThickness;
			Size size;
			if (panel.Wraps)
			{
				foreach (var child in Shown)
					child.Measure(width, double.PositiveInfinity);
				var lines = Lines(width);
				size = new Size(lines.Count == 0 ? 0 : lines.Max(l => l.Sum(c => c.DesiredSize.Width) + (panel.Gap * (l.Count - 1))), lines.Sum(l => l.Max(c => c.DesiredSize.Height)) + (panel.Gap * Math.Max(0, lines.Count - 1)));
			}
			else
			{
				double used = 0, height = 0;
				foreach (var child in Shown.OrderBy(c => ReferenceEquals(c, panel.Fill)))
				{
					var desired = child.Measure(Math.Max(0, width - used), double.PositiveInfinity);
					used += desired.Width;
					height = Math.Max(height, desired.Height);
				}
				size = new Size(panel.Fill is null || double.IsInfinity(width) ? used : width, height);
			}
			return new Size(size.Width + panel.Padding.HorizontalThickness, Math.Max(panel.MinimumHeightRequest, size.Height + panel.Padding.VerticalThickness));
		}

		List<List<IView>> Lines(double width)
		{
			var lines = new List<List<IView>>();
			double used = 0;
			foreach (var child in Shown)
			{
				var wide = child.DesiredSize.Width;
				if (lines.Count == 0 || used + wide > width + 0.5)
				{
					lines.Add([]);
					used = 0;
				}
				lines[^1].Add(child);
				used += wide + panel.Gap;
			}
			return lines;
		}

		public Size ArrangeChildren(Rect bounds)
		{
			var rtl = IsRightToLeft(panel);
			var area = new Rect(bounds.X + panel.Padding.Left, bounds.Y + panel.Padding.Top, bounds.Width - panel.Padding.HorizontalThickness, bounds.Height - panel.Padding.VerticalThickness);
			if (rtl)
				area.X = bounds.X + panel.Padding.Right;
			void Place(IView child, double x, double y, double width, double height) =>
				child.Arrange(new Rect(area.X + (rtl ? area.Width - x - width : x), area.Y + y, width, height));

			if (panel.Wraps)
			{
				double y = 0;
				foreach (var line in Lines(area.Width))
				{
					var height = line.Max(c => c.DesiredSize.Height);
					double x = 0;
					foreach (var child in line)
					{
						Place(child, x, y, child.DesiredSize.Width, height);
						x += child.DesiredSize.Width + panel.Gap;
					}
					y += height + panel.Gap;
				}
				return bounds.Size;
			}
			var room = Math.Max(0, area.Width - Shown.Where(c => !ReferenceEquals(c, panel.Fill)).Sum(c => c.DesiredSize.Width));
			double at = 0;
			foreach (var child in Shown)
			{
				var width = ReferenceEquals(child, panel.Fill) ? room : child.DesiredSize.Width;
				Place(child, at, 0, width, area.Height);
				at += width;
			}
			return bounds.Size;
		}
	}
}
