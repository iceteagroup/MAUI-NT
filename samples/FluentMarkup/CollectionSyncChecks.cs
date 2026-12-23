// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Collections.ObjectModel;
using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>A CollectionView reads a collection within the lock of BindingBase.EnableCollectionSynchronization (dotnet/maui#29671).</summary>
static class CollectionSyncChecks
{
	/// <summary>Says whether it was read without the lock.</summary>
	sealed class GuardedCollection(object gate) : ObservableCollection<string>, IEnumerable
	{
		public bool ReadUnlocked { get; private set; }

		IEnumerator IEnumerable.GetEnumerator()
		{
			ReadUnlocked |= !Monitor.IsEntered(gate);
			return GetEnumerator();
		}
	}

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var gate = new object();
		var reads = 0;
		GuardedCollection Create(params string[] items)
		{
			var collection = new GuardedCollection(gate);
			foreach (var item in items)
				collection.Add(item);
			BindingBase.EnableCollectionSynchronization(collection, gate, (_, context, access, write) =>
			{
				if (!write)
					reads++;
				lock (context)
					access();
			});
			return collection;
		}

		var flat = Create("A", "B");
		var list = new CollectionView { ItemsSource = flat };
		var window = Show(app, list);
		check("a synchronized collection is read within its lock", reads > 0 && !flat.ReadUnlocked && Texts(list).SequenceEqual(["A", "B"]));

		var worker = new Thread(() =>
		{
			for (var i = 0; i < 2000; i++)
			{
				lock (gate)
				{
					flat.Insert(0, "N" + i);
					if (flat.Count > 5)
						flat.RemoveAt(5);
				}
			}
		});
		worker.Start();
		while (worker.IsAlive)
			app.DoEvents();
		worker.Join();
		var shown = Until(app, () => Texts(list).SequenceEqual(flat));
		check("changes from another thread are shown", shown && !flat.ReadUnlocked && flat[0] == "N1999");
		Close(app, window);

		var first = Create("A1", "A2");
		var second = Create("B1");
		var grouped = new CollectionView { IsGrouped = true, ItemsSource = new[] { first, second } };
		window = Show(app, grouped);
		check("a synchronized group is read within its lock", !first.ReadUnlocked && !second.ReadUnlocked && Texts(grouped).SequenceEqual(["A1", "A2", "B1"]));
		Close(app, window);
	}

	// The labels in view, from top to bottom.
	static IEnumerable<string> Texts(CollectionView list) => list.GetVisualTreeDescendants().OfType<Label>()
		.Select(label => (label.Text, Node: (Microsoft.Maui.Platform.MauiGraphics.MgView)label.Handler!.PlatformView!))
		.Where(label => label.Node.Parent?.Parent is not null)
		.OrderBy(label => label.Node.Parent!.Frame.Top)
		.Select(label => label.Text)
		.ToList();

	static bool Until(HeadlessApp app, Func<bool> condition)
	{
		try
		{
			app.WaitUntil(condition);
			return true;
		}
		catch (TimeoutException)
		{
			return false;
		}
	}

	static Window Show(HeadlessApp app, View content)
	{
		var window = app.Show(new ContentPage { Content = content });
		app.DoEvents();
		return window;
	}

	static void Close(HeadlessApp app, Window window)
	{
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}
}
