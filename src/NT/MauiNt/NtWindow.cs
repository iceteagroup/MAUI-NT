// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Essentials;
using MauiNt.Platform.Windowing;
using Microsoft.Maui.Controls;
using MauiWindow = Microsoft.Maui.Controls.Window;

namespace MauiNt;

/// <summary>
/// What a desktop window has and .NET MAUI's <see cref="MauiWindow"/> does not: its state (minimized, maximized), a title bar that is a view of
/// the application, and hiding it while the application goes on. (That a close can be called off is <c>Window.Closing</c>.)
/// </summary>
/// <example>
/// <code>
/// NtWindow.SetTitleBarView(window, bar);                                  // the bar is the caption: it drags the window
/// NtWindow.SetState(window, PlatformWindowState.Maximized);
/// window.PropertyChanged += (_, e) => { if (e.PropertyName == "State") Draw(NtWindow.GetState(window)); };
/// </code>
/// </example>
public static class NtWindow
{
	/// <summary>
	/// Minimized, maximized or neither. It follows what the user does with the system's controls, and setting it does the same to the window; the
	/// window's <c>PropertyChanged</c> says when it changed.
	/// </summary>
	public static readonly BindableProperty StateProperty = BindableProperty.CreateAttached("State", typeof(PlatformWindowState), typeof(NtWindow), PlatformWindowState.Normal,
		propertyChanged: static (window, _, value) => HostOf(window)?.ApplyState((PlatformWindowState)value));

	/// <summary>
	/// The view of the window's page that is its title bar, or null for the system's. The page then has the whole window, and the view is the
	/// caption: the pointer drags the window on it, a double click maximizes it and the edges snap, all done by the system. What in it takes a
	/// press (a button, a field, a view with a gesture) keeps the press. macOS keeps its three window buttons over the view's left end; elsewhere
	/// the application draws its own, with <see cref="StateProperty"/> and <c>Application.CloseWindow</c> or <see cref="RequestClose"/> behind them.
	/// </summary>
	public static readonly BindableProperty TitleBarViewProperty = BindableProperty.CreateAttached("TitleBarView", typeof(View), typeof(NtWindow), null,
		propertyChanged: static (window, _, _) => HostOf(window)?.ApplyTitleBar());

	internal static readonly BindablePropertyKey HasTitleBarPropertyKey = BindableProperty.CreateAttachedReadOnly("HasTitleBar", typeof(bool), typeof(NtWindow), false);

	/// <summary>The view in the title bar that maximizes and restores: Windows 11 shows its snap layouts over it. It takes its own press.</summary>
	public static readonly BindableProperty MaximizeButtonProperty = BindableProperty.CreateAttached("MaximizeButton", typeof(View), typeof(NtWindow), null);

	public static PlatformWindowState GetState(BindableObject window) => (PlatformWindowState)window.GetValue(StateProperty);
	public static void SetState(BindableObject window, PlatformWindowState value) => window.SetValue(StateProperty, value);
	public static View? GetTitleBarView(BindableObject window) => (View?)window.GetValue(TitleBarViewProperty);
	public static void SetTitleBarView(BindableObject window, View? value) => window.SetValue(TitleBarViewProperty, value);
	public static View? GetMaximizeButton(BindableObject window) => (View?)window.GetValue(MaximizeButtonProperty);
	public static void SetMaximizeButton(BindableObject window, View? value) => window.SetValue(MaximizeButtonProperty, value);

	/// <summary>
	/// Whether the title bar is the application's (<see cref="TitleBarViewProperty"/>): known once the window has its platform window, and the window's
	/// <c>PropertyChanged</c> says when it changed. False where the platform keeps its own frame or has none (a browser, a phone): the application
	/// leaves its window buttons out there.
	/// </summary>
	public static readonly BindableProperty HasTitleBarProperty = HasTitleBarPropertyKey.BindableProperty;

	public static bool GetHasTitleBar(BindableObject window) => (bool)window.GetValue(HasTitleBarProperty);

	/// <summary>Closes the window as its close button does: <c>Window.Closing</c> may call it off. Returns whether it closed.</summary>
	public static bool RequestClose(MauiWindow window) => HostOf(window)?.RequestClose() == true;

	/// <summary>Takes the window off the screen and the taskbar; the application goes on (a tray icon brings it back with <see cref="Show"/>).</summary>
	public static void Hide(MauiWindow window) => HostOf(window)?.HomeWindow.Hide();

	/// <summary>Shows the window again, restores it when it is minimized, and brings it to the front.</summary>
	public static void Show(MauiWindow window) => HostOf(window)?.Activate();

	internal static NtWindowHost? HostOf(BindableObject? window)
		=> NtEssentials.Application?.WindowHosts.FirstOrDefault(host => !host.IsClosed && ReferenceEquals(host.Root?.VirtualWindow, window));
}
