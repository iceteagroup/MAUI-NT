// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Reflection;
using System.Text.Json;
using MauiNt.Platform;
using MauiNt.Platform.Headless;
using MauiNt.Platform.Windowing;
using MauiNt.Testing;

namespace Monkey;

static class Program
{
	[STAThread]
	static int Main(string[] args) => MonkeyDriver.Run(args, new MauiStack());
}

sealed class App : Application
{
	protected override Window CreateWindow(IActivationState? activationState) => new(new ContentPage { Content = new Label { Text = "Monkey" } });
}

/// <summary>Every public view of Controls, MauiNt.Modern and MauiNt.Suite with a parameterless constructor, on the headless platform.</summary>
sealed class MauiStack : IMonkeyStack
{
	static readonly string[] s_texts = ["a", "Hello world", "12", "-3.5", " ", "\u00e9\u00df", "\ud83d\ude00", "\u05e9\u05dc\u05d5\u05dd", "x\u0301", "(", "\"", "0000000000"];

	// Windows virtual key codes.
	static readonly (int Key, KeyModifiers Modifiers, string Name)[] s_keys =
	[
		(0x09, 0, "Tab"), (0x09, KeyModifiers.Shift, "Shift+Tab"), (0x0D, 0, "Enter"), (0x1B, 0, "Escape"), (0x20, 0, "Space"), (0x08, 0, "Backspace"), (0x2E, 0, "Delete"),
		(0x25, 0, "Left"), (0x27, 0, "Right"), (0x26, 0, "Up"), (0x28, 0, "Down"), (0x24, 0, "Home"), (0x23, 0, "End"), (0x21, 0, "PageUp"), (0x22, 0, "PageDown"),
		(0x41, KeyModifiers.Control, "Ctrl+A"), (0x43, KeyModifiers.Control, "Ctrl+C"), (0x56, KeyModifiers.Control, "Ctrl+V"), (0x58, KeyModifiers.Control, "Ctrl+X"),
		(0x5A, KeyModifiers.Control, "Ctrl+Z"), (0x24, KeyModifiers.Control, "Ctrl+Home"), (0x23, KeyModifiers.Control, "Ctrl+End"), (0x25, KeyModifiers.Shift, "Shift+Left"),
		(0x28, KeyModifiers.Shift, "Shift+Down"), (0x28, KeyModifiers.Alt, "Alt+Down"), (0x73, 0, "F4"),
	];

	HeadlessApp? _app;
	Window? _window;
	Grid? _host;
	View? _control;

	public string[] Namespaces => ["Microsoft.Maui.", "MauiNt.", "System.Drawing."];

	public IEnumerable<string> Targets() => Assemblies().SelectMany(a => a.GetExportedTypes())
		.Where(t => typeof(View).IsAssignableFrom(t) && !t.IsAbstract && !t.ContainsGenericParameters && t.GetConstructor(Type.EmptyTypes) is not null
			// Base classes without a handler of their own.
			&& t.Name is not ("GroupableItemsView" or "SelectableItemsView" or "StructuredItemsView" or "ReorderableItemsView")
			&& t.Namespace?.Contains("Compatibility", StringComparison.Ordinal) != true && t.GetCustomAttribute<ObsoleteAttribute>() is null)
		.Select(t => t.FullName!).Distinct();

	static Assembly[] Assemblies() => [typeof(View).Assembly, Assembly.Load("MauiNt.Modern"), typeof(MauiNt.Suite.TreeView).Assembly];

	static HeadlessPlatform Platform => (HeadlessPlatform)PlatformServices.Current;

	public void Start() => _app = HeadlessApp.Start(() => MauiApp.CreateBuilder().UseMauiApp<App>().Build());

	public object Open(string target, Random random)
	{
		var control = (View)Activator.CreateInstance(Assemblies().Select(a => a.GetType(target)).First(t => t is not null)!)!;
		_control = control;
		Fill(control);
		control.Margin = new Thickness(20, 20, 20, 60);
		_host = new Grid { Children = { new Button { Text = "Other", VerticalOptions = LayoutOptions.End }, control } };
		_window = _app!.Show(new ContentPage { Content = _host });
		return control;
	}

	public void Act(Random random, Action<string> describe)
	{
		HeadlessWindow[] windows = [.. Platform.HeadlessWindows.Windows.Where(w => w.IsVisible).Skip(1)];
		if (windows.Length == 0)
		{
			describe("nothing (the window is closed)");
			return;
		}

		// The first window is the app's own. The last one is a popup when one is open.
		var window = random.Next(4) == 0 ? windows[random.Next(windows.Length)] : windows[^1];
		var point = PointIn(window, random);
		var choice = random.Next(100);
		if (choice < 34)
		{
			var button = random.Next(5) == 0 ? PointerButton.Right : PointerButton.Left;
			var twice = random.Next(6) == 0;
			describe($"click {button} x{(twice ? 2 : 1)} at {point.X:0},{point.Y:0} of {window.Kind}");
			window.MouseMove(point.X, point.Y);
			if (twice)
				window.DoubleClick(point.X, point.Y);
			else
				window.Click(point.X, point.Y, button);
		}
		else if (choice < 42)
		{
			var to = PointIn(window, random);
			describe($"drag {point.X:0},{point.Y:0} to {to.X:0},{to.Y:0} of {window.Kind}");
			window.Drag(point.X, point.Y, to.X, to.Y, 5);
		}
		else if (choice < 48)
		{
			var notches = random.Next(-3, 4);
			describe($"wheel {notches} at {point.X:0},{point.Y:0}");
			window.Wheel(point.X, point.Y, notches);
		}
		else if (choice < 68)
		{
			var (key, modifiers, name) = s_keys[random.Next(s_keys.Length)];
			describe($"key {name}");
			window.Key(key, modifiers);
		}
		else if (choice < 78)
		{
			var text = s_texts[random.Next(s_texts.Length)];
			describe($"type {JsonSerializer.Serialize(text)}");
			window.Type(text);
		}
		else if (choice < 83)
		{
			var (width, height) = (random.Next(0, 460), random.Next(0, 320));
			describe($"resize {width}x{height}");
			_control!.WidthRequest = width;
			_control.HeightRequest = height;
		}
		else if (choice < 97)
		{
			SetProperty(random, describe);
		}
		else
		{
			describe("reparent (remove from the page and add again)");
			_host!.Children.Remove(_control!);
			_app!.DoEvents();
			_host.Children.Add(_control!);
		}

		_app!.DoEvents();
		Pump(5);
	}

	public void Idle()
	{
		Pump(200);
	}

	// DoEvents runs what is posted; frames and animations are timers of the loop, which only a wait lets through.
	void Pump(int milliseconds)
	{
		var watch = System.Diagnostics.Stopwatch.StartNew();
		_app!.WaitUntil(() => watch.ElapsedMilliseconds >= milliseconds);
	}

	public void Close()
	{
		// Closes the window Show opened; the app keeps running, a later Start joins it.
		_app!.Dispose();
		_app = HeadlessApp.Start(() => throw new InvalidOperationException("The app runs already."));
		_window = null;
		_host = null;
		_control = null;
	}

	Point PointIn(HeadlessWindow window, Random random)
	{
		var scale = window.Scale;
		var area = new Rect(0, 0, Math.Max(1, window.ClientSize.Width / scale), Math.Max(1, window.ClientSize.Height / scale));
		if (random.Next(5) != 0 && _control is { Width: > 0, Height: > 0 } && window.Owner is null)
		{
			var control = new Rect(_host!.X + _control.X, _host.Y + _control.Y, _control.Width, _control.Height).Intersect(area);
			area = control is { Width: > 0, Height: > 0 } ? control : area;
		}

		return new Point((area.X + random.NextDouble() * area.Width) * scale, (area.Y + random.NextDouble() * area.Height) * scale);
	}

	// What a property editor can change: a value an application may set at any time.
	void SetProperty(Random random, Action<string> describe)
	{
		PropertyInfo[] properties = [.. _control!.GetType().GetProperties().OrderBy(p => p.Name, StringComparer.Ordinal)
			.Where(p => p.SetMethod?.IsPublic == true && p.GetIndexParameters().Length == 0
				&& (p.PropertyType == typeof(bool) || p.PropertyType == typeof(int) || p.PropertyType == typeof(double) || p.PropertyType.IsEnum || p.PropertyType == typeof(string) || p.PropertyType == typeof(Thickness))
				&& p.Name is not ("IsVisible" or "AutomationId" or "StyleId" or "ClassId" or "IsPlatformEnabled" or "IsPlatformStateConsistent" or "IsInPlatformLayout" or "Batched" or "DisableLayout"
					// A format that .NET refuses throws when it is used, as documented.
					or "Format" or "StringFormat"))];
		var property = properties[random.Next(properties.Length)];
		var type = property.PropertyType;
		var value = type == typeof(bool) ? random.Next(2) == 0
			: type == typeof(int) ? new[] { 0, 1, 2, 5, 24, 100, -1 }[random.Next(7)]
			: type == typeof(double) ? new[] { 0, 0.5, 1, 12, 100, 1000, -1 }[random.Next(7)]
			: type == typeof(string) ? s_texts[random.Next(s_texts.Length)]
			: type == typeof(Thickness) ? new Thickness(random.Next(0, 20))
			: Enum.GetValues(type).GetValue(random.Next(Enum.GetValues(type).Length))!;
		describe($"set {property.Name} = {value}");
		try
		{
			property.SetValue(_control, value);
		}
		catch (TargetInvocationException e) when (e.InnerException is ArgumentException or InvalidOperationException or NotSupportedException or FormatException)
		{
			// The setter refused the value, as documented for many. What it does later, when drawn or clicked, counts.
		}
	}

	// Content by convention, so that new controls get some without a change here.
	static void Fill(View control)
	{
		string[] rows = [.. Enumerable.Range(0, 30).Select(i => $"Item {i}")];
		try
		{
			switch (control)
			{
				case ItemsView items:
					items.ItemsSource = rows;
					break;
				case MauiNt.Suite.TreeView tree:
					// Nodes, not items: a flat list would have nothing to expand.
					for (var i = 0; i < 8; i++)
						tree.Nodes.Add(new MauiNt.Suite.TreeNode($"Node {i}", new MauiNt.Suite.TreeNode("Child 1"), new MauiNt.Suite.TreeNode("Child 2")));
					return;
				case Picker picker:
					foreach (var row in rows)
						picker.Items.Add(row);
					break;
				case Layout layout:
					layout.Children.Add(new Label { Text = "Inside" });
					layout.Children.Add(new Entry { Text = "Sample text" });
					break;
				case ContentView content when content.Content is null:
					content.Content = new Entry { Text = "Sample text" };
					break;
				case Border border:
					border.Content = new Label { Text = "Inside" };
					break;
				case ScrollView scroll:
					scroll.Content = new Label { Text = string.Join("\n", rows) };
					break;
				case InputView input:
					input.Text = "Sample text";
					break;
				case Label label:
					label.Text = "Sample text";
					break;
				case Button button:
					button.Text = "Sample text";
					break;
			}

			if (control is not ItemsView && control.GetType().GetProperty("ItemsSource", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly) is { CanWrite: true } source
				&& source.PropertyType.IsAssignableFrom(typeof(string[])))
				source.SetValue(control, rows);
		}
		catch (Exception e) when (e is InvalidOperationException or ArgumentException or NotSupportedException or TargetInvocationException)
		{
			// Content of a type of its own: the control stays empty.
		}
	}
}
