// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable

using MauiNt.Mcp;
using MauiNt.Platform.Windowing;

namespace MauiNt.Mcp;

/// <summary>
/// Real input for automation (docs/MCP.md, "Input"): pointer, wheel, key and text events given to a window's host as
/// its platform backend gives them (<see cref="IPlatformWindowClient"/>, device pixels, Win32 virtual keys), so they
/// take the same way as a user's input on every backend, headless included. On the UI thread.
/// </summary>
internal static class McpInput
{
	/// <summary>A point in a window, in device-independent units of its client area.</summary>
	internal readonly record struct WindowPoint(NtWindowHost Host, Point Location)
	{
		public Point Screen => new(Host.WindowFrame.X + Location.X, Host.WindowFrame.Y + Location.Y);
	}

	/// <summary>A key with the modifiers held for it.</summary>
	internal readonly record struct Stroke(int Key, KeyModifiers Modifiers, string Name)
	{
		public override string ToString() => Name;
	}

	static KeyModifiers s_held;
	static readonly HashSet<(NtWindowHost Host, int Key)> s_heldKeys = [];
	static readonly HashSet<(NtWindowHost Host, PointerButton Button, Point At)> s_heldButtons = [];

	static IPlatformWindowClient Client(NtWindowHost host) => host;

	static int Now => Environment.TickCount;

	// ---------------------------------------------------------------------------------------------------------
	// Where
	// ---------------------------------------------------------------------------------------------------------

	/// <summary>
	/// A point of an element: its middle, or x/y in it (negative: from its right or bottom edge). The element is
	/// scrolled into view first.
	/// </summary>
	internal static WindowPoint At(object target, double? x = null, double? y = null)
	{
		if (target is McpWindow window)
			target = window.Root;
		ScrollIntoView(target);
		if (!McpEngine.IsShown(target) || McpEngine.ClientBounds(target, out var host) is not { } bounds || host is null)
			throw new McpToolException($"{McpEngine.Describe(target).ToJsonString()} is not shown: it cannot take input");
		var px = x is { } dx ? (dx < 0 ? bounds.Right + dx : bounds.X + dx) : bounds.Center.X;
		var py = y is { } dy ? (dy < 0 ? bounds.Bottom + dy : bounds.Y + dy) : bounds.Center.Y;
		return new WindowPoint(host, new Point(px, py));
	}

	/// <summary>A point of the active window's client area.</summary>
	internal static WindowPoint AtActiveWindow(double x, double y) => new(ActiveHost(), new Point(x, y));

	/// <summary>A point of the screen (device-independent units): the topmost window there.</summary>
	internal static WindowPoint AtScreen(Point screen)
	{
		foreach (var host in McpEngine.Hosts().Reverse())
		{
			var frame = host.WindowFrame;
			if (frame.Contains(screen))
				return new WindowPoint(host, new Point(screen.X - frame.X, screen.Y - frame.Y));
		}
		throw new McpToolException($"no window of the application is at {screen.X:0},{screen.Y:0}");
	}

	/// <summary>The window input goes to: the newest window shown.</summary>
	internal static NtWindowHost ActiveHost()
		=> McpEngine.Hosts().LastOrDefault() ?? throw new McpToolException("no window is shown");

	/// <summary>Scrolls the scroll views around an element so that it is in view (no animation).</summary>
	internal static void ScrollIntoView(object target)
	{
		if (target is not Element element)
			return;
		var scrolled = false;
		for (var parent = element.Parent; parent is not null; parent = parent.Parent)
		{
			if (parent is ScrollView scroll && element is VisualElement visual)
			{
				if (McpEngine.ClientBounds(scroll, out _) is { } viewport && McpEngine.ClientBounds(visual, out _) is { } bounds
					&& viewport.Contains(bounds.Center))
				{
					continue;
				}
				_ = scroll.ScrollToAsync(visual, ScrollToPosition.MakeVisible, animated: false);
				scrolled = true;
			}
		}
		if (scrolled && McpEngine.ViewOf(element)?.Root is { } root)
			root.UpdateLayout();
	}

	// ---------------------------------------------------------------------------------------------------------
	// Pointer
	// ---------------------------------------------------------------------------------------------------------

	internal static PointerButton Button(string? name) => (name ?? "left").ToLowerInvariant() switch
	{
		"left" or "" => PointerButton.Left,
		"right" => PointerButton.Right,
		"middle" => PointerButton.Middle,
		"x1" => PointerButton.XButton1,
		"x2" => PointerButton.XButton2,
		_ => throw new McpToolException($"unknown button '{name}' (left, right, middle, x1, x2)"),
	};

	static void Pointer(WindowPoint point, PointerEventKind kind, PointerButton button = PointerButton.None, int clicks = 0, double wheelX = 0, double wheelY = 0)
	{
		var scale = point.Host.Scale;
		Client(point.Host).OnPointer(new PointerEvent(kind, point.Location.X * scale, point.Location.Y * scale, button, clicks, wheelX, wheelY, s_held, Now));
	}

	internal static void Move(WindowPoint point) => Pointer(point, PointerEventKind.Move);

	internal static void Down(WindowPoint point, PointerButton button = PointerButton.Left)
	{
		Move(point);
		Pointer(point, PointerEventKind.ButtonDown, button, 1);
		s_heldButtons.Add((point.Host, button, point.Location));
	}

	internal static void Up(WindowPoint point, PointerButton button = PointerButton.Left)
	{
		Pointer(point, PointerEventKind.ButtonUp, button, 1);
		s_heldButtons.RemoveWhere(b => b.Host == point.Host && b.Button == button);
	}

	internal static void Click(WindowPoint point, PointerButton button = PointerButton.Left)
	{
		Move(point);
		Pointer(point, PointerEventKind.ButtonDown, button, 1);
		Pointer(point, PointerEventKind.ButtonUp, button, 1);
	}

	internal static void DoubleClick(WindowPoint point, PointerButton button = PointerButton.Left)
	{
		Move(point);
		Pointer(point, PointerEventKind.ButtonDown, button, 1);
		Pointer(point, PointerEventKind.ButtonUp, button, 1);
		Pointer(point, PointerEventKind.ButtonDown, button, 2);
		Pointer(point, PointerEventKind.ButtonUp, button, 2);
	}

	/// <summary>The wheel: <paramref name="delta"/> in Win32 units (120 a notch, positive away from the user).</summary>
	internal static void Wheel(WindowPoint point, int delta, int deltaX = 0)
	{
		Move(point);
		Pointer(point, PointerEventKind.Wheel, wheelX: deltaX / 120.0, wheelY: delta / 120.0);
	}

	/// <summary>A drag from one point to another (screen coordinates for the end), in steps.</summary>
	internal static void Drag(WindowPoint start, Point endScreen, PointerButton button = PointerButton.Left, int steps = 8)
	{
		var frame = start.Host.WindowFrame;
		var end = new Point(endScreen.X - frame.X, endScreen.Y - frame.Y);
		Down(start, button);
		steps = Math.Clamp(steps, 1, 200);
		for (var i = 1; i <= steps; i++)
		{
			var t = (double)i / steps;
			Move(start with { Location = new Point(start.Location.X + (end.X - start.Location.X) * t, start.Location.Y + (end.Y - start.Location.Y) * t) });
		}
		Up(start with { Location = end }, button);
	}

	/// <summary>Runs <paramref name="action"/> with keys held (Control, Shift, Alt, Meta), pressed and released around it.</summary>
	internal static void WithModifiers(KeyModifiers modifiers, Action action)
	{
		if (modifiers == KeyModifiers.None)
		{
			action();
			return;
		}
		var host = ActiveHost();
		var added = modifiers & ~s_held;
		foreach (var key in ModifierKeys(added))
			Key(host, key, down: true);
		try
		{
			action();
		}
		finally
		{
			foreach (var key in ModifierKeys(added).Reverse())
				Key(host, key, down: false);
		}
	}

	// ---------------------------------------------------------------------------------------------------------
	// Keys
	// ---------------------------------------------------------------------------------------------------------

	static IEnumerable<int> ModifierKeys(KeyModifiers modifiers)
	{
		if ((modifiers & KeyModifiers.Control) != 0)
			yield return 0x11;
		if ((modifiers & KeyModifiers.Shift) != 0)
			yield return 0x10;
		if ((modifiers & KeyModifiers.Alt) != 0)
			yield return 0x12;
		if ((modifiers & KeyModifiers.Meta) != 0)
			yield return 0x5B;
	}

	static KeyModifiers ModifierOf(int key) => key switch
	{
		0x11 or 0xA2 or 0xA3 => KeyModifiers.Control,
		0x10 or 0xA0 or 0xA1 => KeyModifiers.Shift,
		0x12 or 0xA4 or 0xA5 => KeyModifiers.Alt,
		0x5B or 0x5C => KeyModifiers.Meta,
		_ => KeyModifiers.None,
	};

	static void Key(NtWindowHost host, int key, bool down)
	{
		var modifier = ModifierOf(key);
		if (down)
		{
			s_held |= modifier;
			s_heldKeys.Add((host, key));
		}
		Client(host).OnKey(new KeyEvent(down, key, 0, false, s_held, Now));
		if (!down)
		{
			s_held &= ~modifier;
			s_heldKeys.Remove((host, key));
		}
	}

	/// <summary>"Control+S", "Enter", "Shift+Tab", "F5", "a": a key and its modifiers.</summary>
	internal static Stroke ParseKeys(string text)
	{
		var parts = text.Split('+', StringSplitOptions.TrimEntries);
		var modifiers = KeyModifiers.None;
		int? key = null;
		for (var i = 0; i < parts.Length; i++)
		{
			var part = parts[i];
			if (part.Length == 0 && i == parts.Length - 1)
				part = "+";
			switch (part.ToLowerInvariant())
			{
				case "control" or "ctrl":
					modifiers |= KeyModifiers.Control;
					continue;
				case "shift":
					modifiers |= KeyModifiers.Shift;
					continue;
				case "alt" or "option":
					modifiers |= KeyModifiers.Alt;
					continue;
				case "meta" or "windows" or "win" or "cmd" or "command" or "super":
					modifiers |= KeyModifiers.Meta;
					continue;
			}
			key = KeyCode(part) ?? throw new McpToolException($"unknown key '{part}' (names such as Enter, Tab, Escape, Back, Delete, Home, Left, F5, A, D1, Space, OemPlus)");
		}
		if (key is null)
		{
			// Modifiers alone: the last one is the key.
			key = ModifierKeys(modifiers).LastOrDefault();
			if (key == 0)
				throw new McpToolException($"no key in '{text}'");
		}
		return new Stroke(key.Value, modifiers, text);
	}

	static int? KeyCode(string name)
	{
		var lower = name.ToLowerInvariant();
		switch (lower)
		{
			case "enter" or "return":
				return 0x0D;
			case "tab":
				return 0x09;
			case "escape" or "esc":
				return 0x1B;
			case "space" or " ":
				return 0x20;
			case "back" or "backspace":
				return 0x08;
			case "delete" or "del":
				return 0x2E;
			case "insert" or "ins":
				return 0x2D;
			case "home":
				return 0x24;
			case "end":
				return 0x23;
			case "pageup" or "prior":
				return 0x21;
			case "pagedown" or "next":
				return 0x22;
			case "left" or "arrowleft":
				return 0x25;
			case "up" or "arrowup":
				return 0x26;
			case "right" or "arrowright":
				return 0x27;
			case "down" or "arrowdown":
				return 0x28;
			case "apps" or "contextmenu":
				return 0x5D;
			case "oemplus" or "=" or "+":
				return 0xBB;
			case "oemminus" or "-":
				return 0xBD;
			case "oemcomma" or ",":
				return 0xBC;
			case "oemperiod" or ".":
				return 0xBE;
			case "oemquestion" or "/":
				return 0xBF;
			case "oemsemicolon" or ";":
				return 0xBA;
			case "oemquotes" or "'":
				return 0xDE;
			case "oemopenbrackets" or "[":
				return 0xDB;
			case "oemclosebrackets" or "]":
				return 0xDD;
			case "oembackslash" or "\\":
				return 0xDC;
			case "oemtilde" or "`":
				return 0xC0;
			case "multiply":
				return 0x6A;
			case "add":
				return 0x6B;
			case "subtract":
				return 0x6D;
			case "divide":
				return 0x6F;
			case "decimal":
				return 0x6E;
		}
		if (name.Length == 1 && char.IsAsciiLetterOrDigit(name[0]))
			return char.ToUpperInvariant(name[0]);
		if (lower.Length == 2 && lower[0] == 'd' && char.IsAsciiDigit(lower[1]))
			return lower[1];
		if (lower.StartsWith("numpad", StringComparison.Ordinal) && lower.Length == 7 && char.IsAsciiDigit(lower[6]))
			return 0x60 + (lower[6] - '0');
		if (lower.Length is >= 2 and <= 3 && lower[0] == 'f' && int.TryParse(lower[1..], out var f) && f is >= 1 and <= 24)
			return 0x70 + f - 1;
		return null;
	}

	/// <summary>A key pressed and released with its modifiers; a printable key also types its character, as a keyboard does.</summary>
	internal static void Press(NtWindowHost host, Stroke stroke)
	{
		var modifiers = ModifierKeys(stroke.Modifiers & ~s_held).ToList();
		foreach (var modifier in modifiers)
			Key(host, modifier, down: true);
		Key(host, stroke.Key, down: true);
		if ((s_held & (KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta)) == 0 && Character(stroke.Key, (s_held & KeyModifiers.Shift) != 0) is { } character)
			Client(host).OnTextInput(character);
		Key(host, stroke.Key, down: false);
		foreach (var modifier in Enumerable.Reverse(modifiers))
			Key(host, modifier, down: false);
	}

	internal static void KeyDown(NtWindowHost host, Stroke stroke)
	{
		foreach (var modifier in ModifierKeys(stroke.Modifiers & ~s_held))
			Key(host, modifier, down: true);
		Key(host, stroke.Key, down: true);
	}

	internal static void KeyUp(NtWindowHost host, Stroke stroke)
	{
		Key(host, stroke.Key, down: false);
		foreach (var modifier in ModifierKeys(stroke.Modifiers).Reverse())
		{
			if (s_heldKeys.Contains((host, modifier)))
				Key(host, modifier, down: false);
		}
	}

	static string? Character(int key, bool shift) => key switch
	{
		0x20 => " ",
		>= 0x30 and <= 0x39 when !shift => ((char)key).ToString(),
		>= 0x41 and <= 0x5A => (shift ? (char)key : char.ToLowerInvariant((char)key)).ToString(),
		>= 0x60 and <= 0x69 => ((char)('0' + key - 0x60)).ToString(),
		_ => null,
	};

	/// <summary>Types text: each character as text input; line breaks and tabs as their keys.</summary>
	internal static void Type(NtWindowHost host, string text)
	{
		foreach (var c in text.ReplaceLineEndings("\n"))
		{
			switch (c)
			{
				case '\n':
					Press(host, new Stroke(0x0D, KeyModifiers.None, "Enter"));
					break;
				case '\t':
					Press(host, new Stroke(0x09, KeyModifiers.None, "Tab"));
					break;
				case '\b':
					Press(host, new Stroke(0x08, KeyModifiers.None, "Back"));
					break;
				default:
					Client(host).OnTextInput(c.ToString());
					break;
			}
		}
	}

	/// <summary>Releases the keys and buttons a client held and did not release (it went away).</summary>
	internal static void ReleaseHeld()
	{
		var loop = McpUi.Loop;
		if (loop is null)
			return;
		loop.Post(() =>
		{
			foreach (var (host, key) in s_heldKeys.ToList())
			{
				if (!host.IsClosed)
					Key(host, key, down: false);
			}
			foreach (var (host, button, at) in s_heldButtons.ToList())
			{
				if (!host.IsClosed)
					Up(new WindowPoint(host, at), button);
			}
			s_heldKeys.Clear();
			s_heldButtons.Clear();
			s_held = KeyModifiers.None;
		});
	}
}
