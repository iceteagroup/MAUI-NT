// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Diagnostics;
using System.Globalization;
using MauiNt.Testing;

namespace AppBenchmark;

/// <summary>
/// Measures whole pages on the headless platform (docs/BENCHMARK.md). Without <c>--measure</c> it starts itself again for each
/// scenario and run, so that every number comes from a fresh process; with <c>--against</c> two builds take turns.
/// </summary>
static class Program
{
	[STAThread]
	static int Main(string[] args)
	{
		var started = Stopwatch.GetTimestamp();
		if (Option(args, "--measure") is { } name)
			return Measure(name, started);

		var runs = int.Parse(Option(args, "--runs") ?? "5", CultureInfo.InvariantCulture);
		var output = Option(args, "--out");
		var only = Option(args, "--only")?.Split(',');
		List<(string Label, string Path)> builds = [("this", typeof(Program).Assembly.Location)];
		if (Option(args, "--against") is { } other)
			builds.Insert(0, ("other", Path.GetFullPath(other)));

		Console.WriteLine($"{"scenario",-18}{"build",-8}{"median",10}{"lowest",10}{"spread",9}{"allocated",13}");
		foreach (var scenario in Scenarios.All.Keys.Where(k => only is null || only.Contains(k)))
		{
			var results = builds.ToDictionary(b => b.Label, _ => new List<(double Time, double Bytes)>());
			for (var run = 0; run < runs; run++)
			{
				foreach (var (label, path) in builds)
				{
					if (Start(path, scenario) is not { } result)
						return 1;
					results[label].Add(result);
				}
			}

			foreach (var (label, _) in builds)
			{
				double[] times = [.. results[label].Select(r => r.Time).Order()];
				var median = times[times.Length / 2];
				var bytes = results[label].Select(r => r.Bytes).Order().ElementAt(runs / 2);
				Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{scenario,-18}{label,-8}{median,7:0.00} ms{times[0],7:0.00} ms{(times[^1] - times[0]) / median,9:P0}{bytes / 1024,10:0} KB"));
				if (output is not null)
				{
					Directory.CreateDirectory(output);
					File.WriteAllLines(Path.Combine(output, $"{scenario}-{label}.txt"), results[label].Select(r => r.Time.ToString("0.####", CultureInfo.InvariantCulture)));
				}
			}
		}

		return 0;
	}

	static string? Option(string[] args, string name) => Array.IndexOf(args, name) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;

	static (double Time, double Bytes)? Start(string path, string scenario)
	{
		var info = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true };
		if (Path.GetFileNameWithoutExtension(info.FileName) == "dotnet")
			info.ArgumentList.Add(path);
		else
			info.FileName = Path.ChangeExtension(path, OperatingSystem.IsWindows() ? ".exe" : null);
		info.ArgumentList.Add("--measure");
		info.ArgumentList.Add(scenario);
		// With profiles, a method is compiled for good only after many more calls than a run makes: a build that did more work before would
		// look faster. Without them it is as soon as the warm-up is over.
		if (Scenarios.All[scenario].Prepare is not null)
			info.Environment["DOTNET_TieredPGO"] = "0";
		using var process = Process.Start(info)!;
		var text = process.StandardOutput.ReadToEnd();
		process.WaitForExit();
		if (process.ExitCode == 0 && text.Split('\n').LastOrDefault(l => l.StartsWith("RESULT ", StringComparison.Ordinal))?.Split(' ') is { Length: 3 } parts)
			return (double.Parse(parts[1], CultureInfo.InvariantCulture), double.Parse(parts[2], CultureInfo.InvariantCulture));
		Console.Error.WriteLine($"{scenario} failed in {path} (exit code {process.ExitCode}):\n{text}");
		return null;
	}

	// One number: the median of the repeats after the warm-up, or the only one of a scenario that can happen just once.
	static int Measure(string name, long started)
	{
		var scenario = Scenarios.All[name];
		var allocated = GC.GetTotalAllocatedBytes(true);
		using var app = HeadlessApp.Start(() => MauiApp.CreateBuilder().UseMauiApp<App>().Build());
		if (scenario.Prepare is null)
		{
			Print(Stopwatch.GetElapsedTime(started).TotalMilliseconds, GC.GetTotalAllocatedBytes(true) - allocated);
			return 0;
		}

		var step = scenario.Prepare(app);
		for (var i = 0; i < scenario.WarmUp; i++)
			step(i);
		// The tiered compiler replaces the methods in the background.
		Thread.Sleep(300);
		for (var i = 0; i < scenario.WarmUp; i++)
			step(i);
		GC.Collect();
		GC.WaitForPendingFinalizers();
		allocated = GC.GetTotalAllocatedBytes(true);
		var times = new double[scenario.Repeats];
		for (var i = 0; i < times.Length; i++)
		{
			var start = Stopwatch.GetTimestamp();
			step(i);
			times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
		}

		var bytes = (GC.GetTotalAllocatedBytes(true) - allocated) / (double)times.Length;
		Array.Sort(times);
		Print(times[times.Length / 2], bytes);
		return 0;
	}

	static void Print(double time, double bytes) => Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"RESULT {time:0.####} {bytes:0}"));
}

sealed class App : Application
{
	public App() => ThemeMode = "Fluent";

	protected override Window CreateWindow(IActivationState? activationState) => new(new ContentPage { Content = new Label { Text = "Benchmark" } });
}
