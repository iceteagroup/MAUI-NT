// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace PhotoEditor;

static class Checks
{
	public static int Run()
	{
		var failed = 0;
		var total = 0;
		void Check(string name, Func<bool> check)
		{
			total++;
			string? error = null;
			try { if (!check()) error = "not as expected"; }
			catch (Exception e) { error = e.ToString(); }
			if (error is not null) failed++;
			Console.WriteLine($"{(error is null ? "ok  " : "FAIL")} {name}{(error is null ? "" : ": " + error)}");
		}
		EngineChecks.Run(Check);
		EditorChecks.Run(Check);
		Console.WriteLine($"{total - failed} of {total} checks passed");
		return failed == 0 ? 0 : 1;
	}
}
