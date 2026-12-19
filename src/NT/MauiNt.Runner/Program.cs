// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MauiNt.Runner;

/// <summary>The runner's identity.</summary>
internal static class RunnerInfo
{
	public static string Version { get; } = typeof(RunnerInfo).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
		.FirstOrDefault(a => a.Key == "MauiNtRunnerVersion")?.Value ?? "0.1.0-dev";
}

/// <summary>
/// maui-nt, the MAUI NT runner (docs/RUNNER.md): runs MAUI NT applications with a backend, theme, scale and script of
/// the command line (<c>run</c>), inspects them without running them (<c>check</c>), serves them to a browser
/// (<c>serve</c>, docs/REMOTE.md), and is the MCP server AI agents drive them with (<c>mcp</c>, docs/MCP.md).
/// </summary>
internal static class Program
{
	const string Prefix = "maui-nt: ";

	static int Main(string[] args)
	{
		if (args.Length == 0)
			return Help();
		try
		{
			return args[0] switch
			{
				"run" => Run(args[1..]),
				"check" => Check(args[1..]),
				"mcp" => Mcp.McpCommand.Execute(args[1..]),
				"serve" => Serve.ServeCommand.Execute(args[1..]),
				"version" or "--version" => Print(RunnerInfo.Version),
				"help" or "-h" or "--help" or "-?" => Help(),
				_ when args[0].StartsWith('-') || File.Exists(args[0]) || Directory.Exists(args[0]) => Run(args),
				_ => Fail($"unknown command '{args[0]}' (maui-nt help)"),
			};
		}
		catch (RunnerException ex)
		{
			return Fail(ex.Message);
		}
	}

	static int Print(string text)
	{
		Console.WriteLine(text);
		return 0;
	}

	internal static int Fail(string message, int code = 2)
	{
		Console.Error.WriteLine(Prefix + message);
		return code;
	}

	/// <summary>The options of <c>run</c> (and <c>serve</c>): how the application is started.</summary>
	internal sealed class RunOptions
	{
		public string? App { get; set; }
		public List<string> Arguments { get; } = [];
		public string? Platform { get; set; }
		public string? Theme { get; set; }
		public string? Scale { get; set; }
		public string? Screen { get; set; }
		public string? Culture { get; set; }
		public string? Mcp { get; set; }
		public string? Configuration { get; set; }
		public bool Verbose { get; set; }
		public List<string> ScriptOptions { get; } = [];
		public Dictionary<string, string> Environment { get; } = [];

		/// <summary>Reads the options; the first other argument is the application, the rest (and all after --) its own.</summary>
		public static RunOptions Parse(string[] args, Func<string, Func<string>, bool>? extra = null)
		{
			var options = new RunOptions();
			for (var i = 0; i < args.Length; i++)
			{
				var arg = args[i];
				if (options.App is not null)
				{
					options.Arguments.Add(arg);
					continue;
				}
				string Value() => i + 1 < args.Length ? args[++i] : throw new RunnerException($"{arg} needs a value");
				switch (arg)
				{
					case "--":
						if (i + 1 < args.Length)
							options.App = args[++i];
						break;
					case "--platform" or "--backend" or "-p":
						options.Platform = Value();
						break;
					case "--theme" or "-t":
						options.Theme = Value();
						break;
					case "--scale":
						options.Scale = Value();
						break;
					case "--screen":
						options.Screen = Value();
						break;
					case "--culture":
						options.Culture = Value();
						break;
					case "--mcp":
						options.Mcp = "1";
						break;
					case "--configuration" or "-c":
						options.Configuration = Value();
						break;
					case "--env" or "-e":
					{
						var pair = Value();
						var equals = pair.IndexOf('=');
						if (equals <= 0)
							throw new RunnerException($"--env {pair}: NAME=value");
						options.Environment[pair[..equals]] = pair[(equals + 1)..];
						break;
					}
					case "--script" or "--do" or "--shot" or "--out" or "--timeout":
						options.ScriptOptions.Add(arg);
						options.ScriptOptions.Add(Value());
						break;
					case "--stay":
						options.ScriptOptions.Add(arg);
						break;
					case "-v" or "--verbose":
						options.Verbose = true;
						break;
					default:
						if (arg.StartsWith("--mcp=", StringComparison.Ordinal))
							options.Mcp = arg["--mcp=".Length..];
						else if (extra?.Invoke(arg, Value) == true)
						{
						}
						else if (arg.StartsWith('-'))
							throw new RunnerException($"unknown option {arg} (maui-nt help)");
						else
							options.App = arg;
						break;
				}
			}
			return options;
		}

		/// <summary>The process that runs the application with these options.</summary>
		public ProcessStartInfo StartInfo(bool redirect = false)
		{
			var given = App ?? throw new RunnerException("which application? (maui-nt run App.dll, its folder or its project)");
			var target = AppInspector.Resolve(given, Configuration);
			if (target.Kind != AppKind.FrameworkDependent || target.EntryAssembly is null)
				throw new RunnerException(target.Problem ?? $"{given} cannot be started");
			ProcessStartInfo start;
			try
			{
				start = MauiNt.Runner.Mcp.McpLauncher.StartInfo(given.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ? target.EntryAssembly : given, target.EntryAssembly, [.. ScriptOptions, .. Arguments], redirect);
			}
			catch (global::MauiNt.Mcp.McpToolException ex)
			{
				throw new RunnerException(ex.Message);
			}
			if (Platform is not null)
				start.Environment["MAUINT_PLATFORM"] = start.Environment["MAUINT_PLATFORM"] = MauiNt.Runner.Mcp.McpHub.PlatformVariable(Platform);
			if (Theme is not null)
				start.Environment["MAUINT_THEME"] = Theme;
			if (Scale is not null)
				start.Environment["MAUINT_HEADLESS_SCALE"] = Scale;
			if (Screen is not null)
				start.Environment["MAUINT_HEADLESS_SCREEN"] = Screen;
			if (Culture is not null)
			{
				start.Environment["LANG"] = start.Environment["LC_ALL"] = Culture.Replace('-', '_') + ".UTF-8";
				start.Environment["DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY"] = "false";
			}
			if (Mcp is not null)
				start.Environment["MAUINT_MCP"] = Mcp;
			if (Verbose)
				start.Environment["MAUINT_VERBOSE"] = "1";
			foreach (var (key, value) in Environment)
				start.Environment[key] = value;
			return start;
		}
	}

	/// <summary>maui-nt run [options] App.dll|folder|project [-- arguments]: runs it and returns its exit code.</summary>
	static int Run(string[] args)
	{
		var options = RunOptions.Parse(args);
		var start = options.StartInfo();
		if (options.Verbose)
			Console.Error.WriteLine(Prefix + $"{start.FileName} {string.Join(' ', start.ArgumentList)}");
		using var process = Process.Start(start) ?? throw new RunnerException($"{start.FileName} did not start");
		// Ctrl+C ends the application (it gets the signal too); the runner waits for it.
		Console.CancelKeyPress += (_, e) => e.Cancel = true;
		process.WaitForExit();
		return process.ExitCode;
	}

	/// <summary>maui-nt check App.dll|folder|project [--json]: what the application is built with, and whether it runs.</summary>
	static int Check(string[] args)
	{
		var json = args.Contains("--json");
		var given = args.FirstOrDefault(a => !a.StartsWith('-')) ?? throw new RunnerException("which application? (maui-nt check App.dll)");
		var target = AppInspector.Resolve(given, null);
		if (target.Kind != AppKind.FrameworkDependent || target.EntryAssembly is null)
			throw new RunnerException(target.Problem ?? $"{given} cannot be inspected");
		var (report, findings) = AppInspector.Check(target.EntryAssembly);
		report["findings"] = new JsonArray([.. findings.Select(f => (JsonNode)new JsonObject { ["level"] = f.Level, ["text"] = f.Text })]);
		if (json)
		{
			Console.WriteLine(report.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
		}
		else
		{
			Console.WriteLine($"{report["application"]}  ({report["assembly"]})");
			Console.WriteLine($"  frameworks        {string.Join(", ", (report["frameworks"] as JsonArray ?? []).Select(f => f?.ToString()))}");
			Console.WriteLine($"  MAUI NT           {report["maui_nt"] ?? "no"}   MAUI {report["maui"] ?? "?"}");
			Console.WriteLine($"  backends          {string.Join(", ", (report["backends"] as JsonArray ?? []).Select(f => f?.ToString()))}");
			Console.WriteLine($"  themes, modern    {((bool?)report["themes"] == true ? "yes" : "no")}, {((bool?)report["modern_controls"] == true ? "yes" : "no")}");
			Console.WriteLine($"  MCP               {report["mcp"]}");
			if (report["native_libraries"] is JsonArray { Count: > 0 } natives)
				Console.WriteLine($"  native libraries  {string.Join(", ", natives.Select(n => n?.ToString()))}");
			foreach (var finding in findings)
				Console.WriteLine($"  {finding.Level.ToUpperInvariant(),-7} {finding.Text}");
		}
		return findings.Any(f => f.Level == "error") ? 1 : 0;
	}

	static int Help()
	{
		Console.WriteLine($"""
			maui-nt {RunnerInfo.Version}: the MAUI NT runner

			  maui-nt run [options] <app> [arguments]   runs a MAUI NT application: App.dll, its apphost, its folder,
			                                            or its project (built first)
			  maui-nt check <app> [--json]              what it is built with, its backends, and what will not run
			  maui-nt serve [options] <app>             serves it to web browsers: each browser gets its own session
			                                            (docs/REMOTE.md; maui-nt serve --help)
			  maui-nt mcp                               the MCP server for AI agents (docs/MCP.md; maui-nt mcp help)
			  maui-nt mcp <tool> [arguments]            a tool from the command line: list, launch, tree, invoke...
			  maui-nt version

			Options of run:
			  --platform <name>     headless, x11, wayland, sdl, windows, macos, remote (default: the system's; MAUINT_PLATFORM)
			  --theme <mode>        Fluent, Material, iOS, Bootstrap, Breeze, Aero2, Native; Family.Light or .Dark
			  --scale <n>           headless: the device scale (1.5, 2)
			  --screen <WxH>        headless: the virtual screen (1920x1080)
			  --culture <name>      de-DE...
			  --mcp, --mcp=<name>   turns MCP on (MAUINT_MCP)
			  --script <file>, --do "<command>", --shot <png>, --out <dir>, --stay, --timeout <s>
			                        runs a script in the application (docs/MCP.md, Scripts)
			  -e NAME=value         an environment variable
			  -c <configuration>    the configuration a project is built with (Debug)
			  -v                    verbose

			Examples:
			  maui-nt run --theme Material.Dark samples/MauiNtGallery
			  maui-nt run --platform headless --do "click Save" --shot saved.png App.dll
			  maui-nt check bin/Release/net10.0/App.dll
			  claude mcp add maui-nt -- maui-nt mcp
			""");
		return 0;
	}
}

/// <summary>A failure the runner reports in one line (exit code 2).</summary>
internal sealed class RunnerException(string message) : Exception(message);

/// <summary>The exit codes of maui-nt (docs/RUNNER.md); the application's own exit code otherwise.</summary>
internal static class ExitCodes
{
	/// <summary>Wrong command line.</summary>
	public const int Usage = 2;

	/// <summary>A step of a script (maui-nt mcp run, --script, --do) failed.</summary>
	public const int ScriptFailed = 3;

	/// <summary>Something the machine lacks: a .NET runtime, a display, a free port.</summary>
	public const int Environment = 125;

	/// <summary>The application is of a kind maui-nt does not run (not built on MAUI NT, a platform-specific build).</summary>
	public const int CannotRun = 126;

	/// <summary>The application was not found.</summary>
	public const int NotFound = 127;
}
