// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.Concurrent;
using Microsoft.Maui.Animations;
using Microsoft.Maui.Platform.MauiGraphics;
using MauiNt.Platform;
using MauiNt.Platform.Threading;

namespace MauiNt;

/// <summary>
/// The UI thread's message loop on the NT platform layer: the platform's <see cref="IDispatcherLoop"/> (X11, Wayland,
/// Win32, Cocoa, SDL or headless) waits for window events, and this class adds MAUI's work to it: actions posted from
/// any thread, delayed actions and timers. MAUI's dispatcher, timers, ticker and the UI thread's
/// <see cref="SynchronizationContext"/> all run here.
/// </summary>
internal sealed class NtUiLoop : IDispatcherLoopClient
{
	readonly ConcurrentQueue<Action> _queue = new();
	readonly IDispatcherLoop _loop;
	readonly SortedSet<(long Due, long Id)> _timerOrder = new();
	readonly Dictionary<long, Action> _timers = new();
	long _nextTimerId;
	long _armedDue = long.MaxValue;
	int _requested;

	NtUiLoop(IPlatform platform)
	{
		ThreadId = Environment.CurrentManagedThreadId;
		_loop = platform.CreateDispatcherLoop(this);
	}

	/// <summary>Gets the loop of the UI thread, once <see cref="Create"/> ran.</summary>
	public static NtUiLoop? Current { get; private set; }

	/// <summary>Gets the managed id of the UI thread.</summary>
	public int ThreadId { get; }

	/// <summary>Gets whether the calling thread is the UI thread.</summary>
	public bool IsUiThread => Environment.CurrentManagedThreadId == ThreadId;

	/// <summary>Creates the loop of the calling thread, which becomes the UI thread.</summary>
	public static NtUiLoop Create(IPlatform platform)
	{
		Current = new NtUiLoop(platform);
		Microsoft.Maui.Controls.Device.UiLoop = new DeviceUiLoop(Current);   // Device.Geolocation... (NT/Devices)
		MauiNt.Devices.DeviceBarcodeScanner.ImageLoader ??= MauiNt.Devices.BarcodeScannerExtensions.FromFile;
		return Current;
	}

	/// <summary>The loop as <c>Microsoft.Maui.Controls.Device</c>'s device modules use it.</summary>
	sealed class DeviceUiLoop(NtUiLoop loop) : Microsoft.Maui.Controls.IDeviceUiLoop
	{
		public bool IsRunning => !loop.HasQuit;
		public bool IsUiThread => loop.IsUiThread;
		public void Post(Action action) => loop.Post(action);
		public void RunUntil(Func<bool> done) => loop.RunUntil(done);
	}

	/// <summary>Runs an action on the UI thread soon. Any thread.</summary>
	public void Post(Action action)
	{
		_queue.Enqueue(action);
		if (Interlocked.Exchange(ref _requested, 1) == 0)
			_loop.RequestProcessing();
	}

	/// <summary>Runs an action on the UI thread after <paramref name="delay"/>; returns an id for <see cref="Cancel"/>. Any thread.</summary>
	public long PostDelayed(TimeSpan delay, Action action)
	{
		if (!IsUiThread)
		{
			var id = Interlocked.Increment(ref _nextTimerId);
			Post(() => AddTimer(id, delay, action));
			return id;
		}
		var own = Interlocked.Increment(ref _nextTimerId);
		AddTimer(own, delay, action);
		return own;
	}

	/// <summary>Cancels a delayed action. UI thread.</summary>
	public void Cancel(long id)
	{
		if (!_timers.Remove(id))
			return;
		_timerOrder.RemoveWhere(t => t.Id == id);
	}

	void AddTimer(long id, TimeSpan delay, Action action)
	{
		var due = Environment.TickCount64 + Math.Max(0, (long)delay.TotalMilliseconds);
		_timers[id] = action;
		_timerOrder.Add((due, id));
		ArmTimer();
	}

	void ArmTimer()
	{
		if (_timerOrder.Count == 0)
		{
			if (_armedDue != long.MaxValue)
			{
				_loop.KillTimer();
				_armedDue = long.MaxValue;
			}
			return;
		}
		var due = _timerOrder.Min.Due;
		if (due == _armedDue)
			return;
		_armedDue = due;
		_loop.SetTimer((int)Math.Clamp(due - Environment.TickCount64, 0, int.MaxValue));
	}

	/// <summary>Runs the loop until <see cref="Quit"/>.</summary>
	public void Run()
	{
		while (_loop.RunOnce())
		{
		}
	}

	/// <summary>
	/// Runs the loop on its thread until <paramref name="done"/> is true or the loop quits (the synchronous methods of
	/// <c>Device</c>'s device modules): whoever makes it true posts work to wake the loop.
	/// </summary>
	internal void RunUntil(Func<bool> done)
	{
		while (!done() && !HasQuit && _loop.RunOnce())
		{
		}
	}

	/// <summary>Ends <see cref="Run"/>.</summary>
	public void Quit()
	{
		HasQuit = true;
		_loop.Quit();
	}

	/// <summary>Gets whether <see cref="Quit"/> was called: the loop runs no more work.</summary>
	public bool HasQuit { get; private set; }

	/// <summary>Gets whether work posted with <see cref="Post"/> waits to run. Any thread.</summary>
	public bool HasPendingWork => !_queue.IsEmpty;

	void IDispatcherLoopClient.OnProcessQueue()
	{
		Volatile.Write(ref _requested, 0);
		// Only what was queued before this pass: work posted by these actions waits for the next one, so input and
		// rendering are not starved.
		var count = _queue.Count;
		for (var i = 0; i < count && _queue.TryDequeue(out var action); i++)
			Invoke(action);
		if (!_queue.IsEmpty && Interlocked.Exchange(ref _requested, 1) == 0)
			_loop.RequestProcessing();
	}

	void IDispatcherLoopClient.OnTimer()
	{
		_armedDue = long.MaxValue;
		var now = Environment.TickCount64;
		while (_timerOrder.Count > 0 && _timerOrder.Min.Due <= now)
		{
			var (_, id) = _timerOrder.Min;
			_timerOrder.Remove(_timerOrder.Min);
			if (_timers.Remove(id, out var action))
				Invoke(action);
		}
		ArmTimer();
	}

	void IDispatcherLoopClient.OnBackgroundTimer()
	{
	}

	internal static void Invoke(Action action)
	{
		try
		{
			action();
		}
		catch (Exception ex)
		{
			MgDiagnostics.ReportUnhandled("dispatched action", ex);
		}
	}
}

sealed class NtDispatcherProvider : IDispatcherProvider
{
	readonly NtDispatcher _dispatcher = new();

	public IDispatcher? GetForCurrentThread() => NtUiLoop.Current?.IsUiThread == true ? _dispatcher : null;
}

/// <summary>MAUI's dispatcher on the UI loop.</summary>
sealed class NtDispatcher : IDispatcher
{
	static NtUiLoop Loop => NtUiLoop.Current ?? throw new InvalidOperationException("MAUI NT: the UI loop is not running.");

	public bool IsDispatchRequired => !Loop.IsUiThread;

	public bool Dispatch(Action action)
	{
		Loop.Post(action);
		return true;
	}

	public bool DispatchDelayed(TimeSpan delay, Action action)
	{
		Loop.PostDelayed(delay, action);
		return true;
	}

	public IDispatcherTimer CreateTimer() => new NtDispatcherTimer();
}

sealed class NtDispatcherTimer : IDispatcherTimer
{
	long _id;
	int _generation;

	public TimeSpan Interval { get; set; } = TimeSpan.FromMilliseconds(16);
	public bool IsRepeating { get; set; } = true;
	public bool IsRunning { get; private set; }
	public event EventHandler? Tick;

	public void Start()
	{
		Stop();
		IsRunning = true;
		Schedule(++_generation);
	}

	void Schedule(int generation)
	{
		_id = NtUiLoop.Current!.PostDelayed(Interval < TimeSpan.FromMilliseconds(1) ? TimeSpan.FromMilliseconds(1) : Interval, () =>
		{
			if (generation != _generation)
				return;
			if (!IsRepeating)
				IsRunning = false;
			Tick?.Invoke(this, EventArgs.Empty);
			if (IsRepeating && IsRunning && generation == _generation)
				Schedule(generation);
		});
	}

	public void Stop()
	{
		_generation++;
		if (IsRunning && NtUiLoop.Current is { IsUiThread: true } loop)
			loop.Cancel(_id);
		IsRunning = false;
	}
}

/// <summary>Await continuations and other posts to the UI thread go to the UI loop.</summary>
sealed class NtSynchronizationContext(NtUiLoop loop) : SynchronizationContext
{
	public override SynchronizationContext CreateCopy() => new NtSynchronizationContext(loop);

	public override void Post(SendOrPostCallback d, object? state) => loop.Post(() => d(state));

	public override void Send(SendOrPostCallback d, object? state)
	{
		if (loop.IsUiThread)
		{
			d(state);
			return;
		}
		using var done = new ManualResetEventSlim();
		Exception? error = null;
		loop.Post(() =>
		{
			try
			{
				d(state);
			}
			catch (Exception ex)
			{
				error = ex;
			}
			finally
			{
				done.Set();
			}
		});
		done.Wait();
		if (error is not null)
			throw new TargetInvocationExceptionWrapper(error);
	}

	sealed class TargetInvocationExceptionWrapper(Exception inner) : Exception(inner.Message, inner);
}

/// <summary>Drives MAUI animations at <see cref="Ticker.MaxFps"/> from the UI loop.</summary>
sealed class NtTicker : MgTicker
{
	bool _running;
	int _generation;

	public override bool IsRunning => _running;

	public override void Start()
	{
		if (_running)
			return;
		_running = true;
		var generation = ++_generation;
		var interval = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, MaxFps));
		void Tick()
		{
			if (!_running || generation != _generation)
				return;
			Fire?.Invoke();
			if (_running && generation == _generation)
				NtUiLoop.Current!.PostDelayed(interval, Tick);
		}
		NtUiLoop.Current!.PostDelayed(interval, Tick);
	}

	public override void Stop()
	{
		_running = false;
		_generation++;
	}
}
