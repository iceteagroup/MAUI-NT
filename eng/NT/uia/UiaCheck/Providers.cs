// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using UiaCheck;

/// <summary>
/// The check inside the application (<c>UiaCheck --inside</c>), as a .NET startup hook: calls the bridge's providers through
/// their COM interfaces from a thread that isn't the application's, as UI Automation does. It needs nothing of UI Automation's
/// client side, which Wine has only in part.
/// </summary>
internal static class StartupHook
{
	static readonly List<string> s_failures = [];

	public static void Initialize()
	{
		if (Environment.GetEnvironmentVariable("UIACHECK_INSIDE") is { Length: > 0 })
			new Thread(Run) { IsBackground = true }.Start();
	}

	static void Check(bool condition, string message)
	{
		Console.WriteLine((condition ? "ok   " : "FAIL ") + message);
		if (!condition)
			s_failures.Add(message);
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

	/// <summary>The error a call answers with, or 0.</summary>
	static int ErrorOf(Action call)
	{
		try
		{
			call();
			return 0;
		}
		catch (Exception ex)
		{
			return ex.HResult;
		}
	}

	static void Run()
	{
		try
		{
			CheckProviders();
		}
		catch (Exception ex)
		{
			Check(false, "the check itself: " + ex);
		}
		Console.WriteLine("RESULT: " + (s_failures.Count == 0 ? "PASS" : $"FAIL ({s_failures.Count}): " + string.Join("; ", s_failures)));
		Console.Out.Flush();
		Environment.Exit(s_failures.Count == 0 ? 0 : 1);
	}

	const int ControlType = 30003, Name = 30005, HasKeyboardFocus = 30008, IsEnabled = 30010, LabeledBy = 30018;
	const int Invoke = 10000, Value = 10002, RangeValue = 10003, SelectionItem = 10010, Text = 10014, Toggle = 10015, Text2 = 10024;
	const int Parent = 0, NextSibling = 1, PreviousSibling = 2, FirstChild = 3, LastChild = 4;

	static object? Property(object provider, int property) => ((IRawElementProviderSimple)provider).GetPropertyValue(property);

	static T Pattern<T>(object provider, int pattern) => (T)(((IRawElementProviderSimple)provider).GetPatternProvider(pattern) ?? throw new InvalidOperationException($"no pattern {pattern}"));

	static bool Has(object provider, int pattern) => ((IRawElementProviderSimple)provider).GetPatternProvider(pattern) is not null;

	static List<IRawElementProviderFragment> Children(IRawElementProviderFragment parent)
	{
		var children = new List<IRawElementProviderFragment>();
		for (var child = parent.Navigate(FirstChild); child is not null; child = child.Navigate(NextSibling))
			children.Add(child);
		return children;
	}

	static IEnumerable<IRawElementProviderFragment> Tree(IRawElementProviderFragment root) => Children(root).SelectMany(child => Tree(child).Prepend(child));

	static bool Same(IRawElementProviderFragment? a, IRawElementProviderFragment? b)
		=> a is not null && b is not null && (a.GetRuntimeId() ?? []).SequenceEqual(b.GetRuntimeId() ?? []);

	/// <summary>The provider of the first window, as the bridge gives it to UI Automation.</summary>
	static IRawElementProviderFragment? Root()
	{
		var platform = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "MauiNt.Platform");
		if (platform?.GetType("MauiNt.Platform.PlatformAccessibility")!.GetProperty("DesktopBridge")!.GetValue(null) is not { } bridge)
			return null;
		const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
		var providers = (System.Collections.IDictionary)bridge.GetType().GetField("_providers", any)!.GetValue(bridge)!;
		if (providers.Values.Cast<object>().FirstOrDefault(p => p.GetType().Name == "UiaWindow") is not { } window)
			return null;
		var unknown = (nint)bridge.GetType().Assembly.GetType("MauiNt.Accessibility.UiAutomation.UiaNative")!.GetMethod("UnknownOf")!.Invoke(null, [window])!;
		return (IRawElementProviderFragment)Marshal.GetObjectForIUnknown(unknown);
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	static extern nint FindWindowW(string? windowClass, string title);

	[DllImport("user32.dll")]
	static extern nint SendMessageW(nint hwnd, uint message, nint wParam, nint lParam);

	static void CheckProviders()
	{
		const uint getObject = 0x003D;
		const int uiaRootObjectId = -25;
		IRawElementProviderFragment? found = null;
		Check(Until(() =>
		{
			// What UI Automation sends a window when a client asks for it.
			if (FindWindowW(null, "Hello, MAUI NT") is var hwnd and not 0)
				SendMessageW(hwnd, getObject, 0, uiaRootObjectId);
			return (found = Root()) is not null && Tree(found).Any(n => Equals(Property(n, Name), "Greet"));
		}, 60), "the page's providers");
		if (found is not { } root)
			return;
		var nodes = Tree(root).ToList();
		IRawElementProviderFragment Find(int type, string? name = null)
			=> nodes.Find(n => Equals(Property(n, ControlType), type) && (name is null || Equals(Property(n, Name), name))) ?? throw new InvalidOperationException($"no element {type} {name}");
		var (button, entry, switcher, checkBox) = (Find(50000, "Greet"), Find(50004), Find(50000, ""), Find(50002));

		// ── The tree ────────────────────────────────────────────────────────

		Check(((IRawElementProviderSimple)root).GetHostRawElementProvider() is not null && root.GetRuntimeId() is null && root.GetBoundingRectangle() == default, "the window has its handle's provider");
		Check(((IRawElementProviderSimple)button).GetHostRawElementProvider() is null && button.GetEmbeddedFragmentRoots() == 0, "a button doesn't");
		Check(((IRawElementProviderSimple)button).GetProviderOptions() == 2, "server-side providers");
		var parent = button.Navigate(Parent)!;
		var backward = new List<IRawElementProviderFragment>();
		for (var child = parent.Navigate(LastChild); child is not null; child = child.Navigate(PreviousSibling))
			backward.Insert(0, child);
		Check(backward.Zip(Children(parent)).All(c => Same(c.First, c.Second)) && backward.Count == Children(parent).Count, "the children, forward and backward");
		Check(button.GetFragmentRoot() is IRawElementProviderFragment and IRawElementProviderFragmentRoot, "the button's root");
		var bounds = button.GetBoundingRectangle();
		var hit = ((IRawElementProviderFragmentRoot)root).ElementProviderFromPoint(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
		Check(Same(hit, button), "the button is found at its position");
		Check(Property(button, 30001) is null && Property(button, LabeledBy) is null, "properties it doesn't have are empty");

		// ── Focus and text ──────────────────────────────────────────────────

		entry.SetFocus();
		Check(Until(() => Equals(Property(entry, HasKeyboardFocus), true)), "the entry takes the focus");
		Check(Same(((IRawElementProviderFragmentRoot)root).GetFocus(), entry), "the entry is the focused element");
		var value = Pattern<IValueProvider>(entry, Value);
		Check(value.GetValue() == "Luca" && !value.GetIsReadOnly(), "entry value");
		value.SetValue("Zoë 😀 Smith");
		Check(Until(() => value.GetValue() == "Zoë 😀 Smith"), $"entry value replaced ({value.GetValue()})");
		CheckText(entry);

		// ── Actions ─────────────────────────────────────────────────────────

		Pattern<IInvokeProvider>(button, Invoke).Invoke();
		Check(Until(() => Tree(root).Any(n => Equals(Property(n, Name), "Hello, Zoë 😀 Smith! Volume 65."))), "the click changed the page");
		Check(!Has(button, Toggle) && !Has(button, Value) && !Has(button, Text) && !Has(button, SelectionItem), "a button only has a click");

		foreach (var (element, what) in new[] { (switcher, "switch"), (checkBox, "check box") })
		{
			var toggle = Pattern<IToggleProvider>(element, Toggle);
			var before = toggle.GetToggleState();
			toggle.Toggle();
			Check(Until(() => toggle.GetToggleState() == 1 - before) && !Has(element, Invoke), $"the {what} toggles from {before}");
		}

		var (team, pro) = (Pattern<ISelectionItemProvider>(Find(50013, "Team"), SelectionItem), Pattern<ISelectionItemProvider>(Find(50013, "Pro"), SelectionItem));
		Check(pro.GetIsSelected() && !team.GetIsSelected(), "Pro is selected");
		team.Select();
		Check(Until(() => team.GetIsSelected() && !pro.GetIsSelected()), "Team takes over");
		Check(ErrorOf(team.RemoveFromSelection) != 0, "a radio button can't be deselected");

		var (slider, progress) = (Pattern<IRangeValueProvider>(Find(50015), RangeValue), Pattern<IRangeValueProvider>(Find(50012, ""), RangeValue));
		Check(slider.GetValue() == 65 && slider.GetMinimum() == 0 && slider.GetMaximum() == 100 && slider.GetSmallChange() > 0 && !slider.GetIsReadOnly(), "slider value");
		slider.SetValue(20);
		Check(Until(() => slider.GetValue() == 20), "slider set");
		Check(Until(() => Math.Abs(progress.GetValue() - 0.2) < 0.001) && progress.GetIsReadOnly(), "the bound progress bar follows");
		Check(ErrorOf(() => slider.SetValue(101)) == unchecked((int)0x80070057) && ErrorOf(() => progress.SetValue(1)) != 0, "values that can't be set are refused");
	}

	static void CheckText(IRawElementProviderFragment entry)
	{
		const int character = 0, word = 2, line = 3, document = 6;
		const int start = 0, end = 1;
		var text = Pattern<ITextProvider2>(entry, Text2);
		Check(Has(entry, Text), "text pattern");
		var all = text.GetDocumentRange();
		Check(all.GetText(-1) == "Zoë 😀 Smith" && all.GetText(3) == "Zoë", "text of the entry");

		var range = all.Clone();
		range.ExpandToEnclosingUnit(word);
		var words = new List<string> { range.GetText(-1) };
		while (range.Move(word, 1) == 1)
			words.Add(range.GetText(-1));
		Check(words.SequenceEqual(["Zoë ", "😀 ", "Smith"]), "words: " + string.Join('|', words));
		Check(range.Move(word, -5) == -2 && range.GetText(-1) == "Zoë ", "back to the first word");
		Check(range.Move(character, 4) == 4 && range.GetText(-1) == "😀", $"an emoji is one character ('{range.GetText(-1)}')");
		range.ExpandToEnclosingUnit(line);
		Check(range.Compare(all), "the line is the whole text");
		Check(range.MoveEndpointByUnit(end, character, -5) == -5 && range.GetText(-1) == "Zoë 😀 ", $"five characters off the end ('{range.GetText(-1)}')");
		Check(range.CompareEndpoints(start, all, start) == 0 && range.CompareEndpoints(end, all, end) < 0, "endpoints compared");
		range.MoveEndpointByRange(start, range, end);
		Check(range.GetText(-1).Length == 0 && range.Move(character, 99) == 5 && range.CompareEndpoints(start, all, end) == 0, "an empty range walks to the end");

		var smith = all.FindText("smith", false, true);
		Check(smith?.GetText(-1) == "Smith" && all.FindText("smith", false, false) is null, "found, whatever the case");
		range = all.Clone();
		range.ExpandToEnclosingUnit(character);
		var (first, last) = (range.GetBoundingRectangles()!, smith!.GetBoundingRectangles()!);
		var bounds = entry.GetBoundingRectangle();
		Check(first.Length == 4 && last.Length == 4 && first[2] > 1 && first[0] + first[2] <= last[0] && first[0] > bounds.Left && last[0] + last[2] < bounds.Left + bounds.Width,
			$"places {string.Join(' ', first)} and {string.Join(' ', last)}");
		var under = text.RangeFromPoint(new UiaPoint(last[0] + 1, last[1] + last[3] / 2))!;
		Check(under.CompareEndpoints(start, smith, start) == 0 && under.CompareEndpoints(start, under, end) == 0, "the place under a point");

		smith.Select();
		Check(Until(() => text.GetSelection() is [ITextRangeProvider selection] && selection.GetText(-1) == "Smith"), "selection");
		Check(text.GetCaretRange(out var active)!.CompareEndpoints(start, all, end) == 0 && active, "the caret is after it");
		Check(text.GetVisibleRanges() is [ITextRangeProvider visible] && visible.GetText(-1) == "Zoë 😀 Smith", "the text in view");
		Check(Equals(all.GetAttributeValue(40015), false) && all.GetAttributeValue(40005) is not null and not string, "attributes");
		Check(ErrorOf(smith.AddToSelection) != 0 && ErrorOf(() => text.RangeFromChild(0)) != 0, "what a field can't do is refused");
		range.ExpandToEnclosingUnit(document);
		Check(range.Compare(all) && Same((IRawElementProviderFragment)range.GetEnclosingElement(), entry), "the whole text is the entry's");
	}
}
