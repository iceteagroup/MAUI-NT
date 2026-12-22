// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace MauiNt.Modern;

/// <summary>The built-in (English) texts of the formatted text views and the <see cref="ChatBox"/>.</summary>
internal static class ModernText
{
	internal const string Copy = "Copy";
	internal const string SelectAll = "Select all";
	internal const string CopyCode = "Copy code";
	internal const string Conversation = "Conversation";
	internal const string Messages = "Messages";
	internal const string Message = "Message";
	internal const string Placeholder = "Write a message";
	internal const string Send = "Send";
	internal const string Stop = "Stop";
	internal const string Empty = "No messages yet";
	internal const string Today = "Today";
	internal const string Yesterday = "Yesterday";
	internal const string TypingOne = "{0} is typing…";
	internal const string TypingTwo = "{0} and {1} are typing…";
	internal const string TypingMany = "Several people are typing…";
	internal const string RemoveAttachment = "Remove {0}";
	internal const string Attach = "Attach files";
	internal const string AttachDrop = "Drop files to attach them";
	internal const string PastedImage = "Pasted image.png";

	internal static string? Status(ChatBoxMessageStatus status) => status switch
	{
		ChatBoxMessageStatus.Sending => "sending",
		ChatBoxMessageStatus.Sent => "sent",
		ChatBoxMessageStatus.Read => "read",
		ChatBoxMessageStatus.Failed => "not sent",
		_ => null,
	};
}
