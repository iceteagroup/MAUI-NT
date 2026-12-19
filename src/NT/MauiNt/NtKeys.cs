// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

namespace MauiNt;

/// <summary>
/// The platform layer's keys (Win32 virtual-key codes, as every NT backend reports them) as the drawn scene names them
/// (the DOM's <c>KeyboardEvent.key</c> values: "Enter", "ArrowLeft", "a").
/// </summary>
static class NtKeys
{
	public static string? Name(int vk, bool shift) => vk switch
	{
		0x08 => "Backspace",
		0x09 => "Tab",
		0x0D => "Enter",
		0x10 or 0xA0 or 0xA1 => "Shift",
		0x11 or 0xA2 or 0xA3 => "Control",
		0x12 or 0xA4 or 0xA5 => "Alt",
		0x13 => "Pause",
		0x14 => "CapsLock",
		0x1B => "Escape",
		0x20 => " ",
		0x21 => "PageUp",
		0x22 => "PageDown",
		0x23 => "End",
		0x24 => "Home",
		0x25 => "ArrowLeft",
		0x26 => "ArrowUp",
		0x27 => "ArrowRight",
		0x28 => "ArrowDown",
		0x2C => "PrintScreen",
		0x2D => "Insert",
		0x2E => "Delete",
		>= 0x30 and <= 0x39 => ((char)vk).ToString(),
		>= 0x41 and <= 0x5A => (shift ? (char)vk : char.ToLowerInvariant((char)vk)).ToString(),
		0x5B or 0x5C => "Meta",
		0x5D => "ContextMenu",
		>= 0x60 and <= 0x69 => ((char)('0' + vk - 0x60)).ToString(),
		0x6A => "*",
		0x6B => "+",
		0x6D => "-",
		0x6E => ".",
		0x6F => "/",
		>= 0x70 and <= 0x87 => "F" + (vk - 0x70 + 1),
		0x90 => "NumLock",
		0x91 => "ScrollLock",
		0xBA => ";",
		0xBB => "=",
		0xBC => ",",
		0xBD => "-",
		0xBE => ".",
		0xBF => "/",
		0xC0 => "`",
		0xDB => "[",
		0xDC => "\\",
		0xDD => "]",
		0xDE => "'",
		_ => null,
	};
}
