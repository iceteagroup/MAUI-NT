// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace MauiNt.Automation;

/// <summary>
/// MAUI NT: what an automation action or data request cannot do (a row out of range, an unknown item): reported to the
/// caller (an MCP agent, a script) as the reason the request failed, not as an error of the application.
/// </summary>
public sealed class AutomationException : Exception
{
	public AutomationException(string message) : base(message)
	{
	}

	public AutomationException(string message, Exception inner) : base(message, inner)
	{
	}
}
