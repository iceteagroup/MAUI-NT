using System.Runtime.CompilerServices;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace Microsoft.Maui.Platform.MauiGraphics;

/// <summary>Whose context menu rules <see cref="MgContextFlyouts"/> follows (.NET MAUI's on each platform).</summary>
public enum MgContextFlyoutStyle
{
	/// <summary>WinUI's: the nearest flyout only; Shift+F10 and the menu key; a text box's own flyout replaces its text menu.</summary>
	Windows,

	/// <summary>UIKit's (iOS and Mac Catalyst): the nearest flyout only; a long press opens it over other long-press gestures; text menus get the items.</summary>
	Apple,

	/// <summary>Android's: the flyouts of the element and its ancestors, merged; the element's long-press gestures come first; holding Enter opens it; text menus get the items.</summary>
	Android,
}

/// <summary>
/// Implemented by window hosts that can show the system's own context menu (Android's, UIKit's): the context flyouts
/// show it instead of MAUI NT's drawn menu.
/// </summary>
public interface IMgContextMenu
{
	/// <summary>
	/// Shows the system's context menu at <paramref name="position"/> (window units) with <paramref name="entries"/>;
	/// their <see cref="MgMenuEntry.Invoked"/> run on the UI thread. False when the system has none now.
	/// </summary>
	bool ShowContextMenu(Point position, IReadOnlyList<MgMenuEntry> entries);
}

/// <summary>How a text box's menus show the context flyouts that apply to it.</summary>
public enum MgTextMenuFlyouts
{
	/// <summary>The text box's own menu only.</summary>
	None,

	/// <summary>The text box's own flyout instead of its text menu (WinUI).</summary>
	Replace,

	/// <summary>The text menu, with the items of the flyouts added (iOS 16+, Mac Catalyst 16+, Android).</summary>
	Merge,
}

/// <summary>
/// <c>FlyoutBase.ContextFlyout</c> on every view, as .NET MAUI shows it on each platform (dotnet/maui#40482 and #41332):
/// a long press with touch or a pen, a secondary click, Shift+F10 or the menu key (Windows) and holding Enter or the
/// D-pad center on a focused control (Android) open the menu of the element, or of its closest ancestor with one. Its
/// items are read every time it opens. Disabled and input transparent elements, and flyouts with only separators, open
/// none. The input is watched by the window (<see cref="MgRoot"/>) before the views see it, so taps, scrolling and
/// selection work as they do without a flyout.
/// </summary>
/// <remarks>
/// <para>
/// A long press is shared the way each platform shares it. Apple: the menu takes it over (also from a
/// LongPressGestureRecognizer or a drag). Android and Windows: the long-press gestures of the pressed element come first
/// (LongPressGestureRecognizer, a DragGestureRecognizer that can drag), then the menu. Text boxes keep their long press
/// (text selection) everywhere: on Apple and Android the items of their flyout, or of an ancestor's, are added to their
/// edit menus and to the menu of a secondary click (Android puts them first, Apple after the text's actions); on Windows
/// a text box's own flyout replaces its text menu, as WinUI's does.
/// </para>
/// <para>
/// On Android the menus of the element's ancestors follow its own, as Android builds context menus; elsewhere only the
/// closest flyout opens. Android's menus have no pictures; elsewhere file and font images are shown.
/// </para>
/// <para>
/// The MSBuild property <c>MauiEnableMobileContextFlyouts</c> (the <c>Microsoft.Maui.RuntimeFeature.AreMobileContextFlyoutsEnabled</c>
/// switch) set to false turns them off on iOS and Android, and the text menu items on Apple and Android, as in .NET MAUI.
/// <c>Microsoft.Maui.RuntimeFeature.IsAndroidContextFlyoutKeyTrackingEnabled</c> set to false stops held keys from
/// opening them on Android.
/// </para>
/// <para>
/// The menu is the system's on Android and iOS (17.4 and later) when the host offers one (<see cref="IMgContextMenu"/>,
/// the <c>MauiNt.ContextMenu</c> switch), else MAUI NT's drawn menu.
/// </para>
/// </remarks>
public static class MgContextFlyouts
{
	const string SwitchPrefix = "Microsoft.Maui.RuntimeFeature.";

	/// <summary>How long a touch or a confirm key is held before the menu opens.</summary>
	public static readonly TimeSpan LongPressDelay = TimeSpan.FromMilliseconds(500);

	/// <summary>How far (window units) a touch may move before it is no longer a long press.</summary>
	const double TouchSlop = 10;

	static readonly ConditionalWeakTable<MgView, IView> Owners = new();
	static readonly ConditionalWeakTable<MgRoot, Tracker> Trackers = new();
	static MgContextFlyoutStyle? s_style;
	static bool? s_isMobile;

	/// <summary>The platform whose rules apply: the one the app runs on (a browser on an Apple device: Apple).</summary>
	public static MgContextFlyoutStyle Style
	{
		get => s_style ??= OperatingSystem.IsAndroid() ? MgContextFlyoutStyle.Android
			: OperatingSystem.IsIOS() || OperatingSystem.IsMacCatalyst() || OperatingSystem.IsMacOS() || MgPlatform.IsApple ? MgContextFlyoutStyle.Apple
			: MgContextFlyoutStyle.Windows;
		set => s_style = value;
	}

	/// <summary>Whether the app runs on a phone or tablet OS (Android, iOS), where <c>MauiEnableMobileContextFlyouts</c> applies.</summary>
	public static bool IsMobile
	{
		get => s_isMobile ??= OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();
		set => s_isMobile = value;
	}

	static bool Switch(string name, bool defaultValue)
		=> AppContext.TryGetSwitch(SwitchPrefix + name, out var value) ? value : defaultValue;

	static bool MobileSwitch => Switch("AreMobileContextFlyoutsEnabled", true);

	/// <summary>Whether context flyouts open at all: always on desktops, on iOS and Android unless <c>MauiEnableMobileContextFlyouts</c> is false.</summary>
	public static bool AreEnabled => !IsMobile || MobileSwitch;

	/// <summary>Whether text boxes add the items of the flyouts to their menus (Apple and Android, unless <c>MauiEnableMobileContextFlyouts</c> is false).</summary>
	public static bool AddsItemsToTextMenus => Style != MgContextFlyoutStyle.Windows && MobileSwitch;

	static bool IsKeyTrackingEnabled => Switch("IsAndroidContextFlyoutKeyTrackingEnabled", true);

	// ── The elements with a flyout ──────────────────────────────────────────

	/// <summary>Records the view a node renders, when it has a context flyout (the handler's ContextFlyout mapping).</summary>
	public static void Register(MgView node, IView view)
	{
		if (view is IContextFlyoutElement { ContextFlyout: IMenuFlyout flyout })
		{
			Owners.AddOrUpdate(node, view);
			// A node takes the pointer to be found under it (a label has no background of its own).
			node.HandlesInput = true;
			// File pictures load now, so the first menu has them.
			if (Style != MgContextFlyoutStyle.Android)
				_ = MgMenus.Entries(flyout.OfType<IMenuElement>(), icons: true);
		}
		else
		{
			Owners.Remove(node);
		}
	}

	/// <summary>The node's flyout when it can open now: its element is enabled, takes input and the flyout has an item.</summary>
	public static IMenuFlyout? FlyoutOf(MgView node)
		=> Owners.TryGetValue(node, out var view) && view is { IsEnabled: true, InputTransparent: false }
			&& view is IContextFlyoutElement { ContextFlyout: IMenuFlyout flyout } && flyout.Any(i => i is not IMenuFlyoutSeparator)
			? flyout
			: null;

	/// <summary>
	/// The flyouts that apply to <paramref name="node"/>: its own or its closest ancestor's; on Android also those of
	/// the ancestors after it (a flyout shared by several is added once).
	/// </summary>
	public static IReadOnlyList<IMenuFlyout> Collect(MgView? node)
	{
		List<IMenuFlyout>? flyouts = null;
		for (var current = node; current is not null && current is not MgRoot; current = current.Parent)
		{
			if (FlyoutOf(current) is not { } flyout || flyouts?.Contains(flyout) == true)
				continue;
			(flyouts ??= new()).Add(flyout);
			if (Style != MgContextFlyoutStyle.Android)
				break;
		}
		return flyouts ?? (IReadOnlyList<IMenuFlyout>)Array.Empty<IMenuFlyout>();
	}

	/// <summary>The menu entries of <paramref name="flyouts"/>, one after the other (pictures except on Android).</summary>
	public static IReadOnlyList<MgMenuEntry> Entries(IReadOnlyList<IMenuFlyout> flyouts)
	{
		var icons = Style != MgContextFlyoutStyle.Android;
		var entries = new List<MgMenuEntry>();
		foreach (var flyout in flyouts)
			entries.AddRange(MgMenus.Entries(flyout.OfType<IMenuElement>(), icons));
		return Tidy(entries);
	}

	/// <summary>Drops separators at the start and the end, and repeated ones.</summary>
	internal static IReadOnlyList<MgMenuEntry> Tidy(List<MgMenuEntry> entries)
	{
		var result = new List<MgMenuEntry>(entries.Count);
		foreach (var entry in entries)
		{
			if (entry.IsSeparator && (result.Count == 0 || result[^1].IsSeparator))
				continue;
			result.Add(entry);
		}
		while (result.Count > 0 && result[^1].IsSeparator)
			result.RemoveAt(result.Count - 1);
		return result;
	}

	/// <summary>Shows a context menu at <paramref name="position"/> (window units): the system's when the host has one, else the drawn one.</summary>
	public static bool Show(MgRoot root, IReadOnlyList<MgMenuEntry> entries, Point position)
	{
		if (entries.Count == 0)
			return false;
		if (root.Host is IMgContextMenu system && system.ShowContextMenu(position, entries))
			return true;
		MgMenu.Show(root, entries, position);
		return true;
	}

	/// <summary>Opens the flyouts that apply to <paramref name="node"/> at <paramref name="position"/>; false when none applies.</summary>
	public static bool ShowFor(MgView node, Point position)
	{
		if (!AreEnabled || node.Root is not { } root)
			return false;
		var flyouts = Collect(node);
		return flyouts.Count > 0 && Show(root, Entries(flyouts), position);
	}

	/// <summary>How a text box's menus show the flyouts that apply to it, and which.</summary>
	public static (MgTextMenuFlyouts Mode, IReadOnlyList<IMenuFlyout> Flyouts) ForText(MgView text)
	{
		if (!AreEnabled)
			return (MgTextMenuFlyouts.None, Array.Empty<IMenuFlyout>());
		if (AddsItemsToTextMenus)
		{
			var flyouts = Collect(text);
			return (flyouts.Count > 0 ? MgTextMenuFlyouts.Merge : MgTextMenuFlyouts.None, flyouts);
		}
		return FlyoutOf(text) is { } own ? (MgTextMenuFlyouts.Replace, [own]) : (MgTextMenuFlyouts.None, Array.Empty<IMenuFlyout>());
	}

	static MgTextBoxView? TextBoxOf(MgView? node)
	{
		for (var current = node; current is not null && current is not MgRoot; current = current.Parent)
		{
			if (current is MgTextBoxView text)
				return text;
		}
		return null;
	}

	/// <summary>The MAUI view of the element a node belongs to (a control's inner parts belong to the control).</summary>
	static IView? ElementOf(MgView node)
	{
		for (var current = node; current is not null && current is not MgRoot; current = current.Parent)
		{
			if (current.VirtualView is { } view)
				return view;
		}
		return null;
	}

	/// <summary>Whether the element does something itself on a long press: a long-press gesture, or a drag gesture that can drag.</summary>
	static bool HasLongPressHandler(MgView node)
		=> ElementOf(node) is View { GestureRecognizers: { Count: > 0 } recognizers }
			&& recognizers.Any(r => r is LongPressGestureRecognizer || r is DragGestureRecognizer { CanDrag: true });

	/// <summary>Whether a long press on <paramref name="target"/> does something else than opening a context menu.</summary>
	static bool DefersLongPress(MgView target)
	{
		if (!target.IsEffectivelyEnabled)
			return true;
		// Text keeps selecting text on a long press; its edit menu shows the items instead.
		if (TextBoxOf(target) is not null)
			return true;
		// UIKit's context menu takes the long press over.
		if (Style == MgContextFlyoutStyle.Apple)
			return false;
		return HasLongPressHandler(target);
	}

	// ── Input, watched by the window ────────────────────────────────────────

	sealed class Tracker
	{
		// A touch or pen press that may become a long press.
		public long PressId = -1;
		public Point PressStart;
		public MgView? PressTarget;
		public IDispatcherTimer? PressTimer;

		// A secondary click whose release opens the menu.
		public long SecondaryId = -1;
		public MgView? SecondaryTarget;

		// A held confirm key (Android).
		public string? Key;
		public MgKeyModifiers KeyModifiers;
		public string? KeyCode;
		public MgView? KeyTarget;
		public IDispatcherTimer? KeyTimer;
		public bool KeyMenuShown;
		public bool Replaying;

		public void CancelPress()
		{
			PressTimer?.Stop();
			PressTimer = null;
			PressId = -1;
			PressTarget = null;
		}
	}

	static Tracker TrackerOf(MgRoot root) => Trackers.GetValue(root, static _ => new Tracker());

	static IDispatcherTimer? StartTimer(Action tick)
	{
		var timer = Dispatcher.GetForCurrentThread()?.CreateTimer();
		if (timer is null)
			return null;
		timer.Interval = LongPressDelay;
		timer.IsRepeating = false;
		timer.Tick += (_, _) => tick();
		timer.Start();
		return timer;
	}

	/// <summary>A press starts (before the views see it): a touch or pen press may become a long press.</summary>
	internal static void OnPointerPressed(MgRoot root, long id, MgView? target, MgPointerEventArgs e)
	{
		var tracker = TrackerOf(root);
		tracker.CancelPress();
		if (target is null || e.Device == MgPointerDevice.Mouse || e.Buttons.HasFlag(MgPointerButtons.Secondary) || !AreEnabled)
			return;
		if (Collect(target).Count == 0 || DefersLongPress(target))
			return;
		tracker.PressId = id;
		tracker.PressStart = e.WindowPosition;
		tracker.PressTarget = target;
		tracker.PressTimer = StartTimer(() =>
		{
			if (tracker.PressId != id || tracker.PressTarget is not { } pressed)
				return;
			var at = tracker.PressStart;
			tracker.CancelPress();
			var flyouts = Collect(pressed);
			if (flyouts.Count == 0 || pressed.Root != root)
				return;
			// The menu takes the press over: the views get a cancel (a button doesn't click, a drag doesn't start).
			root.OnPointerCanceled(id);
			Show(root, Entries(flyouts), at);
		});
	}

	/// <summary>
	/// A secondary click that no view handled (the views saw it first): the context menu opens on its release. True
	/// when the press is taken.
	/// </summary>
	internal static bool TakeSecondaryPress(MgRoot root, long id, MgView? target, MgPointerEventArgs e)
	{
		if (target is null || e.Device == MgPointerDevice.Touch || !e.Buttons.HasFlag(MgPointerButtons.Secondary) || !AreEnabled
			|| TextBoxOf(target) is not null || Collect(target).Count == 0)
			return false;
		var tracker = TrackerOf(root);
		tracker.SecondaryId = id;
		tracker.SecondaryTarget = target;
		return true;
	}

	internal static void OnPointerMoved(MgRoot root, long id, Point position)
	{
		if (!Trackers.TryGetValue(root, out var tracker) || tracker.PressId != id)
			return;
		if (Math.Abs(position.X - tracker.PressStart.X) + Math.Abs(position.Y - tracker.PressStart.Y) > TouchSlop)
			tracker.CancelPress();
	}

	/// <summary>A press ends. True when it was a secondary click taken by <see cref="TakeSecondaryPress"/> (its menu opens).</summary>
	internal static bool OnPointerReleased(MgRoot root, long id, Point position)
	{
		if (!Trackers.TryGetValue(root, out var tracker))
			return false;
		if (tracker.PressId == id)
			tracker.CancelPress();
		if (tracker.SecondaryId != id)
			return false;
		var target = tracker.SecondaryTarget;
		tracker.SecondaryId = -1;
		tracker.SecondaryTarget = null;
		if (target is not null && target.Root == root)
			ShowFor(target, position);
		return true;
	}

	internal static void OnPointerCanceled(MgRoot root, long id)
	{
		if (!Trackers.TryGetValue(root, out var tracker))
			return;
		if (tracker.PressId == id)
			tracker.CancelPress();
		if (tracker.SecondaryId == id)
		{
			tracker.SecondaryId = -1;
			tracker.SecondaryTarget = null;
		}
	}

	/// <summary>Where a menu opened from the keyboard opens: the middle of the focused view.</summary>
	static Point KeyboardPosition(MgView view) => view.ToRoot(new Point(view.Width / 2, view.Height / 2));

	/// <summary>
	/// A key goes down, before the views see it. True when it is taken: Shift+F10 or the menu key (Windows), or a
	/// confirm key held on a focused control (Android).
	/// </summary>
	internal static bool OnKeyDown(MgRoot root, MgKeyEventArgs e)
	{
		var tracker = TrackerOf(root);
		if (tracker.Replaying || !AreEnabled)
			return false;

		// A held confirm key: its repeats are part of the hold; another key ends it (the key went down as a press).
		if (tracker.Key is { } held)
		{
			if (e.Key == held && e.IsRepeat)
				return true;
			if (tracker.KeyTimer is not null)
				EndKeyHold(root, tracker, replay: true);
		}

		var focused = root.FocusedView;
		if (Style == MgContextFlyoutStyle.Windows)
		{
			var menuKey = e.Key == "ContextMenu" && (e.Modifiers & ~MgKeyModifiers.Shift) == MgKeyModifiers.None
				|| e.Key == "F10" && e.Modifiers == MgKeyModifiers.Shift;
			if (!menuKey || focused is null || e.IsRepeat)
				return false;
			// A text box opens its own menu (or its flyout).
			if (TextBoxOf(focused) is { } text)
				return text.ShowContextMenuFromKeyboard();
			return ShowFor(focused, KeyboardPosition(focused));
		}

		if (Style != MgContextFlyoutStyle.Android || !IsKeyTrackingEnabled || e.IsRepeat || e.Modifiers != MgKeyModifiers.None
			|| e.Key is not ("Enter" or " ") || focused is null || !focused.IsEffectivelyEnabled || TextBoxOf(focused) is not null)
			return false;
		// As a native long click: the focused view must take presses (or have a flyout), and its own long press comes first.
		var receives = focused.HandlesInput || focused.Semantics.Tap is not null || FlyoutOf(focused) is not null;
		if (!receives || HasLongPressHandler(focused) || Collect(focused).Count == 0)
			return false;
		tracker.Key = e.Key;
		tracker.KeyModifiers = e.Modifiers;
		tracker.KeyCode = e.Code;
		tracker.KeyTarget = focused;
		tracker.KeyMenuShown = false;
		tracker.KeyTimer = StartTimer(() =>
		{
			if (tracker.KeyTarget is not { } target || tracker.KeyTimer is null)
				return;
			tracker.KeyTimer = null;
			tracker.KeyMenuShown = true;
			if (target.Root == root)
				ShowFor(target, KeyboardPosition(target));
		});
		return true;
	}

	/// <summary>A key goes up, before the views see it. True when it ends a held confirm key that opened the menu.</summary>
	internal static bool OnKeyUp(MgRoot root, MgKeyEventArgs e)
	{
		if (!Trackers.TryGetValue(root, out var tracker) || tracker.Key is null || tracker.Replaying || e.Key != tracker.Key)
			return false;
		if (tracker.KeyMenuShown)
		{
			// The rest of the press belongs to the menu.
			tracker.Key = null;
			tracker.KeyTarget = null;
			tracker.KeyMenuShown = false;
			return true;
		}
		// Released before the menu: the views get the press now, then this release.
		EndKeyHold(root, tracker, replay: true);
		return false;
	}

	static void EndKeyHold(MgRoot root, Tracker tracker, bool replay)
	{
		tracker.KeyTimer?.Stop();
		tracker.KeyTimer = null;
		var key = tracker.Key;
		tracker.Key = null;
		tracker.KeyTarget = null;
		tracker.KeyMenuShown = false;
		if (!replay || key is null)
			return;
		tracker.Replaying = true;
		try
		{
			root.OnKeyDown(key, tracker.KeyModifiers, isRepeat: false, tracker.KeyCode);
		}
		finally
		{
			tracker.Replaying = false;
		}
	}
}
