// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Modern;

/// <summary>
/// The messages of a <see cref="ChatBox"/>: a list of rows of different heights that draws itself, follows new text
/// at its end, and keeps its place when messages are added above.
/// </summary>
internal sealed partial class ChatBoxMessageList : MarkupControl
{
	const double Margin16 = 16;
	const double MaxColumn = 760;
	const double AvatarSize = 32;
	const double AvatarGap = 10;
	const double MessageGap = 22;
	const double PartGap = 8;
	const double ToolSize = 28;

	readonly ChatBox _chat;
	readonly List<Row> _rows = new();
	readonly Dictionary<ChatBoxMessage, Row> _rowOf = new(ReferenceEqualityComparer.Instance);
	MarkupLook? _look;
	MarkupLook? _ownLook;
	int _updateQueued;
	bool _follow = true;
	bool _atTop = true;
	bool _positioned;
	(Row? Row, double Offset) _place;
	double _column;
	double _left;
	double _width;
	bool _rightToLeft;
	int _toolsVersion;
	double _typingTop;
	string? _typingText;

	// One delegate: an icon that loads keeps it once.
	readonly Action _loaded;

	internal ChatBoxMessageList(ChatBox chat)
	{
		_chat = chat;
		_loaded = QueueUpdate;
	}

	// A message with what is drawn for it. The coordinates are relative to its top.
	sealed class Row
	{
		internal required ChatBoxMessage Message { get; init; }

		internal List<PartRow> Parts { get; } = new();

		internal int Index { get; set; }

		internal double Top { get; set; }

		internal double Height { get; set; }

		internal bool IsOwn { get; set; }

		internal object? LayoutKey { get; set; }

		internal string? Day { get; set; }

		internal double DayTop { get; set; }

		internal Rect Avatar { get; set; }

		internal Rect Name { get; set; }

		internal Rect Time { get; set; }

		internal string? TimeText { get; set; }

		internal double ToolsTop { get; set; }

		internal List<(ChatBoxTool Tool, Rect Bounds)> Tools { get; } = new();
	}

	sealed class PartRow
	{
		internal required ChatBoxPart Part { get; init; }

		internal MarkupText? Text { get; set; }

		internal View? Element { get; set; }

		internal ChatBoxPartTemplate? Template { get; set; }

		internal Rect Bounds { get; set; }

		internal Rect Bubble { get; set; }

		internal string? Label { get; set; }
	}

	internal readonly record struct RowPart(ChatBoxMessage Message, string Kind, object Item);

	// Messages

	internal void Attach(ChatBoxMessageCollection? old, ChatBoxMessageCollection messages)
	{
		if (old is not null)
			old.CollectionChanged -= MessagesChanged;
		messages.CollectionChanged += MessagesChanged;
		_follow = true;
		_positioned = false;
		Sync();
	}

	void MessagesChanged(object? sender, NotifyCollectionChangedEventArgs e)
	{
		Sync();
		if (e.Action == NotifyCollectionChangedAction.Add && e.NewStartingIndex + e.NewItems!.Count == _chat.Messages.Count)
		{
			var message = (ChatBoxMessage)e.NewItems[^1]!;
			if (IsOwn(message))
			{
				// What the user sends is always shown.
				_follow = true;
			}

			Announce(message);
		}
	}

	void Sync()
	{
		var kept = new HashSet<ChatBoxMessage>(ReferenceEqualityComparer.Instance);
		var previous = new Dictionary<ChatBoxMessage, Row>(_rowOf, ReferenceEqualityComparer.Instance);
		_rows.Clear();
		_rowOf.Clear();
		foreach (ChatBoxMessage message in _chat.Messages)
		{
			if (!kept.Add(message))
			{
				// The same message twice is shown once.
				continue;
			}

			if (!previous.Remove(message, out Row? row))
			{
				row = new Row { Message = message };
				message.PropertyChanged += MessageChanged;
			}

			row.Index = _rows.Count;
			_rows.Add(row);
			_rowOf[message] = row;
		}

		foreach (Row row in previous.Values)
		{
			row.Message.PropertyChanged -= MessageChanged;
			foreach (PartRow part in row.Parts)
				Release(part);
		}

		_atTop = false;
		UpdateView();
	}

	// On any thread: the changes of a burst are shown together.
	void MessageChanged(object? sender, PropertyChangedEventArgs e) => QueueUpdate();

	internal void QueueUpdate()
	{
		if (!Dispatcher.IsDispatchRequired)
			UpdateView();
		else if (Interlocked.Exchange(ref _updateQueued, 1) == 0)
		{
			Dispatcher.Dispatch(() =>
			{
				Volatile.Write(ref _updateQueued, 0);
				UpdateView();
			});
		}
	}

	internal void ToolsChanged()
	{
		_toolsVersion++;
		UpdateView();
	}

	/// <summary>The templates of parts changed: their elements are made again.</summary>
	internal void TemplatesChanged()
	{
		foreach (Row row in _rows)
		{
			foreach (PartRow part in row.Parts)
				Release(part);
			row.Parts.Clear();
			row.LayoutKey = null;
		}

		UpdateView();
	}

	void Release(PartRow part)
	{
		part.Text?.Release();
		if (part.Element is not null)
		{
			Unhost(part.Element);
			part.Element = null;
		}
	}

	bool IsOwn(ChatBoxMessage message) => ChatBoxUser.Same(message.Sender, _chat.User);

	// Layout

	internal override double DefaultWidth => 480;

	internal override bool SelectsNearestText => false;

	private protected override Color ActualTextColor => _chat.ActualTextColor;

	Color MutedColor => Fade(ThemeColor("ChatBox.MutedText", "#5D6A85", "#A3AEC6", "MutedForeground"));

	Color HoverColor => ThemeColor("ChatBox.Hover", "#F0F1FC", "#33363F", "HoverBackground");

	Color LineColor => ThemeColor("ChatBox.Line", "#E1E5EF", "#3B4256", "Border");

	Color DangerColor => ThemeColor("ChatBox.Danger", "#C4162C", "#FB7185", "Danger");

	Color BubbleColor => ThemeColor("ChatBox.OwnBubble", "#E9EAFF", "#3A3D73", "AccentSoft");

	MarkupLook OwnLook(MarkupLook look)
	{
		Color text = Fade(ThemeColor("ChatBox.OwnBubble.Text", "#1D1B5E", "#EDEEFF", "OnAccentSoft"));
		Color bubble = BubbleColor;
		return look with
		{
			ForeColor = text,
			LinkColor = text,
			MutedColor = text,
			CodeBackColor = ModernTheme.Mix(bubble, text, 0.08),
			TableHeaderColor = ModernTheme.Mix(bubble, text, 0.08),
			BorderColor = ModernTheme.Mix(bubble, text, 0.25),
			SelectionColor = ModernTheme.Mix(bubble, text, 0.25),
		};
	}

	// The constructor of the base class asks before there are rows.
	internal override IEnumerable<(MarkupText Text, Point Origin)> Texts
	{
		get
		{
			foreach (Row row in _rows ?? [])
			{
				foreach (PartRow part in row.Parts)
				{
					if (part.Text is not null)
						yield return (part.Text, new Point(part.Bounds.X, part.Bounds.Y + row.Top));
				}
			}
		}
	}

	internal override double LayoutContent(double width)
	{
		_width = width;
		_rightToLeft = IsRightToLeft;
		_look = CreateLook();
		_ownLook = OwnLook(_look);
		_column = Math.Max(1, Math.Min(MaxColumn, width - (2 * Margin16)));
		_left = Math.Max(Margin16, Math.Floor((width - _column) / 2));
		ChatBoxTool[] tools = _chat.Tools.Where(t => t.Placement == ChatBoxToolPlacement.Message && t.IsVisible).ToArray();
		DateTime day = default;
		double y = 20;
		foreach (Row row in _rows)
		{
			DateTime own = row.Message.Time.Date;
			string? heading = own != day && _chat.ShowDays ? DayText(own) : null;
			day = own;
			LayoutRow(row, heading, tools);
			row.Top = y;
			y += row.Height + (row.Tools.Count > 0 ? 6 : MessageGap);
			AddRowParts(row);
		}

		_typingText = TypingText();
		if (_typingText is not null)
		{
			_typingTop = y;
			y += 20 + MessageGap;
		}

		return _rows.Count == 0 && _typingText is null ? 0 : y - MessageGap + 20;
	}

	void LayoutRow(Row row, string? heading, ChatBoxTool[] tools)
	{
		ChatBoxMessage message = row.Message;
		int version = message.Version;
		bool isOwn = IsOwn(message);
		var key = (version, isOwn, heading, _column, _left, _width, (_look, _ownLook), _toolsVersion, (message.Sender?.Name, _chat.TimeFormat, _chat.ShowAvatars, _chat.BubbleRadius, MgFonts.Generation));
		bool hosted = row.Parts.Exists(p => p.Element is not null || p.Text is { HasHosted: true });
		if (!hosted && key.Equals(row.LayoutKey))
			return;
		row.LayoutKey = key;
		LayoutRow(row, message, isOwn, heading, tools);
		if (_rightToLeft)
			Mirror(row);
	}

	Rect Mirror(Rect r) => new(_width - r.Right, r.Y, r.Width, r.Height);

	// Everything is laid out from the left, then moved to the other side.
	void Mirror(Row row)
	{
		(row.Avatar, row.Name, row.Time) = (Mirror(row.Avatar), Mirror(row.Name), Mirror(row.Time));
		foreach (PartRow part in row.Parts)
			(part.Bounds, part.Bubble) = (Mirror(part.Bounds), Mirror(part.Bubble));
		for (int i = 0; i < row.Tools.Count; i++)
		{
			row.Tools[i] = (row.Tools[i].Tool, Mirror(row.Tools[i].Bounds));
		}
	}

	void LayoutRow(Row row, ChatBoxMessage message, bool isOwn, string? heading, ChatBoxTool[] tools)
	{
		row.IsOwn = isOwn;
		row.Day = heading;
		row.Tools.Clear();
		SyncParts(row, message.Snapshot());
		double y = 0;
		if (heading is not null)
		{
			row.DayTop = 0;
			y = 18 + MessageGap;
		}

		double small = SmallSize;
		string time = message.Time.ToString(_chat.TimeFormat ?? "t", CultureInfo.CurrentCulture);
		row.TimeText = ModernText.Status(message.Status) is { } status ? time + ", " + status : time;
		Size timeSize = ModernPaint.Measure(row.TimeText, FontFamily, small);
		if (isOwn)
		{
			double right = _left + _column;
			double widest = Math.Floor(_column * 0.84);
			foreach (PartRow part in row.Parts)
			{
				if (part.Text is not null)
				{
					if (part.Text.Source.Length == 0)
					{
						part.Bubble = default;
						part.Bounds = new Rect(right, y, 0, 0);
						continue;
					}

					Size size = part.Text.Layout(widest - 28, _ownLook!, shrink: true);
					part.Bubble = new Rect(right - size.Width - 28, y, size.Width + 28, size.Height + 18);
					part.Bounds = new Rect(part.Bubble.X + 14, y + 9, size.Width, size.Height);
					y = part.Bubble.Bottom + 6;
				}
				else
				{
					Size size = MeasurePart(part, widest);
					part.Bounds = new Rect(right - size.Width, y, size.Width, size.Height);
					y = part.Bounds.Bottom + 6;
				}
			}

			row.Avatar = default;
			row.Name = default;
			row.Time = new Rect(right - timeSize.Width, y, timeSize.Width, timeSize.Height);
			row.Height = row.Time.Bottom;
			return;
		}

		double x = _left;
		if (_chat.ShowAvatars)
		{
			row.Avatar = new Rect(x, y, AvatarSize, AvatarSize);
			x += AvatarSize + AvatarGap;
		}
		else
			row.Avatar = default;
		double width = Math.Max(1, _left + _column - x);
		Size name = ModernPaint.Measure(message.Sender?.Name, FontFamily, TextSize, FontWeights.SemiBold);
		double nameWidth = Math.Min(name.Width, Math.Max(0, width - timeSize.Width - 8));
		row.Name = new Rect(x, y, nameWidth, name.Height);
		row.Time = new Rect(x + nameWidth + (nameWidth > 0 ? 8 : 0), y + name.Height - timeSize.Height - 1, timeSize.Width, timeSize.Height);
		y += name.Height + 5;
		foreach (PartRow part in row.Parts)
		{
			Size size;
			if (part.Text is not null)
			{
				if (part.Text.Source.Length == 0)
				{
					part.Bounds = new Rect(x, y, 0, 0);
					continue;
				}

				size = part.Text.Layout(width, _look!);
			}
			else
				size = MeasurePart(part, width);
			part.Bubble = default;
			part.Bounds = new Rect(x, y, size.Width, size.Height);
			y += size.Height + PartGap;
		}

		y = Math.Max(y - PartGap, row.Avatar.IsEmpty ? 0 : row.Avatar.Bottom);
		if (tools.Length > 0)
		{
			y += 4;
			row.ToolsTop = y;
			double at = x - 6;
			foreach (ChatBoxTool tool in tools)
			{
				double w = ModernIcon.Has(tool.Icon, _loaded) ? ToolSize : ModernPaint.Measure(tool.Text, FontFamily, small).Width + 16;
				row.Tools.Add((tool, new Rect(at, y, w, ToolSize)));
				at += w + 2;
			}

			y += ToolSize;
		}

		row.Height = y;
	}

	double SmallSize => Math.Max(9, TextSize - 2);

	void SyncParts(Row row, ChatBoxPart[] parts)
	{
		var previous = new List<PartRow>(row.Parts);
		row.Parts.Clear();
		foreach (ChatBoxPart part in parts)
		{
			ChatBoxPartTemplate? template = _chat.PartTemplates.Find(part.Type);
			MarkupTextFormat? format = template is null && part is ChatBoxTextPart text ? text.Format switch
			{
				ChatBoxTextFormat.PlainText => MarkupTextFormat.PlainText,
				ChatBoxTextFormat.Html => MarkupTextFormat.Html,
				_ => MarkupTextFormat.Markdown,
			} : null;
			PartRow? same = previous.Find(p => ReferenceEquals(p.Part, part) && ReferenceEquals(p.Template, template) && p.Text?.Format == format);
			if (same is not null)
				previous.Remove(same);
			else
			{
				same = new PartRow { Part = part, Template = template };
				if (format is { } f)
					same.Text = new MarkupText(this, f) { Tag = row.Message };
				else if (template is not null)
				{
					same.Element = ChatBoxPartTemplateCollection.Create(template, part);
					if (same.Element is not null)
						Host(same.Element);
				}
			}

			same.Text?.SetSource(((ChatBoxTextPart)part).Text);
			row.Parts.Add(same);
		}

		foreach (PartRow part in previous)
			Release(part);
	}

	// The picture of an attachment. While it loads, and when it cannot be loaded, the file is shown.
	MarkupImages.Loaded? Picture(ChatBoxPart part) =>
		part is ChatBoxAttachmentPart { Image: { } image } file && MarkupImages.Get(image, file.Touch) is { Image: not null } loaded ? loaded : null;

	Size MeasurePart(PartRow part, double width)
	{
		if (part.Element is not null)
		{
			Size desired = ((IView)part.Element).Measure(width, double.PositiveInfinity);
			bool fills = part.Element.HorizontalOptions.Alignment == LayoutAlignment.Fill && part.Element.WidthRequest < 0;
			return new Size(fills ? width : Math.Min(width, desired.Width), desired.Height);
		}

		if (part.Template is not null)
		{
			// The template shows nothing for this part.
			return default;
		}

		if (Picture(part.Part) is { } picture)
		{
			double scale = Math.Min(1, Math.Min(Math.Min(width, 320) / Math.Max(1, picture.Size.Width), 240 / Math.Max(1, picture.Size.Height)));
			return new Size(Math.Max(16, picture.Size.Width * scale), Math.Max(16, picture.Size.Height * scale));
		}

		part.Label = part.Part is ChatBoxAttachmentPart file
			? file.Error is { } error ? file.Name + "  " + error
				: file.Length is long length ? file.Name + "  " + SizeText(length) : file.Name
			: part.Part.Type;
		Size text = ModernPaint.Measure(part.Label, FontFamily, TextSize - 1);
		return new Size(Math.Min(width, text.Width + 42), text.Height + 14);
	}

	internal static string SizeText(long bytes) => bytes switch
	{
		< 1024 => string.Format(CultureInfo.CurrentCulture, "{0:0} B", bytes),
		< 1024 * 1024 => string.Format(CultureInfo.CurrentCulture, "{0:0} KB", bytes / 1024.0),
		< 1024L * 1024 * 1024 => string.Format(CultureInfo.CurrentCulture, "{0:0.#} MB", bytes / (1024.0 * 1024)),
		_ => string.Format(CultureInfo.CurrentCulture, "{0:0.#} GB", bytes / (1024.0 * 1024 * 1024)),
	};

	static string DayText(DateTime day)
	{
		int ago = (DateTime.Today - day).Days;
		return ago == 0 ? ModernText.Today
			: ago == 1 ? ModernText.Yesterday
			: day.ToString("D", CultureInfo.CurrentCulture);
	}

	string? TypingText()
	{
		string[] names = _chat.TypingUsers.Where(u => u is not null && !ChatBoxUser.Same(u, _chat.User)).Select(u => u.Name).Distinct().ToArray();
		return names.Length switch
		{
			0 => null,
			1 => string.Format(CultureInfo.CurrentCulture, ModernText.TypingOne, names[0]),
			2 => string.Format(CultureInfo.CurrentCulture, ModernText.TypingTwo, names[0], names[1]),
			_ => ModernText.TypingMany,
		};
	}

	void AddRowParts(Row row)
	{
		// Tab goes through the parts of a message from top to bottom.
		foreach (PartRow part in row.Parts)
		{
			var origin = new Point(part.Bounds.X, part.Bounds.Y + row.Top);
			if (part.Text is not null)
			{
				if (part.Bounds.Height > 0)
					AddTextParts(part.Text, origin);
			}
			else if (part.Element is null && part.Part is ChatBoxAttachmentPart attachment && part.Bounds.Height > 0)
				AddPart(new RowPart(row.Message, "attachment", attachment), new Rect(origin, part.Bounds.Size), () => _chat.ClickAttachment(attachment, row.Message));
		}

		foreach ((ChatBoxTool tool, Rect bounds) in row.Tools)
		{
			Rect at = bounds.Offset(0, row.Top);
			AddPart(new RowPart(row.Message, "tool", tool), at, () => ClickTool(tool, row.Message, at), tool.IsEnabled, toolTip: ModernIcon.Has(tool.Icon, _loaded) ? tool.Text : null);
		}
	}

	void ClickTool(ChatBoxTool tool, ChatBoxMessage message, Rect bounds)
	{
		if (tool.Kind == ChatBoxToolKind.Menu)
		{
			if (Node is { Root: { } root } node)
			{
				Point corner = node.ToRoot(bounds.Location);
				MgMenu.ShowBelow(root, _chat.CreateMenu(tool, message), new Rect(corner, bounds.Size), _rightToLeft);
			}

			return;
		}

		if (tool.Kind == ChatBoxToolKind.Toggle && !message.CheckedTools.Remove(tool.Name))
			message.CheckedTools.Add(tool.Name);
		_chat.ClickTool(tool, message);
	}

	// Scrolling

	/// <summary>Whether the list follows new text at its end.</summary>
	internal bool Follows => _follow;

	internal void ScrollToEnd()
	{
		_follow = true;
		SetScroll(MaxScroll);
	}

	internal void ScrollTo(ChatBoxMessage message)
	{
		EnsureLayout();
		if (_rowOf.TryGetValue(message, out Row? row))
			SetScroll(row.Top - 12);
	}

	internal override double ScrollAfterLayout(double offset, double maximum)
	{
		// Without a viewport yet there is nothing to follow.
		if (_follow)
			offset = maximum;
		else if (_place.Row is { } row && _rowOf.TryGetValue(row.Message, out Row? now) && ReferenceEquals(row, now))
			offset = row.Top + _place.Offset;
		_positioned = true;
		offset = Math.Clamp(offset, 0, maximum);
		KeepAnchor(offset);
		return offset;
	}

	internal override void OnScrollChanged()
	{
		_follow = ScrollValue >= MaxScroll - 2;
		KeepAnchor(ScrollValue);
		bool top = ScrollValue <= 2 && MaxScroll > 0;
		if (top && !_atTop && _positioned)
			Dispatcher.Dispatch(_chat.RaiseLoadOlder);
		_atTop = top;
	}

	// The first message in view, and how far into it the view begins.
	void KeepAnchor(double offset)
	{
		foreach (Row row in _rows)
		{
			if (row.Top + row.Height > offset)
			{
				_place = (row, offset - row.Top);
				return;
			}
		}

		_place = default;
	}

	// Drawing

	internal override void ArrangeHosted()
	{
		base.ArrangeHosted();
		foreach (Row row in _rows)
		{
			foreach (PartRow part in row.Parts)
			{
				if (part.Element is not null)
					((IView)part.Element).Arrange(part.Bounds.Offset(0, row.Top));
			}
		}
	}

	internal override void RenderContent(ICanvas canvas, Rect visible)
	{
		MarkupLook look = LookForDrawing();
		MarkupLook own = OwnLook(look);
		Row? last = _rows.FindLast(r => !r.IsOwn);
		Color muted = MutedColor;
		foreach (Row row in _rows)
		{
			if (row.Top + row.Height < visible.Top)
				continue;
			if (row.Top > visible.Bottom)
				break;
			RenderRow(canvas, row, row.IsOwn ? own : look, visible, muted, row == last || row == _hoverRow);
		}

		if (_typingText is not null)
		{
			var bounds = new Rect(_left + (_chat.ShowAvatars ? AvatarSize + AvatarGap : 0), _typingTop, _column, 20);
			ModernPaint.Text(canvas, _typingText, FontFamily, TextSize - 1, _rightToLeft ? Mirror(bounds) : bounds, muted, align: _rightToLeft ? HorizontalAlignment.Right : HorizontalAlignment.Left);
		}
	}

	void RenderRow(ICanvas canvas, Row row, MarkupLook look, Rect visible, Color muted, bool showTools)
	{
		Rect At(Rect r) => new(r.X, r.Y + row.Top, r.Width, r.Height);
		double small = SmallSize;
		if (row.Day is not null)
		{
			Color line = LineColor;
			double w = Math.Min(ModernPaint.Measure(row.Day, FontFamily, small).Width, _column);
			double x = _left + ((_column - w) / 2), y = row.Top + row.DayTop;
			ModernPaint.Text(canvas, row.Day, FontFamily, small, new Rect(x, y, w + 1, 18), muted);
			ModernPaint.Line(canvas, line, new Point(_left, y + 9.5), new Point(Math.Max(_left, x - 12), y + 9.5));
			ModernPaint.Line(canvas, line, new Point(Math.Min(_left + _column, x + w + 12), y + 9.5), new Point(_left + _column, y + 9.5));
		}

		if (!row.Avatar.IsEmpty)
			RenderAvatar(canvas, row.Message.Sender, At(row.Avatar));
		if (!row.IsOwn)
			ModernPaint.Text(canvas, row.Message.Sender?.Name, FontFamily, TextSize, At(row.Name), look.ForeColor, FontWeights.SemiBold);
		bool failed = row.Message.Status == ChatBoxMessageStatus.Failed;
		ModernPaint.Text(canvas, row.TimeText, FontFamily, small, At(row.Time), failed ? Fade(DangerColor) : muted);
		foreach (PartRow part in row.Parts)
		{
			if (part.Bounds.Height <= 0 || part.Element is not null)
				continue;
			Rect bounds = At(part.Bounds);
			if (part.Text is not null)
			{
				if (!part.Bubble.IsEmpty)
					ModernPaint.Fill(canvas, BubbleColor, At(part.Bubble), _chat.BubbleRadius);
				if (bounds.IntersectsWith(visible))
					RenderText(canvas, part.Text, bounds.Location, visible, look);
			}
			else
				RenderAttachment(canvas, row, part, bounds, muted);
		}

		foreach ((ChatBoxTool tool, Rect at) in row.Tools)
		{
			var key = new RowPart(row.Message, "tool", tool);
			bool isChecked = tool.Kind == ChatBoxToolKind.Toggle && row.Message.CheckedTools.Contains(tool.Name);
			if (!showTools && !isChecked && !(FocusKey is RowPart focus && ReferenceEquals(focus.Message, row.Message) && HasKeyboard))
				continue;
			Rect bounds = At(at);
			Color color = isChecked ? Fade(_chat.AccentColor) : muted;
			if (!tool.IsEnabled)
				color = ModernTheme.WithOpacity(color, 0.5);
			if (IsHot(key))
				ModernPaint.Fill(canvas, HoverColor, bounds, 5);
			if (IsFocusedPart(key))
				ModernPaint.Stroke(canvas, _chat.AccentColor, bounds, 5, 1);
			if (!ModernIcon.Draw(canvas, tool.Icon, new Rect(bounds.X + ((bounds.Width - 16) / 2), bounds.Y + ((bounds.Height - 16) / 2), 16, 16), color, _loaded))
				ModernPaint.Text(canvas, tool.Text, FontFamily, small, bounds, color, align: HorizontalAlignment.Center);
		}
	}

	void RenderAvatar(ICanvas canvas, ChatBoxUser? user, Rect bounds)
	{
		if (ModernIcon.Has(user?.ImageSource, _loaded))
		{
			canvas.SaveState();
			var clip = new PathF();
			clip.AppendEllipse(ModernPaint.F(bounds));
			canvas.ClipPath(clip);
			ModernIcon.Draw(canvas, user!.ImageSource, bounds, ActualTextColor, _loaded, cover: true);
			canvas.RestoreState();
			return;
		}

		ModernPaint.Fill(canvas, ThemeColor("ChatBox.Avatar", "#E3E7F1", "#434858", "AccentSoft"), bounds, bounds.Width / 2);
		ModernPaint.Text(canvas, Initials(user?.Name), FontFamily, 12, bounds, Fade(ActualTextColor), FontWeights.SemiBold, HorizontalAlignment.Center);
	}

	static string Initials(string? name)
	{
		string[] words = (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
		return words.Length == 0 ? "?" : (StringInfo.GetNextTextElement(words[0]) + (words.Length > 1 ? StringInfo.GetNextTextElement(words[^1]) : string.Empty)).ToUpperInvariant();
	}

	void RenderAttachment(ICanvas canvas, Row row, PartRow part, Rect bounds, Color muted)
	{
		var key = new RowPart(row.Message, "attachment", part.Part);
		if (Picture(part.Part) is { } picture)
			ModernPaint.ImageCover(canvas, picture.Image!, bounds, 6);
		else
		{
			if (IsHot(key))
				ModernPaint.Fill(canvas, HoverColor, bounds, 6);
			ModernPaint.Stroke(canvas, ThemeColor("ChatBox.Border", "#D7DCE8", "#4A5164", "Border"), bounds, 6);
			var icon = new Rect(bounds.X + 10, bounds.Y + ((bounds.Height - 14) / 2), 12, 14);
			var label = new Rect(bounds.X + 30, bounds.Y, Math.Max(0, bounds.Width - 40), bounds.Height);
			if (_rightToLeft)
			{
				icon.X = bounds.Right - 22;
				label.X = bounds.X + 10;
			}

			ModernPaint.Document(canvas, muted, icon, 1.2);
			ModernPaint.Text(canvas, part.Label, FontFamily, TextSize - 1, label, Fade(part.Part is ChatBoxAttachmentPart { Error: not null } ? DangerColor : ActualTextColor),
				align: _rightToLeft ? HorizontalAlignment.Right : HorizontalAlignment.Left);
		}

		if (part.Part is ChatBoxAttachmentPart { Progress: < 1 and double done, Error: null })
			ModernPaint.Progress(canvas, new Rect(bounds.X + 8, bounds.Bottom - 5, Math.Max(0, bounds.Width - 16), 3), done, LineColor, _chat.AccentColor, _rightToLeft);
		if (IsFocusedPart(key))
			ModernPaint.Stroke(canvas, _chat.AccentColor, bounds, 6, 2);
	}

	Row? _hoverRow;

	private protected override void OnPointerOver(Point? point)
	{
		Row? row = point is { } at ? _rows.Find(r => at.Y >= r.Top && at.Y < r.Top + r.Height) : null;
		if (row != _hoverRow)
		{
			_hoverRow = row;
			Repaint();
		}
	}

	// The text of a message

	/// <summary>The text a message shows, without the markup.</summary>
	internal string PlainText(ChatBoxMessage message)
	{
		EnsureLayout();
		return _rowOf.TryGetValue(message, out Row? row) ? PlainText(row) : string.Empty;
	}

	static string PlainText(Row row) =>
		string.Join("\n", row.Parts.Select(p => p.Text is not null ? p.Text.Text : p.Part is ChatBoxAttachmentPart a ? a.Name : null).Where(t => !string.IsNullOrEmpty(t)));
}
