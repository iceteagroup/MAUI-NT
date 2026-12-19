// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

#nullable enable
#pragma warning disable CS0618 // ListView is obsolete: it is still automated.

using System.Collections;
using System.Globalization;
using System.Reflection;
using MauiNt.Automation;

namespace MauiNt.Mcp;

/// <summary>
/// The automation of MAUI's own controls (docs/MCP.md, "Actions" and "Reading data"): what the other NT frameworks'
/// controls implement themselves, MAUI's get from an adapter here, so every control answers <c>actions</c>,
/// <c>invoke</c> and <c>data</c> the same way: entries, pickers, item views (CollectionView, ListView, CarouselView),
/// tabbed pages, Shell, navigation and flyout pages, check boxes, switches, radio buttons, sliders, steppers, date and
/// time pickers, scroll views, refresh and swipe views, web views. The modern controls implement the interfaces
/// themselves. On the UI thread.
/// </summary>
internal static class McpControls
{
	/// <summary>The actions of a MAUI control, or null.</summary>
	internal static IAutomationActions? ActionsOf(object target) => target is IAutomationActions own ? own : AdapterOf(target);

	/// <summary>The data of a MAUI control, or null.</summary>
	internal static IAutomationData? DataOf(object target)
		=> target is IAutomationData own ? own : AdapterOf(target) is { HasData: true } adapter ? adapter : null;

	static Adapter? AdapterOf(object target) => target switch
	{
		InputView input => new InputAdapter(input),
		Picker picker => new PickerAdapter(picker),
		CarouselView carousel => new CarouselAdapter(carousel),
		ItemsView items => new ItemsAdapter(items),
		ListView list => new ListViewAdapter(list),
		TabbedPage tabbed => new TabbedAdapter(tabbed),
		Shell shell => new ShellAdapter(shell),
		NavigationPage navigation => new NavigationAdapter(navigation),
		FlyoutPage flyout => new FlyoutAdapter(flyout),
		CheckBox or Switch or RadioButton => new ToggleAdapter((View)target),
		Slider or Stepper => new RangeAdapter((View)target),
		DatePicker date => new DateAdapter(date),
		TimePicker time => new TimeAdapter(time),
		ScrollView scroll => new ScrollAdapter(scroll),
		RefreshView refresh => new RefreshAdapter(refresh),
		SwipeView swipe => new SwipeAdapter(swipe),
		WebView web => new WebAdapter(web),
		Layout layout when BindableLayout.GetItemsSource(layout) is not null => new BindableLayoutAdapter(layout),
		_ => null,
	};

	// ---------------------------------------------------------------------------------------------------------
	// Shared
	// ---------------------------------------------------------------------------------------------------------

	static AutomationActionParameter P(string name, Type type, string description, bool required = true) => new(name, type, description, required);

	static AutomationActionInfo A(string name, string description, params AutomationActionParameter[] parameters) => new(name, description, parameters);

	static T Arg<T>(IReadOnlyDictionary<string, object?> arguments, string name, T fallback)
		=> arguments.TryGetValue(name, out var value) && value is T typed ? typed : fallback;

	/// <summary>The text an item is shown by: a string, a name-like property, or its own ToString.</summary>
	internal static string ItemText(object? item)
	{
		switch (item)
		{
			case null:
				return "";
			case string text:
				return text;
			case IFormattable formattable:
				return formattable.ToString(null, CultureInfo.CurrentCulture);
		}
		foreach (var name in new[] { "Text", "Title", "Name", "DisplayName", "Label", "Caption", "Header" })
		{
			if (item.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public) is { CanRead: true } property
				&& property.GetIndexParameters().Length == 0 && property.GetValue(item) is { } value)
			{
				return Convert.ToString(value, CultureInfo.CurrentCulture) ?? "";
			}
		}
		return item.ToString() ?? "";
	}

	/// <summary>An item by its index (a number) or its text (exact, then in any case, then contained).</summary>
	static int IndexOf(IList items, object? value, Func<object?, string>? text = null)
	{
		text ??= ItemText;
		if (value is int index || (value is string digits && int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out index)))
		{
			return index >= 0 && index < items.Count ? index : throw new AutomationException($"index {index} is out of range ({items.Count} items)");
		}
		var wanted = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
		for (var pass = 0; pass < 3; pass++)
		{
			for (var i = 0; i < items.Count; i++)
			{
				var shown = text(items[i]);
				if (pass == 0 ? shown == wanted : pass == 1 ? string.Equals(shown, wanted, StringComparison.OrdinalIgnoreCase) : shown.Contains(wanted, StringComparison.OrdinalIgnoreCase))
					return i;
			}
		}
		throw new AutomationException($"no item '{wanted}' (items: {string.Join(", ", items.Cast<object?>().Take(20).Select(text))}{(items.Count > 20 ? ", ..." : "")})");
	}

	static IList ToList(IEnumerable? source) => source as IList ?? source?.Cast<object?>().ToList() ?? (IList)Array.Empty<object>();

	/// <summary>
	/// A page of a list: one column per public property of its items (their text, numbers and booleans as they are), or
	/// one column "Value" for a list of texts or numbers.
	/// </summary>
	internal static AutomationDataPage ListPage(IList list, int offset, int limit, AutomationDataOptions options, string kind, Func<int, bool>? selected = null)
	{
		var first = list.Cast<object?>().FirstOrDefault(i => i is not null);
		var simple = first is null or string or IFormattable or bool;
		var properties = simple ? [] : first!.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public)
			.Where(p => p.GetIndexParameters().Length == 0 && p.GetMethod?.IsPublic == true && IsCellType(p.PropertyType)).ToArray();
		var columns = simple ? new List<string> { "Value" } : properties.Select(p => p.Name).ToList();
		if (options.Columns is { Count: > 0 } wanted)
		{
			var chosen = new List<string>();
			foreach (var column in wanted)
			{
				var match = int.TryParse(column, NumberStyles.Integer, CultureInfo.InvariantCulture, out var at) && at >= 0 && at < columns.Count
					? columns[at]
					: columns.FirstOrDefault(c => c.Equals(column, StringComparison.OrdinalIgnoreCase)) ?? throw new AutomationException($"no column '{column}' (columns: {string.Join(", ", columns)})");
				chosen.Add(match);
			}
			columns = chosen;
		}
		if (selected is not null)
			columns.Insert(0, "Selected");

		var rows = new List<IReadOnlyList<object?>>();
		for (var i = offset; i < Math.Min(list.Count, offset + limit); i++)
		{
			var item = list[i];
			var row = new List<object?>();
			foreach (var column in columns)
			{
				if (column == "Selected" && selected is not null)
					row.Add(selected(i));
				else if (simple)
					row.Add(Cell(item));
				else
					row.Add(Cell(item is null ? null : properties.First(p => p.Name == column).GetValue(item)));
			}
			rows.Add(row);
		}
		return new AutomationDataPage(columns, rows, list.Count) { Details = new Dictionary<string, object?> { ["kind"] = kind } };
	}

	static bool IsCellType(Type type)
	{
		type = Nullable.GetUnderlyingType(type) ?? type;
		return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(DateTime)
			|| type == typeof(DateTimeOffset) || type == typeof(TimeSpan) || type == typeof(Guid) || type == typeof(Color);
	}

	/// <summary>A cell's value as the tools give it: numbers and booleans as they are, anything else as its text.</summary>
	internal static object? Cell(object? value) => value switch
	{
		null or string or bool or int or long or double or float or decimal or short or byte => value,
		Color color => color.ToArgbHex(includeAlpha: true),
		Enum => value.ToString(),
		IFormattable formattable => formattable.ToString(null, CultureInfo.CurrentCulture),
		_ => ItemText(value),
	};

	static object Report(params (string Key, object? Value)[] fields) => fields.ToDictionary(f => f.Key, f => f.Value);

	/// <summary>The realized view of an item in an item view (the element whose BindingContext is the item), or null.</summary>
	static VisualElement? ViewOfItem(Element container, object? item)
		=> McpEngine.Descendants(container).OfType<VisualElement>().FirstOrDefault(v => v != container && ReferenceEquals(v.BindingContext, item) && v.Parent is not null && !ReferenceEquals(v.Parent.BindingContext, item) && McpEngine.IsShown(v));

	abstract class Adapter : IAutomationActions, IAutomationData
	{
		public virtual bool HasData => false;

		public abstract IEnumerable<AutomationActionInfo> GetActions();

		public abstract object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments);

		public virtual AutomationDataPage GetData(int offset, int limit) => GetData(offset, limit, new AutomationDataOptions());

		public virtual AutomationDataPage GetData(int offset, int limit, AutomationDataOptions options)
			=> throw new AutomationException("this control has no data");

		protected static AutomationException Unknown(string action) => new($"unknown action '{action}'");
	}

	// ---------------------------------------------------------------------------------------------------------
	// Text
	// ---------------------------------------------------------------------------------------------------------

	sealed class InputAdapter(InputView input) : Adapter
	{
		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("type", "Sets the text as the user types it (TextChanged runs); append adds it at the end.", P("text", typeof(string), "The text."), P("append", typeof(bool), "Add it at the end instead of replacing.", false));
			yield return A("clear", "Empties the text.");
			yield return A("select_text", "Selects part of the text (the caret moves to its start).", P("start", typeof(int), "The first character."), P("length", typeof(int), "How many characters (default: to the end).", false));
			if (input is Entry or SearchBar or Editor)
				yield return A("submit", input is SearchBar ? "Presses the search button (SearchButtonPressed, SearchCommand)." : "Completes the input as the Enter key does (Completed, ReturnCommand).");
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			if (input.IsReadOnly && action is "type" or "clear")
				throw new AutomationException($"the {input.GetType().Name} is read-only");
			switch (action)
			{
				case "type":
				{
					var text = Arg(arguments, "text", "");
					input.Text = Arg(arguments, "append", false) ? input.Text + text : text;
					input.CursorPosition = input.Text?.Length ?? 0;
					return Report(("text", input.Text));
				}
				case "clear":
					input.Text = "";
					return Report(("text", ""));
				case "select_text":
				{
					var length = input.Text?.Length ?? 0;
					var start = Math.Clamp(Arg(arguments, "start", 0), 0, length);
					var count = Math.Clamp(arguments.ContainsKey("length") ? Arg(arguments, "length", 0) : length - start, 0, length - start);
					input.Focus();
					input.CursorPosition = start;
					input.SelectionLength = count;
					return Report(("selected", input.Text?.Substring(start, count)));
				}
				case "submit":
					switch (input)
					{
						case Entry entry:
							entry.SendCompleted();
							break;
						case SearchBar search:
							search.OnSearchButtonPressed();
							break;
						case Editor editor:
							editor.SendCompleted();
							break;
					}
					return Report(("text", input.Text));
				default:
					throw Unknown(action);
			}
		}
	}

	// ---------------------------------------------------------------------------------------------------------
	// Lists
	// ---------------------------------------------------------------------------------------------------------

	sealed class PickerAdapter(Picker picker) : Adapter
	{
		public override bool HasData => true;

		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("select", "Selects an item by its text or index (SelectedIndexChanged runs).", P("value", typeof(object), "The item's text or index."));
			yield return A("clear_selection", "Selects nothing (SelectedIndex -1).");
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			switch (action)
			{
				case "select":
					picker.SelectedIndex = IndexOf(picker.Items.ToList(), arguments.GetValueOrDefault("value"), i => i as string ?? "");
					return Report(("selected", picker.Items[picker.SelectedIndex]), ("index", picker.SelectedIndex));
				case "clear_selection":
					picker.SelectedIndex = -1;
					return Report(("index", -1));
				default:
					throw Unknown(action);
			}
		}

		public override AutomationDataPage GetData(int offset, int limit, AutomationDataOptions options)
		{
			var page = ListPage(picker.Items.ToList(), offset, limit, options, "picker", i => i == picker.SelectedIndex);
			return page with { Details = new Dictionary<string, object?> { ["kind"] = "picker", ["selected_index"] = picker.SelectedIndex, ["title"] = picker.Title } };
		}
	}

	class ItemsAdapter(ItemsView items) : Adapter
	{
		public override bool HasData => true;

		protected IList Items => ToList(items.ItemsSource);

		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			if (items is SelectableItemsView { SelectionMode: not SelectionMode.None } selectable)
			{
				yield return A("select", "Selects an item by its text or index (SelectionChanged runs) and scrolls it into view.", P("value", typeof(object), "The item's text or index."));
				if (selectable.SelectionMode == SelectionMode.Multiple)
					yield return A("select_items", "Selects these items (texts or indexes), and no others.", P("values", typeof(string[]), "The items."));
				yield return A("clear_selection", "Selects nothing.");
			}
			yield return A("scroll_to", "Scrolls an item (text or index) into view.", P("value", typeof(object), "The item's text or index."));
			yield return A("click_item", "Clicks the shown view of an item (text or index): its tap gestures run.", P("value", typeof(object), "The item's text or index."));
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			var list = Items;
			switch (action)
			{
				case "select" when items is SelectableItemsView selectable:
				{
					var index = IndexOf(list, arguments.GetValueOrDefault("value"));
					if (selectable.SelectionMode == SelectionMode.Multiple)
						selectable.SelectedItems = new List<object> { list[index]! };
					else
						selectable.SelectedItem = list[index];
					items.ScrollTo(index, position: ScrollToPosition.MakeVisible, animate: false);
					return Report(("selected", ItemText(list[index])), ("index", index));
				}
				case "select_items" when items is SelectableItemsView selectable:
				{
					var wanted = arguments.GetValueOrDefault("values") as string[] ?? [];
					selectable.SelectedItems = wanted.Select(w => list[IndexOf(list, w)]!).ToList();
					return Report(("selected", selectable.SelectedItems.Select(ItemText).ToList()));
				}
				case "clear_selection" when items is SelectableItemsView selectable:
					selectable.SelectedItem = null;
					selectable.SelectedItems?.Clear();
					return Report(("selected", null));
				case "scroll_to":
				{
					var index = IndexOf(list, arguments.GetValueOrDefault("value"));
					items.ScrollTo(index, position: ScrollToPosition.MakeVisible, animate: false);
					return Report(("index", index));
				}
				case "click_item":
				{
					var index = IndexOf(list, arguments.GetValueOrDefault("value"));
					items.ScrollTo(index, position: ScrollToPosition.MakeVisible, animate: false);
					McpEngine.ViewOf(items)?.Root?.UpdateLayout();
					var view = ViewOfItem(items, list[index]) ?? throw new AutomationException($"item {index} has no view shown (scroll_to it first)");
					McpInput.Click(McpInput.At(view));
					return Report(("clicked", ItemText(list[index])), ("index", index));
				}
				default:
					throw Unknown(action);
			}
		}

		public override AutomationDataPage GetData(int offset, int limit, AutomationDataOptions options)
		{
			var list = Items;
			Func<int, bool>? selected = items is SelectableItemsView { SelectionMode: not SelectionMode.None } selectable
				? i => selectable.SelectionMode == SelectionMode.Multiple ? selectable.SelectedItems?.Contains(list[i]!) == true : Equals(selectable.SelectedItem, list[i])
				: null;
			var page = ListPage(list, offset, limit, options, items.GetType().Name, selected);
			var details = new Dictionary<string, object?> { ["kind"] = items.GetType().Name };
			if (items is SelectableItemsView chooser)
				details["selection_mode"] = chooser.SelectionMode.ToString();
			return page with { Details = details };
		}
	}

	sealed class CarouselAdapter(CarouselView carousel) : ItemsAdapter(carousel)
	{
		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("select", "Shows an item (text or index): Position and CurrentItem change.", P("value", typeof(object), "The item's text or index."));
			yield return A("next", "Shows the next item.");
			yield return A("previous", "Shows the previous item.");
			foreach (var action in base.GetActions())
				yield return action;
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			var list = Items;
			switch (action)
			{
				case "select":
					carousel.Position = IndexOf(list, arguments.GetValueOrDefault("value"));
					return Report(("position", carousel.Position), ("current", ItemText(carousel.CurrentItem)));
				case "next" or "previous":
				{
					var count = list.Count;
					if (count == 0)
						throw new AutomationException("the carousel has no items");
					var next = carousel.Position + (action == "next" ? 1 : -1);
					carousel.Position = carousel.Loop ? (next + count) % count : Math.Clamp(next, 0, count - 1);
					return Report(("position", carousel.Position), ("current", ItemText(carousel.CurrentItem)));
				}
				default:
					return base.Invoke(action, arguments);
			}
		}
	}

	sealed class ListViewAdapter(ListView list) : Adapter
	{
		public override bool HasData => true;

		IList Items => ToList(list.ItemsSource);

		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			if (list.SelectionMode != ListViewSelectionMode.None)
				yield return A("select", "Selects an item by its text or index (ItemSelected runs) and scrolls it into view.", P("value", typeof(object), "The item's text or index."));
			yield return A("tap_item", "Taps an item (ItemTapped runs, and it is selected).", P("value", typeof(object), "The item's text or index."));
			yield return A("scroll_to", "Scrolls an item into view.", P("value", typeof(object), "The item's text or index."));
			yield return A("clear_selection", "Selects nothing.");
			if (list.IsPullToRefreshEnabled)
				yield return A("refresh", "Pulls to refresh (Refreshing, RefreshCommand).");
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			var items = Items;
			switch (action)
			{
				case "select":
				{
					var index = IndexOf(items, arguments.GetValueOrDefault("value"));
					list.SelectedItem = items[index];
					list.ScrollTo(items[index], ScrollToPosition.MakeVisible, false);
					return Report(("selected", ItemText(items[index])), ("index", index));
				}
				case "tap_item":
				{
					var index = IndexOf(items, arguments.GetValueOrDefault("value"));
					list.ScrollTo(items[index], ScrollToPosition.MakeVisible, false);
					McpEngine.ViewOf(list)?.Root?.UpdateLayout();
					if (ViewOfItem(list, items[index]) is { } view)
						McpInput.Click(McpInput.At(view));
					else
					{
						list.SelectedItem = items[index];
						list.NotifyRowTapped(index, cell: null);
					}
					return Report(("tapped", ItemText(items[index])), ("index", index));
				}
				case "scroll_to":
				{
					var index = IndexOf(items, arguments.GetValueOrDefault("value"));
					list.ScrollTo(items[index], ScrollToPosition.MakeVisible, false);
					return Report(("index", index));
				}
				case "clear_selection":
					list.SelectedItem = null;
					return Report(("selected", null));
				case "refresh":
					list.BeginRefresh();
					return Report(("refreshing", list.IsRefreshing));
				default:
					throw Unknown(action);
			}
		}

		public override AutomationDataPage GetData(int offset, int limit, AutomationDataOptions options)
		{
			var items = Items;
			var page = ListPage(items, offset, limit, options, "ListView", i => Equals(list.SelectedItem, items[i]));
			return page with { Details = new Dictionary<string, object?> { ["kind"] = "ListView", ["grouped"] = list.IsGroupingEnabled } };
		}
	}

	sealed class BindableLayoutAdapter(Layout layout) : Adapter
	{
		public override bool HasData => true;

		IList Items => ToList(BindableLayout.GetItemsSource(layout));

		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("click_item", "Clicks the view of an item (text or index) of the bound layout.", P("value", typeof(object), "The item's text or index."));
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			if (action != "click_item")
				throw Unknown(action);
			var items = Items;
			var index = IndexOf(items, arguments.GetValueOrDefault("value"));
			var view = ViewOfItem(layout, items[index]) ?? throw new AutomationException($"item {index} has no view shown");
			McpInput.Click(McpInput.At(view));
			return Report(("clicked", ItemText(items[index])), ("index", index));
		}

		public override AutomationDataPage GetData(int offset, int limit, AutomationDataOptions options) => ListPage(Items, offset, limit, options, "BindableLayout");
	}

	// ---------------------------------------------------------------------------------------------------------
	// Pages
	// ---------------------------------------------------------------------------------------------------------

	sealed class TabbedAdapter(TabbedPage tabbed) : Adapter
	{
		public override bool HasData => true;

		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("select", "Shows a tab by its title or index (CurrentPageChanged runs).", P("value", typeof(object), "The tab's title or index."));
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			if (action != "select")
				throw Unknown(action);
			var pages = tabbed.Children.ToList();
			var index = IndexOf(pages, arguments.GetValueOrDefault("value"), p => (p as Page)?.Title ?? "");
			tabbed.CurrentPage = pages[index];
			return Report(("tab", pages[index].Title), ("index", index));
		}

		public override AutomationDataPage GetData(int offset, int limit, AutomationDataOptions options)
		{
			var pages = tabbed.Children.ToList();
			var rows = pages.Skip(offset).Take(limit).Select((p, i) => (IReadOnlyList<object?>)[offset + i, p.Title, p == tabbed.CurrentPage]).ToList();
			return new AutomationDataPage(["Index", "Title", "Selected"], rows, pages.Count) { Details = new Dictionary<string, object?> { ["kind"] = "tabs" } };
		}
	}

	sealed class ShellAdapter(Shell shell) : Adapter
	{
		public override bool HasData => true;

		IEnumerable<(BaseShellItem Item, string Path)> Contents()
		{
			foreach (var item in shell.Items)
			{
				foreach (var section in item.Items)
				{
					foreach (var content in section.Items)
						yield return (content, string.Join(" > ", new[] { item.Title, section.Title, content.Title }.Where(t => !string.IsNullOrEmpty(t)).Distinct()));
				}
			}
		}

		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("navigate", "Goes to a route (Shell.GoToAsync): //main/details, details?id=3, ..", P("route", typeof(string), "The route."));
			yield return A("select", "Shows a flyout item or tab by its title (or its path: Item > Tab).", P("value", typeof(string), "The title."));
			yield return A("back", "Goes back (GoToAsync(\"..\")).");
			yield return A("open_flyout", "Opens the flyout.");
			yield return A("close_flyout", "Closes the flyout.");
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			switch (action)
			{
				case "navigate":
					_ = shell.GoToAsync(Arg(arguments, "route", "") is { Length: > 0 } route ? route : throw new AutomationException("a route is needed"));
					return Report(("route", arguments["route"]));
				case "back":
					_ = shell.GoToAsync("..");
					return Report(("location", shell.CurrentState?.Location?.ToString()));
				case "select":
				{
					var contents = Contents().ToList();
					var index = IndexOf(contents.Select(c => c.Path).ToList(), arguments.GetValueOrDefault("value"));
					if (index < 0)
						throw new AutomationException("no such item");
					var content = (ShellContent)contents[index].Item;
					var section = (ShellSection)content.Parent;
					var item = (ShellItem)section.Parent;
					section.CurrentItem = content;
					item.CurrentItem = section;
					shell.CurrentItem = item;
					shell.FlyoutIsPresented = false;
					return Report(("selected", contents[index].Path));
				}
				case "open_flyout":
					shell.FlyoutIsPresented = true;
					return Report(("flyout", true));
				case "close_flyout":
					shell.FlyoutIsPresented = false;
					return Report(("flyout", false));
				default:
					throw Unknown(action);
			}
		}

		public override AutomationDataPage GetData(int offset, int limit, AutomationDataOptions options)
		{
			var current = shell.CurrentItem?.CurrentItem?.CurrentItem;
			var contents = Contents().ToList();
			var rows = contents.Skip(offset).Take(limit).Select(c => (IReadOnlyList<object?>)[c.Path, c.Item.Route, c.Item == current]).ToList();
			return new AutomationDataPage(["Path", "Route", "Current"], rows, contents.Count)
			{
				Details = new Dictionary<string, object?> { ["kind"] = "shell", ["location"] = shell.CurrentState?.Location?.ToString() },
			};
		}
	}

	sealed class NavigationAdapter(NavigationPage navigation) : Adapter
	{
		public override bool HasData => true;

		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("back", "Goes back one page (PopAsync), as the back button does.");
			yield return A("to_root", "Goes back to the first page (PopToRootAsync).");
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			switch (action)
			{
				case "back":
					if (navigation.Navigation.NavigationStack.Count < 2)
						throw new AutomationException("the first page is shown: there is no page to go back to");
					_ = navigation.PopAsync(animated: false);
					return Report(("back_to", navigation.Navigation.NavigationStack[^2].Title));
				case "to_root":
					_ = navigation.PopToRootAsync(animated: false);
					return Report(("root", navigation.RootPage?.Title));
				default:
					throw Unknown(action);
			}
		}

		public override AutomationDataPage GetData(int offset, int limit, AutomationDataOptions options)
		{
			var stack = navigation.Navigation.NavigationStack;
			var rows = stack.Skip(offset).Take(limit).Select((p, i) => (IReadOnlyList<object?>)[offset + i, p.Title, p.GetType().Name, p == navigation.CurrentPage]).ToList();
			return new AutomationDataPage(["Index", "Title", "Type", "Current"], rows, stack.Count) { Details = new Dictionary<string, object?> { ["kind"] = "navigation_stack" } };
		}
	}

	sealed class FlyoutAdapter(FlyoutPage flyout) : Adapter
	{
		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("open_flyout", "Shows the flyout (IsPresented).");
			yield return A("close_flyout", "Hides the flyout.");
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			flyout.IsPresented = action switch
			{
				"open_flyout" => true,
				"close_flyout" => false,
				_ => throw Unknown(action),
			};
			return Report(("presented", flyout.IsPresented));
		}
	}

	// ---------------------------------------------------------------------------------------------------------
	// Values
	// ---------------------------------------------------------------------------------------------------------

	sealed class ToggleAdapter(View view) : Adapter
	{
		bool State
		{
			get => view switch { CheckBox c => c.IsChecked, Switch s => s.IsToggled, RadioButton r => r.IsChecked, _ => false };
			set
			{
				switch (view)
				{
					case CheckBox c:
						c.IsChecked = value;
						break;
					case Switch s:
						s.IsToggled = value;
						break;
					case RadioButton r:
						r.IsChecked = value;
						break;
				}
			}
		}

		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("check", view is Switch ? "Turns it on." : "Checks it.");
			if (view is not RadioButton)
			{
				yield return A("uncheck", view is Switch ? "Turns it off." : "Unchecks it.");
				yield return A("toggle", "Flips it.");
			}
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			if (!view.IsEnabled)
				throw new AutomationException($"the {view.GetType().Name} is disabled");
			State = action switch
			{
				"check" => true,
				"uncheck" when view is not RadioButton => false,
				"toggle" when view is not RadioButton => !State,
				_ => throw Unknown(action),
			};
			return Report(("checked", State));
		}
	}

	sealed class RangeAdapter(View view) : Adapter
	{
		(double Minimum, double Maximum, double Value) Range => view switch
		{
			Slider s => (s.Minimum, s.Maximum, s.Value),
			Stepper s => (s.Minimum, s.Maximum, s.Value),
			_ => (0, 0, 0),
		};

		void Set(double value)
		{
			var (min, max, _) = Range;
			value = Math.Clamp(value, min, max);
			switch (view)
			{
				case Slider s:
					s.Value = value;
					break;
				case Stepper s:
					s.Value = value;
					break;
			}
		}

		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("set_value", "Sets the value (kept between Minimum and Maximum; ValueChanged runs).", P("value", typeof(double), "The value."));
			if (view is Stepper)
			{
				yield return A("increment", "Adds one Increment, as the + button.");
				yield return A("decrement", "Subtracts one Increment, as the - button.");
			}
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			if (!view.IsEnabled)
				throw new AutomationException($"the {view.GetType().Name} is disabled");
			switch (action)
			{
				case "set_value":
					Set(Arg(arguments, "value", Range.Value));
					break;
				case "increment" when view is Stepper stepper:
					Set(stepper.Value + stepper.Increment);
					break;
				case "decrement" when view is Stepper stepper:
					Set(stepper.Value - stepper.Increment);
					break;
				default:
					throw Unknown(action);
			}
			return Report(("value", Range.Value));
		}
	}

	sealed class DateAdapter(DatePicker picker) : Adapter
	{
		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("set_date", "Sets the date (kept between MinimumDate and MaximumDate; DateSelected runs).", P("date", typeof(DateTime), "The date: 2025-03-14."));
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			if (action != "set_date")
				throw Unknown(action);
			var date = Arg(arguments, "date", DateTime.Today).Date;
			if (picker.MinimumDate is { } min && date < min || picker.MaximumDate is { } max && date > max)
				throw new AutomationException($"{date:yyyy-MM-dd} is out of the range {picker.MinimumDate:yyyy-MM-dd} to {picker.MaximumDate:yyyy-MM-dd}");
			picker.Date = date;
			return Report(("date", picker.Date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
		}
	}

	sealed class TimeAdapter(TimePicker picker) : Adapter
	{
		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("set_time", "Sets the time (TimeSelected runs).", P("time", typeof(TimeSpan), "The time: 14:30."));
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			if (action != "set_time")
				throw Unknown(action);
			picker.Time = Arg(arguments, "time", TimeSpan.Zero);
			return Report(("time", picker.Time?.ToString(@"hh\:mm", CultureInfo.InvariantCulture)));
		}
	}

	// ---------------------------------------------------------------------------------------------------------
	// Containers
	// ---------------------------------------------------------------------------------------------------------

	sealed class ScrollAdapter(ScrollView scroll) : Adapter
	{
		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("scroll_to", "Scrolls to a position (device-independent units).", P("x", typeof(double), "Horizontal offset.", false), P("y", typeof(double), "Vertical offset.", false));
			yield return A("scroll_to_end", "Scrolls to the end (the bottom, or the right for a horizontal scroll view).");
			yield return A("scroll_to_start", "Scrolls to the start.");
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			var horizontal = scroll.Orientation == ScrollOrientation.Horizontal;
			var size = scroll.ContentSize;
			switch (action)
			{
				case "scroll_to":
					_ = scroll.ScrollToAsync(Arg(arguments, "x", scroll.ScrollX), Arg(arguments, "y", scroll.ScrollY), false);
					break;
				case "scroll_to_end":
					_ = scroll.ScrollToAsync(horizontal ? Math.Max(0, size.Width - scroll.Width) : scroll.ScrollX, horizontal ? scroll.ScrollY : Math.Max(0, size.Height - scroll.Height), false);
					break;
				case "scroll_to_start":
					_ = scroll.ScrollToAsync(0, 0, false);
					break;
				default:
					throw Unknown(action);
			}
			return Report(("x", scroll.ScrollX), ("y", scroll.ScrollY));
		}
	}

	sealed class RefreshAdapter(RefreshView refresh) : Adapter
	{
		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("refresh", "Pulls to refresh (IsRefreshing, Command).");
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			if (action != "refresh")
				throw Unknown(action);
			if (!refresh.IsEnabled)
				throw new AutomationException("the RefreshView is disabled");
			refresh.IsRefreshing = true;
			return Report(("refreshing", refresh.IsRefreshing));
		}
	}

	sealed class SwipeAdapter(SwipeView swipe) : Adapter
	{
		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("open", "Reveals the swipe items of a side.", P("side", typeof(OpenSwipeItem), "LeftItems, TopItems, RightItems or BottomItems."));
			yield return A("close", "Hides the swipe items.");
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			switch (action)
			{
				case "open":
					swipe.Open(Arg(arguments, "side", OpenSwipeItem.LeftItems), animated: false);
					return Report(("open", arguments.GetValueOrDefault("side")?.ToString()));
				case "close":
					swipe.Close(animated: false);
					return Report(("open", null));
				default:
					throw Unknown(action);
			}
		}
	}

	sealed class WebAdapter(WebView web) : Adapter
	{
		public override IEnumerable<AutomationActionInfo> GetActions()
		{
			yield return A("navigate", "Opens an address.", P("url", typeof(string), "The address."));
			yield return A("back", "Goes back.");
			yield return A("forward", "Goes forward.");
			yield return A("reload", "Loads the page again.");
		}

		public override object? Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
		{
			switch (action)
			{
				case "navigate":
					web.Source = new UrlWebViewSource { Url = Arg(arguments, "url", "") };
					break;
				case "back":
					web.GoBack();
					break;
				case "forward":
					web.GoForward();
					break;
				case "reload":
					web.Reload();
					break;
				default:
					throw Unknown(action);
			}
			return Report(("source", (web.Source as UrlWebViewSource)?.Url));
		}
	}
}
