// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Runtime.CompilerServices;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>Where <see cref="Notifications"/> stacks its toasts.</summary>
public enum NotificationPlacement
{
	TopRight,
	BottomRight,
	TopCenter,
	BottomCenter,
}

/// <summary>
/// Toasts: <see cref="Show"/> stacks an <see cref="InfoBar"/> over the window of an
/// element, newest last, and closes it after its duration (zero keeps it until it is closed). The toasts sit in a
/// non-modal overlay: the page under them keeps working. They are ordinary InfoBars in the window's tree, so automation
/// reads and closes them like any other.
/// </summary>
public static class Notifications
{
	sealed class Host
	{
		public required ModernOverlay Overlay;
		public required VerticalStackLayout Stack;
	}

	static readonly ConditionalWeakTable<Window, Host> s_hosts = new();

	/// <summary>Gets or sets where the toasts stack.</summary>
	public static NotificationPlacement Placement { get; set; } = NotificationPlacement.BottomRight;

	/// <summary>Gets or sets the most toasts shown (the oldest closes first).</summary>
	public static int MaxShown { get; set; } = 4;

	/// <summary>Gets or sets how long a toast stays by default.</summary>
	public static TimeSpan DefaultDuration { get; set; } = TimeSpan.FromSeconds(5);

	/// <summary>Shows a toast over the window of <paramref name="anchor"/>; returns it, or null when the anchor is not shown.</summary>
	public static InfoBar? Show(VisualElement anchor, string title, string? message = null, InfoBarSeverity severity = InfoBarSeverity.Informational,
		TimeSpan? duration = null, string? actionText = null, Action? action = null)
	{
		var window = anchor.Window;
		if (window is null)
			return null;
		if (!s_hosts.TryGetValue(window, out var host))
		{
			var stack = new VerticalStackLayout { Spacing = 8, WidthRequest = 360, Margin = new Thickness(16) };
			stack.HorizontalOptions = Placement is NotificationPlacement.TopCenter or NotificationPlacement.BottomCenter ? LayoutOptions.Center : LayoutOptions.End;
			stack.VerticalOptions = Placement is NotificationPlacement.TopRight or NotificationPlacement.TopCenter ? LayoutOptions.Start : LayoutOptions.End;
			var root = new Grid { stack };
			if (ModernOverlay.Show(anchor, root, modal: false) is not { } overlay)
				return null;
			overlay.CardView = stack;
			host = new Host { Overlay = overlay, Stack = stack };
			s_hosts.Add(window, host);
		}
		var toast = new InfoBar
		{
			Title = title,
			Message = message,
			Severity = severity,
			ActionText = actionText,
			AutomationId = "Toast",
			Shadow = new Shadow { Radius = 14, Opacity = 0.16f, Offset = new Point(0, 4), Brush = Colors.Black },
		};
		toast.ActionClicked += (s, e) =>
		{
			action?.Invoke();
			Close(toast);
		};
		toast.Closed += (s, e) => Close(toast);
		host.Stack.Add(toast);
		SemanticScreenReader.Announce(toast.Spoken);
		while (host.Stack.Count > Math.Max(1, MaxShown))
			host.Stack.RemoveAt(0);
		var stay = duration ?? DefaultDuration;
		if (stay > TimeSpan.Zero)
			anchor.Dispatcher.DispatchDelayed(stay, () => Close(toast));
		return toast;
	}

	/// <summary>Closes a toast.</summary>
	public static void Close(InfoBar toast)
	{
		foreach (var (window, host) in s_hosts)
		{
			if (!host.Stack.Remove(toast))
				continue;
			if (host.Stack.Count == 0)
			{
				host.Overlay.Close();
				s_hosts.Remove(window);
			}
			return;
		}
	}

	/// <summary>The toasts shown over the window of <paramref name="anchor"/>.</summary>
	public static IReadOnlyList<InfoBar> Shown(VisualElement anchor) =>
		anchor.Window is { } window && s_hosts.TryGetValue(window, out var host) ? host.Stack.OfType<InfoBar>().ToList() : [];
}
