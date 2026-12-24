// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.
//
// Reads and drives samples/HelloMauiNt through UI Automation's client interfaces, as Narrator and NVDA do: the tree, control
// types, names, values, places, focus, actions, text and its editing, and the events they produce.
//
// Usage: UiaCheck <HelloMauiNt.exe>. It runs on Windows, and under Wine as far as Wine has UI Automation: what Wine doesn't
// implement is skipped and listed. On Windows everything has to be there.
//        UiaCheck --inside <HelloMauiNt.exe>: inside the application, without a client (Providers.cs).

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UiaCheck;

const int RuntimeId = 30000, ControlType = 30003, Name = 30005, HasKeyboardFocus = 30008, IsEnabled = 30010, FrameworkId = 30024, ValueValue = 30045,
	RangeValueValue = 30047, IsSelected = 30079, ToggleState = 30086, PositionInSet = 30152, SizeOfSet = 30153;
const int Button = 50000, CheckBox = 50002, Edit = 50004, ProgressBar = 50012, RadioButton = 50013, Slider = 50015, Window = 50032;
const int InvokePattern = 10000, ValuePattern = 10002, RangeValuePattern = 10003, SelectionItemPattern = 10010, TextPattern = 10014, TogglePattern = 10015;
const int FocusChanged = 20005, StructureChanged = 20002, TextChanged = 20015, TextSelectionChanged = 20014;
const int Character = 0, Word = 2, Document = 6;

var wine = NativeLibrary.TryGetExport(NativeLibrary.Load("ntdll.dll"), "wine_get_version", out _);
var failures = new List<string>();
var skipped = new List<string>();

var inside = args[0] == "--inside";
var start = new ProcessStartInfo(args[^1]) { UseShellExecute = false };
if (inside)
{
	start.Environment["DOTNET_STARTUP_HOOKS"] = Path.Combine(AppContext.BaseDirectory, "UiaCheck.dll");
	start.Environment["UIACHECK_INSIDE"] = "1";
}
using var process = Process.Start(start)!;
if (inside)
{
	process.WaitForExit();
	return process.ExitCode;
}

try
{
	Run();
}
catch (Exception ex)
{
	Check(false, "the check itself: " + ex);
}
finally
{
	process.Kill();
}

if (skipped.Count > 0)
	Console.WriteLine($"NOT TESTED, missing in Wine ({skipped.Count}): " + string.Join("; ", skipped));
Console.WriteLine("RESULT: " + (failures.Count == 0 ? "PASS" : $"FAIL ({failures.Count}): " + string.Join("; ", failures)));
return failures.Count == 0 ? 0 : 1;

void Check(bool condition, string message)
{
	Console.WriteLine((condition ? "ok   " : "FAIL ") + message);
	if (!condition)
		failures.Add(message);
}

// Something Wine may not have: E_NOTIMPL, a missing interface or a pattern that is never there.
void Try(string what, Action action)
{
	try
	{
		action();
	}
	catch (Exception ex) when (wine && ex is NotImplementedException or InvalidCastException or MissingInWineException)
	{
		Console.WriteLine($"skip {what}: {ex.Message}");
		skipped.Add(what);
	}
	catch (Exception ex)
	{
		Check(false, $"{what}: {ex.GetType().Name} 0x{ex.HResult:X8} {ex.Message}");
	}
}

static bool Until(Func<bool> condition, double seconds = 5)
{
	for (var end = Stopwatch.StartNew(); end.Elapsed.TotalSeconds < seconds; Thread.Sleep(20))
	{
		if (condition())
			return true;
	}
	return condition();
}

void Run()
{
	nint hwnd = 0;
	Check(Until(() => (hwnd = Native.WindowOf(process.Id, "Hello, MAUI NT")) != 0, 60), "the application's window");
	if (hwnd == 0)
		return;
	var automation = (IUIAutomation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("e22ad333-b25f-460c-83d0-0581107395c9"))!)!;
	var any = automation.CreateTrueCondition();

	// The page is drawn a moment after the window opens.
	var root = automation.ElementFromHandle(hwnd);
	var nodes = new List<Node>();
	Check(Until(() => (nodes = ReadTree(any, root)).Any(n => n.Name == "Greet"), 30), "the page's elements");
	foreach (var node in nodes)
		Console.WriteLine($"{new string(' ', 2 * node.Depth)}{node.Type} '{node.Name}' {node.Bounds}");

	Node Find(int type, string? name = null)
	{
		var node = nodes.Find(n => n.Type == type && (name is null || n.Name == name));
		Check(node is not null, $"element {type} {name}");
		return node ?? throw new InvalidOperationException("The check can't go on without it.");
	}

	T Pattern<T>(Node node, int pattern) where T : class
		=> node.Element.GetCurrentPattern(pattern) as T ?? throw (wine ? new MissingInWineException($"no pattern {pattern}") : new InvalidOperationException($"no pattern {pattern}"));

	// ── The tree ────────────────────────────────────────────────────────────

	var window = nodes[0];
	Check(window is { Type: Window, Name: "Hello, MAUI NT" } && Equals(root.GetCurrentPropertyValueEx(FrameworkId, true), "MAUI NT"), "the window");
	var button = Find(Button, "Greet");
	var (inner, outer) = (button.Bounds, window.Bounds);
	Check(inner.Right - inner.Left > 10 && inner.Bottom - inner.Top > 10 && outer.Left <= inner.Left && inner.Right <= outer.Right
		&& outer.Top <= inner.Top && inner.Bottom <= outer.Bottom, $"the button {inner} is inside the window {outer}");
	Try("runtime ids", () =>
	{
		if (wine && button.Id.Length == 0)
			throw new MissingInWineException("no runtime ids");
		Check(nodes.Skip(1).All(n => n.Id.Length > 0) && nodes.Select(n => string.Join('.', n.Id)).Distinct().Count() == nodes.Count, "every element has a runtime id of its own");
		Check(ReadTree(any, root).Select(n => string.Join('.', n.Id)).SequenceEqual(nodes.Select(n => string.Join('.', n.Id))), "runtime ids stay the same");
	});
	Try("comparing elements", () =>
	{
		var again = ReadTree(any, root);
		Check(automation.CompareElements(button.Element, again[nodes.IndexOf(button)].Element) && !automation.CompareElements(button.Element, again[1].Element), "an element equals itself only");
	});
	Try("walking backward", () =>
	{
		var walker = automation.GetRawViewWalker();
		var parent = walker.GetParentElement(button.Element);
		var children = Children(any, parent!);
		var backward = new List<IUIAutomationElement>();
		for (var child = walker.GetLastChildElement(parent!); child is not null; child = walker.GetPreviousSiblingElement(child))
			backward.Insert(0, child);
		Check(backward.Count == children.Count && backward.Zip(children).All(c => automation.CompareElements(c.First, c.Second)), "the children, forward and backward");
	});
	Try("the element at a point", () =>
	{
		Native.BringToTop(hwnd);
		var hit = automation.ElementFromPoint(new Point((inner.Left + inner.Right) / 2, (inner.Top + inner.Bottom) / 2));
		Check(automation.CompareElements(hit, button.Element), $"the button is found at its position ('{hit.GetCurrentPropertyValueEx(Name, true)}')");
	});

	// ── Events ──────────────────────────────────────────────────────────────

	const int subtree = 7;
	var events = new Events();
	Try("focus events", () => automation.AddFocusChangedEventHandler(0, events));
	Try("text events", () =>
	{
		automation.AddAutomationEventHandler(TextChanged, root, subtree, 0, events);
		automation.AddAutomationEventHandler(TextSelectionChanged, root, subtree, 0, events);
	});
	Try("property events", () => automation.AddPropertyChangedEventHandler(root, subtree, 0, events, [Name, ValueValue, ToggleState, RangeValueValue]));
	Try("structure events", () => automation.AddStructureChangedEventHandler(root, subtree, 0, events));

	void Saw(int kind, string name, string what)
	{
		if (Until(() => events.Seen.Any(e => e.Kind == kind && e.Name == name)) || !wine)
			Check(events.Seen.Any(e => e.Kind == kind && e.Name == name), what);
		else
		{
			Console.WriteLine($"skip {what}: no such event");
			skipped.Add(what);
		}
	}

	// ── Focus and text ──────────────────────────────────────────────────────

	var entry = Find(Edit);
	object? EntryValue() => entry.Element.GetCurrentPropertyValueEx(ValueValue, true);
	Try("the focus", () =>
	{
		entry.Element.SetFocus();
		Check(Until(() => Equals(entry.Element.GetCurrentPropertyValueEx(HasKeyboardFocus, true), true)), "the entry takes the focus");
		Saw(FocusChanged, entry.Name, "focus event");
	});
	Try("the focused element", () => Check(automation.CompareElements(automation.GetFocusedElement(), entry.Element), "the entry is the focused element"));
	Try("the entry's value", () =>
	{
		var value = Pattern<IUIAutomationValuePattern>(entry, ValuePattern);
		Check(Equals(EntryValue(), "Luca"), $"entry value ({EntryValue()})");
		value.SetValue("Zoë 😀 Smith");
		Check(Until(() => Equals(EntryValue(), "Zoë 😀 Smith")), $"entry value replaced ({EntryValue()})");
		Saw(TextChanged, entry.Name, "text event");
		Saw(ValueValue, entry.Name, "value event");
	});
	Try("the entry's text", () =>
	{
		var text = Pattern<IUIAutomationTextPattern>(entry, TextPattern);
		var all = text.GetDocumentRange();
		Check(all.GetText(-1) == "Zoë 😀 Smith" && all.GetText(3) == "Zoë", "text of the entry");
		var words = new List<string>();
		var range = all.Clone();
		range.ExpandToEnclosingUnit(Word);
		do
			words.Add(range.GetText(-1));
		while (range.Move(Word, 1) == 1);
		Check(words.SequenceEqual(["Zoë ", "😀 ", "Smith"]), "words: " + string.Join('|', words));
		Check(range.Move(Character, -1) == -1 && range.GetText(-1) == " ", $"a character back ('{range.GetText(-1)}')");
		Check(range.Move(Character, -1) == -1 && range.GetText(-1) == "😀", $"an emoji is one character ('{range.GetText(-1)}')");
		var smith = all.FindText("smith", false, true);
		Check(smith?.GetText(-1) == "Smith", "found, whatever the case");
		var (first, last) = (range.GetBoundingRectangles(), smith!.GetBoundingRectangles());
		Check(first.Length == 4 && last.Length == 4 && first[2] > 1 && first[0] < last[0], $"places {string.Join(' ', first)} and {string.Join(' ', last)}");
		smith.Select();
		Check(Until(() => text.GetSelection() is { } s && s.GetLength() == 1 && s.GetElement(0).GetText(-1) == "Smith"), "selection");
		Saw(TextSelectionChanged, entry.Name, "selection event");
		range.ExpandToEnclosingUnit(Document);
		Check(range.GetText(-1) == "Zoë 😀 Smith", "the whole text");
	});

	// ── Actions: the application answers them as it does a click ────────────

	Try("a click", () =>
	{
		var name = EntryValue();
		Pattern<IUIAutomationInvokePattern>(button, InvokePattern).Invoke();
		var answer = $"Hello, {name}! Volume 65.";
		Check(Until(() => nodes.Any(n => Equals(n.Element.GetCurrentPropertyValueEx(Name, true), answer))), "the click changed the page");
		Saw(Name, answer, "name event");
	});
	Try("the switch", () =>
	{
		var toggle = nodes.Find(n => n.Type == Button && Equals(n.Element.GetCurrentPropertyValueEx(ToggleState, true), 1)) ?? throw new MissingInWineException("no toggle state");
		Pattern<IUIAutomationTogglePattern>(toggle, TogglePattern).Toggle();
		Check(Until(() => Equals(toggle.Element.GetCurrentPropertyValueEx(ToggleState, true), 0)), "the switch turned off");
		Saw(ToggleState, toggle.Name, "toggle event");
	});
	Check(Equals(Find(CheckBox).Element.GetCurrentPropertyValueEx(IsEnabled, true), true), "the check box is enabled");

	var (team, pro) = (Find(RadioButton, "Team"), Find(RadioButton, "Pro"));
	Check(Equals(team.Element.GetCurrentPropertyValueEx(PositionInSet, true), 3) && Equals(team.Element.GetCurrentPropertyValueEx(SizeOfSet, true), 3), "Team is 3 of 3");
	Try("the radio buttons", () =>
	{
		var select = Pattern<IUIAutomationSelectionItemPattern>(team, SelectionItemPattern);
		Check(Equals(pro.Element.GetCurrentPropertyValueEx(IsSelected, true), true) && Equals(team.Element.GetCurrentPropertyValueEx(IsSelected, true), false), "Pro is selected");
		select.Select();
		Check(Until(() => Equals(team.Element.GetCurrentPropertyValueEx(IsSelected, true), true) && Equals(pro.Element.GetCurrentPropertyValueEx(IsSelected, true), false)), "Team takes over");
	});
	var (slider, progress) = (Find(Slider), Find(ProgressBar));
	Try("the slider", () =>
	{
		var range = Pattern<IUIAutomationRangeValuePattern>(slider, RangeValuePattern);
		Check(Equals(slider.Element.GetCurrentPropertyValueEx(RangeValueValue, true), 65.0) && range.GetMaximum() == 100, "slider value");
		range.SetValue(20);
		Check(Until(() => Equals(slider.Element.GetCurrentPropertyValueEx(RangeValueValue, true), 20.0)), "slider set");
		Check(Until(() => progress.Element.GetCurrentPropertyValueEx(RangeValueValue, true) is double p && Math.Abs(p - 0.2) < 0.001), "the bound progress bar follows");
		Saw(RangeValueValue, slider.Name, "range value event");
	});
	Console.WriteLine($"events: {string.Join(", ", events.Seen.Select(e => $"{e.Kind} '{e.Name}'").Distinct())}");
	Console.WriteLine($"structure events: {events.Seen.Count(e => e.Kind == StructureChanged)}");
}

static int[] IdOf(IUIAutomationElement element)
{
	try
	{
		return element.GetCurrentPropertyValueEx(RuntimeId, true) as int[] ?? [];
	}
	catch (NotImplementedException)
	{
		return [];
	}
}

static List<IUIAutomationElement> Children(object condition, IUIAutomationElement parent)
{
	const int children = 2;
	var found = parent.FindAll(children, condition);
	return found is null ? [] : Enumerable.Range(0, found.GetLength()).Select(found.GetElement).ToList();
}

static List<Node> ReadTree(object condition, IUIAutomationElement root)
{
	var nodes = new List<Node>();
	void Read(IUIAutomationElement element, int depth)
	{
		// The window handle's own parts (the title bar) aren't the application's.
		if (depth > 0 && !Equals(element.GetCurrentPropertyValueEx(FrameworkId, true), "MAUI NT"))
			return;
		nodes.Add(new Node(element, depth, IdOf(element), element.GetCurrentPropertyValueEx(ControlType, true) as int? ?? 0,
			element.GetCurrentPropertyValueEx(Name, true) as string ?? "", element.GetBoundingRectangle()));
		foreach (var child in Children(condition, element))
			Read(child, depth + 1);
	}
	Read(root, 0);
	return nodes;
}

sealed class MissingInWineException(string message) : Exception(message);

sealed record Node(IUIAutomationElement Element, int Depth, int[] Id, int Type, string Name, Rectangle Bounds);

/// <summary>Remembers the events: the event's or the property's number and the element's name.</summary>
sealed class Events : IUIAutomationFocusChangedEventHandler, IUIAutomationEventHandler, IUIAutomationPropertyChangedEventHandler, IUIAutomationStructureChangedEventHandler
{
	public ConcurrentQueue<(int Kind, string Name)> Seen { get; } = [];

	void Add(int kind, IUIAutomationElement sender)
	{
		// Focus events come from every application, whose names (window titles, for example) don't belong in the output.
		if (Equals(sender.GetCurrentPropertyValueEx(30024, true), "MAUI NT"))
			Seen.Enqueue((kind, sender.GetCurrentPropertyValueEx(30005, true) as string ?? ""));
	}

	public void HandleFocusChangedEvent(IUIAutomationElement sender) => Add(20005, sender);

	public void HandleAutomationEvent(IUIAutomationElement sender, int eventId) => Add(eventId, sender);

	public void HandlePropertyChangedEvent(IUIAutomationElement sender, int property, object? value) => Add(property, sender);

	public void HandleStructureChangedEvent(IUIAutomationElement sender, int type, nint runtimeId) => Add(20002, sender);
}

static class Native
{
	delegate bool EnumWindowsProc(nint hwnd, nint lParam);

	[DllImport("user32.dll")]
	static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);

	[DllImport("user32.dll")]
	static extern uint GetWindowThreadProcessId(nint hwnd, out int processId);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	static extern int GetWindowTextW(nint hwnd, char[] text, int length);

	[DllImport("user32.dll")]
	static extern bool IsWindowVisible(nint hwnd);

	[DllImport("user32.dll")]
	static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);

	/// <summary>Puts a window above the others, which a process in the background may do, unlike activating it.</summary>
	public static void BringToTop(nint hwnd)
	{
		const nint topmost = -1;
		const uint noSize = 1, noMove = 2, noActivate = 0x10;
		SetWindowPos(hwnd, topmost, 0, 0, 0, 0, noSize | noMove | noActivate);
	}

	/// <summary>The visible window of a process with a title, or 0.</summary>
	public static nint WindowOf(int processId, string title)
	{
		nint found = 0;
		EnumWindows((hwnd, _) =>
		{
			var text = new char[200];
			GetWindowThreadProcessId(hwnd, out var owner);
			if (owner == processId && IsWindowVisible(hwnd) && new string(text, 0, GetWindowTextW(hwnd, text, text.Length)) == title)
				found = hwnd;
			return found == 0;
		}, 0);
		return found;
	}
}
