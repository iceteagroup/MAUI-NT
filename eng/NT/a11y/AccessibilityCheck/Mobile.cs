// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.Concurrent;
using MauiNt.Platform;
using MauiNt.Platform.Windowing;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Platform.MauiGraphics;
using static StartupHook;

namespace AccessibilityCheck;

/// <summary>What the Android (a tree with scroll views) and iOS (a list with what is scrolled away) backends get from the bridge.</summary>
internal static class MobileCheck
{
	/// <summary>A window's client whose content is the application's window.</summary>
	class Client : System.Reflection.DispatchProxy
	{
		object? _content;

		protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args) => method!.Name == "get_Content" ? _content : null;

		public static IPlatformWindowClient Of(object content)
		{
			var client = Create<IPlatformWindowClient, Client>();
			((Client)(object)client)._content = content;
			return client;
		}
	}

	public static void Run()
	{
		Check(Until(() => Application.Current?.Windows is [{ Handler.PlatformView: MgRoot }, ..], 30), "the application's window");
		Hello(Bridge(flat: false), "android");
		Hello(Bridge(flat: true), "ios");
		TestPage.Show();
		Android(Bridge(flat: false));
		TestPage.Show();
		Ios(Bridge(flat: true));
	}

	/// <summary>The bridge, as it is created on a device.</summary>
	static IMobileAccessibility Bridge(bool flat) => TestPage.OnUi(() =>
	{
		(PlatformAccessibility.Mobile as IDisposable)?.Dispose();
		var type = System.Reflection.Assembly.Load("MauiNt.Accessibility").GetType("MauiNt.Accessibility.Mobile.MobileBridge")!;
		var bridge = Activator.CreateInstance(type, IPlatformApplication.Current, Dispatcher.GetForCurrentThread(), flat)!;
		type.GetMethod("Start")!.Invoke(bridge, null);
		return PlatformAccessibility.Mobile!;
	});

	static IPlatformWindowClient[] Windows => [Client.Of(((MgRoot)Application.Current!.Windows[0].Handler!.PlatformView!).Host)];

	static MobileAccessibilityTree Tree(IMobileAccessibility bridge) => bridge.GetTree(Windows);

	static MobileAccessibilityNode? Find(IMobileAccessibility bridge, MobileAccessibilityRole role, string? label = null)
		=> Tree(bridge).InReadingOrder().FirstOrDefault(n => n.Role == role && (label is null || n.Label == label));

	static MobileAccessibilityNode Get(IMobileAccessibility bridge, MobileAccessibilityRole role, string? label = null)
	{
		MobileAccessibilityNode? node = null;
		Check(Until(() => (node = Find(bridge, role, label)) is not null), $"{role} {label}");
		return node ?? throw new InvalidOperationException("The check can't go on without it.");
	}

	static ConcurrentQueue<MobileAccessibilityChanges> Follow(IMobileAccessibility bridge)
	{
		var changes = new ConcurrentQueue<MobileAccessibilityChanges>();
		bridge.Changed += changes.Enqueue;
		return changes;
	}

	static void Print(MobileAccessibilityTree tree)
	{
		foreach (var n in tree.InReadingOrder())
		{
			var depth = 0;
			for (var p = n.ParentId; p != 0; p = tree.Nodes[p].ParentId)
				depth++;
			Console.WriteLine($"{new string(' ', 2 * depth)}{n.Id} {n.Role} '{n.Label}' {(n.IsStop ? "stop" : "")}{(n.IsOffscreen ? " offscreen" : "")} value={n.Value} {n.Bounds} {n.Actions}");
		}
	}

	static void Hello(IMobileAccessibility bridge, string system)
	{
		Console.WriteLine($"── {system}");
		Check(Until(() => Find(bridge, MobileAccessibilityRole.Button, "Greet") is not null, 30), "the page's elements");
		Print(Tree(bridge));
		var changes = Follow(bridge);
		var tree = Tree(bridge);
		Check(tree.Nodes.Values.All(n => n.ParentId == 0 ? tree.Roots.Contains(n.Id) : tree.Nodes[n.ParentId].Children.Contains(n.Id)), "parents and children agree");
		Check(tree.InReadingOrder().Count() == tree.Nodes.Count, "every node is reached");

		var button = Get(bridge, MobileAccessibilityRole.Button, "Greet");
		Check(tree.HitTest(button.Bounds.X + button.Bounds.Width / 2, button.Bounds.Y + button.Bounds.Height / 2)?.Id == button.Id, "the button is found at its position");

		var entry = Get(bridge, MobileAccessibilityRole.TextField);
		Check(bridge.Perform(entry.Id, MobileAccessibilityActions.Activate) && Until(() => Tree(bridge).Focused == entry.Id), "activating the entry gives it the focus");
		Check(Until(() => changes.Any(c => c.Focused == entry.Id)), "focus change");
		Check(bridge.SetText(entry.Id, "Zoë 😀 Smith", 4) && Until(() => Find(bridge, MobileAccessibilityRole.TextField) is { Text: "Zoë 😀 Smith", SelectionStart: 4, SelectionEnd: 4 }), "text and caret set");
		Check(Until(() => changes.Any(c => c.Nodes.Any(n => n.After.Id == entry.Id && n.Before.Text != n.After.Text && n.After.Text == "Zoë 😀 Smith"))), "text change");
		Check(bridge.GetTextBoundary(entry.Id, 4, MobileTextUnit.Character) == (4, 6), "an emoji is one character");
		Check(bridge.GetTextBoundary(entry.Id, 8, MobileTextUnit.Word) == (7, 12) && bridge.GetTextBoundary(entry.Id, 8, MobileTextUnit.Line) == (0, 12), "a word and the line");
		var (first, last) = (bridge.GetTextBounds(entry.Id, 0, 1), bridge.GetTextBounds(entry.Id, 11, 12));
		Check(first is [{ Width: > 1 }] && last is [{ Width: > 1 }] && first[0].X < last[0].X && Find(bridge, MobileAccessibilityRole.TextField)!.Bounds.Contains(first[0].Location), "places of the first and last character");
		Check(last.Count > 0 && bridge.GetTextIndexAt(entry.Id, last[0].X + 1, last[0].Y + 2) == 11, "the character at a place");
		Check(bridge.SetSelection(entry.Id, 7, 12) && Until(() => Find(bridge, MobileAccessibilityRole.TextField) is { SelectionStart: 7, SelectionEnd: 12 }), "selection");

		Check(bridge.Perform(button.Id, MobileAccessibilityActions.Activate) && Until(() => Find(bridge, MobileAccessibilityRole.Text, "Hello, Zoë 😀 Smith! Volume 65.") is not null), "the click changed the page");
		var on = Get(bridge, MobileAccessibilityRole.Switch);
		Check(on.IsChecked == true && bridge.Perform(on.Id, MobileAccessibilityActions.Activate) && Until(() => Find(bridge, MobileAccessibilityRole.Switch)!.IsChecked == false), "the switch turned off");
		Check(Until(() => changes.Any(c => c.Nodes.Any(n => n.After.Id == on.Id && n.After.IsChecked == false))), "switch change");
		var (team, pro) = (Get(bridge, MobileAccessibilityRole.RadioButton, "Team"), Get(bridge, MobileAccessibilityRole.RadioButton, "Pro"));
		Check(pro.IsChecked == true && bridge.Perform(team.Id, MobileAccessibilityActions.Activate)
			&& Until(() => Tree(bridge).Nodes[team.Id].IsChecked == true && Tree(bridge).Nodes[pro.Id].IsChecked == false), "Team takes over");
		var slider = Get(bridge, MobileAccessibilityRole.Slider);
		Check(slider is { Range: (0, 100, 65) } && bridge.Perform(slider.Id, MobileAccessibilityActions.Increment) && Until(() => Tree(bridge).Nodes[slider.Id].Range is (_, _, 70)), "the slider steps");
		Check(bridge.SetValue(slider.Id, 20) && Until(() => Find(bridge, MobileAccessibilityRole.ProgressBar)?.Range is (_, _, > 0.19 and < 0.21)), "the slider set, and the bound progress bar follows");
		TestPage.OnUi(() =>
		{
			var page = (ContentPage)TestPage.Page;
			((Entry)page.FindByName("NameEntry")).Text = "Luca";
			((Slider)page.FindByName("Volume")).Value = 65;
			foreach (var view in page.GetVisualTreeDescendants())
			{
				if (view is Switch s)
					s.IsToggled = true;
				if (view is RadioButton { Content: "Pro" } radio)
					radio.IsChecked = true;
			}
			((MgRoot)Application.Current!.Windows[0].Handler!.PlatformView!).Focus(null);
		});
		Check(Until(() => Find(bridge, MobileAccessibilityRole.TextField)?.Text == "Luca" && Tree(bridge).Focused == 0), "changes that the application makes");
		bridge.Stop();
		changes.Clear();
		TestPage.OnUi(() => ((ContentPage)TestPage.Page).FindByName<Label>("Greeting").Text = "Nobody listens");
		Thread.Sleep(300);
		Check(changes.IsEmpty, "nothing is followed after the reader went away");
		Check(Find(bridge, MobileAccessibilityRole.Text, "Nobody listens") is not null, "asked again, the tree is current");
	}

	static void Page(IMobileAccessibility bridge)
	{
		Check(Until(() => Find(bridge, MobileAccessibilityRole.Header, "Inbox") is { HeadingLevel: 2 }, 15), "a heading");
		Print(Tree(bridge));
		Check(Get(bridge, MobileAccessibilityRole.ComboBox) is { Value: "Green" }, "the picker's choice");
		Check(Get(bridge, MobileAccessibilityRole.TextField) is { IsPassword: true, Text: "••••••" }, "a password is bullets");
		Check(Get(bridge, MobileAccessibilityRole.Button, "Send") is { Hint: "Sends the message" }, "a hint");
		var stepper = Get(bridge, MobileAccessibilityRole.Stepper, "Copies");
		Check(stepper.Value == "3" && bridge.Perform(stepper.Id, MobileAccessibilityActions.Increment) && Until(() => Tree(bridge).Nodes[stepper.Id].Value == "4"), "the stepper steps");
		var list = Get(bridge, MobileAccessibilityRole.List);
		Check(list is { Collection.Rows: 40, IsStop: false }, "the list has 40 items");
		var item = Get(bridge, MobileAccessibilityRole.ListItem, "Item 2");
		Check(item is { CollectionItem.Row: 1, IsSelected: false } && bridge.Perform(item.Id, MobileAccessibilityActions.Activate) && Until(() => Tree(bridge).Nodes[item.Id].IsSelected == true), "an item is selected");
		var swipe = Tree(bridge).InReadingOrder().FirstOrDefault(n => n.CustomActions.Contains("Delete"));
		Check(swipe is not null && bridge.PerformCustomAction(swipe.Id, swipe.CustomActions.ToList().IndexOf("Delete")) && Until(() => TestPage.Invoked == "Delete"), "a swipe item is a custom action");
	}

	static void Android(IMobileAccessibility bridge)
	{
		Console.WriteLine("── android, test page");
		var changes = Follow(bridge);
		Page(bridge);
		var scroll = Get(bridge, MobileAccessibilityRole.ScrollView);
		Check(scroll.Can(MobileAccessibilityActions.ScrollForward) && !scroll.Can(MobileAccessibilityActions.ScrollBackward) && Tree(bridge).Nodes.Values.All(n => !n.IsOffscreen), "a scroll view at its start, with what it shows");
		changes.Clear();
		Check(bridge.Perform(scroll.Id, MobileAccessibilityActions.ScrollForward) && Until(() => Tree(bridge).Nodes[scroll.Id].Can(MobileAccessibilityActions.ScrollBackward)), "it scrolls");
		Check(Until(() => changes.Any(c => c.Scrolled.Any(s => s.Id == scroll.Id && s.Y > 0))), "the way it scrolled: " + string.Join(' ', changes.SelectMany(c => c.Scrolled)));
		Check(bridge.Perform(scroll.Id, MobileAccessibilityActions.ScrollBackward) && Until(() => !Tree(bridge).Nodes[scroll.Id].Can(MobileAccessibilityActions.ScrollBackward)), "and back");
		Common(bridge, changes);
	}

	static void Ios(IMobileAccessibility bridge)
	{
		Console.WriteLine("── ios, test page");
		var changes = Follow(bridge);
		Page(bridge);
		Check(Tree(bridge).Nodes.Values.All(n => n.Role != MobileAccessibilityRole.ScrollView), "no scroll views");
		var last = Get(bridge, MobileAccessibilityRole.Button, "Button 30");
		changes.Clear();
		Check(last.IsOffscreen && bridge.Perform(last.Id, MobileAccessibilityActions.ShowOnScreen) && Until(() => !Tree(bridge).Nodes[last.Id].IsOffscreen), "an item that was scrolled out of view comes in");
		Check(Until(() => changes.Any(c => c.Moved)), "moved");
		Check(bridge.Perform(last.Id, MobileAccessibilityActions.ScrollBackward) && Until(() => changes.Any(c => c.ScrollPosition is not null)), "a page back: " + changes.LastOrDefault(c => c.ScrollPosition is not null)?.ScrollPosition);
		Common(bridge, changes);
	}

	static void Common(IMobileAccessibility bridge, ConcurrentQueue<MobileAccessibilityChanges> changes)
	{
		TestPage.OnUi(() => Microsoft.Maui.Accessibility.SemanticScreenReader.Announce("Saved"));
		Check(Until(() => changes.Any(c => c.Announcements.Any(a => a is { Text: "Saved", Assertive: false }))), "SemanticScreenReader.Announce");
		var status = Tree(bridge).InReadingOrder().FirstOrDefault(n => n.AutomationId == "Status");
		Check(status is { LiveRegion: 1 }, "a live region");
		changes.Clear();
		var text = "Sent " + Environment.TickCount;
		TestPage.OnUi(() => TestPage.Status!.Text = text);
		Check(Until(() => changes.Any(c => c.Announcements.Any(a => a.Text == text && !a.Assertive && a.LiveRegionId == status!.Id))), "its change is announced");

		changes.Clear();
		TestPage.OnUi(() => ((MgRoot)Application.Current!.Windows[0].Handler!.PlatformView!).Announce("Attention", MgLiveSetting.Assertive));
		Check(Until(() => changes.Any(c => c.Announcements.Any(a => a is { Text: "Attention", Assertive: true, LiveRegionId: 0 }))), "an announcement");
		TestPage.OnUi(() => TestPage.Status!.SetMgSemanticFocus());
		Check(Until(() => changes.Any(c => c.MoveCursorTo == status!.Id)), "the reader's cursor moves to a view");

		changes.Clear();
		var answer = TestPage.OnUi(() => TestPage.Page.DisplayAlertAsync("Delete?", "It can't be undone.", "Yes", "No"));
		var isUp = Until(() => Find(bridge, MobileAccessibilityRole.Dialog) is not null);
		Check(isUp && Find(bridge, MobileAccessibilityRole.Header, "Inbox") is null, "a dialog hides the page behind it");
		Print(Tree(bridge));
		Check(Until(() => changes.Any(c => c.ScreenChanged)), "another screen: " + changes.FirstOrDefault(c => c.ScreenChanged)?.ScreenTitle);
		Check(isUp && bridge.Perform(Find(bridge, MobileAccessibilityRole.Dialog)!.Id, MobileAccessibilityActions.Dismiss) && Until(() => answer.IsCompleted) && !answer.Result, "it is dismissed");
		Check(Until(() => Find(bridge, MobileAccessibilityRole.Header, "Inbox") is not null), "the page is back");
	}
}
