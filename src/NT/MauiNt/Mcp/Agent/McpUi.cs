// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable

using System.Diagnostics;
using System.Text.Json.Nodes;
using MauiNt.Mcp;

namespace MauiNt.Mcp;

/// <summary>
/// Runs the agent's work on the UI thread (the <see cref="NtUiLoop"/>), from the pipe's threads. MAUI has no nested
/// message loops: a dialog (DisplayAlert, an action sheet, a modal page) is shown and the call that showed it returns
/// (its Task completes later), so an action answers once the work it queued has run, with <c>"modal"</c> describing a
/// dialog it opened; the requests that follow address that dialog (docs/MCP.md, "Design points").
/// </summary>
internal static class McpUi
{
	/// <summary>How long a request waits for the UI thread by default.</summary>
	internal static TimeSpan DefaultTimeout { get; } = TimeSpan.FromSeconds(30);

	/// <summary>The application, once MAUI runs (its Application object exists).</summary>
	internal static NtMauiApplication? Application
		=> IPlatformApplication.Current is NtMauiApplication { Application: not null } application ? application : null;

	/// <summary>The UI loop, while it runs.</summary>
	internal static NtUiLoop? Loop => NtUiLoop.Current is { HasQuit: false } loop ? loop : null;

	/// <summary>Whether the application runs its UI loop with MAUI started.</summary>
	internal static bool HasUIThread => Loop is not null && Application is not null;

	/// <summary>How many dialogs and modal pages are up (0 without any). On the UI thread.</summary>
	internal static int ModalDepth => McpEngine.ShownWindows().Count(w => w.IsModal);

	/// <summary>Waits until the application runs its UI loop (an application that is still starting).</summary>
	internal static async Task WaitForUIThreadAsync(TimeSpan timeout)
	{
		var watch = Stopwatch.StartNew();
		while (!HasUIThread)
		{
			if (watch.Elapsed > timeout)
				throw new McpToolException("the application runs no UI loop (yet): MAUI has not started", McpWire.Busy);
			await Task.Delay(50).ConfigureAwait(false);
		}
	}

	/// <summary>Runs <paramref name="work"/> on the UI thread and returns its result.</summary>
	internal static async Task<T> RunAsync<T>(Func<T> work, TimeSpan? timeout = null)
	{
		var limit = timeout ?? DefaultTimeout;
		await WaitForUIThreadAsync(limit).ConfigureAwait(false);
		var loop = Loop ?? throw new McpToolException("the application has shut down");
		var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
		var started = false;
		loop.Post(() =>
		{
			Volatile.Write(ref started, true);
			try
			{
				completion.TrySetResult(work());
			}
			catch (Exception ex)
			{
				completion.TrySetException(ex);
			}
		});

		var finished = await Task.WhenAny(completion.Task, Task.Delay(limit)).ConfigureAwait(false);
		if (finished != completion.Task)
		{
			throw new McpToolException(Volatile.Read(ref started)
				? $"the request is still running on the UI thread after {limit.TotalSeconds:0} s"
				: $"the UI thread did not take the request within {limit.TotalSeconds:0} s: it is busy or blocked", McpWire.Busy);
		}

		return await completion.Task.ConfigureAwait(false);
	}

	/// <summary>
	/// Runs an action that may open a dialog (a click, a key, a property whose setter shows an alert): it answers once
	/// the action returned and the work it queued ran (a few passes of the loop), with <c>"modal"</c> describing a dialog
	/// or modal page that opened meanwhile. The requests that follow address that dialog.
	/// </summary>
	internal static async Task<JsonObject> RunActionAsync(Func<JsonObject> action, TimeSpan? timeout = null)
	{
		var limit = timeout ?? DefaultTimeout;
		HashSet<object>? before = null;
		var result = await RunAsync(() =>
		{
			before = McpEngine.ShownWindows().Where(w => w.IsModal).Select(w => w.Root).ToHashSet(ReferenceEqualityComparer.Instance);
			return action();
		}, limit).ConfigureAwait(false);

		// The work the action queued (a handler that awaits, a dialog shown after a dispatch) runs first.
		for (var pass = 0; pass < 3; pass++)
		{
			try
			{
				await RunAsync(() => 0, TimeSpan.FromSeconds(2)).ConfigureAwait(false);
			}
			catch (McpToolException)
			{
				break;
			}
		}

		try
		{
			var modal = await RunAsync(() => McpEngine.ShownWindows().FirstOrDefault(w => w.IsModal && before?.Contains(w.Root) != true) is { } window
				? McpEngine.DescribeWindow(window) : null, TimeSpan.FromSeconds(2)).ConfigureAwait(false);
			if (modal is not null && result["modal"] is null)
			{
				result["modal"] = modal;
				result["pending"] = "what the action awaits continues when the dialog closes";
			}
		}
		catch (McpToolException)
		{
			// Busy: the answer goes without the dialog.
		}

		return result;
	}

	/// <summary>
	/// Waits until the UI is idle: no work queued on the loop and no frame waiting to be drawn, for
	/// <paramref name="quiet"/> in a row; or, while something animates, once three more frames were presented after the
	/// queued work ran. Timers do not count (a clock would never let it be idle).
	/// </summary>
	internal static async Task<bool> WaitIdleAsync(TimeSpan timeout, TimeSpan? quiet = null)
	{
		var calm = quiet ?? TimeSpan.FromMilliseconds(150);
		var watch = Stopwatch.StartNew();
		TimeSpan? idleSince = null;
		long? framesAtFirstIdle = null;
		while (watch.Elapsed < timeout)
		{
			bool idle;
			try
			{
				idle = await RunAsync(IsIdle, timeout - watch.Elapsed).ConfigureAwait(false);
			}
			catch (McpToolException)
			{
				return false;
			}

			var frames = NtWindowHost.PresentedFrames;
			if (idle)
			{
				idleSince ??= watch.Elapsed;
				if (watch.Elapsed - idleSince.Value >= calm)
					return true;
			}
			else
			{
				idleSince = null;
			}

			// An animation: the work queued ran (the probe did), and frames keep coming.
			framesAtFirstIdle ??= frames;
			if (frames - framesAtFirstIdle.Value >= 3 && watch.Elapsed >= calm)
				return true;

			await Task.Delay(30).ConfigureAwait(false);
		}

		return false;
	}

	/// <summary>Whether nothing waits on the UI loop and every window drew its last change. On the UI thread.</summary>
	internal static bool IsIdle()
		=> Loop is { } loop && !loop.HasPendingWork && Application?.WindowHosts.All(h => !h.IsFramePending) != false;
}
