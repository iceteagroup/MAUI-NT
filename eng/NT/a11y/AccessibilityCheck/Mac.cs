// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.InteropServices;
using MauiNt.Accessibility.MacOS.Native;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Platform.MauiGraphics;
using static StartupHook;
using static AccessibilityCheck.TestPage;

namespace AccessibilityCheck;

/// <summary>Asks the NSAccessibility elements what AppKit asks them for VoiceOver.</summary>
internal static unsafe class MacCheck
{
	public static void Run()
	{
		Check(Until(() => Application.Current?.Windows is [{ Handler.PlatformView: MgRoot }, ..], 30), "the application's window");
		Check(ObjC.EnsureLoaded() is null, "the Objective-C runtime");
		Check(Until(() => Find("AXButton", "Greet") != 0, 30), "the page's elements");
		OnUi(() => Print(View, 0));

		var greet = Get("AXButton", "Greet");
		Check(Text(greet, "accessibilityRoleDescription").Length > 0, "a role in words: " + Text(greet, "accessibilityRoleDescription"));
		Check(OnUi(() => ObjC.Send(greet, "accessibilityWindow") == Window && ObjC.Send(greet, "accessibilityTopLevelUIElement") == Window), "its window");
		Check(OnUi(() => IsChildOf(greet, ObjC.Send(greet, "accessibilityParent"))), "its parent has it as a child");
		var frame = OnUi(() => ObjC.SendRect(greet, "accessibilityFrame"));
		var window = OnUi(() => ObjC.SendRect(Window, "frame"));
		Check(frame.Width > 20 && frame.X > window.X && frame.Y > window.Y && frame.X + frame.Width < window.X + window.Width && frame.Y + frame.Height < window.Y + window.Height, "its frame is in the window's");
		var middle = new NSPoint(frame.X + frame.Width / 2, frame.Y + frame.Height / 2);
		Check(OnUi(() => ObjC.Send(View, "accessibilityHitTest:", middle)) == greet, "it is found at its position");
		Check(Allowed(greet, "accessibilityPerformPress") && !Allowed(greet, "accessibilityPerformIncrement") && !Allowed(greet, "setAccessibilityValue:"), "a button can be pressed, not changed");

		var entry = Get("AXTextField");
		OnUi(() => ObjC.SendFlag(entry, "setAccessibilityFocused:", true));
		Check(Until(() => Bool(entry, "isAccessibilityFocused") && OnUi(() => ObjC.Send(View, "accessibilityFocusedUIElement")) == entry), "the entry has the focus");
		OnUi(() => ObjC.Send(entry, "setAccessibilityValue:", ObjC.NSString("Zoë 😀 Smith")));
		Check(Until(() => Text(entry, "accessibilityValue") == "Zoë 😀 Smith") && Number(entry, "accessibilityNumberOfCharacters") == 12, "text set");
		OnUi(() => ObjC.Send(entry, "setAccessibilitySelectedTextRange:", new NSRange(7, 5)));
		Check(Until(() => Text(entry, "accessibilitySelectedText") == "Smith"), "selection");
		Check(OnUi(() => ObjC.ToManagedString(ObjC.Send(entry, "accessibilityStringForRange:", new NSRange(0, 3)))) == "Zoë", "a part of the text");
		Check(OnUi(() => ObjC.ToManagedString(ObjC.Send(ObjC.Send(entry, "accessibilityAttributedStringForRange:", new NSRange(0, 3)), "string"))) == "Zoë", "the same with attributes");
		Check(OnUi(() => RangeAt(entry, "accessibilityRangeForIndex:", 4)) is { Location: 4, Length: 2 }, "an emoji is one character");
		Check(OnUi(() => RangeAt(entry, "accessibilityRangeForLine:", 0)) is { Location: 0, Length: 12 }, "the line");
		var (first, last) = OnUi(() => (FrameOf(entry, 0, 1), FrameOf(entry, 11, 1)));
		var box = OnUi(() => ObjC.SendRect(entry, "accessibilityFrame"));
		Check(first.Width > 1 && first.X < last.X && first.X >= box.X && first.Y >= box.Y && first.Y + first.Height <= box.Y + box.Height, "places of the first and last character");
		Check(OnUi(() => ((delegate* unmanaged<nint, nint, NSPoint, NSRange>)ObjC.MsgSend)(entry, ObjC.Sel("accessibilityRangeForPosition:"), new NSPoint(last.X + 1, last.Y + last.Height / 2))) is { Location: 11 }, "the character at a place");

		Check(Do(greet, "accessibilityPerformPress") && Until(() => Find("AXStaticText", "Hello, Zoë 😀 Smith! Volume 65.") != 0), "pressing the button changed the page");
		var toggle = Get("AXCheckBox", subrole: "AXSwitch");
		Check(Value(toggle) == 1 && Do(toggle, "accessibilityPerformPress") && Until(() => Value(toggle) == 0), "the switch turned off");
		var (team, pro) = (Get("AXRadioButton", "Team"), Get("AXRadioButton", "Pro"));
		Check(Value(pro) == 1 && Do(team, "accessibilityPerformPress") && Until(() => Value(team) == 1 && Value(pro) == 0), "Team takes over");
		var slider = Get("AXSlider");
		Check(Value(slider) == 65 && Do(slider, "accessibilityPerformIncrement") && Until(() => Value(slider) == 70), "the slider steps");
		OnUi(() => ObjC.Send(slider, "setAccessibilityValue:", ObjC.NSNumber(20.0)));
		Check(Until(() => Value(slider) == 20 && Value(Get("AXProgressIndicator")) is > 0.19 and < 0.21), "the slider set, and the bound progress bar follows");

		TestPage.Show();
		Check(Until(() => Find("AXHeading") != 0), "a heading");
		OnUi(() => Print(View, 0));
		Check(Value(Find("AXHeading")) == 2, "its level");
		Check(Bool(Get("AXTextField", subrole: "AXSecureTextField"), "isAccessibilityProtectedContent") && Text(Find("AXTextField", subrole: "AXSecureTextField"), "accessibilityValue") == "••••••", "a password is bullets");
		Check(Text(Get("AXButton", "Send"), "accessibilityHelp") == "Sends the message", "a hint");
		var swipe = OnUi(() => All(View).FirstOrDefault(e => ObjC.ArrayItems(ObjC.Send(e, "accessibilityCustomActions")).Count > 0));
		Check(swipe != 0 && OnUi(() =>
		{
			var action = ObjC.ArrayItems(ObjC.Send(swipe, "accessibilityCustomActions"))[0];
			return ObjC.ToManagedString(ObjC.Send(action, "name")) == "Delete" && ObjC.SendBool(ObjC.Send(action, "target"), ObjC.SelectorName(ObjC.Send(action, "selector")));
		}) && Until(() => TestPage.Invoked == "Delete"), "a swipe item is a custom action");
		var last30 = Get("AXButton", "Button 30");
		var y = OnUi(() => ObjC.SendRect(last30, "accessibilityFrame").Y);
		Check(Do(last30, "accessibilityPerformScrollToVisible") && Until(() => OnUi(() => ObjC.SendRect(last30, "accessibilityFrame").Y) > y), "an item that was scrolled out of view comes in");

		// Nobody hears these here; they must not fail.
		OnUi(() => Microsoft.Maui.Accessibility.SemanticScreenReader.Announce("Saved"));
		OnUi(() => TestPage.Status!.Text = "Sent");

		var answer = OnUi(() => TestPage.Page.DisplayAlertAsync("Delete?", "It can't be undone.", "Yes", "No"));
		var isUp = Until(() => Find("AXButton", "Yes") != 0);
		OnUi(() => Print(View, 0));
		Check(isUp && Find("AXHeading") == 0, "a dialog hides the page behind it");
		var dialog = OnUi(() => All(View).FirstOrDefault(e => ObjC.SendBool(e, "isAccessibilityModal")));
		ObjC.Retain(dialog); // (as a client does, so that no other element gets its address)
		Check(dialog != 0 && Do(dialog, "accessibilityPerformCancel") && Until(() => answer.IsCompleted) && !answer.Result, "it is dismissed");
		Check(Until(() => Find("AXHeading") != 0), "the page is back");
		Check(Text(dialog, "accessibilityRole").Length == 0, "an element whose view is gone answers with nothing");
	}

	// (AppKit is asked on its main thread, which is the UI thread)

	/// <summary>The application's first window whose content has elements.</summary>
	static nint Window => ObjC.ArrayItems(ObjC.Send(ObjC.Send(ObjC.Class("NSApplication"), "sharedApplication"), "windows"))
		.FirstOrDefault(w => ObjC.ArrayItems(ObjC.Send(ObjC.Send(w, "contentView"), "accessibilityChildren")).Count > 0);

	static nint View => Window is var window and not 0 ? ObjC.Send(window, "contentView") : 0;

	static IEnumerable<nint> All(nint element)
		=> element == 0 ? [] : ObjC.ArrayItems(ObjC.Send(element, "accessibilityChildren")).SelectMany(child => All(child).Prepend(child));

	static bool IsChildOf(nint element, nint parent) => ObjC.ArrayItems(ObjC.Send(parent, "accessibilityChildren")).Contains(element);

	/// <summary>By the label, or a text's value.</summary>
	static nint Find(string role, string? name = null, string? subrole = null) => OnUi(() => All(View).FirstOrDefault(e =>
		StringOf(e, "accessibilityRole") == role
		&& (subrole is null || StringOf(e, "accessibilitySubrole") == subrole)
		&& (name is null || StringOf(e, role == "AXStaticText" ? "accessibilityValue" : "accessibilityLabel") == name)));

	static nint Get(string role, string? name = null, string? subrole = null)
	{
		nint element = 0;
		Check(Until(() => (element = Find(role, name, subrole)) != 0), $"{role} {subrole} {name}");
		return element != 0 ? element : throw new InvalidOperationException("The check can't go on without it.");
	}

	static string StringOf(nint element, string selector) => ObjC.Send(element, selector) is var text and not 0
		&& ObjC.SendBool(text, "isKindOfClass:", ObjC.Class("NSString")) ? ObjC.ToManagedString(text) ?? "" : "";

	static string Text(nint element, string selector) => OnUi(() => StringOf(element, selector));

	static nint Number(nint element, string selector) => OnUi(() => ObjC.Send(element, selector));

	static double Value(nint element) => OnUi(() => ObjC.Send(element, "accessibilityValue") is var value and not 0
		&& ObjC.SendBool(value, "isKindOfClass:", ObjC.Class("NSNumber")) ? ObjC.SendDouble(value, "doubleValue") : double.NaN);

	static bool Bool(nint element, string selector) => OnUi(() => ObjC.SendBool(element, selector));

	static bool Do(nint element, string selector) => Bool(element, selector);

	static bool Allowed(nint element, string selector) => OnUi(() => ObjC.SendBool(element, "isAccessibilitySelectorAllowed:", ObjC.Sel(selector)));

	static NSRange RangeAt(nint element, string selector, nint index) => ((delegate* unmanaged<nint, nint, nint, NSRange>)ObjC.MsgSend)(element, ObjC.Sel(selector), index);

	// (Intel Macs return a rectangle through another function)
	static readonly nint s_msgSendRect = RuntimeInformation.ProcessArchitecture == Architecture.X64
		? NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libobjc.A.dylib"), "objc_msgSend_stret") : ObjC.MsgSend;

	static NSRect FrameOf(nint element, int start, int length)
		=> ((delegate* unmanaged<nint, nint, NSRange, NSRect>)s_msgSendRect)(element, ObjC.Sel("accessibilityFrameForRange:"), new NSRange(start, length));

	static void Print(nint element, int depth)
	{
		foreach (var e in ObjC.ArrayItems(ObjC.Send(element, "accessibilityChildren")))
		{
			var value = ObjC.Send(e, "accessibilityValue");
			var frame = ObjC.SendRect(e, "accessibilityFrame");
			Console.WriteLine($"{new string(' ', 2 * depth)}{StringOf(e, "accessibilityRole")} {StringOf(e, "accessibilitySubrole")} '{StringOf(e, "accessibilityLabel")}'"
				+ $" value={(value == 0 ? "" : ObjC.ToManagedString(ObjC.Send(value, "description")))} {frame.X},{frame.Y} {frame.Width}x{frame.Height}");
			Print(e, depth + 1);
		}
	}
}
