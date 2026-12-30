// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Modern;

/// <summary>A range with a name beside the calendar of a <see cref="DateRangePicker"/>: "Last 7 days".</summary>
/// <param name="Text">The name.</param>
/// <param name="GetRange">The range on a day, which is today when the user picks it.</param>
public sealed record DateRangePreset(string Text, Func<DateTime, DateRange> GetRange)
{
	/// <summary>Today, yesterday, the last 7 and 30 days, this month, last month and this year.</summary>
	public static IReadOnlyList<DateRangePreset> Common { get; } =
	[
		new("Today", d => new DateRange(d)),
		new("Yesterday", d => new DateRange(d.AddDays(-1))),
		new("Last 7 days", d => new DateRange(d.AddDays(-6), d)),
		new("Last 30 days", d => new DateRange(d.AddDays(-29), d)),
		new("This month", d => MonthOf(d)),
		new("Last month", d => MonthOf(MonthOf(d).Start.AddDays(-1))),
		new("This year", d => new DateRange(new DateTime(d.Year, 1, 1), new DateTime(d.Year, 12, 31))),
	];

	static DateRange MonthOf(DateTime d) => new(new DateTime(d.Year, d.Month, 1), new DateTime(d.Year, d.Month, DateTime.DaysInMonth(d.Year, d.Month)));

	public override string ToString() => Text;
}

/// <summary>
/// A field with a range of dates (<see cref="SelectedRange"/>). It opens a <see cref="CalendarView"/> with two months, one where the
/// window is narrow, and the ranges of <see cref="Presets"/> beside it. The calendar closes when the range is complete; Escape or a click
/// outside leaves the range as it was. <see cref="Calendar"/> has everything else: days that are taken, marks, week numbers.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
[DefaultProperty(nameof(SelectedRange))]
[DefaultEvent(nameof(SelectedRangeChanged))]
public partial class DateRangePicker : ModernView, IMgDrawableViewSource, IAutomationData
{
	public static readonly BindableProperty SelectedRangeProperty = Prop<DateRangePicker, DateRange?>(nameof(SelectedRange), null, measure: true, mode: BindingMode.TwoWay, changed: (v, _, _) => v.SelectedRangeChanged?.Invoke(v, EventArgs.Empty));
	public static readonly BindableProperty PlaceholderProperty = Prop<DateRangePicker, string?>(nameof(Placeholder), ModernText.SelectRange, measure: true);
	public static readonly BindableProperty FormatProperty = Prop<DateRangePicker, string>(nameof(Format), "d", measure: true);
	public static readonly BindableProperty MinimumDateProperty = Prop<DateRangePicker, DateTime?>(nameof(MinimumDate), null);
	public static readonly BindableProperty MaximumDateProperty = Prop<DateRangePicker, DateTime?>(nameof(MaximumDate), null);
	public static readonly BindableProperty MonthCountProperty = Prop<DateRangePicker, int>(nameof(MonthCount), 2);
	public static readonly BindableProperty ShowPresetsProperty = Prop<DateRangePicker, bool>(nameof(ShowPresets), true);
	public static readonly BindableProperty ShowClearButtonProperty = Prop<DateRangePicker, bool>(nameof(ShowClearButton), true, measure: true);

	const double Padding = 12;
	const double Glyph = 18;

	Popup? _popup;
	bool _committing;

	public DateRangePicker()
	{
		Calendar = new CalendarView { SelectionMode = CalendarSelectionMode.SingleRange, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Start };
		Calendar.SetBinding(CalendarView.MinimumDateProperty, new Binding(nameof(MinimumDate), source: this));
		Calendar.SetBinding(CalendarView.MaximumDateProperty, new Binding(nameof(MaximumDate), source: this));
		Calendar.SetBinding(CalendarView.MonthCountProperty, new Binding(nameof(MonthCount), source: this));
		Calendar.Picked += () =>
		{
			if (_popup is not null)
				Commit(Calendar.SelectedRange);
		};
		// Gone from the page, with everything around it or alone.
		Unloaded += (_, _) => Close();
	}

	/// <summary>Gets or sets the dates, or null for none.</summary>
	[Category("Data"), Description("The dates.")]
	public DateRange? SelectedRange { get => (DateRange?)GetValue(SelectedRangeProperty); set => SetValue(SelectedRangeProperty, value); }

	/// <summary>Gets or sets the text while there are no dates.</summary>
	[Category("Appearance"), Description("The text while there are no dates.")]
	public string? Placeholder { get => (string?)GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }

	/// <summary>Gets or sets the .NET format of the dates in the field: "d", "MMM d".</summary>
	[Category("Appearance"), Description("The .NET format of the dates in the field.")]
	public string Format { get => (string)GetValue(FormatProperty); set => SetValue(FormatProperty, value); }

	/// <summary>Gets or sets the first day that can be selected, or null.</summary>
	[Category("Behavior"), Description("The first day that can be selected.")]
	public DateTime? MinimumDate { get => (DateTime?)GetValue(MinimumDateProperty); set => SetValue(MinimumDateProperty, value); }

	/// <summary>Gets or sets the last day that can be selected, or null.</summary>
	[Category("Behavior"), Description("The last day that can be selected.")]
	public DateTime? MaximumDate { get => (DateTime?)GetValue(MaximumDateProperty); set => SetValue(MaximumDateProperty, value); }

	/// <summary>Gets or sets how many months show side by side, where there is room.</summary>
	[Category("Appearance"), Description("The months side by side, as many as there is room for.")]
	public int MonthCount { get => (int)GetValue(MonthCountProperty); set => SetValue(MonthCountProperty, value); }

	/// <summary>Gets or sets whether the ranges of <see cref="Presets"/> show beside the calendar.</summary>
	[Category("Appearance"), Description("Whether the ranges with a name show beside the calendar.")]
	public bool ShowPresets { get => (bool)GetValue(ShowPresetsProperty); set => SetValue(ShowPresetsProperty, value); }

	/// <summary>Gets or sets whether a button in the field takes the dates away.</summary>
	[Category("Appearance"), Description("Whether a button takes the dates away.")]
	public bool ShowClearButton { get => (bool)GetValue(ShowClearButtonProperty); set => SetValue(ShowClearButtonProperty, value); }

	/// <summary>Gets the ranges with a name. They begin as <see cref="DateRangePreset.Common"/>.</summary>
	[Browsable(false)]
	public ObservableCollection<DateRangePreset> Presets { get; } = new(DateRangePreset.Common);

	/// <summary>Gets the calendar that opens. Its selection is the picker's own: set <see cref="SelectedRange"/> instead.</summary>
	[Browsable(false)]
	public CalendarView Calendar { get; }

	/// <summary>Gets whether the calendar is open.</summary>
	[Browsable(false)]
	public bool IsDropDownOpen => _popup is not null;

	/// <summary>Raised when the dates change, by the user or in code.</summary>
	public event EventHandler? SelectedRangeChanged;

	/// <summary>Raised when the calendar has opened.</summary>
	public event EventHandler? DropDownOpened;

	/// <summary>Raised when the calendar has closed.</summary>
	public event EventHandler? DropDownClosed;

	/// <summary>The dates as the field shows them.</summary>
	string Shown
	{
		get
		{
			if (SelectedRange is not { } range)
				return "";
			var culture = Calendar.Culture ?? CultureInfo.CurrentCulture;
			string Text(DateTime day)
			{
				try
				{
					return day.ToString(Format, culture);
				}
				catch (Exception e) when (e is FormatException or ArgumentOutOfRangeException)
				{
					// Not a format, or a day that the culture's calendar doesn't have.
					return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
				}
			}
			return range.Days == 1 ? Text(range.Start) : $"{Text(range.Start)} – {Text(range.End)}";
		}
	}

	bool CanClear => ShowClearButton && SelectedRange is not null;

	// ── The field: as the DatePicker's ─

	static double TextSize => MgTheme.Current.FontSize;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var text = Math.Max(ModernPaint.Measure(Shown, null, TextSize).Width, ModernPaint.Measure(Placeholder, null, TextSize).Width);
		return new Size(Math.Max(120, text) + (2 * Padding) + Glyph + 8 + (ShowClearButton ? 24 : 0), Math.Max(TextSize * 1.25 + 12, MgTheme.Current.ControlHeight));
	}

	bool IsRightToLeft => ((IVisualElementController)this).EffectiveFlowDirection.HasFlag(EffectiveFlowDirection.RightToLeft);

	Rect Mirror(Rect r) => IsRightToLeft ? new Rect(Width - r.Right, r.Y, r.Width, r.Height) : r;

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var theme = MgTheme.Current;
		Rect r = bounds;
		var focused = Handler?.PlatformView is MgView { IsFocused: true };
		var active = focused || IsDropDownOpen;
		var text = Palette("DateRangePicker.Text", "#14213A", "#E6EAF2", "InputForeground");
		var muted = ModernTones.Muted(this, "DateRangePicker");
		var border = active ? Palette("DateRangePicker.Focus", "#4F46E5", "#7C75FF", "Accent") : PointerPosition is not null ? muted : Palette("DateRangePicker.Border", "#C9D1E0", "#454C5B", "InputBorder");
		ModernPaint.Fill(canvas, Palette("DateRangePicker.Background", "#FFFFFF", "#1E222A", "InputBackground"), r, theme.CornerRadius);
		// Where the ends are half circles, a pointed join shows a spike at fractional scales.
		canvas.StrokeLineJoin = LineJoin.Round;
		ModernPaint.Stroke(canvas, border, r, theme.CornerRadius, active ? 2 : 1);
		SetPart("field", bounds);

		var glyph = new Rect(r.Right - Padding - Glyph, r.Center.Y - (Glyph / 2), Glyph, Glyph);
		var end = glyph.X - 8;
		DrawCalendar(canvas, Mirror(glyph), muted);
		if (CanClear)
		{
			var clear = new Rect(end - 20, r.Center.Y - 12, 24, 24);
			var shown = Mirror(clear);
			SetPart("clear", ModernPaint.F(shown));
			if (HoverPart == "clear")
				ModernPaint.Fill(canvas, ModernTheme.WithOpacity(text, 0.08), shown, 12);
			canvas.StrokeSize = 1.5f;
			canvas.StrokeLineCap = LineCap.Round;
			canvas.StrokeColor = muted;
			var (x, y) = ((float)shown.Center.X, (float)shown.Center.Y);
			canvas.DrawLine(x - 4, y - 4, x + 4, y + 4);
			canvas.DrawLine(x + 4, y - 4, x - 4, y + 4);
			end = clear.X - 4;
		}
		var area = Mirror(new Rect(r.X + Padding, r.Y, Math.Max(0, end - r.X - Padding), r.Height));
		var empty = SelectedRange is null;
		ModernPaint.Text(canvas, empty ? Placeholder : Shown, null, TextSize, area, empty ? muted : text, align: IsRightToLeft ? HorizontalAlignment.Right : HorizontalAlignment.Left);
	}

	static void DrawCalendar(ICanvas canvas, Rect r, Color color)
	{
		var page = new Rect(r.X + 2, r.Y + 3, r.Width - 4, r.Height - 5);
		ModernPaint.Stroke(canvas, color, page, 3, 1.4);
		ModernPaint.Line(canvas, color, new Point(page.X, page.Y + 4.5), new Point(page.Right, page.Y + 4.5), 1.4);
		ModernPaint.Line(canvas, color, new Point(page.X + 4, r.Y + 1), new Point(page.X + 4, r.Y + 4), 1.4);
		ModernPaint.Line(canvas, color, new Point(page.Right - 4, r.Y + 1), new Point(page.Right - 4, r.Y + 4), 1.4);
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part == "clear" && CanClear)
			SelectedRange = null;
		else
			Open();
	}

	MgDrawableView IMgDrawableViewSource.CreateDrawableView() => new Node(this);

	sealed class Node : MgDrawableView
	{
		readonly DateRangePicker _owner;

		internal Node(DateRangePicker owner)
		{
			_owner = owner;
			IsFocusable = true;
			Cursor = MgCursor.Hand;
			Semantics.Role = MgSemanticRole.ComboBox;
			FocusChanged += (_, _) => Invalidate();
			KeyDown += (_, e) =>
			{
				if (!IsEffectivelyEnabled)
					return;
				if (e.Key is "Enter" or " " or "F4" || (e.Key == "ArrowDown" && e.Modifiers.HasFlag(MgKeyModifiers.Alt)))
				{
					if (!e.IsRepeat)
						owner.Open();
				}
				else if (e.Key is "Delete" or "Backspace" && owner.CanClear)
					owner.SelectedRange = null;
				else
					return;
				e.Handled = true;
			};
		}

		protected internal override bool DrawsDefaultFocusRing => false;

		protected internal override bool? SemanticExpanded => _owner.IsDropDownOpen;

		protected internal override string? SemanticText => _owner.Placeholder;

		protected internal override string? SemanticValue => _owner.Shown is { Length: > 0 } text ? text : null;
	}

	// ── The calendar ─

	/// <summary>Opens the calendar. Nothing happens while the picker isn't shown.</summary>
	public void Open()
	{
		if (_popup is not null || !IsEnabled || Handler is not { PlatformView: MgView { Root: { } root } node, MauiContext: { } context })
			return;
		Calendar.SelectedRange = SelectedRange;
		Calendar.ShowRange(SelectedRange ?? new DateRange(DateTime.Today));
		var panel = new Panel(this);
		var popup = _popup = new Popup(node.BoundsInRoot(), panel, context, IsRightToLeft);
		popup.Closed += (_, _) => OnClosed(panel);
		root.ShowOverlay(popup);
		Calendar.Focus();
		Invalidate();
		DropDownOpened?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>Closes the calendar and leaves the dates as they are.</summary>
	public void Close() => _popup?.Close();

	void OnClosed(Panel panel)
	{
		_popup = null;
		panel.Release();
		Calendar.ClearSelection();
		Invalidate();
		if (!_committing)
			DropDownClosed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>Closes the calendar and takes the dates. Handlers of both events find the calendar closed and the new dates.</summary>
	void Commit(DateRange? range)
	{
		var wasOpen = IsDropDownOpen;
		_committing = true;
		try
		{
			Close();
		}
		finally
		{
			_committing = false;
		}
		SelectedRange = range;
		if (wasOpen)
			DropDownClosed?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>What a preset gives today, within the first and the last day allowed; null when nothing is left or a day of it is taken.</summary>
	DateRange? RangeOf(DateRangePreset preset)
	{
		var range = preset.GetRange(DateTime.Today);
		var (start, end) = (range.Start, range.End);
		if (MinimumDate is { } min && start < min.Date)
			start = min.Date;
		if (MaximumDate is { } max && end > max.Date)
			end = max.Date;
		return start <= end && Calendar.Allows(new DateRange(start, end)) ? new DateRange(start, end) : null;
	}

	protected override void OnHandlerChanging(HandlerChangingEventArgs args)
	{
		Close();
		base.OnHandlerChanging(args);
	}

	/// <summary>The card under the field, as the DatePicker's, with a view of MAUI in it.</summary>
	sealed class Popup : MgAnchoredPopup
	{
		readonly Panel _view;
		readonly MgView _node;

		internal Popup(Rect anchor, Panel view, IMauiContext context, bool rightToLeft)
			: base(rightToLeft ? new Rect(Math.Max(0, anchor.Right - view.WidthIn(double.PositiveInfinity)), anchor.Y, 1, anchor.Height) : anchor)
		{
			_view = view;
			_node = (MgView)Microsoft.Maui.Platform.ElementExtensions.ToPlatform(view, context);
			IsFocusable = false;
			Add(_node);
			Closed += (_, _) => Remove(_node);
		}

		// The keyboard stays in the calendar until it closes.
		public override bool IsModal => true;

		protected override bool MatchAnchorWidth => false;

		protected override Size ContentSize(Size windowSize)
		{
			_view.Arrange(windowSize.Width - 16);
			return ((IView)_view).Measure(windowSize.Width - 16, windowSize.Height - 16);
		}

		protected override void LayoutContent(Rect card) => ((IView)_view).Arrange(card);
	}

	/// <summary>The presets and the calendar: side by side, or one above the other in a narrow window.</summary>
	sealed class Panel : Grid
	{
		const double PresetWidth = 132;

		readonly DateRangePicker _owner;
		readonly StackLayout _presets = new() { Spacing = 2 };
		readonly ScrollView _scroll;
		bool? _wide;

		internal Panel(DateRangePicker owner)
		{
			_owner = owner;
			// Resources, colors and the direction of the text are the picker's.
			Parent = owner;
			Padding = new Thickness(6);
			_scroll = new ScrollView { Content = _presets };
			foreach (var preset in owner.Presets)
			{
				if (owner.ShowPresets && owner.RangeOf(preset) is { } range)
					_presets.Add(new PresetButton(owner, preset.Text, range));
			}
			Add(_owner.Calendar);
			if (HasPresets)
				Add(_scroll);
		}

		bool HasPresets => _presets.Count > 0;

		/// <summary>The width with everything that has room.</summary>
		internal double WidthIn(double available)
		{
			var side = HasPresets ? PresetWidth + 8 : 0;
			return _owner.Calendar.WidthIn(Math.Max(1, available - side - 12)) + side + 12;
		}

		internal void Arrange(double available)
		{
			if (!HasPresets)
				return;
			var wide = WidthIn(available) <= available;
			if (wide == _wide)
				return;
			_wide = wide;
			ColumnDefinitions.Clear();
			RowDefinitions.Clear();
			if (wide)
			{
				ColumnDefinitions.Add(new ColumnDefinition(PresetWidth));
				ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
			}
			else
			{
				RowDefinitions.Add(new RowDefinition(GridLength.Auto));
				RowDefinitions.Add(new RowDefinition(GridLength.Auto));
			}
			(ColumnSpacing, RowSpacing) = (8, 4);
			_presets.Orientation = wide ? StackOrientation.Vertical : StackOrientation.Horizontal;
			_scroll.Orientation = wide ? ScrollOrientation.Vertical : ScrollOrientation.Horizontal;
			SetColumn((BindableObject)_owner.Calendar, wide ? 1 : 0);
			SetRow((BindableObject)_owner.Calendar, wide ? 0 : 1);
		}

		/// <summary>The calendar is the picker's: the next panel gets it.</summary>
		internal void Release()
		{
			Remove(_owner.Calendar);
			Parent = null;
		}
	}

	/// <summary>A preset beside the calendar.</summary>
	sealed class PresetButton : ModernView, IMgDrawableViewSource
	{
		readonly DateRangePicker _owner;
		readonly string _text;
		readonly DateRange _range;

		internal PresetButton(DateRangePicker owner, string text, DateRange range)
		{
			(_owner, _text, _range) = (owner, text, range);
			SemanticProperties.SetDescription(this, text);
		}

		protected override Size MeasureContent(double widthConstraint, double heightConstraint) => new(ModernPaint.Measure(_text, null, 13).Width + 20, 32);

		protected override void Draw(ICanvas canvas, RectF bounds)
		{
			SetPart("preset", bounds);
			var chosen = _owner.SelectedRange == _range;
			var accent = Palette("DateRangePicker.Focus", "#4F46E5", "#7C75FF", "Accent");
			var text = ModernTones.Text(this, "DateRangePicker");
			if (chosen)
				ModernPaint.Fill(canvas, Palette("DateRangePicker.Preset", "#ECEBFF", "#2D2A5A", "AccentSoft"), bounds, 6);
			else if (HoverPart is not null)
				ModernPaint.Fill(canvas, ModernTheme.WithOpacity(text, 0.08), bounds, 6);
			if (Handler?.PlatformView is MgView { IsFocused: true, Root.ShowFocusRings: true })
				ModernPaint.Stroke(canvas, accent, bounds, 6, 2);
			var align = ((IVisualElementController)this).EffectiveFlowDirection.HasFlag(EffectiveFlowDirection.RightToLeft) ? HorizontalAlignment.Right : HorizontalAlignment.Left;
			ModernPaint.Text(canvas, _text, null, 13, new Rect(10, 0, Math.Max(0, bounds.Width - 20), bounds.Height), text, chosen ? FontWeights.SemiBold : FontWeights.Regular, align);
		}

		protected override void OnClicked(PointF point, string? part) => _owner.Commit(_range);

		MgDrawableView IMgDrawableViewSource.CreateDrawableView() => new ButtonNode(this);

		sealed class ButtonNode : MgDrawableView
		{
			internal ButtonNode(PresetButton button)
			{
				IsFocusable = true;
				Semantics.Role = MgSemanticRole.Button;
				FocusChanged += (_, _) => Invalidate();
				KeyDown += (_, e) =>
				{
					if (e.Key is not ("Enter" or " "))
						return;
					e.Handled = true;
					if (!e.IsRepeat)
						button._owner.Commit(button._range);
				};
			}

			protected internal override bool DrawsDefaultFocusRing => false;
		}
	}

	// ── Automation (docs/MCP.md) ─

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("set_range", "Selects the dates (SelectedRangeChanged).", Param("start", typeof(DateTime), "The first day: 2026-03-02."), Param("end", typeof(DateTime), "The last day: 2026-03-06."));
		if (Presets.Count > 0)
			yield return Action("choose_preset", "Selects a range by its name, as a click beside the calendar.", Param("value", typeof(object), "The name or the index: " + string.Join(", ", Presets.Take(20)) + "."));
		yield return Action("clear", "Takes the dates away.");
		yield return Action("open", "Opens the calendar.");
		yield return Action("close", "Closes the calendar.");
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "set_range":
				var (start, end) = (Calendar.Selectable(arguments, "start"), Calendar.Selectable(arguments, "end"));
				Calendar.CheckRange(start, end);
				Commit(new DateRange(start, end));
				break;
			case "choose_preset":
				var preset = Presets[IndexOf(Presets, arguments.GetValueOrDefault("value"), p => p.Text)];
				Commit(RangeOf(preset) ?? throw new AutomationException($"'{preset.Text}' can't be selected (MinimumDate, MaximumDate, BlackoutDates, MaxSelectionCount)"));
				break;
			case "clear":
				SelectedRange = null;
				break;
			case "open":
				Open();
				break;
			case "close":
				Close();
				break;
			default:
				return base.InvokeAutomation(action, arguments);
		}
		return Report(("selected", SelectedRange?.ToString()), ("text", Shown), ("open", IsDropDownOpen));
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit)
		=> Page("date range", ["Preset", "Range"], Presets.Select(p => (IReadOnlyList<object?>)[p.Text, RangeOf(p)?.ToString()]).ToList(), offset, limit,
			new() { ["selected"] = SelectedRange?.ToString(), ["text"] = Shown, ["open"] = IsDropDownOpen });
}
