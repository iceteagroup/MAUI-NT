// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.CompilerServices;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;

namespace FluentMarkup;

/// <summary>A window that closed leaves nothing in memory: the modern controls follow the theme without being held by it.</summary>
static class ClosedViewMemoryChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		Check("a view drawn by its own code (MeterBar)", () => new MeterBar());
		Check("a markup view (MarkdownView)", () => new MarkdownView { Text = "**Text**" });
		Check("a chat box", () => new ChatBox());
		Check("a tree view", () => new MauiNt.Suite.TreeView { ItemsSource = new[] { "one", "two" } });
		Check("a tree grid", Table);
		TextSize();

		void Check(string name, Func<View> create)
		{
			// The last closed window may stay until the next one: two of three must be gone.
			WeakReference[] closed = [ShowAndClose(create), ShowAndClose(create), ShowAndClose(create)];
			for (var i = 0; i < 10 && closed.Count(r => r.IsAlive) > 1; i++)
			{
				var watch = System.Diagnostics.Stopwatch.StartNew();
				app.WaitUntil(() => watch.ElapsedMilliseconds > 100);
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GC.Collect();
			}
			check($"closing a window frees {name}", closed.Count(r => r.IsAlive) <= 1);
		}

		void TextSize()
		{
			var grid = Table();
			var window = app.Show(new ContentPage { Content = grid });
			app.Screenshot(window);
			var before = grid.GetRowBounds(grid.Rows[1]).Height;
			try
			{
				MgAccessibilitySettings.TextScale = 3;
				app.Screenshot(window);
				check("the rows of a tree grid follow the text size of the system", grid.GetRowBounds(grid.Rows[1]).Height > before + 10);
			}
			finally
			{
				MgAccessibilitySettings.TextScale = 1;
			}
			app.Application.CloseWindow(window);
			app.DoEvents();
		}
	}

	static MauiNt.Suite.TreeDataGrid Table()
	{
		var grid = new MauiNt.Suite.TreeDataGrid { ItemsSource = new[] { "one", "two" } };
		grid.Columns.AddText("Text", ".");
		return grid;
	}

	// Its own frame: no local keeps the view alive. Its own HeadlessApp: one holds the windows it showed until it is disposed.
	[MethodImpl(MethodImplOptions.NoInlining)]
	static WeakReference ShowAndClose(Func<View> create)
	{
		var view = create();
		using var app = HeadlessApp.Start(Program.CreateMauiApp);
		app.Show(new ContentPage { Content = new Grid { Children = { view } } });
		return new WeakReference(view);
	}
}
