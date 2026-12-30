// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Modern;

public partial class CalendarView : IMgDrawableViewSource, IAutomationData
{
	MgPointerDevice _device;
	MgKeyModifiers _modifiers;
	bool _byKeyboard;
	PointF _pressedAt;
	PointF? _swipe;

	MgDrawableView IMgDrawableViewSource.CreateDrawableView() => new Node(this);

	/// <summary>The node of the calendar: the keyboard, and the parts for a screen reader.</summary>
	sealed class Node : MgDrawableView
	{
		readonly CalendarView _owner;

		internal Node(CalendarView owner)
		{
			_owner = owner;
			IsFocusable = true;
			Semantics.Role = MgSemanticRole.Grid;
			PointerPressed += (_, e) => (owner._device, owner._modifiers) = (e.Device, e.Modifiers);
			PointerWheel += (_, e) =>
			{
				// On a page that scrolls, the wheel is the page's until the user is in the calendar.
				if (!IsFocused || !IsEffectivelyEnabled || e.WheelDelta.Y == 0)
					return;
				owner.Page(e.WheelDelta.Y > 0 ? 1 : -1);
				e.Handled = true;
			};
			KeyDown += (_, e) =>
			{
				if (IsEffectivelyEnabled && owner.OnKey(e))
					e.Handled = true;
			};
			FocusChanged += (_, focused) =>
			{
				owner._byKeyboard &= focused;
				Invalidate();
			};
		}

		protected internal override bool DrawsDefaultFocusRing => false;

		protected internal override string? SemanticText => _owner.TitleOf(_owner.DisplayDate);

		protected internal override string? SemanticValue => _owner.SelectionText;

		protected internal override MgSemanticCollection? SemanticCollection
		{
			get
			{
				var mode = _owner.SelectionMode switch
				{
					CalendarSelectionMode.SingleDate => MgSemanticSelectionMode.Single,
					CalendarSelectionMode.None => MgSemanticSelectionMode.None,
					_ => MgSemanticSelectionMode.Multiple,
				};
				var cells = _owner.Parts().Where(IsCell).ToList();
				return new(cells.Count, _owner.DisplayMode == CalendarMode.Month ? Weeks : cells.Select(c => c.Row).DefaultIfEmpty().Max() + 1, _owner.DisplayMode == CalendarMode.Month ? 7 : 4, mode);
			}
		}

		static bool IsCell(Part part) => part.Kind is (PartKind.Day or PartKind.Month or PartKind.Year) && !part.Outside;

		protected internal override void AddVirtualSemantics(List<MgVirtualSemantic> items)
		{
			var parts = _owner.Parts().Where(p => IsCell(p) || p.Kind is PartKind.Previous or PartKind.Next or PartKind.Title or PartKind.Today).ToList();
			var (count, index, focused, range) = (parts.Count(IsCell), 0, _owner.FocusDay, _owner.RangeToDraw);
			foreach (var part in parts)
			{
				var (a, b) = (ToRoot(part.Bounds.Location), ToRoot(new Point(part.Bounds.Right, part.Bounds.Bottom)));
				var bounds = new Rect(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y));
				var enabled = _owner.IsEnabledPart(part);
				if (!IsCell(part))
				{
					items.Add(new MgVirtualSemantic(MgSemanticRole.Button, _owner.LabelOf(part), bounds, null) { Enabled = enabled });
					continue;
				}
				var isDay = part.Kind == PartKind.Day;
				var special = isDay ? _owner.SpecialOf(part.Date).Select(s => s.Text ?? s.Caption) : [];
				var selected = isDay
					? range?.Contains(part.Date) == true || (_owner.SelectionMode != CalendarSelectionMode.SingleRange && _owner.IsSelected(part.Date))
					: _owner.SelectionStart is { } start && start >= part.Date && start <= _owner.EndOf(part);
				var hints = (isDay && part.Date == DateTime.Today ? special.Prepend(ModernText.Today) : special).Where(t => !string.IsNullOrEmpty(t));
				items.Add(new MgVirtualSemantic(MgSemanticRole.Cell, _owner.LabelOf(part), bounds, selected)
				{
					Enabled = enabled,
					CollectionItem = new MgSemanticCollectionItem(index++, count, part.Row, part.Column),
					Hint = string.Join(", ", hints) is { Length: > 0 } hint ? hint : null,
					IsFocused = IsFocused && focused >= part.Date && focused <= _owner.EndOf(part),
				});
			}
		}
	}

	/// <summary>The selection in words, for a screen reader.</summary>
	string? SelectionText
	{
		get
		{
			var culture = Days.Culture;
			return SelectionMode switch
			{
				CalendarSelectionMode.SingleDate when SelectedDate is { } day => Days.Clamp(day).ToString("D", culture),
				CalendarSelectionMode.SingleRange when SelectedRange is { } range => range.Days == 1 ? Days.Clamp(range.Start).ToString("D", culture) : $"{Days.Clamp(range.Start).ToString("D", culture)} – {Days.Clamp(range.End).ToString("D", culture)}",
				CalendarSelectionMode.MultipleRange when SelectedDates.Count > 0 => string.Join("; ", SelectedDates.Take(10).Select(d => Days.Clamp(d).ToString("d", culture))) + (SelectedDates.Count > 10 ? "…" : ""),
				_ => null,
			};
		}
	}

	// ── Pointer ─

	protected override bool DragsWithoutPart => true;

	protected override void OnPressed(PointF point, string? part)
	{
		_byKeyboard = false;
		_pressedAt = point;
		_swipe = null;
		_dragFrom = null;
	}

	protected override void OnDragged(PointF point, string? pressedPart)
	{
		if (_device == MgPointerDevice.Touch)
		{
			_swipe = new PointF(point.X - _pressedAt.X, point.Y - _pressedAt.Y);
			return;
		}
		// A range with the mouse: from the day where the button went down to the one under the pointer.
		if (SelectionMode is not (CalendarSelectionMode.SingleRange or CalendarSelectionMode.MultipleRange) || DisplayMode != CalendarMode.Month)
			return;
		if (PartAt(point) is not { Kind: PartKind.Day } over)
			return;
		if (_dragFrom is null)
		{
			if (PartAt(_pressedAt) is not { Kind: PartKind.Day } pressed || pressed.Date == over.Date || !IsSelectable(pressed.Date))
				return;
			_anchor = null;
			_dragFrom = pressed.Date;
		}
		_preview = new DateRange(_dragFrom.Value, Reach(_dragFrom.Value, over.Date));
		Invalidate();
	}

	protected override bool OnReleased(PointF point, string? pressedPart, string? part)
	{
		if (_swipe is { } swipe)
		{
			_swipe = null;
			// A finger that moves turns the page and picks nothing.
			if (Math.Abs(swipe.X) >= 40 && Math.Abs(swipe.X) > Math.Abs(swipe.Y) * 1.5)
			{
				Page((swipe.X < 0) != IsRightToLeft ? 1 : -1);
				return true;
			}
			return Math.Abs(swipe.X) > 10 || Math.Abs(swipe.Y) > 10;
		}
		if (_dragFrom is null || _preview is not { } range)
			return false;
		var to = range.Start == _dragFrom ? range.End : range.Start;
		var multiple = _dragFrom.Value;
		EndDrag();
		_focus = to;
		if (SelectionMode == CalendarSelectionMode.SingleRange)
			Pick(() => SelectedRange = range);
		else
			AddDays(multiple, to);
		Picked?.Invoke();
		return true;
	}

	protected override void OnClicked(PointF point, string? part)
	{
		var extend = _modifiers.HasFlag(MgKeyModifiers.Shift);
		_modifiers = default;
		foreach (var p in Parts())
		{
			if (p.Name != part)
				continue;
			if (IsEnabledPart(p))
				Click(p, extend);
			return;
		}
	}

	void Click(Part part, bool extend)
	{
		switch (part.Kind)
		{
			case PartKind.Previous:
				Page(-1);
				break;
			case PartKind.Next:
				Page(1);
				break;
			case PartKind.Title:
				ZoomOut(part.Date);
				break;
			case PartKind.Day:
				Choose(part.Date, extend);
				break;
			case PartKind.Today:
				GoToToday();
				break;
			default:
				ZoomIn(part.Date);
				break;
		}
	}

	/// <summary>While a range is picked, the days up to the one under the pointer show as selected.</summary>
	private protected override void OnHoverChanged(PointF? point)
	{
		if (_anchor is not { } from)
			return;
		_preview = point is { } at && PartAt(at) is { Kind: PartKind.Day } over && IsSelectable(over.Date) && Reach(from, over.Date) == over.Date ? new DateRange(from, over.Date) : null;
	}

	// ── Keyboard ─

	bool OnKey(MgKeyEventArgs e)
	{
		_byKeyboard |= e.Key != "Escape";
		if (e.Modifiers.HasFlag(MgKeyModifiers.Alt) || (e.Modifiers.HasFlag(MgKeyModifiers.Meta) && !e.Command))
			return false;
		if (e.Command && e.Key is ("ArrowUp" or "ArrowDown"))
		{
			if (e.Key == "ArrowUp")
				ZoomOut(Days.MonthStart(FocusDay));
			else if (DisplayMode != CalendarMode.Month)
				ZoomIn(FocusDay);
			return true;
		}
		switch (e.Key)
		{
			case "Enter" or " ":
				if (e.IsRepeat)
					return true;
				if (DisplayMode == CalendarMode.Month)
					Choose(FocusDay, e.Shift);
				else
					ZoomIn(FocusDay);
				return true;
			case "Escape":
				return CancelRange();
		}
		var (dates, focus) = (Days, FocusDay);
		var side = IsRightToLeft ? -1 : 1;
		DateTime? next = DisplayMode switch
		{
			CalendarMode.Month => e.Key switch
			{
				"ArrowLeft" => dates.AddDays(focus, -side),
				"ArrowRight" => dates.AddDays(focus, side),
				"ArrowUp" => dates.AddDays(focus, -7),
				"ArrowDown" => dates.AddDays(focus, 7),
				"PageUp" => e.Command ? dates.AddYears(focus, -1) : dates.AddMonths(focus, -1),
				"PageDown" => e.Command ? dates.AddYears(focus, 1) : dates.AddMonths(focus, 1),
				"Home" => dates.MonthStart(focus),
				"End" => dates.MonthEnd(focus),
				_ => null,
			},
			CalendarMode.Year => e.Key switch
			{
				"ArrowLeft" => dates.AddMonths(focus, -side),
				"ArrowRight" => dates.AddMonths(focus, side),
				"ArrowUp" => dates.AddMonths(focus, -4),
				"ArrowDown" => dates.AddMonths(focus, 4),
				"PageUp" => dates.AddYears(focus, -1),
				"PageDown" => dates.AddYears(focus, 1),
				_ => null,
			},
			_ => e.Key switch
			{
				"ArrowLeft" => dates.AddYears(focus, -side),
				"ArrowRight" => dates.AddYears(focus, side),
				"ArrowUp" => dates.AddYears(focus, -4),
				"ArrowDown" => dates.AddYears(focus, 4),
				"PageUp" => dates.AddYears(focus, -10),
				"PageDown" => dates.AddYears(focus, 10),
				_ => null,
			},
		};
		if (next is not { } to)
			return false;
		to = to < FirstAllowed ? FirstAllowed : to > LastAllowed ? LastAllowed : to;
		if (DisplayMode != CalendarMode.Month)
		{
			_focus = to;
			var (first, last) = Shown;
			if (to < first || to > last)
				DisplayDate = to;
			Invalidate();
			return true;
		}
		if (e.Shift && SelectionMode is (CalendarSelectionMode.SingleRange or CalendarSelectionMode.MultipleRange))
			Extend(focus, to);
		else
		{
			_focus = to;
			if (_anchor is { } from)
				_preview = Reach(from, to) == to ? new DateRange(from, to) : null;
		}
		ShowDate(FocusDay);
		Invalidate();
		return true;
	}

	/// <summary>Shift and an arrow: the range from where Shift went down to the day the keyboard moves to.</summary>
	void Extend(DateTime focus, DateTime to)
	{
		if (SelectionMode == CalendarSelectionMode.MultipleRange)
		{
			_focus = to;
			AddDays(focus, to);
			return;
		}
		var from = SelectedRange is { } range && _anchor is null && (range.Start == focus || range.End == focus)
			? (range.End == focus ? range.Start : range.End)
			: _anchor ?? focus;
		if (!IsSelectable(from))
		{
			_focus = to;
			return;
		}
		// A day that can't be an end is passed in the direction of the key. Where nothing follows that can, the range stays before it.
		var (step, next) = (to < focus ? -1 : 1, to);
		for (var i = 0; i < 366 && !IsSelectable(next) && next > FirstAllowed && next < LastAllowed; i++)
			next = next.AddDays(step);
		to = IsSelectable(next) && Reach(from, next) == next ? next : Reach(from, to);
		_anchor = null;
		_preview = null;
		_focus = to;
		Pick(() => SelectedRange = new DateRange(from, to));
	}

	// ── Automation (docs/MCP.md) ─

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		if (SelectionMode != CalendarSelectionMode.None)
		{
			yield return Action("select_date", "Selects a day as a click does (SelectedDatesChanged). With MultipleRange, a click on a selected day deselects it.", Param("date", typeof(DateTime), "The day: 2026-03-14."));
			yield return Action("clear_selection", "Takes the selection away.");
		}
		if (SelectionMode is CalendarSelectionMode.SingleRange or CalendarSelectionMode.MultipleRange)
			yield return Action("select_range", "Selects the days from one to another.", Param("start", typeof(DateTime), "The first day: 2026-03-02."), Param("end", typeof(DateTime), "The last day: 2026-03-06."));
		yield return Action("show_date", "Shows the month of a day.", Param("date", typeof(DateTime), "The day: 2026-03-14."));
		yield return Action("next", "Clicks the arrow to the next month, year or decade.");
		yield return Action("previous", "Clicks the arrow to the previous month, year or decade.");
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "select_date" when SelectionMode != CalendarSelectionMode.None:
				var day = Selectable(arguments, "date");
				CancelRange();
				if (SelectionMode == CalendarSelectionMode.SingleRange)
					SelectAutomated(day, day);
				else
					Choose(day, false);
				break;
			case "select_range" when SelectionMode is CalendarSelectionMode.SingleRange or CalendarSelectionMode.MultipleRange:
				SelectAutomated(Selectable(arguments, "start"), Selectable(arguments, "end"));
				break;
			case "clear_selection":
				ClearSelection();
				break;
			case "show_date":
				DisplayMode = CalendarMode.Month;
				ShowDate(Day(arguments, "date"));
				break;
			case "next" or "previous":
				if (!CanPage(action == "next" ? 1 : -1))
					throw new AutomationException("there is nothing more to show in that direction (MinimumDate, MaximumDate)");
				Page(action == "next" ? 1 : -1);
				break;
			default:
				return base.InvokeAutomation(action, arguments);
		}
		return Report(("selected", SelectedTexts), ("shown", TitleOf(DisplayDate)));
	}

	static DateTime Day(IReadOnlyDictionary<string, object?> arguments, string name) =>
		arguments.TryGetValue(name, out var value) && value is DateTime day ? day.Date : throw new AutomationException($"{name} is needed, a date such as 2026-03-14");

	internal DateTime Selectable(IReadOnlyDictionary<string, object?> arguments, string name)
	{
		var day = Day(arguments, name);
		return IsSelectable(day) ? day : throw new AutomationException($"{Iso(day)} can't be selected (MinimumDate, MaximumDate, BlackoutDates, IsDateEnabled)");
	}

	internal void CheckRange(DateTime start, DateTime end)
	{
		if (Reach(start, end) != end)
			throw new AutomationException($"the range from {Iso(start)} to {Iso(end)} goes over a day that is taken, or has more days than allowed (BlackoutDates, MaxSelectionCount)");
	}

	void SelectAutomated(DateTime start, DateTime end)
	{
		CheckRange(start, end);
		CancelRange();
		_focus = end;
		if (SelectionMode == CalendarSelectionMode.SingleRange)
			Pick(() => SelectedRange = new DateRange(start, end));
		else
			AddDays(start, end);
		ShowDate(end);
		ShowDate(start);
		Picked?.Invoke();
	}

	static string Iso(DateTime day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

	object? SelectedTexts => SelectionMode switch
	{
		CalendarSelectionMode.SingleDate => SelectedDate is { } day ? Iso(day) : null,
		CalendarSelectionMode.SingleRange => SelectedRange?.ToString(),
		CalendarSelectionMode.MultipleRange => SelectedDates.Select(Iso).ToList(),
		_ => null,
	};

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
	{
		// The days of the months that show.
		var dates = Days;
		var first = dates.MonthStart(DisplayDate);
		var count = (dates.MonthEnd(dates.AddMonths(first, MonthsShown - 1)) - first).Days + 1;
		var rows = Enumerable.Range(0, count).Select(i => first.AddDays(i)).Select(d => (IReadOnlyList<object?>)
			[Iso(d), IsSelectable(d), IsSelected(d), string.Join(", ", SpecialOf(d).Select(s => string.Join(" ", new[] { s.Text, s.Caption }.Where(t => !string.IsNullOrEmpty(t)))))]).ToList();
		return Page("calendar", ["Date", "Selectable", "Selected", "Special"], rows, offset, limit, new()
		{
			["selection_mode"] = SelectionMode.ToString(),
			["selected"] = SelectedTexts,
			["shown"] = TitleOf(DisplayDate),
			["minimum"] = MinimumDate is { } min ? Iso(min) : null,
			["maximum"] = MaximumDate is { } max ? Iso(max) : null,
		});
	}
}
