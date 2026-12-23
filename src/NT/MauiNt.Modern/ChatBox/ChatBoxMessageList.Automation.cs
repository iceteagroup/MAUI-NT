// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

// The messages as a list for a screen reader: each message is an item named by its sender, time and text, followed by its
// links, attachments and tools. The controls of the application are read as themselves.
internal sealed partial class ChatBoxMessageList
{
	internal override MgSemanticRole CanvasRole => MgSemanticRole.List;

	internal override string? CanvasLabel => ModernText.Messages;

	internal override void AddSemantics(List<MgVirtualSemantic> items)
	{
		EnsureLayout();
		var parts = Parts.ToLookup(p => p.Key switch
		{
			TextPart text => text.Text.Tag,
			RowPart row => row.Message,
			_ => null,
		});
		foreach (var row in _rows)
		{
			items.Add(new MgVirtualSemantic(MgSemanticRole.ListItem, Describe(row), new Rect(_left, row.Top, _column, row.Height), null));
			items.AddRange(parts[row.Message].Select(Describe).OfType<MgVirtualSemantic>());
		}
		if (_typingText is not null)
			items.Add(new MgVirtualSemantic(MgSemanticRole.Text, _typingText, new Rect(_left, _typingTop, _column, 20), null));
	}

	private protected override MgVirtualSemantic? Describe(Part part) => part.Key switch
	{
		RowPart { Item: ChatBoxTool tool } row => new MgVirtualSemantic(MgSemanticRole.Button, tool.Text, part.Bounds, null)
		{
			Enabled = part.Enabled,
			Checked = tool.Kind == ChatBoxToolKind.Toggle ? row.Message.CheckedTools.Contains(tool.Name) : null,
		},
		RowPart { Item: ChatBoxAttachmentPart file } => new MgVirtualSemantic(MgSemanticRole.Link, file.Name, part.Bounds, null),
		_ => base.Describe(part),
	};

	static string Describe(Row row) => string.Join(", ", new[] { row.Message.Sender?.Name, row.TimeText }.Where(t => !string.IsNullOrEmpty(t))) + ": " + PlainText(row);

	// A screen reader says what others wrote. A message that is still empty is read when the user gets to it.
	void Announce(ChatBoxMessage message)
	{
		if (!IsOwn(message) && message.Text.Length > 0)
			this.Announce(message.Sender?.Name + ": " + PlainText(message));
	}

	/// <summary>A click on a link of a message.</summary>
	internal Dictionary<string, object?> ClickLinkOf(ChatBoxMessage message, object what)
	{
		EnsureLayout();
		var texts = _rowOf[message].Parts.Where(p => p.Text is { Links.Count: > 0 }).Select(p => p.Text!).ToArray();
		if (texts.Length == 0)
			throw new AutomationException("the message has no links");
		var wanted = AutomationTools.Text(what);
		return ClickLink(texts.FirstOrDefault(t => t.Links.Any(l => l.Text == wanted || l.Url == wanted)) ?? texts[0], what);
	}

	/// <summary>A click on an attachment or a tool of a message.</summary>
	internal void ClickItemOf(ChatBoxMessage message, object item, string what)
	{
		EnsureLayout();
		ClickPart(new RowPart(message, item is ChatBoxTool ? "tool" : "attachment", item), what);
	}
}

// What automation can do with a chat and read from it (docs/MCP.md, "Actions" and "Reading data"), through the same
// buttons as the user.
public partial class ChatBox : IAutomationActions, IAutomationData
{
	static readonly AutomationActionParameter s_message = new("message", typeof(object), "The message: its index (from 0, negative from the end) or a part of its text. The last one when left out.", false);

	IEnumerable<AutomationActionInfo> IAutomationActions.GetActions() =>
	[
		new("send", "Types a message in the input and sends it with the send button (MessageSending, MessageSent).", [new("text", typeof(string), "The text of the message.")]),
		new("attach_files", "Attaches local files to the next message as a drop of them does (AttachmentAdding, which can refuse them).", [new("paths", typeof(string[]), "The full paths of the files.")]),
		new("remove_attachment", "Clicks the remove button of a file of the next message.", [new("attachment", typeof(object), "The file: its index or its name.")]),
		new("stop", "Clicks the stop button (StopClick; IsBusy).", []),
		new("click_suggestion", "Clicks a suggestion, which sends it.", [new("suggestion", typeof(object), "The suggestion: its index or its text.")]),
		new("click_tool", "Clicks a tool of the header, the input or a message (ToolClick).", [new("tool", typeof(object), "The tool: its index in Tools, its text or its name."), s_message]),
		new("click_link", "Clicks a link in a message (LinkClick; the application decides what opens).", [new("link", typeof(object), "The link: its index in the message, its text or its address."), s_message]),
		new("click_attachment", "Clicks an attachment of a message (AttachmentClick).", [new("attachment", typeof(object), "The attachment: its index in the message or its name."), s_message]),
		new("scroll_to_message", "Scrolls a message into view.", [s_message]),
	];

	object? IAutomationActions.Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (!IsEnabled)
			throw new AutomationException("the ChatBox is disabled");
		switch (action)
		{
			case "send":
				return AutomateSend(AutomationTools.Text(AutomationTools.Required(arguments, "text")));
			case "attach_files":
				if (!AcceptsFiles)
					throw new AutomationException("the chat takes no files (CanAttach, IsReadOnly)");
				var paths = PathsOf(AutomationTools.Required(arguments, "paths"));
				if (paths.Length == 0)
					throw new AutomationException("no file paths were given");
				return AutomationTools.Report(("added", AttachFiles(paths, ChatBoxAttachmentSource.Drop)), ("attachments", Attachments.Count));
			case "remove_attachment":
				var pending = Attachments[AutomationTools.IndexOf(Attachments, AutomationTools.Required(arguments, "attachment"), f => f.Name, "attachment")];
				Click(_chips[pending].RemoveButton, "the remove button");
				return AutomationTools.Report(("removed", pending.Name), ("attachments", Attachments.Count));
			case "stop":
				if (!IsBusy)
					throw new AutomationException("the chat is not busy");
				if (!_footer.IsVisible)
					throw new AutomationException("the chat has no input (IsReadOnly, or an InputArea of the application)");
				Click(_send, "the stop button");
				return AutomationTools.Report(("clicked", ModernText.Stop));
			case "click_suggestion":
				if (!_footer.IsVisible)
					throw new AutomationException("the suggestions are not shown");
				var suggestion = AutomationTools.IndexOf(Suggestions, AutomationTools.Required(arguments, "suggestion"), s => s, "suggestion");
				var text = Suggestions[suggestion];
				Click((ChatBoxButton)_suggestionPanel[suggestion], "the suggestion");
				return AutomationTools.Report(("clicked", text), ("messages", Messages.Count));
			case "click_tool":
				return AutomateTool(AutomationTools.Required(arguments, "tool"), arguments);
			case "click_link":
				return _list.ClickLinkOf(MessageOf(arguments), AutomationTools.Required(arguments, "link"));
			case "click_attachment":
				var message = MessageOf(arguments);
				var files = message.Parts.OfType<ChatBoxAttachmentPart>().ToArray();
				var file = files[AutomationTools.IndexOf(files, AutomationTools.Required(arguments, "attachment"), f => f.Name, "attachment")];
				_list.ClickItemOf(message, file, "the attachment " + file.Name);
				return AutomationTools.Report(("clicked", file.Name));
			case "scroll_to_message":
				var target = MessageOf(arguments);
				ScrollIntoView(target);
				return AutomationTools.Report(("message", Messages.IndexOf(target)));
			default:
				throw new AutomationException($"unknown action '{action}'");
		}
	}

	Dictionary<string, object?> AutomateSend(string text)
	{
		if (!_footer.IsVisible)
			throw new AutomationException("the chat has no input (IsReadOnly, or an InputArea of the application)");
		if (!AttachmentsReady)
			throw new AutomationException("an attachment is not ready (Progress) or has an error");
		if (IsBusy)
			throw new AutomationException("the chat is busy (IsBusy): nothing can be sent before it is done or stopped");
		_input.Text = text;
		var before = Messages.Count;
		Click(_send, "the send button");
		return AutomationTools.Report(("sent", Messages.Count > before), ("messages", Messages.Count));
	}

	Dictionary<string, object?> AutomateTool(object what, IReadOnlyDictionary<string, object?> arguments)
	{
		var wanted = AutomationTools.Text(what);
		var tool = Tools[AutomationTools.IndexOf(Tools, what, t => t.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase) ? t.Name : t.Text, "tool")];
		if (tool.Placement == ChatBoxToolPlacement.Message)
			_list.ClickItemOf(MessageOf(arguments), tool, "the tool " + tool.Text);
		else
		{
			var shown = tool.Placement == ChatBoxToolPlacement.Header ? _header.IsVisible : _footer.IsVisible;
			var panel = tool.Placement == ChatBoxToolPlacement.Header ? _headerTools : _inputTools;
			var button = panel.Children.OfType<ChatBoxButton>().FirstOrDefault(b => ReferenceEquals(b.Tag, tool));
			Click(shown && button is not null ? button : throw new AutomationException("the tool is not shown"), "the tool " + tool.Text);
		}
		return AutomationTools.Report(("clicked", tool.Text));
	}

	static void Click(ChatBoxButton button, string what)
	{
		if (!button.IsEnabled)
			throw new AutomationException($"{what} is disabled");
		button.Click();
	}

	static string[] PathsOf(object value) =>
		(value is string text ? text.Split([';', '\n'], StringSplitOptions.TrimEntries) : value is IEnumerable list ? list.Cast<object?>().Select(AutomationTools.Text) : [AutomationTools.Text(value)])
			.Where(p => p.Length > 0).ToArray();

	ChatBoxMessage MessageOf(IReadOnlyDictionary<string, object?> arguments)
	{
		if (Messages.Count == 0)
			throw new AutomationException("the chat has no messages");
		if (arguments.GetValueOrDefault("message") is not { } what)
			return Messages[^1];
		var text = AutomationTools.Text(what);
		if (int.TryParse(text, CultureInfo.InvariantCulture, out var index))
		{
			index = index < 0 ? Messages.Count + index : index;
			return index >= 0 && index < Messages.Count ? Messages[index] : throw new AutomationException($"there is no message {text}: the chat has {Messages.Count}");
		}
		return Messages.LastOrDefault(m => GetPlainText(m).Contains(text, StringComparison.OrdinalIgnoreCase)) ?? throw new AutomationException($"no message contains '{text}'");
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit) => ((IAutomationData)this).GetData(offset, limit, new AutomationDataOptions());

	AutomationDataPage IAutomationData.GetData(int offset, int limit, AutomationDataOptions options) =>
		AutomationTools.Page(Messages, offset, limit, options, ["Sender", "Time", "Text", "Status"],
			m => [m.Sender?.Name, m.Time.ToString(TimeFormat ?? "t", CultureInfo.CurrentCulture), GetPlainText(m), m.Status.ToString()],
			m => [m.Sender?.Id, m.Time, m.Text, m.Status.ToString()],
			new()
			{
				["kind"] = "chat",
				["title"] = Title,
				["user"] = User?.Name,
				["input"] = InputText,
				["busy"] = IsBusy,
				["selected"] = SelectedText,
				["can_attach"] = CanAttach,
				["attachments"] = Attachments.Select(a => a.Name).ToArray(),
				["suggestions"] = Suggestions.ToArray(),
				["typing"] = TypingUsers.Select(u => u.Name).ToArray(),
				["tools"] = Tools.Where(t => t.IsVisible).Select(t => t.Text).ToArray(),
			});
}
