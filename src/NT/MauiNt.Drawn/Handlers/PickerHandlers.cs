using System.Globalization;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace Microsoft.Maui.Platform.MauiGraphics.Handlers;

/// <summary>Shared by the picker handlers: the field, and opening its popup under it.</summary>
public abstract class PickerFieldHandler<TVirtualView> : MgViewHandler<TVirtualView, MgPickerFieldView>
	where TVirtualView : class, IView
{
	protected PickerFieldHandler(IPropertyMapper mapper) : base(mapper)
	{
	}

	MgAnchoredPopup? _popup;

	protected override MgPickerFieldView CreatePlatformView() => new();

	protected override void ConnectHandler(MgPickerFieldView platformView)
	{
		base.ConnectHandler(platformView);
		platformView.OpenRequested += OnOpenRequested;
		platformView.SelectionKey = OnSelectionKey;
	}

	protected override void DisconnectHandler(MgPickerFieldView platformView)
	{
		platformView.OpenRequested -= OnOpenRequested;
		platformView.SelectionKey = null;
		_popup?.Close();
		base.DisconnectHandler(platformView);
	}

	void OnOpenRequested(object? sender, EventArgs e) => Open();

	/// <summary>ArrowUp, ArrowDown, Home or End on the closed field; returns whether the picker used it.</summary>
	protected virtual bool OnSelectionKey(string key) => false;

	/// <summary>Opens the popup (also from IsOpen = true).</summary>
	protected void Open()
	{
		if (_popup is not null || _native || PlatformView.Root is not { } root)
			return;
		if (OpenNative(NativePickers) is { } native)
		{
			_ = RunNativeAsync(native, root);
			return;
		}
		OpenDrawn(root);
	}

	protected void Close() => _popup?.Close();

	bool _native;

	IMgNativePickers? NativePickers => MauiContext?.Services.GetService(typeof(IMgWindowHost)) as IMgNativePickers;

	/// <summary>Opens the system picker instead of the popup: its task, or null for the drawn popup.</summary>
	protected virtual Task? OpenNative(IMgNativePickers? pickers) => null;

	async Task RunNativeAsync(Task picking, MgRoot root)
	{
		_native = true;
		PlatformView.IsOpen = true;
		SetIsOpen(true);
		try
		{
			await picking;
		}
		catch (NotSupportedException)
		{
			// The system wouldn't show its picker (a browser that refused): the drawn one opens.
			_native = false;
			PlatformView.IsOpen = false;
			if (CurrentView is not null && PlatformView.Root is not null)
				OpenDrawn(root);
			return;
		}
		catch (Exception ex)
		{
			MgDiagnostics.ReportUnhandled("The system picker", ex);
		}
		_native = false;
		PlatformView.IsOpen = false;
		PlatformView.Invalidate();
		SetIsOpen(false);
		root.Focus(PlatformView);
	}

	void OpenDrawn(MgRoot root)
	{
		// (closing the popup while the handler disconnects finds PlatformView null already)
		var field = PlatformView;
		var popup = CreatePopup(field.BoundsInRoot());
		_popup = popup;
		popup.Closed += (_, _) =>
		{
			_popup = null;
			field.IsOpen = false;
			field.Invalidate();
			SetIsOpen(false);
			root.Focus(field);
		};
		field.IsOpen = true;
		SetIsOpen(true);
		root.ShowOverlay(popup);
		root.Focus(popup);
	}

	protected abstract MgAnchoredPopup CreatePopup(Rect anchor);

	protected abstract void SetIsOpen(bool open);

	protected static void MapTextStyle(PickerFieldHandler<TVirtualView> handler, TVirtualView view)
	{
		if (view is not ITextStyle style)
			return;
		handler.PlatformView.TextColor = style.TextColor;
		handler.PlatformView.Font = style.Font;
		handler.PlatformView.CharacterSpacing = style.CharacterSpacing;
		if (view is ITextAlignment alignment)
			handler.PlatformView.HorizontalTextAlignment = alignment.HorizontalTextAlignment;
	}
}

public class PickerHandler : PickerFieldHandler<IPicker>, Microsoft.Maui.Handlers.IPickerHandler
{
	object Microsoft.Maui.Handlers.IPickerHandler.PlatformView => PlatformView;

	public static IPropertyMapper<IPicker, PickerHandler> Mapper =
		new PropertyMapper<IPicker, PickerHandler>(MgViewHandler.ViewMapper, MauiMapperChain.Of(Microsoft.Maui.Handlers.PickerHandler.Mapper))
		{
			[nameof(IPicker.SelectedIndex)] = MapText,
			[nameof(IPicker.Items)] = MapText,
			[nameof(IPicker.Title)] = MapText,
			[nameof(IPicker.TitleColor)] = MapText,
			[nameof(ITextStyle.TextColor)] = (h, v) => MapTextStyle(h, v),
			[nameof(ITextStyle.Font)] = (h, v) => MapTextStyle(h, v),
			[nameof(ITextStyle.CharacterSpacing)] = (h, v) => MapTextStyle(h, v),
			[nameof(ITextAlignment.HorizontalTextAlignment)] = (h, v) => MapTextStyle(h, v),
			[nameof(IPicker.IsOpen)] = MapIsOpen,
		};

	public PickerHandler() : base(Mapper)
	{
	}

	protected override void ConnectHandler(MgPickerFieldView platformView)
	{
		base.ConnectHandler(platformView);
		// Items changing in place (ItemsSource collection changes) don't come through the mapper.
		if (VirtualView is Microsoft.Maui.Controls.Picker { Items: System.Collections.Specialized.INotifyCollectionChanged items })
			items.CollectionChanged += OnItemsChanged;
	}

	protected override void DisconnectHandler(MgPickerFieldView platformView)
	{
		if (VirtualView is Microsoft.Maui.Controls.Picker { Items: System.Collections.Specialized.INotifyCollectionChanged items })
			items.CollectionChanged -= OnItemsChanged;
		base.DisconnectHandler(platformView);
	}

	void OnItemsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
	{
		if (CurrentView is { } view)
			MapText(this, view);
	}

	static List<string> ItemsOf(IPicker picker) => Enumerable.Range(0, picker.GetCount()).Select(i => picker.GetItem(i) ?? "").ToList();

	public static void MapText(PickerHandler handler, IPicker picker)
	{
		var items = ItemsOf(picker);
		var index = picker.SelectedIndex;
		handler.PlatformView.Text = index >= 0 && index < items.Count ? items[index] : "";
		handler.PlatformView.Placeholder = picker.Title ?? "";
		handler.PlatformView.PlaceholderColor = picker.TitleColor;
		handler.InvalidateNativeMeasure();
		handler.PlatformView.InvalidateLayout();
	}

	static void MapIsOpen(PickerHandler handler, IPicker picker)
	{
		if (picker.IsOpen)
			handler.Open();
		else
			handler.Close();
	}

	/// <summary>Selects another item without opening the list, as a closed combo box does on Windows; it stops at the ends.</summary>
	protected override bool OnSelectionKey(string key)
	{
		if (CurrentView is not { } picker || picker.GetCount() is not (> 0 and var count))
			return false;
		var index = picker.SelectedIndex;
		var next = key switch
		{
			"ArrowUp" => index > 0 ? index - 1 : index,
			"ArrowDown" => Math.Min(count - 1, index + 1),
			"Home" => 0,
			_ => count - 1,
		};
		if (next != index)
			picker.SelectedIndex = next;
		return true;
	}

	protected override MgAnchoredPopup CreatePopup(Rect anchor)
		=> new MgListPopup(anchor, ItemsOf(VirtualView), VirtualView.SelectedIndex, index =>
		{
			if (CurrentView is { } view)
				view.SelectedIndex = index;
		});

	protected override void SetIsOpen(bool open)
	{
		if (CurrentView is { } view && view.IsOpen != open)
			view.IsOpen = open;
	}
}

public class DatePickerHandler : PickerFieldHandler<IDatePicker>, Microsoft.Maui.Handlers.IDatePickerHandler
{
	object Microsoft.Maui.Handlers.IDatePickerHandler.PlatformView => PlatformView;

	public static IPropertyMapper<IDatePicker, DatePickerHandler> Mapper =
		new PropertyMapper<IDatePicker, DatePickerHandler>(MgViewHandler.ViewMapper, MauiMapperChain.Of(Microsoft.Maui.Handlers.DatePickerHandler.Mapper))
		{
			[nameof(IDatePicker.Date)] = MapText,
			[nameof(IDatePicker.Format)] = MapText,
			[nameof(ITextStyle.TextColor)] = (h, v) => MapTextStyle(h, v),
			[nameof(ITextStyle.Font)] = (h, v) => MapTextStyle(h, v),
			[nameof(ITextStyle.CharacterSpacing)] = (h, v) => MapTextStyle(h, v),
			[nameof(IDatePicker.IsOpen)] = MapIsOpen,
		};

	public DatePickerHandler() : base(Mapper)
	{
	}

	public static void MapText(DatePickerHandler handler, IDatePicker picker)
	{
		var format = string.IsNullOrEmpty(picker.Format) ? "d" : picker.Format;
		handler.PlatformView.Text = picker.Date is { } date ? date.ToString(format, CultureInfo.CurrentCulture) : "";
		handler.PlatformView.Placeholder = DateTime.Today.ToString(format, CultureInfo.CurrentCulture);
		handler.PlatformView.PlaceholderIsTitle = false;
		handler.InvalidateNativeMeasure();
		handler.PlatformView.InvalidateLayout();
	}

	static void MapIsOpen(DatePickerHandler handler, IDatePicker picker)
	{
		if (picker.IsOpen)
			handler.Open();
		else
			handler.Close();
	}

	protected override Task? OpenNative(IMgNativePickers? pickers)
	{
		var task = pickers?.PickDateAsync(VirtualView.Date ?? DateTime.Today, VirtualView.MinimumDate ?? DateTime.MinValue, VirtualView.MaximumDate ?? DateTime.MaxValue);
		return task is null ? null : SetWhenPicked(task);
	}

	async Task SetWhenPicked(Task<DateTime?> picking)
	{
		if (await picking is { } date && CurrentView is { } view)
			view.Date = date;
	}

	protected override MgAnchoredPopup CreatePopup(Rect anchor)
		=> new MgCalendarPopup(anchor, VirtualView.Date, VirtualView.MinimumDate, VirtualView.MaximumDate, date =>
		{
			if (CurrentView is { } view)
				view.Date = date;
		});

	protected override void SetIsOpen(bool open)
	{
		if (CurrentView is { } view && view.IsOpen != open)
			view.IsOpen = open;
	}
}

public class TimePickerHandler : PickerFieldHandler<ITimePicker>, Microsoft.Maui.Handlers.ITimePickerHandler
{
	object Microsoft.Maui.Handlers.ITimePickerHandler.PlatformView => PlatformView;

	public static IPropertyMapper<ITimePicker, TimePickerHandler> Mapper =
		new PropertyMapper<ITimePicker, TimePickerHandler>(MgViewHandler.ViewMapper, MauiMapperChain.Of(Microsoft.Maui.Handlers.TimePickerHandler.Mapper))
		{
			[nameof(ITimePicker.Time)] = MapText,
			[nameof(ITimePicker.Format)] = MapText,
			[nameof(ITextStyle.TextColor)] = (h, v) => MapTextStyle(h, v),
			[nameof(ITextStyle.Font)] = (h, v) => MapTextStyle(h, v),
			[nameof(ITextStyle.CharacterSpacing)] = (h, v) => MapTextStyle(h, v),
			[nameof(ITimePicker.IsOpen)] = MapIsOpen,
		};

	public TimePickerHandler() : base(Mapper)
	{
	}

	static string Format(ITimePicker picker) => string.IsNullOrEmpty(picker.Format) ? "t" : picker.Format;

	public static void MapText(TimePickerHandler handler, ITimePicker picker)
	{
		handler.PlatformView.Text = picker.Time is { } time ? DateTime.Today.Add(time).ToString(Format(picker), CultureInfo.CurrentCulture) : "";
		handler.PlatformView.Placeholder = DateTime.Today.Add(new TimeSpan(9, 0, 0)).ToString(Format(picker), CultureInfo.CurrentCulture);
		handler.PlatformView.PlaceholderIsTitle = false;
		handler.InvalidateNativeMeasure();
		handler.PlatformView.InvalidateLayout();
	}

	static void MapIsOpen(TimePickerHandler handler, ITimePicker picker)
	{
		if (picker.IsOpen)
			handler.Open();
		else
			handler.Close();
	}

	/// <summary>A 12-hour clock when the format (or the culture's short time pattern) uses 'h' or 't'.</summary>
	bool TwelveHour
	{
		get
		{
			var format = Format(VirtualView);
			var pattern = format.Length == 1 ? CultureInfo.CurrentCulture.DateTimeFormat.GetAllDateTimePatterns(format[0]).FirstOrDefault() ?? "" : format;
			return pattern.Contains('h') || pattern.Contains('t');
		}
	}

	protected override Task? OpenNative(IMgNativePickers? pickers)
	{
		var task = pickers?.PickTimeAsync(VirtualView.Time ?? new TimeSpan(9, 0, 0), !TwelveHour);
		return task is null ? null : SetWhenPicked(task);
	}

	async Task SetWhenPicked(Task<TimeSpan?> picking)
	{
		if (await picking is { } time && CurrentView is { } view)
			view.Time = time;
	}

	protected override MgAnchoredPopup CreatePopup(Rect anchor)
		=> new MgTimePopup(anchor, VirtualView.Time, TwelveHour, time =>
		{
			if (CurrentView is { } view)
				view.Time = time;
		});

	protected override void SetIsOpen(bool open)
	{
		if (CurrentView is { } view && view.IsOpen != open)
			view.IsOpen = open;
	}
}
