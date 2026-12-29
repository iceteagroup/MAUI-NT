// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.CompilerServices;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>A window that closes while a text field in it has the focus leaves nothing in memory: its caret stops blinking.</summary>
static class ClosedFocusMemoryChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		Check("Entry", () => new Entry { Text = "Text" });
		Check("Editor", () => new Editor { Text = "Text" });
		Check("SearchBar", () => new SearchBar { Text = "Text" });

		void Check(string name, Func<View> create)
		{
			// The last closed window may stay until the next one: two of three must be gone.
			WeakReference[] closed = [FocusAndClose(create), FocusAndClose(create), FocusAndClose(create)];
			for (var i = 0; i < 10 && closed.Count(r => r.IsAlive) > 1; i++)
			{
				var watch = System.Diagnostics.Stopwatch.StartNew();
				app.WaitUntil(() => watch.ElapsedMilliseconds > 100);
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GC.Collect();
			}
			check($"closing a window with the focus in its {name} frees it", closed.Count(r => r.IsAlive) <= 1);
		}
	}

	// Its own frame: no local keeps the view alive. Its own HeadlessApp: one holds the windows it showed until it is disposed.
	[MethodImpl(MethodImplOptions.NoInlining)]
	static WeakReference FocusAndClose(Func<View> create)
	{
		var view = create();
		using var app = HeadlessApp.Start(Program.CreateMauiApp);
		app.Show(new ContentPage { Content = new Grid { Children = { view } } });
		app.Type(view, "a");
		return new WeakReference(view);
	}
}
