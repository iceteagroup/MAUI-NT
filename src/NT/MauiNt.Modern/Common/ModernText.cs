// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace MauiNt.Modern;

/// <summary>The built-in (English) texts of the formatted text views, the <see cref="ChatBox"/> and the <see cref="CalendarView"/>, and what screen readers say of the drawn controls.</summary>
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

	internal const string Close = "Close";
	internal const string More = "{0} more: {1}";
	internal const string Increase = "Increase";
	internal const string Decrease = "Decrease";
	internal const string Rating = "Rating";
	internal const string RatingValue = "{0:0.#} of {1}";
	internal const string Color = "Color";
	internal const string Hue = "Hue";
	internal const string Saturation = "Saturation";
	internal const string Brightness = "Brightness";
	internal const string Opacity = "Opacity";
	internal const string Chart = "Chart";
	internal const string SeriesSummary = "{0} values from {1} to {2}, lowest {3}, highest {4}";
	internal const string MonthSummary = "{0}: {1} days, total {2}, highest {3}";
	internal const string Map = "Map";
	internal const string Scene = "Scene";
	internal const string Places = "{0} places: {1}";
	internal const string ZoomIn = "Zoom in";
	internal const string ZoomOut = "Zoom out";
	internal const string ReportsTo = "Reports to {0}";
	internal const string ReportsOf = "Reports of {0} ({1})";
	internal const string Milestone = "Milestone";
	internal const string After = "After {0}";
	internal const string FieldChanged = "{0}: {1}, was {2}";
	internal const string FieldUnchanged = "{0}: {1}";
	internal const string RevertField = "Revert {0}";
	internal const string MoveTo = "Move to {0}";
	internal const string DayEarlier = "Move one day earlier";
	internal const string DayLater = "Move one day later";
	internal const string WeekEarlier = "Move one week earlier";
	internal const string WeekLater = "Move one week later";
	internal const string FreeHour = "{0}, free";
	internal const string Suggestions = "Suggestions";
	internal const string FilterField = "Field";
	internal const string FilterOperator = "Operator";
	internal const string FilterValue = "Value";
	internal const string RemoveCondition = "Remove condition";

	internal static string Presence(AvatarPresence presence) => presence switch
	{
		AvatarPresence.Online => "online",
		AvatarPresence.Away => "away",
		AvatarPresence.Busy => "busy",
		_ => "offline",
	};

	internal static string? Step(StepStatus status) => status switch
	{
		StepStatus.Completed => "completed",
		StepStatus.Current => "current step",
		StepStatus.Error => "error",
		_ => null,
	};

	internal static string? Severity(InfoBarSeverity severity) => severity switch
	{
		InfoBarSeverity.Success => "Success",
		InfoBarSeverity.Warning => "Warning",
		InfoBarSeverity.Error => "Error",
		_ => null,
	};

	internal const string SelectRange = "Select dates";
	internal const string RangeFrom = "From {0}. Pick the last day.";

	internal static string Previous(CalendarMode mode) => mode switch { CalendarMode.Year => "Previous year", CalendarMode.Decade => "Previous decade", _ => "Previous month" };

	internal static string Next(CalendarMode mode) => mode switch { CalendarMode.Year => "Next year", CalendarMode.Decade => "Next decade", _ => "Next month" };

	internal static string? Status(ChatBoxMessageStatus status) => status switch
	{
		ChatBoxMessageStatus.Sending => "sending",
		ChatBoxMessageStatus.Sent => "sent",
		ChatBoxMessageStatus.Read => "read",
		ChatBoxMessageStatus.Failed => "not sent",
		_ => null,
	};
}
