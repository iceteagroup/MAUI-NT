// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace PhotoEditor;

/// <summary>The desktop's entry point (MauiNtGenerateEntryPoint=false): it opens a picture of the command line, or runs the checks.</summary>
static class Program
{
	static void Main(string[] args)
	{
		if (args.Contains("--check"))
		{
			Environment.SetEnvironmentVariable("MAUINT_PLATFORM", "headless");
			Environment.Exit(Checks.Run());
		}
		if (args is [var picture] && File.Exists(picture))
			App.Picture = File.ReadAllBytes(picture);
		MauiNt.MauiNtHost.Run(MauiProgram.CreateMauiApp, args);
	}
}
