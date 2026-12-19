// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MauiNt.Runner;

/// <summary>What a path names.</summary>
internal enum AppKind
{
	/// <summary>A framework-dependent .NET application: what maui-nt runs.</summary>
	FrameworkDependent,

	/// <summary>The file or folder does not exist.</summary>
	NotFound,

	/// <summary>A folder without an application (or with several), or a file that is no .NET application.</summary>
	NoApplication,

	/// <summary>A project that did not build.</summary>
	BuildFailed,
}

/// <summary>An application as maui-nt found it.</summary>
internal sealed class AppTarget
{
	public required string Input { get; init; }

	public AppKind Kind { get; set; }

	/// <summary>The assembly <c>dotnet</c> runs.</summary>
	public string? EntryAssembly { get; set; }

	/// <summary>Why it cannot be run.</summary>
	public string? Problem { get; set; }
}

/// <summary>
/// Finds the application a path names (App.dll, its apphost, its folder, or its project, which is built first) and
/// inspects it without running it (<c>maui-nt check</c>): the frameworks and libraries it was built with, the NT
/// backends it carries, and what will not run on MAUI NT (platform-specific builds, native bindings).
/// </summary>
internal static class AppInspector
{
	/// <summary>The application <paramref name="given"/> names. A project is built (Debug, or <paramref name="configuration"/>).</summary>
	public static AppTarget Resolve(string given, string? configuration)
	{
		var target = new AppTarget { Input = given };
		var full = Path.GetFullPath(given);
		if (Directory.Exists(full))
		{
			var projects = Directory.GetFiles(full, "*.csproj");
			var configs = Directory.GetFiles(full, "*.runtimeconfig.json");
			if (configs.Length == 0 && projects.Length == 1)
				return Resolve(projects[0], configuration);
			var candidates = configs.Select(c => Path.Combine(full, Path.GetFileName(c)[..^".runtimeconfig.json".Length] + ".dll")).Where(File.Exists).ToList();
			var nt = candidates.Where(c => File.Exists(Path.Combine(full, "MauiNt.dll"))).ToList();
			if (candidates.Count == 1 || nt.Count == 1)
			{
				target.Kind = AppKind.FrameworkDependent;
				target.EntryAssembly = candidates.Count == 1 ? candidates[0] : nt[0];
				return target;
			}
			target.Kind = AppKind.NoApplication;
			target.Problem = candidates.Count == 0
				? $"{given}: no application in this folder (no *.runtimeconfig.json with its assembly)"
				: $"{given}: several applications in this folder ({string.Join(", ", candidates.Select(Path.GetFileName))}): name one";
			return target;
		}

		if (!File.Exists(full))
		{
			target.Kind = AppKind.NotFound;
			target.Problem = $"{given} does not exist";
			return target;
		}

		if (full.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
			return Build(target, full, configuration);

		// App.dll, or its apphost (App, App.exe).
		var assembly = full.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? full : Path.ChangeExtension(full, ".dll");
		if (!File.Exists(assembly) || !File.Exists(Path.ChangeExtension(assembly, ".runtimeconfig.json")))
		{
			target.Kind = AppKind.NoApplication;
			target.Problem = $"{given} is no framework-dependent .NET application (no {Path.GetFileNameWithoutExtension(assembly)}.runtimeconfig.json next to it)";
			return target;
		}
		target.Kind = AppKind.FrameworkDependent;
		target.EntryAssembly = assembly;
		return target;
	}

	/// <summary>Builds a project and finds its output.</summary>
	static AppTarget Build(AppTarget target, string project, string? configuration)
	{
		configuration ??= "Debug";
		var dotnet = Mcp.McpLauncher.DotnetHost();
		Console.Error.WriteLine($"maui-nt: building {Path.GetFileName(project)} ({configuration})");
		var build = Process.Start(new ProcessStartInfo(dotnet, ["build", project, "-c", configuration, "-nologo", "-v", "q"]) { UseShellExecute = false })!;
		build.WaitForExit();
		if (build.ExitCode != 0)
		{
			target.Kind = AppKind.BuildFailed;
			target.Problem = $"{Path.GetFileName(project)} did not build (exit code {build.ExitCode})";
			return target;
		}
		var query = new ProcessStartInfo(dotnet, ["msbuild", project, "-getProperty:TargetPath", "-p:Configuration=" + configuration, "-nologo"])
		{
			UseShellExecute = false,
			RedirectStandardOutput = true,
		};
		using var process = Process.Start(query)!;
		var path = process.StandardOutput.ReadToEnd().Trim();
		process.WaitForExit();
		if (string.IsNullOrEmpty(path) || !File.Exists(path))
		{
			target.Kind = AppKind.NoApplication;
			target.Problem = $"{Path.GetFileName(project)} built, but its output was not found ({path})";
			return target;
		}
		target.Kind = AppKind.FrameworkDependent;
		target.EntryAssembly = path;
		return target;
	}

	// ---------------------------------------------------------------------------------------------------------
	// maui-nt check
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>A finding: info, warning (it may not work), error (it will not run).</summary>
	internal sealed record Finding(string Level, string Text);

	/// <summary>What <c>maui-nt check</c> reports about an application.</summary>
	internal static (JsonObject Report, List<Finding> Findings) Check(string assembly)
	{
		var folder = Path.GetDirectoryName(assembly)!;
		var findings = new List<Finding>();
		var report = new JsonObject { ["application"] = Path.GetFileNameWithoutExtension(assembly), ["assembly"] = assembly };

		// The framework it runs on.
		try
		{
			var config = JsonNode.Parse(File.ReadAllText(Path.ChangeExtension(assembly, ".runtimeconfig.json")))?["runtimeOptions"];
			var frameworks = (config?["frameworks"] as JsonArray)?.Select(f => $"{f?["name"]} {f?["version"]}").ToList()
				?? (config?["framework"] is { } single ? [$"{single["name"]} {single["version"]}"] : []);
			report["frameworks"] = new JsonArray([.. frameworks.Select(f => (JsonNode)f)]);
			if (frameworks.Any(f => f.StartsWith("Microsoft.WindowsDesktop.App", StringComparison.Ordinal)))
				findings.Add(new("warning", "it asks for Microsoft.WindowsDesktop.App (the Windows desktop frameworks): MAUI NT does not provide it"));
		}
		catch (Exception ex) when (ex is IOException or JsonException)
		{
			findings.Add(new("error", "no readable runtimeconfig.json: it is no framework-dependent application"));
		}

		// MAUI NT and its parts.
		string? Version(string file)
		{
			var path = Path.Combine(folder, file);
			return File.Exists(path) ? FileVersionInfo.GetVersionInfo(path).ProductVersion ?? "?" : null;
		}

		var host = Version("MauiNt.dll");
		report["maui_nt"] = host;
		if (host is null)
			findings.Add(new("error", "MauiNt.dll is not next to it: it is not built on MAUI NT (UseMauiNt). Build it with the MAUI-NT SDK"));
		report["maui"] = Version("Microsoft.Maui.Controls.dll");
		var backends = new[] { "X11", "Wayland", "Windows", "MacOS", "Sdl", "Remote", "Android", "iOS", "Browser" }
			.Where(b => File.Exists(Path.Combine(folder, $"MauiNt.Platform.{b}.dll"))).Prepend("Headless").ToList();
		report["backends"] = new JsonArray([.. backends.Select(b => (JsonNode)b)]);
		report["themes"] = File.Exists(Path.Combine(folder, "MauiNt.Themes.dll"));
		report["modern_controls"] = File.Exists(Path.Combine(folder, "MauiNt.Modern.dll"));
		report["renderer"] = File.Exists(Path.Combine(folder, "System.Drawing.Managed.dll")) || Directory.GetFiles(folder, "SystemDrawing*.dll").Length > 0 ? "SDM" : null;

		// What it references and calls.
		var references = new SortedSet<string>(StringComparer.Ordinal);
		var natives = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
		var mcp = false;
		foreach (var file in Directory.GetFiles(folder, "*.dll"))
		{
			try
			{
				using var stream = File.OpenRead(file);
				using var pe = new PEReader(stream);
				if (!pe.HasMetadata)
					continue;
				var metadata = pe.GetMetadataReader();
				var isApp = Path.GetFullPath(file) == Path.GetFullPath(assembly);
				foreach (var handle in metadata.AssemblyReferences)
				{
					var name = metadata.GetString(metadata.GetAssemblyReference(handle).Name);
					if (isApp)
						references.Add(name);
					if (name is "Mono.Android" or "Microsoft.iOS" or "Microsoft.MacCatalyst" or "Microsoft.Windows.SDK.NET" or "Microsoft.WinUI" or "Xamarin.iOS" or "Xamarin.Android")
						findings.Add(new("error", $"{Path.GetFileName(file)} references {name}: a platform-specific build (net*-android, -ios, -windows): build it for net10.0, MAUI NT draws every platform itself"));
				}
				if (isApp)
				{
					foreach (var typeHandle in metadata.TypeReferences)
					{
						if (metadata.GetString(metadata.GetTypeReference(typeHandle).Name) is "McpOptions" or "ApplicationMcpExtensions")
							mcp = true;
					}
				}
				foreach (var methodHandle in metadata.MethodDefinitions)
				{
					var method = metadata.GetMethodDefinition(methodHandle);
					var import = method.GetImport();
					if (import.Module.IsNil)
						continue;
					natives.Add(metadata.GetString(metadata.GetModuleReference(import.Module).Name) + $" ({Path.GetFileName(file)})");
				}
			}
			catch (Exception ex) when (ex is BadImageFormatException or IOException or InvalidOperationException)
			{
			}
		}
		report["references"] = new JsonArray([.. references.Select(r => (JsonNode)r)]);
		report["mcp"] = mcp ? "Application.EnableMcp" : "MAUINT_MCP=1 turns it on";
		var windowsOnly = natives.Where(n => n.StartsWith("user32", StringComparison.OrdinalIgnoreCase) || n.StartsWith("gdi32", StringComparison.OrdinalIgnoreCase) || n.StartsWith("dwmapi", StringComparison.OrdinalIgnoreCase)).ToList();
		var appNatives = natives.Where(n => !n.Contains("(MauiNt.", StringComparison.Ordinal) && !n.Contains("(System.", StringComparison.Ordinal) && !n.Contains("(MauiNt", StringComparison.Ordinal) && !n.Contains("(Microsoft.", StringComparison.Ordinal)).ToList();
		report["native_libraries"] = new JsonArray([.. appNatives.Select(n => (JsonNode)n)]);
		foreach (var native in appNatives.Where(windowsOnly.Contains))
			findings.Add(new("warning", $"calls the Windows library {native}: it works on Windows only"));
		if (findings.All(f => f.Level != "error"))
			findings.Insert(0, new("ok", $"runs on MAUI NT {host} with the {string.Join(", ", backends)} backends"));
		return (report, findings);
	}
}
