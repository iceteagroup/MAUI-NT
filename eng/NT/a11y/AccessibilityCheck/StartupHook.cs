// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Diagnostics;
using System.Runtime.CompilerServices;

/// <summary>Runs a check on a thread of its own inside the application.</summary>
internal static class StartupHook
{
	static readonly List<string> s_failures = [];

	public static void Initialize()
	{
		if (Environment.GetEnvironmentVariable("ACCESSIBILITYCHECK") is { Length: > 0 } which)
			new Thread(() => Run(which)) { IsBackground = true }.Start();
	}

	static void Run(string which)
	{
		try
		{
			if (which == "mac")
				Mac();
			else
				Mobile();
		}
		catch (Exception ex)
		{
			Check(false, "the check itself: " + ex);
		}
		Console.WriteLine("RESULT: " + (s_failures.Count == 0 ? "PASS" : $"FAIL ({s_failures.Count}): " + string.Join("; ", s_failures.Select(f => f.Split('\n')[0]))));
		Console.Out.Flush();
		Environment.Exit(s_failures.Count == 0 ? 0 : 1);
	}

	// (the application's assemblies are loaded when these are compiled)
	[MethodImpl(MethodImplOptions.NoInlining)]
	static void Mac() => AccessibilityCheck.MacCheck.Run();

	[MethodImpl(MethodImplOptions.NoInlining)]
	static void Mobile() => AccessibilityCheck.MobileCheck.Run();

	public static void Check(bool condition, string message)
	{
		Console.WriteLine((condition ? "ok   " : "FAIL ") + message);
		if (!condition)
			s_failures.Add(message);
	}

	public static bool Until(Func<bool> condition, double seconds = 5)
	{
		for (var end = Stopwatch.StartNew(); end.Elapsed.TotalSeconds < seconds; Thread.Sleep(20))
		{
			if (condition())
				return true;
		}
		return condition();
	}
}
