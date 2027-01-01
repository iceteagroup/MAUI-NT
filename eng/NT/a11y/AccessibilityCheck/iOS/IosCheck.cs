// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.
//
// Checks the UIAccessibility elements inside the iOS gallery (built with -p:AccessibilityCheck=true, docs/ACCESSIBILITY.md):
// it asks them through the Objective-C runtime what UIKit asks them for VoiceOver, prints the results and ends the application.

#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using CoreGraphics;
using Foundation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Platform.MauiGraphics;
using ObjCRuntime;
using UIKit;

namespace AccessibilityCheck;

internal static class IosCheck
{
	const ulong Header = 1 << 16, Button = 1, Adjustable = 1 << 12, Selected = 1 << 3;

	static readonly List<string> s_failures = [];

	[ModuleInitializer]
	internal static void Start()
	{
		Environment.SetEnvironmentVariable("MAUINT_DIALOGS", "Nt"); // (the system's own alert has its own accessibility)
		new Thread(() =>
		{
			try
			{
				Run();
			}
			catch (Exception ex)
			{
				Check(false, "the check itself: " + ex);
			}
			Console.WriteLine("RESULT: " + (s_failures.Count == 0 ? "PASS" : $"FAIL ({s_failures.Count}): " + string.Join("; ", s_failures.Select(f => f.Split('\n')[0]))));
			Thread.Sleep(1000);
			Environment.Exit(s_failures.Count == 0 ? 0 : 1);
		}) { IsBackground = true }.Start();
	}

	static void Run()
	{
		Check(Until(() => Application.Current?.Windows is [{ Handler.PlatformView: MgRoot }, ..], 60), "the application's window");
		Thread.Sleep(2000);
		Print("the gallery");
		TestPage.Show();

		var heading = Get("Inbox");
		Print("the test page");
		Check(Has(heading, Header), "a heading");
		var send = Get("Send");
		Check(Has(send, Button) && Text(send, "accessibilityHint") == "Sends the message", "a button with a hint");
		var frame = Frame(send);
		var screen = OnMain(() => UIScreen.MainScreen.Bounds);
		Check(frame.Width > 20 && frame.Height > 10 && screen.Contains(frame), $"its frame {frame} is on the screen {screen}");
		Check(OnMain(() => Bool(send, "isAccessibilityElement") && send.PerformSelector(new Selector("accessibilityContainer")) == Host), "its container");
		Check(Text(Get("Color"), "accessibilityValue") == "Green", "the picker's choice");
		Check(Text(Get("Password"), "accessibilityValue") == "••••••", "a password is bullets");

		var copies = Get("Copies");
		OnMain(() => copies.PerformSelector(new Selector("accessibilityIncrement")));
		Check(Has(copies, Adjustable) && Until(() => Text(Find("Copies"), "accessibilityValue") == "4"), "the stepper steps");
		var item = Get("Item 2");
		Check(Activate(item) && Until(() => Has(Find("Item 2"), Selected)), "an item is selected");
		var swipe = Get("Swipe me");
		var actions = OnMain(() => ((UIAccessibilityElement)swipe).AccessibilityCustomActions ?? []);
		Check(actions.Length == 1 && actions[0].Name == "Delete", $"{actions.Length} custom action");
		var ran = OnMain(() => actions[0].ActionHandler?.Invoke(actions[0]));
		Check(ran == true, $"its handler answers {(ran is null ? "nothing" : ran)}");
		Check(Until(() => TestPage.Invoked == "Delete"), "a swipe item is a custom action");

		var name = Frame(Get("Your name"));
		var above = Elements().Where(e => Text(e, "accessibilityLabel") != "Your name" && Frame(e).Contains(name.GetMidX(), name.GetMidY())).ToList();
		Check(name.Width > 20 && above.Count == 0, "no item that was scrolled out of the list lies over the entry");
		var volume = Get("Volume");
		Check(Has(volume, Adjustable) && Text(volume, "accessibilityValue").StartsWith("65", StringComparison.Ordinal), "the slider's value");
		OnMain(() => volume.PerformSelector(new Selector("accessibilityDecrement")));
		Check(Until(() => TestPage.OnUi(() => TestPage.Volume!.Value) < 65), "the slider steps");
		var toggle = Get("Notifications");
		Check(Text(toggle, "accessibilityValue") == "1" && Activate(toggle) && Until(() => !TestPage.OnUi(() => TestPage.Toggle!.IsToggled) && Text(Find("Notifications"), "accessibilityValue") == "0"), "the switch turned off");

		Entry();

		var last = Get("Button 30");
		Check(Frame(last).Width > 20 && !screen.IntersectsWith(Frame(last)), "a button that was scrolled out of view is there");
		OnMain(() => last.PerformSelector(new Selector("accessibilityElementDidBecomeFocused")));
		Check(Until(() => Frame(Find("Button 30")) is var shown && shown.Width > 20 && screen.Contains(shown)), "it comes in when VoiceOver reaches it");
		var before = Frame(last).Y;
		Check(OnMain(() => SendBool(last.Handle, Selector.GetHandle("accessibilityScroll:"), (nint)(long)UIAccessibilityScrollDirection.Down))
			&& Until(() => Frame(Find("Button 30")).Y > before), "three fingers scroll a page back");

		// Nobody hears these here; they must not fail.
		TestPage.OnUi(() => Microsoft.Maui.Accessibility.SemanticScreenReader.Announce("Saved"));
		TestPage.OnUi(() => TestPage.Status!.Text = "Sent");

		var answer = TestPage.OnUi(() => TestPage.Page.DisplayAlertAsync("Delete?", "It can't be undone.", "Yes", "No"));
		Check(Until(() => Find("Yes") is not null) && Find("Inbox") is null, "a dialog hides the page behind it");
		Print("the dialog");
		Check(Find("Yes") is { } yes && OnMain(() => Bool(yes, "accessibilityPerformEscape")) && Until(() => answer.IsCompleted) && !answer.Result, "a scrub dismisses it");
		Check(Until(() => Find("Inbox") is not null), "the page is back");
	}

	/// <summary>The field's text through the text input that VoiceOver's rotor uses.</summary>
	static void Entry()
	{
		var entry = Get("Your name");
		Check(Text(entry, "accessibilityValue") == "Luca", "the entry's text");
		Check(Activate(entry) && Until(() => TestPage.OnUi(() => TestPage.Name!.IsFocused)), "activating the entry gives it the focus");
		var input = OnMain(() => entry.PerformSelector(new Selector("accessibilityTextInputResponder")));
		Check(input is not null && OnMain(() => input.ConformsToProtocol(Runtime.GetProtocol("UITextInput"))), "its text input");
		if (input is null)
			return;

		NSObject Range() => Ask(input, "textRangeFromPosition:toPosition:", Ask(input, "beginningOfDocument"), Ask(input, "endOfDocument"));
		Check(OnMain(() => Ask(input, "textInRange:", Range()).ToString()) == "Luca", "the text of the whole range");
		OnMain(() => Ask(input, "setSelectedTextRange:", Range()));
		Check(Until(() => TestPage.OnUi(() => TestPage.Name!.SelectionLength) == 4), "the selection");
		OnMain(() => Ask(input, "replaceRange:withText:", Range(), new NSString("Zoë 😀 Smith")));
		Check(Until(() => TestPage.OnUi(() => TestPage.Name!.Text) == "Zoë 😀 Smith" && Text(Find("Your name"), "accessibilityValue") == "Zoë 😀 Smith"), "text set");
		Check(OnMain(() =>
		{
			// (by words, forward)
			var word = Runtime.GetNSObject(SendRange(Ask(input, "tokenizer").Handle, Selector.GetHandle("rangeEnclosingPosition:withGranularity:inDirection:"),
				Ask(input, "beginningOfDocument").Handle, (nint)(long)UITextGranularity.Word, 0));
			return word is null ? "" : Ask(input, "textInRange:", word).ToString();
		}) == "Zoë", "the first word");
		var (first, field) = OnMain(() => (SendRect(input.Handle, Selector.GetHandle("firstRectForRange:"), Range().Handle), Frame(Find("Your name"))));
		Check(first.Width > 10 && first.Height > 5 && first.Width <= field.Width, $"the place of the text {first} in {field}");
	}

	// (UIKit asks on the main thread, which is not the application's UI thread)

	static T OnMain<T>(Func<T> function)
	{
		if (NSThread.IsMain)
			return function();
		T result = default!;
		UIApplication.SharedApplication.InvokeOnMainThread(() => result = function());
		return result;
	}

	static UIView? s_host;

	/// <summary>The view with the elements.</summary>
	static UIView? Host => s_host ??= UIApplication.SharedApplication.ConnectedScenes.ToArray().OfType<UIWindowScene>()
		.SelectMany(s => s.Windows).SelectMany(Views).FirstOrDefault(v => v.GetType().Name == "IosHostView");

	static IEnumerable<UIView> Views(UIView view) => view.Subviews.SelectMany(Views).Prepend(view);

	static NSObject[] Elements() => OnMain(() => Host?.PerformSelector(new Selector("accessibilityElements")) is NSArray array
		? Enumerable.Range(0, (int)array.Count).Select(i => array.GetItem<NSObject>((nuint)i)).ToArray() : []);

	static NSObject? Find(string label) => Elements().FirstOrDefault(e => Text(e, "accessibilityLabel") == label);

	static NSObject Get(string label)
	{
		NSObject? element = null;
		Check(Until(() => (element = Find(label)) is not null, 10), label);
		return element ?? throw new InvalidOperationException("The check can't go on without it.");
	}

	static NSObject Ask(NSObject target, string selector, NSObject? a = null, NSObject? b = null)
		=> (b is not null ? target.PerformSelector(new Selector(selector), a, b) : a is not null ? target.PerformSelector(new Selector(selector), a) : target.PerformSelector(new Selector(selector)))!;

	static string Text(NSObject? element, string selector) => element is null ? "" : OnMain(() => element.PerformSelector(new Selector(selector))?.ToString() ?? "");

	static bool Has(NSObject? element, ulong traits) => element is not null && OnMain(() => (SendTraits(element.Handle, Selector.GetHandle("accessibilityTraits")) & traits) == traits);

	static bool Bool(NSObject element, string selector) => SendBool(element.Handle, Selector.GetHandle(selector));

	static bool Activate(NSObject element) => OnMain(() => Bool(element, "accessibilityActivate"));

	static CGRect Frame(NSObject? element) => element is null ? default : OnMain(() => SendRect(element.Handle, Selector.GetHandle("accessibilityFrame")));

	static void Print(string what)
	{
		Console.WriteLine("── " + what);
		foreach (var e in Elements())
			Console.WriteLine($"'{Text(e, "accessibilityLabel")}' value='{Text(e, "accessibilityValue")}' traits={OnMain(() => SendTraits(e.Handle, Selector.GetHandle("accessibilityTraits"))):x} {Frame(e)}");
	}

	static void Check(bool condition, string message)
	{
		Console.WriteLine((condition ? "ok   " : "FAIL ") + message);
		if (!condition)
			s_failures.Add(message);
	}

	static bool Until(Func<bool> condition, double seconds = 5)
	{
		for (var end = Stopwatch.StartNew(); end.Elapsed.TotalSeconds < seconds; Thread.Sleep(50))
		{
			if (condition())
				return true;
		}
		return condition();
	}

	const string ObjC = "/usr/lib/libobjc.dylib";

	[DllImport(ObjC, EntryPoint = "objc_msgSend")]
	[return: MarshalAs(UnmanagedType.I1)]
	static extern bool SendBool(IntPtr obj, IntPtr sel);

	[DllImport(ObjC, EntryPoint = "objc_msgSend")]
	[return: MarshalAs(UnmanagedType.I1)]
	static extern bool SendBool(IntPtr obj, IntPtr sel, nint a);

	[DllImport(ObjC, EntryPoint = "objc_msgSend")]
	static extern ulong SendTraits(IntPtr obj, IntPtr sel);

	[DllImport(ObjC, EntryPoint = "objc_msgSend")]
	static extern IntPtr SendRange(IntPtr obj, IntPtr sel, IntPtr position, nint granularity, nint direction);

	// (arm64: the simulator on Apple silicon, and devices)
	[DllImport(ObjC, EntryPoint = "objc_msgSend")]
	static extern CGRect SendRect(IntPtr obj, IntPtr sel);

	[DllImport(ObjC, EntryPoint = "objc_msgSend")]
	static extern CGRect SendRect(IntPtr obj, IntPtr sel, IntPtr a);
}
