// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Automation;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>A ChatBox whose TimeFormat isn't a format of a time shows the short time instead of failing while it is drawn.</summary>
static class ChatBoxTimeFormatChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var time = new DateTime(2026, 3, 2, 14, 5, 0);
		var chat = new ChatBox { TimeFormat = "HH.mm" };
		chat.Messages.Add(new ChatBoxMessage { Text = "Hello", Time = time });
		var window = app.Show(new ContentPage { Content = chat });
		app.Screenshot(window);
		string? Shown() => ((IAutomationData)chat).GetData(0, 1).Rows[0][1] as string;
		check("ChatBox.TimeFormat formats the times", Shown() == "14.05");
		var failed = false;
		try
		{
			chat.TimeFormat = "x";
			app.DoEvents();
			app.Screenshot(window);
			failed = Shown() != time.ToString("t");
		}
		catch (FormatException)
		{
			failed = true;
		}
		check("a ChatBox.TimeFormat that is no format shows the short time", !failed);
		chat.TimeFormat = "t";
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}
}
