// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable

using System;
using System.ComponentModel;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using MauiNt.Platform;

using Device = Microsoft.Maui.Controls.Device;

namespace MauiNt.Devices;

/// <summary>
/// The asynchronous plumbing of the device modules: platform tasks complete on any thread; the module tasks complete on
/// the caller's synchronization context (its UI thread), with the default result on cancellation.
/// </summary>
internal static class DeviceTasks
{
    /// <summary>
    /// A task that completes in the synchronization context of the caller (on MAUI NT's UI thread, its loop; without
    /// one, on the thread pool, as an <see langword="await"/> would) with the result of <paramref name="platformTask"/>,
    /// or with <paramref name="cancelled"/> when it was cancelled.
    /// </summary>
    /// <remarks>
    /// The context, not the thread's dispatcher: code that runs before the dispatcher does (the asynchronous Main of a
    /// web page, before <c>Application.RunAsync</c>) would wait forever for a dispatcher that it starts itself.
    /// </remarks>
    internal static Task<T> OnUIThread<T>(Task<T> platformTask, T cancelled)
    {
        SynchronizationContext? context = SynchronizationContext.Current;
        TaskCompletionSource<T> completion = new();

        // Completed through the context's queue (also when the platform task is already complete), so that the code
        // after the call runs first, as with a real picker.
        platformTask.ContinueWith(
            t =>
            {
                void Complete()
                {
                    if (t.IsCanceled || (t.IsFaulted && t.Exception!.InnerException is OperationCanceledException))
                    {
                        completion.TrySetResult(cancelled);
                    }
                    else if (t.IsFaulted)
                    {
                        completion.TrySetException(t.Exception!.InnerExceptions);
                    }
                    else
                    {
                        completion.TrySetResult(t.Result);
                    }
                }

                if (context is not null)
                {
                    context.Post(static state => ((Action)state!)(), (Action)Complete);
                }
                else
                {
                    Complete();
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        return completion.Task;
    }

    /// <summary>
    /// Waits for <paramref name="task"/>: on the UI thread, running MAUI NT's UI loop until it completes (the windows keep
    /// rendering, input and timers keep running); on another thread, blocks.
    /// </summary>
    internal static T Wait<T>(Task<T> task)
    {
        if (Device.UiLoop is not { IsUiThread: true } loop)
        {
            return task.GetAwaiter().GetResult();
        }

        if (!task.IsCompleted)
        {
            PlatformServices.ThrowIfBlockingUnsupported("This synchronous method of Device", "its asynchronous counterpart (the method with the Async suffix)");

            // Wake the loop when the task completes.
            task.ContinueWith(_ => loop.Post(static () => { }), TaskScheduler.Default);
            loop.RunUntil(() => task.IsCompleted);
            if (!task.IsCompleted)
            {
                // The loop quit.
                return default!;
            }
        }

        return task.GetAwaiter().GetResult();
    }
}
