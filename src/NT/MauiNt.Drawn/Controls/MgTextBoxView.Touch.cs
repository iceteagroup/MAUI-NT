using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Text;

namespace Microsoft.Maui.Platform.MauiGraphics.Controls;

/// <summary>The editing actions of a text box's touch menu.</summary>
[Flags]
public enum MgEditActions
{
	None = 0,
	Cut = 1,
	Copy = 2,
	Paste = 4,
	SelectAll = 8,
}

/// <summary>
/// Implemented by window hosts whose platform has a floating edit menu (Android's text toolbar, iOS's edit menu): the
/// text boxes show it after a long press instead of MAUI NT's drawn menu.
/// </summary>
public interface IMgTextEditMenu
{
	/// <summary>
	/// Shows (or moves) the system's edit menu at <paramref name="selection"/> (window units) with <paramref name="actions"/>;
	/// <paramref name="chosen"/> runs on the UI thread with the action picked. False when the system has none now.
	/// </summary>
	bool ShowEditMenu(Rect selection, MgEditActions actions, Action<MgEditActions> chosen);

	/// <summary>
	/// Shows the system's edit menu with <paramref name="items"/> (the items of context flyouts) after the actions; their
	/// <see cref="MgMenuEntry.Invoked"/> run on the UI thread. False when the system can't show them (the drawn menu does).
	/// </summary>
	bool ShowEditMenu(Rect selection, MgEditActions actions, IReadOnlyList<MgMenuEntry> items, Action<MgEditActions> chosen)
		=> items.Count == 0 && ShowEditMenu(selection, actions, chosen);

	/// <summary>Hides the system's edit menu.</summary>
	void HideEditMenu();
}

// Touch selection: a long press selects the word under the finger (or puts the caret in empty text), shows selection
// handles dragged with the finger, and the edit menu (the system's, IMgTextEditMenu, or MAUI NT's drawn one).
public partial class MgTextBoxView
{
	static readonly TimeSpan LongPressDelay = TimeSpan.FromMilliseconds(500);

	IDispatcherTimer? _longPress;
	MgSelectionHandles? _handles;
	bool _touchMenuShown;
	MgMenu? _drawnTouchMenu;
	bool _openingTouchMenu;

	/// <summary>Whether the touch selection (handles and edit menu) is shown.</summary>
	internal bool IsTouchSelectionShown => _handles is not null || _touchMenuShown;

	void TouchPressed(MgPointerEventArgs e)
	{
		HideTouchSelection();
		if (e.Device != MgPointerDevice.Touch || e.ClickCount != 1)
			return;
		var index = IndexAt(e.Position);
		_longPress?.Stop();
		_longPress = Dispatcher.GetForCurrentThread()?.CreateTimer();
		if (_longPress is null)
			return;
		_longPress.Interval = LongPressDelay;
		_longPress.IsRepeating = false;
		_longPress.Tick += (_, _) =>
		{
			if (!IsPressed || _dragged)
				return;
			var (start, end) = WordAt(index);
			// A finger on the end of a word (before a space) means that word.
			if ((end <= start || string.IsNullOrWhiteSpace(_text[start..end])) && index > 0)
				(start, end) = WordAt(index - 1);
			if (end > start && !string.IsNullOrWhiteSpace(_text[start..end]) && !_isPassword)
				Select(start, end);
			else
				Select(index, index);
			ShowTouchSelection();
		};
		_longPress.Start();
	}

	void TouchMoved()
	{
		if (_dragged)
			_longPress?.Stop();
	}

	void ShowTouchSelection()
	{
		if (Root is not { } root)
			return;
		if (HasSelection && _handles is null)
		{
			_handles = new MgSelectionHandles(this);
			root.ShowOverlay(_handles);
		}
		ShowEditMenu();
	}

	void ShowEditMenu()
	{
		if (Root is not { } root || ((IMgSemanticText)this).GetSemanticRangeBounds(SelectionStart, SelectionEnd - SelectionStart) is not { } bounds)
			return;
		var canCopy = HasSelection && !_isPassword;
		var actions = (canCopy && !_isReadOnly ? MgEditActions.Cut : 0)
			| (canCopy ? MgEditActions.Copy : 0)
			| (!_isReadOnly ? MgEditActions.Paste : 0)
			| (_text.Length > 0 && (SelectionStart > 0 || SelectionEnd < _text.Length) ? MgEditActions.SelectAll : 0);
		if (actions == MgEditActions.None)
			return;
		// The handles hang under the selection: the menu leaves them uncovered.
		if (_handles is not null)
			bounds = new Rect(bounds.X, bounds.Y, bounds.Width, bounds.Height + MgSelectionHandles.Size);
		// The items of the context flyouts that apply follow the text's actions (iOS's edit menu, Android's text toolbar).
		var (mode, flyouts) = MgContextFlyouts.ForText(this);
		IReadOnlyList<MgMenuEntry> items = mode == MgTextMenuFlyouts.Merge ? MgContextFlyouts.Entries(flyouts) : Array.Empty<MgMenuEntry>();
		if (root.Host is IMgTextEditMenu menu && menu.ShowEditMenu(bounds, actions, items, EditAction))
		{
			_touchMenuShown = true;
			return;
		}
		_touchMenuShown = true;
		MgMenu drawn;
		_openingTouchMenu = true;
		try
		{
			drawn = MgMenu.ShowBelow(root, items.Count == 0 ? ContextMenuEntries()
				: MgContextFlyouts.Tidy(ContextMenuEntries().Append(MgMenuEntry.Separator).Concat(items).ToList()), bounds);
		}
		finally
		{
			_openingTouchMenu = false;
		}
		_drawnTouchMenu = drawn;
		drawn.Closed += (_, _) =>
		{
			if (_drawnTouchMenu != drawn)
				return;
			_drawnTouchMenu = null;
			_touchMenuShown = false;
			// The drawn menu took the focus while open: the handles stay only if it came back.
			if (!IsFocused)
				HideTouchSelection();
		};
	}

	void EditAction(MgEditActions action)
	{
		switch (action)
		{
			case MgEditActions.Cut:
				Cut();
				HideTouchSelection();
				break;
			case MgEditActions.Copy:
				Copy();
				// As Android: the selection collapses at its end after a copy.
				Select(SelectionEnd, SelectionEnd);
				HideTouchSelection();
				break;
			case MgEditActions.Paste:
				_ = PasteAsync(fromMenu: true);
				HideTouchSelection();
				break;
			case MgEditActions.SelectAll:
				Select(0, _text.Length);
				ShowTouchSelection();
				break;
		}
	}

	/// <summary>The text box lost the focus: the handles go, unless to the drawn edit menu.</summary>
	void TouchFocusLost()
	{
		if (_drawnTouchMenu is null && !_openingTouchMenu)
			HideTouchSelection();
	}

	/// <summary>Hides the handles and the edit menu.</summary>
	internal void HideTouchSelection()
	{
		_longPress?.Stop();
		if (_handles is not null)
		{
			Root?.HideOverlay(_handles);
			_handles = null;
		}
		if (_drawnTouchMenu is { } drawn)
		{
			_drawnTouchMenu = null;
			drawn.Close();
		}
		if (_touchMenuShown)
		{
			_touchMenuShown = false;
			if (Root?.Host is IMgTextEditMenu menu)
				menu.HideEditMenu();
		}
	}

	/// <summary>The selection changed: the handles follow it, or go when it collapsed.</summary>
	void TouchSelectionChanged()
	{
		if (_handles is null)
			return;
		if (!HasSelection)
			HideTouchSelection();
		else
			_handles.Invalidate();
	}

	/// <summary>Where the handles stand (window units): under the selection's first and last character.</summary>
	internal (Point Start, Point End)? HandlePoints()
	{
		if (!HasSelection || Root is null)
			return null;
		var rects = ((IMgSemanticText)this).GetRangeRects(SelectionStart, SelectionEnd - SelectionStart);
		if (rects.Length == 0)
			return null;
		var first = rects[0];
		var last = rects[^1];
		return (new Point(first.Left, first.Bottom), new Point(last.Right, last.Bottom));
	}

	/// <summary>A handle was dragged to <paramref name="windowPoint"/>: the selection's start or end follows it.</summary>
	internal void DragHandle(bool start, Point windowPoint)
	{
		var index = IndexAt(FromRoot(windowPoint));
		if (start)
			Select(SelectionEnd, Math.Min(index, SelectionEnd - 1));
		else
			Select(SelectionStart, Math.Max(index, SelectionStart + 1));
		if (_touchMenuShown && Root?.Host is IMgTextEditMenu menu)
			menu.HideEditMenu();
	}

	internal void HandleReleased() => ShowEditMenu();
}

/// <summary>The selection handles of a text box: teardrops under the selection's ends, dragged with a finger.</summary>
sealed class MgSelectionHandles : MgOverlay
{
	internal const double Size = 22;

	readonly MgTextBoxView _box;
	bool? _dragging; // true: the start handle

	internal MgSelectionHandles(MgTextBoxView box) => _box = box;

	public override bool IsModal => false;

	public override void Layout(Size windowSize) => Frame = new Rect(0, 0, windowSize.Width, windowSize.Height);

	Rect HandleRect(Point at, bool start) => new(start ? at.X - Size : at.X, at.Y, Size, Size);

	public override MgView? HitTest(Point point)
	{
		if (_box.HandlePoints() is not { } points)
			return null;
		return HandleRect(points.Start, true).Inflate(8, 8).Contains(point) || HandleRect(points.End, false).Inflate(8, 8).Contains(point) ? this : null;
	}

	protected override void OnPointerPressed(MgPointerEventArgs e)
	{
		if (_box.HandlePoints() is not { } points)
			return;
		_dragging = HandleRect(points.Start, true).Inflate(8, 8).Contains(e.WindowPosition);
		e.Handled = true;
	}

	protected override void OnPointerMoved(MgPointerEventArgs e)
	{
		if (_dragging is not { } start)
			return;
		// The finger holds the handle under the text: the point above it is in the line.
		_box.DragHandle(start, new Point(e.WindowPosition.X + (start ? Size / 2 : -Size / 2), e.WindowPosition.Y - Size));
		e.Handled = true;
	}

	protected override void OnPointerReleased(MgPointerEventArgs e)
	{
		if (_dragging is null)
			return;
		_dragging = null;
		e.Handled = true;
		_box.HandleReleased();
	}

	protected override void OnPointerCanceled(MgPointerEventArgs e) => _dragging = null;

	protected override void OnDraw(MgCanvas canvas)
	{
		if (_box.HandlePoints() is not { } points)
			return;
		var paint = new RenderPaint { Color = MgTheme.Current.Primary };
		Draw(canvas, points.Start, true, paint);
		Draw(canvas, points.End, false, paint);
	}

	// A teardrop: a circle with the corner toward the text square.
	static void Draw(MgCanvas canvas, Point at, bool start, RenderPaint paint)
	{
		var r = (float)(Size / 2);
		var cx = (float)(start ? at.X - r : at.X + r);
		var cy = (float)(at.Y + r);
		canvas.DrawCircle(cx, cy, r, paint);
		canvas.DrawRect(start ? RenderRect.Create(cx, (float)at.Y, r, r) : RenderRect.Create((float)at.X, (float)at.Y, r, r), paint);
	}
}
