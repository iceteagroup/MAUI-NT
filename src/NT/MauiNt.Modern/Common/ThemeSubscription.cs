// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Theming;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

/// <summary>
/// A view's subscription to <see cref="NtTheme.Changed"/> and, when asked for, to <see cref="MgFonts.FontsChanged"/>. These
/// events are static and a view keeps its parent when its window closes, so the subscription holds the view weakly: a
/// closed window can be collected.
/// </summary>
sealed class ThemeSubscription
{
	readonly WeakReference<View> _view;
	readonly Action<View> _changed;
	readonly bool _fonts;
	bool _active;

	/// <param name="view">The view to tell.</param>
	/// <param name="changed">What to do, on the view's dispatcher. A static lambda: one that captures the view would keep it.</param>
	/// <param name="fonts">Whether to follow the registered fonts too.</param>
	public ThemeSubscription(View view, Action<View> changed, bool fonts = false)
	{
		_view = new WeakReference<View>(view);
		_changed = changed;
		_fonts = fonts;
	}

	/// <summary>Starts (again) or stops following the events.</summary>
	public bool Active
	{
		get => _active;
		set
		{
			if (_active == value)
				return;
			_active = value;
			if (value)
			{
				NtTheme.Changed += OnChanged;
				if (_fonts)
					MgFonts.FontsChanged += OnChanged;
			}
			else
			{
				NtTheme.Changed -= OnChanged;
				if (_fonts)
					MgFonts.FontsChanged -= OnChanged;
			}
		}
	}

	void OnChanged(object? sender, EventArgs e)
	{
		if (_view.TryGetTarget(out var view))
			view.Dispatcher.Dispatch(() => _changed(view));
		else
			Active = false;
	}
}
