// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using MauiNt.Automation;
using MauiNt.Suite;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace FluentMarkup;

/// <summary>
/// The LookupBox of IceTeaGroup.MAUI-NT.Suite (docs/SUITE.md): its list, the search, one and several items, values without
/// items, mouse, touch, keys, screen readers and agents.
/// </summary>
static class LookupBoxChecks
{
	public sealed class Person(int id, string name, string city, params Person[] team) : INotifyPropertyChanged
	{
		string _name = name;
		public int Id { get; } = id;
		public string Name
		{
			get => _name;
			set
			{
				_name = value;
				PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
			}
		}
		public string City { get; } = city;
		public Person[] Team { get; } = team;
		public event PropertyChangedEventHandler? PropertyChanged;
		internal int Listeners => PropertyChanged?.GetInvocationList().Length ?? 0;
		public override string ToString() => Name;
	}

	public sealed class Model : INotifyPropertyChanged
	{
		object? _manager;
		Person? _person;
		IList? _names;
		public ObservableCollection<Person> People { get; } = LookupBoxChecks.People();
		public ObservableCollection<int> Team { get; } = [2];
		public object? Manager { get => _manager; set => Set(ref _manager, value); }
		// (a view model that doesn't want the fifth)
		public Person? Person { get => _person; set => Set(ref _person, value?.Id == 5 ? People[0] : value); }
		public IList? Chosen { get => _names; set => Set(ref _names, value); }
		public event PropertyChangedEventHandler? PropertyChanged;
		void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
		{
			field = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
		}
	}

	sealed class Failed(string message) : Exception(message);

	static HeadlessApp s_app = null!;

	/// <summary>Runs the checks whose names have <paramref name="only"/> in them. Each has a window of its own.</summary>
	public static void Run(HeadlessApp app, Action<string, bool> check, string only = "")
	{
		s_app = app;
		(string Name, Action Test)[] tests =
		[
			("an item is taken with the mouse", TakenByMouse),
			("an item is taken with the keyboard", TakenByKeys),
			("what is written is found", Found),
			("Enter and Tab take the best fit", BestFit),
			("a text that is no item goes", NoItem),
			("an empty text selects nothing", EmptyText),
			("a value waits for its item", ValueWaits),
			("changes of the item show", ItemChanges),
			("a table and a binding", Table),
			("a view model is bound in XAML", Xaml),
			("items need no properties", PlainItems),
			("an empty field works", EmptyField),
			("a tree is searched and opened", Tree),
			("a filter and items that can't be taken", FilterAndUnusable),
			("letters search where nobody writes", Letters),
			("a field that can't be changed stays", ReadOnly),
			("several are checked and the list stays open", Several),
			("all that was found are taken", All),
			("tokens are removed", Tokens),
			("the field grows and counts the rest", Grows),
			("a list is pasted", Pasted),
			("new items are made", NewItems),
			("there can be a most", Most),
			("a provider finds the items", Provider),
			("a press elsewhere closes the list", Elsewhere),
			("the list goes where there is room", Room),
			("it is mirrored", Mirrored),
			("the list gets another size", Resized),
			("a finger opens, takes and scrolls", Touch),
			("screen readers get names, roles and values", ScreenReaders),
			("an agent uses it", Agent),
			("another thread changes the list", OtherThread),
			("items that come while it is open are found", ComeWhileOpen),
			("a selected value is read in the closed event", ClosedEvent),
			("a field that was removed with an open list isn't held", NotHeld),
			("it is drawn", Drawn),
			("random input keeps it whole", RandomInput),
			("100,000 items stay fast", ManyItems),
		];
		foreach (var (name, test) in tests)
		{
			if (!name.Contains(only, StringComparison.OrdinalIgnoreCase))
				continue;
			var ok = true;
			try
			{
				test();
			}
			catch (Exception e)
			{
				Console.WriteLine($"LookupBox: {name}: {(e is Failed ? e.Message + At(e) : e)}");
				ok = false;
			}
			CloseWindows();
			check("LookupBox: " + name, ok);
		}

		static string At(Exception e) => " (" + string.Join(" < ", new StackTrace(e, true).GetFrames().Skip(1).Take(3).Select(f => f.GetMethod()?.Name + ":" + f.GetFileLineNumber())) + ")";
	}

	static readonly List<Window> s_windows = [];

	static void CloseWindows()
	{
		foreach (var window in s_windows)
			Application.Current!.CloseWindow(window);
		s_windows.Clear();
		s_app.DoEvents();
	}

	static void True(bool ok, string what = "expected true")
	{
		if (!ok)
			throw new Failed(what);
	}

	static void Equal<T>(T expected, T actual, string what = "")
	{
		if (!EqualityComparer<T>.Default.Equals(expected, actual))
			throw new Failed($"{what} expected <{expected}>, but it is <{actual}>");
	}

	static ObservableCollection<Person> People() =>
	[
		new(1, "Anna Smith", "Berlin"),
		new(2, "Ben Jones", "Paris"),
		new(3, "Chloé Martin", "Lyon"),
		new(4, "Dan Smith", "Paris"),
		new(5, "Eve Brown", "Oslo"),
		new(6, "Joanna Gray", "Rome"),
	];

	static bool s_quick;

	/// <summary>Most checks need the work done, not the frames drawn.</summary>
	static void Pump()
	{
		s_app.DoEvents();
		if (!s_quick)
			s_app.Screenshot(s_windows[^1]);
	}

	static Window Host(View view)
	{
		var window = s_app.Show(new ContentPage { Content = view });
		s_windows.Add(window);
		Pump();
		Pump();
		return window;
	}

	sealed class Desk
	{
		internal readonly LookupBox Box = new() { WidthRequest = 260, DisplayMemberPath = "Name", ValueMemberPath = "Id" };
		internal readonly Entry Next = new() { WidthRequest = 100 };
		internal readonly AbsoluteLayout Panel = [];
		internal readonly ObservableCollection<Person> Items = People();
		internal int Changes;
		internal int Commits;

		internal Desk(bool multiple = false, bool columns = false, double top = 20)
		{
			Box.SelectionMode = multiple ? LookupSelectionMode.Multiple : LookupSelectionMode.Single;
			if (columns)
			{
				Box.Columns.AddText("Name", "Name", 140);
				Box.Columns.AddText("City", "City", 90);
			}
			Box.ItemsSource = Items;
			Box.SelectionChanged += (_, _) => Changes++;
			Box.SelectionChangeCommitted += (_, _) => Commits++;
			Panel.Add(Box);
			AbsoluteLayout.SetLayoutBounds(Box, new Rect(20, top, AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize));
			Panel.Add(Next);
			AbsoluteLayout.SetLayoutBounds(Next, new Rect(500, 20, AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize));
		}

		internal Desk Open()
		{
			Host(Panel);
			Box.Focus();
			Pump();
			return this;
		}

		internal MgTextBoxView Field => (MgTextBoxView)Box.Handler!.PlatformView!;
		internal MgRoot Root => Field.Root!;
		internal string Written => Field.Text;
		internal string Rows => string.Join(' ', ((IAutomationData)Box).GetData(0, 1000).Rows.Select(r => r[1]));
		internal string Values => string.Join(' ', Box.SelectedValues.Cast<object>());
		internal IReadOnlyList<MgSemanticNode> Nodes => MgAccessibility.Collect(Root);
		internal MgSemanticNode[] Tokens => [.. Nodes.Where(n => n.Role == MgSemanticRole.ListItem)];
		internal string TokenTexts => string.Join('|', Tokens.Select(t => t.Label));
		internal string? Current => Nodes.FirstOrDefault(n => n.Role == MgSemanticRole.Cell && n.IsFocused)?.Label;
		internal MgOverlay? List => Root.Overlays.FirstOrDefault(o => o.GetType().Name == "LookupDropDown");

		internal MgSemanticNode Part(string name) => Nodes.FirstOrDefault(n => n.Role is MgSemanticRole.Button or MgSemanticRole.CheckBox && n.Label == name)
			?? throw new Failed($"no part '{name}' in " + string.Join('|', Nodes.Select(n => n.Label)));

		internal bool Has(string name) => Nodes.Any(n => n.Role is MgSemanticRole.Button or MgSemanticRole.CheckBox && n.Label == name);

		internal void Mouse(Point at, bool? down = null, MgPointerDevice device = MgPointerDevice.Mouse)
		{
			var id = device == MgPointerDevice.Mouse ? 0 : 7;
			if (down == true)
				Root.OnPointerPressed(id, at, device, MgPointerButtons.Primary, MgKeyModifiers.None);
			else if (down == false)
				Root.OnPointerReleased(id, at, device, MgPointerButtons.Primary, MgKeyModifiers.None);
			else
				Root.OnPointerMoved(id, at, device, MgPointerButtons.Primary, MgKeyModifiers.None);
			Pump();
		}

		internal void Click(Point at, MgPointerDevice device = MgPointerDevice.Mouse)
		{
			Mouse(at, device: device);
			Mouse(at, true, device);
			Mouse(at, false, device);
		}

		internal void Click(string part, MgPointerDevice device = MgPointerDevice.Mouse) => Click(Part(part).Bounds.Center, device);

		internal Point RowAt(string name) => (Nodes.FirstOrDefault(n => n.Role == MgSemanticRole.Cell && n.Label == name) ?? throw new Failed("no row " + name)).Bounds.Center;

		internal void ClickRow(string name, MgPointerDevice device = MgPointerDevice.Mouse) => Click(RowAt(name), device);

		/// <summary>The cross of a token.</summary>
		internal void ClickCross(int token)
		{
			var bounds = Tokens[token].Bounds;
			Click(new Point(Box.FlowDirection == FlowDirection.RightToLeft ? bounds.X + 9 : bounds.Right - 9, bounds.Center.Y));
		}

		internal void Key(params string[] keys)
		{
			foreach (var key in keys)
				s_app.Press(key);
			Pump();
		}

		internal void Type(string text)
		{
			foreach (var c in text)
			{
				if (!Root.OnKeyDown(c.ToString(), MgKeyModifiers.None))
					Root.OnTextInput(c.ToString());
				s_app.DoEvents();
			}
			Pump();
		}

		/// <summary>Writes something else in place of the whole text.</summary>
		internal void Rewrite(string text)
		{
			Field.CursorPosition = 0;
			Field.SelectionLength = Field.Text.Length;
			Type(text);
		}
	}

	// ── One item ─

	static void TakenByMouse()
	{
		var desk = new Desk().Open();
		desk.Click("Open");
		True(desk.Box.IsDropDownOpen);
		Equal("1 2 3 4 5 6", desk.Rows);
		desk.ClickRow("Ben Jones");
		True(!desk.Box.IsDropDownOpen, "it is still open");
		Equal((2, "Ben Jones", "Ben Jones"), ((int)desk.Box.SelectedValue!, desk.Box.Text, desk.Written));
		True(ReferenceEquals(desk.Items[1], desk.Box.SelectedItem));
		Equal((1, 1), (desk.Changes, desk.Commits));

		// It opens where it was, the button closes it, and the focus never left.
		desk.Click("Open");
		Equal("Ben Jones", desk.Current);
		desk.Click("Close");
		True(!desk.Box.IsDropDownOpen && desk.Box.IsFocused);

		// The same one again is no change.
		desk.Click("Open");
		desk.ClickRow("Ben Jones");
		Equal((1, 1), (desk.Changes, desk.Commits));
	}

	static void TakenByKeys()
	{
		var desk = new Desk().Open();
		desk.Key("Down");
		True(desk.Box.IsDropDownOpen);
		desk.Key("Down", "Down", "Down", "Up", "Enter");
		True(!desk.Box.IsDropDownOpen);
		Equal<object?>(2, desk.Box.SelectedValue);
		desk.Key("F4", CommandKey.Name + "+End");
		Equal("Joanna Gray", desk.Current);
		desk.Key("Escape");
		True(!desk.Box.IsDropDownOpen);
		Equal<object?>(2, desk.Box.SelectedValue);
		desk.Key("Alt+Down");
		True(desk.Box.IsDropDownOpen);
		desk.Key("Alt+Up");
		True(!desk.Box.IsDropDownOpen);
		Equal(1, desk.Changes);
	}

	static void Found()
	{
		foreach (var (mode, text, found) in ((LookupSearchMode, string, string)[])
		[
			(LookupSearchMode.Words, "smi par", "4"), (LookupSearchMode.Words, "PARIS", "2 4"), (LookupSearchMode.Words, "chloe", "3"), (LookupSearchMode.Words, "anna", "1 6"), (LookupSearchMode.Words, "zz", ""),
			(LookupSearchMode.Contains, "a s", "1"), (LookupSearchMode.Contains, "smith par", ""),
			(LookupSearchMode.StartsWith, "anna", "1"), (LookupSearchMode.StartsWith, "par", "2 4"), (LookupSearchMode.StartsWith, "smith", ""),
		])
		{
			var desk = new Desk(columns: true).Open();
			desk.Box.SearchMode = mode;
			desk.Type(text);
			True(desk.Box.IsDropDownOpen);
			Equal((mode, text, found), (mode, desk.Written, desk.Rows));
			True(desk.Box.SelectedItem is null);
			CloseWindows();
		}
	}

	static void BestFit()
	{
		var desk = new Desk().Open();
		desk.Type("jo");
		// Ben Jones has it too, Joanna begins with it.
		Equal(("2 6", "Joanna Gray"), (desk.Rows, desk.Current));
		desk.Key("Enter");
		Equal((6, "Joanna Gray"), ((int)desk.Box.SelectedValue!, desk.Written));

		// The text is selected: the next letters begin again, and Tab goes on to the next field.
		desk.Type("ev");
		desk.Key("Tab");
		Equal((5, "Eve Brown"), ((int)desk.Box.SelectedValue!, desk.Written));
		True(desk.Next.IsFocused, "Tab didn't go on");
		True(!desk.Box.IsDropDownOpen);
	}

	static void NoItem()
	{
		var desk = new Desk();
		desk.Box.SelectedValue = 1;
		desk.Open();
		desk.Changes = 0;
		desk.Type("xyz");
		Equal("", desk.Rows);
		desk.Key("Enter", "Tab");
		Equal((1, "Anna Smith"), ((int)desk.Box.SelectedValue!, desk.Written));

		// Escape too, and leaving takes nothing that was only half written.
		desk.Box.Focus();
		desk.Rewrite("ben");
		desk.Key("Escape");
		Equal("Anna Smith", desk.Written);
		desk.Rewrite("ben");
		desk.Next.Focus();
		Pump();
		Equal((1, "Anna Smith", false), ((int)desk.Box.SelectedValue!, desk.Written, desk.Box.IsDropDownOpen));
		Equal(0, desk.Changes);
		True(desk.Next.IsFocused, "the focus came back");

		// The whole text is the item.
		desk.Box.Focus();
		desk.Rewrite("ben jones");
		desk.Next.Focus();
		Pump();
		Equal((2, "Ben Jones"), ((int)desk.Box.SelectedValue!, desk.Written));
		// Also when the focus goes nowhere.
		desk.Box.Focus();
		desk.Rewrite("anna smith");
		desk.Box.Unfocus();
		Pump();
		Equal((1, false, false), ((int)desk.Box.SelectedValue!, desk.Box.IsFocused, desk.Box.IsDropDownOpen));
	}

	static void EmptyText()
	{
		var desk = new Desk();
		desk.Box.SelectedValue = 1;
		desk.Open();
		desk.Key("Delete");
		Equal("1 2 3 4 5 6", desk.Rows);
		Equal<object?>(1, desk.Box.SelectedValue);
		desk.Key("Enter");
		Equal((null, false), (desk.Box.SelectedValue, desk.Box.IsDropDownOpen));

		desk.Box.SelectedValue = 1;
		desk.Box.AllowClear = false;
		desk.Rewrite("");
		desk.Key("Delete", "Tab");
		Equal((1, "Anna Smith"), ((int)desk.Box.SelectedValue!, desk.Written));

		desk.Box.AllowClear = true;
		desk.Box.ShowClearButton = true;
		Pump();
		desk.Click("Clear");
		Equal((null, ""), (desk.Box.SelectedItem, desk.Written));
	}

	static void ValueWaits()
	{
		var desk = new Desk();
		desk.Box.ItemsSource = null;
		desk.Box.ValueMemberPath = "";
		desk.Box.SelectedValue = 4L;
		desk.Box.ValueMemberPath = "Id";
		desk.Open();
		Equal((4L, null, ""), ((long)desk.Box.SelectedValue!, desk.Box.SelectedItem, desk.Written));
		desk.Changes = 0;
		desk.Box.ItemsSource = desk.Items;
		Pump();
		True(ReferenceEquals(desk.Items[3], desk.Box.SelectedItem));
		Equal("Dan Smith", desk.Written);

		// One that the list doesn't have stays as it is, and shows.
		desk.Box.SelectedValue = 77;
		Equal((77, null, "77"), ((int)desk.Box.SelectedValue!, desk.Box.SelectedItem, desk.Written));
		desk.Items.Add(new Person(77, "Zoe", "Bonn"));
		Pump();
		Equal("Zoe", desk.Written);

		// And one whose item goes, for a list with others.
		desk.Items.RemoveAt(6);
		Pump();
		Equal((77, "Zoe"), ((int)desk.Box.SelectedValue!, desk.Box.Text));
		ObservableCollection<Person> others = [new(77, "Zoe Miller", "Bonn")];
		desk.Box.ItemsSource = others;
		Pump();
		Equal("Zoe Miller", desk.Written);
		True(ReferenceEquals(others[0], desk.Box.SelectedItem));
		Equal(1, desk.Changes);
	}

	static void ItemChanges()
	{
		var desk = new Desk().Open();
		var anna = desk.Items[0];
		desk.Box.SelectedItem = anna;
		anna.Name = "Anna Jones";
		Equal("Anna Jones", desk.Written);
		Task.Run(() => anna.Name = "Anna Lee").Wait();
		Pump();
		Equal("Anna Lee", desk.Written);
		desk.Box.SelectedItem = desk.Items[1];
		Equal(0, anna.Listeners);
	}

	static void Table()
	{
		using DataTable cities = new();
		cities.Columns.Add("Code", typeof(int));
		cities.Columns.Add("City");
		cities.Rows.Add(10, "Rome");
		cities.Rows.Add(20, "Oslo");
		var model = new Model { Manager = 20L };
		var desk = new Desk();
		var box = desk.Box;
		(box.ItemsSource, box.DisplayMemberPath, box.ValueMemberPath) = (null, "City", "Code");
		desk.Panel.BindingContext = model;
		box.SetBinding(LookupBox.SelectedValueProperty, "Manager");
		desk.Open();
		box.ItemsSource = cities;
		Pump();
		Equal("Oslo", desk.Written);
		model.Manager = DBNull.Value;
		Pump();
		Equal((null, ""), (box.SelectedItem, desk.Written));
		desk.Type("ro");
		desk.Key("Enter");
		Equal<object?>(10, model.Manager);
		desk.Key("Delete", "Enter");
		Equal((null, ""), (model.Manager, box.Text));
		model.Manager = 20;
		Equal("Oslo", box.Text);
	}

	/// <summary>As it is written in XAML, with everything from a view model and the list before the mode.</summary>
	static void Xaml()
	{
		var model = new Model { Manager = 3L };
		var panel = new VerticalStackLayout().LoadFromXaml("""
			<VerticalStackLayout xmlns="http://schemas.microsoft.com/dotnet/2021/maui" xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml" xmlns:suite="http://schemas.iceteagroup.com/maui-nt/suite">
			  <suite:LookupBox SelectedValue="{Binding Manager}" ItemsSource="{Binding People}" DisplayMemberPath="Name" ValueMemberPath="Id">
			    <suite:TreeDataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*"/>
			    <suite:TreeDataGridTextColumn Header="City" Binding="{Binding City}" Width="110"/>
			  </suite:LookupBox>
			  <suite:LookupBox SelectedValues="{Binding Team}" SelectionMode="Multiple" ItemsSource="{Binding People}" DisplayMemberPath="Name" ValueMemberPath="Id"/>
			  <suite:LookupBox SelectedItem="{Binding Person}" ItemsSource="{Binding People}" DisplayMemberPath="Name"/>
			  <suite:LookupBox SelectedItems="{Binding Chosen}" SelectionMode="Multiple" ItemsSource="{Binding People}" DisplayMemberPath="Name"/>
			</VerticalStackLayout>
			""");
		panel.BindingContext = model;
		LookupBox[] boxes = [.. panel.Children.Cast<LookupBox>()];
		Host(panel);
		Equal(("Chloé Martin", "Ben Jones", ""), (boxes[0].Text, boxes[1].Text, boxes[2].Text));
		boxes[0].SelectedItem = model.People[1];
		Equal<object?>(2, model.Manager);
		model.Manager = null;
		Equal("", boxes[0].Text);
		model.Team.Add(5);
		Pump();
		Equal("Ben Jones, Eve Brown", boxes[1].Text);
		Do(boxes[1], "Anna Smith");
		Equal("2 5 1", string.Join(' ', model.Team));
		Do(boxes[2], "Eve Brown");
		Pump();
		Equal(("Anna Smith", 1), (boxes[2].Text, model.Person!.Id));
		model.Person = model.People[3];
		Pump();
		Equal("Dan Smith", boxes[2].Text);
		// A list that the view model doesn't have yet is made, of the type of the items.
		Do(boxes[3], "Eve Brown");
		Do(boxes[3], "Ben Jones");
		Equal("Eve Brown, Ben Jones", string.Join(", ", (Person[])model.Chosen!));
		model.Chosen = new List<Person> { model.People[0] };
		Equal("Anna Smith", boxes[3].Text);

		static void Do(LookupBox box, string item) => ((IAutomationActions)box).Invoke("select", new Dictionary<string, object?> { ["item"] = item });
	}

	static void PlainItems()
	{
		LookupBox box = new() { ItemsSource = new[] { "red", "green", "blue" } };
		Host(box);
		box.SelectedItem = "green";
		Equal(("green", "green"), (box.Text, (string?)box.SelectedValue));
		box.Text = "BLUE";
		Equal("blue", (string?)box.SelectedItem);
		box.Text = "pink";
		Equal("blue", (string?)box.SelectedItem);
		box.Text = "";
		True(box.SelectedItem is null);
	}

	/// <summary>Nothing is set, and nothing happens.</summary>
	static void EmptyField()
	{
		foreach (var mode in Enum.GetValues<LookupSelectionMode>())
		{
			var desk = new Desk();
			desk.Panel.Remove(desk.Box);
			LookupBox box = new() { SelectionMode = mode, WidthRequest = 100 };
			desk.Panel.Insert(0, box);
			Host(desk.Panel);
			box.Focus();
			desk.Key("Down", "Down", "Enter", CommandKey.Name + "+a", "F6", "Left", "Backspace", "Delete");
			var root = ((MgView)box.Handler!.PlatformView!).Root!;
			foreach (var c in "x;y")
				root.OnTextInput(c.ToString());
			desk.Key("Enter", "Tab");
			box.IsDropDownOpen = true;
			Pump();
			True(box.IsDropDownOpen && box.IsFocused, "it isn't open");
			True(MgAccessibility.Collect(root).Any(n => n.Role == MgSemanticRole.Grid));
			Equal((0, ""), (box.SelectedValues.Count, box.Text));
			CloseWindows();
		}
	}

	static void Tree()
	{
		var desk = new Desk();
		desk.Box.ItemsSource = new[] { new Person(1, "Sales", "", new Person(2, "Ann", ""), new Person(3, "Bob", "")), new Person(4, "Support", "", new Person(5, "Cid", "", new Person(6, "Bobby", ""))) };
		desk.Box.ChildrenMemberPath = "Team";
		desk.Box.SelectedValue = 6;
		desk.Open();
		Equal("Bobby", desk.Written);
		desk.Key("F4");
		Equal(("Bobby", "1 4 5 6"), (desk.Current, desk.Rows));
		True(desk.Nodes.First(n => n.Role == MgSemanticRole.Grid).Bounds.Height >= 6 * 20, "there is no room for the rows that are closed");
		desk.Key(CommandKey.Name + "+Home", "Right", "Right");
		Equal("Ann", desk.Current);
		desk.Key("Left", "Left");
		Equal("1 4 5 6", desk.Rows);
		desk.Type("bob");
		Equal(("1 3 4 5 6", "Bob"), (desk.Rows, desk.Current));
		desk.Key("Enter");
		Equal<object?>(3, desk.Box.SelectedValue);
		// With check boxes the arrow opens, the rest of the row takes.
		desk.Box.SelectionMode = LookupSelectionMode.Multiple;
		desk.Key("F4", CommandKey.Name + "+Home", "Right");
		desk.ClickRow("Ann");
		Equal("3 2", desk.Values);
	}

	static void FilterAndUnusable()
	{
		var desk = new Desk().Open();
		desk.Box.Filter = i => ((Person)i).City == "Paris";
		desk.Box.IsEnabledSelector = i => ((Person)i).Id != 4;
		desk.Key("F4");
		Equal("2 4", desk.Rows);
		desk.ClickRow("Dan Smith");
		Equal((true, null), (desk.Box.IsDropDownOpen, desk.Box.SelectedItem));
		desk.Box.Filter = i => ((Person)i).City != "Paris";
		Equal("1 3 5 6", desk.Rows);
		desk.Type("smith");
		Equal("1", desk.Rows);
		desk.Key("Escape", "F4");
		Equal("1 3 5 6", desk.Rows);
	}

	static void Letters()
	{
		var desk = new Desk();
		desk.Box.SearchMode = LookupSearchMode.None;
		desk.Open();
		desk.Type("d");
		True(desk.Box.IsDropDownOpen);
		Equal(("Dan Smith", "1 2 3 4 5 6"), (desk.Current, desk.Rows));
		desk.Key("Space");
		Equal((4, "Dan Smith"), ((int)desk.Box.SelectedValue!, desk.Written));
		desk.Click(new Point(60, 30));
		True(desk.Box.IsDropDownOpen);
		desk.Click(new Point(60, 30));
		True(!desk.Box.IsDropDownOpen);
		desk.Key("Delete");
		True(desk.Box.SelectedValue is null);
	}

	static void ReadOnly()
	{
		var desk = new Desk(multiple: true);
		desk.Box.SelectedValues = new object[] { 1, 2 };
		desk.Box.IsReadOnly = true;
		desk.Open();
		desk.Changes = 0;
		desk.Key("F4", "Backspace", "Down");
		desk.Click("Open");
		desk.Type("x");
		for (var i = 0; i < desk.Tokens.Length; i++)
			desk.ClickCross(i);
		True(!desk.Box.IsDropDownOpen);
		desk.Box.IsReadOnly = false;
		desk.Box.IsEnabled = false;
		desk.Box.IsDropDownOpen = true;
		Pump();
		desk.Click("Open");
		True(!desk.Box.IsDropDownOpen);
		Equal(("1 2", 0), (desk.Values, desk.Changes));
	}

	// ── Several items ─

	static void Several()
	{
		var desk = new Desk(multiple: true);
		desk.Box.WidthRequest = 360;
		desk.Open();
		desk.Key("F4");
		foreach (var name in (string[])["Ben Jones", "Eve Brown", "Anna Smith", "Eve Brown"])
			desk.ClickRow(name);
		True(desk.Box.IsDropDownOpen);
		Equal("2 1", desk.Values);
		Equal("Ben Jones|Anna Smith", desk.TokenTexts);
		Equal("Ben Jones, Anna Smith", desk.Box.Text);
		Equal((4, 4), (desk.Changes, desk.Commits));
		desk.Type("smith");
		Equal("1 4", desk.Rows);
		desk.Key("Down", "Enter");
		Equal("2 1 4", desk.Values);

		// The next letter begins a new search.
		desk.Type("e");
		Equal("e", desk.Written);
		desk.Key("Escape");
		Equal(("", false), (desk.Written, desk.Box.IsDropDownOpen));
		Equal("2 1 4", desk.Values);
	}

	static void All()
	{
		var desk = new Desk(multiple: true).Open();
		desk.Box.SelectedValues = new object[] { 5 };
		desk.Type("smith");
		Equal(false, desk.Part("Select all").Checked);
		desk.Click("Select all");
		Equal(("5 1 4", true), (desk.Values, desk.Part("Select all").Checked));
		desk.ClickRow("Anna Smith");
		Equal("Partly checked", desk.Part("Select all").Value);
		desk.Click("Select all");
		desk.Click("Select all");
		Equal("5", desk.Values);
		desk.Key("Escape", "F4", CommandKey.Name + "+a");
		Equal("5 1 2 3 4 6", desk.Values);

		// Only the selected ones, and all again.
		desk.Key(CommandKey.Name + "+a");
		Equal("", desk.Values);
		desk.ClickRow("Chloé Martin");
		desk.ClickRow("Joanna Gray");
		desk.Click("Selected: 2");
		Equal("3 6", desk.Rows);
		desk.Key("F6");
		Equal("1 2 3 4 5 6", desk.Rows);
	}

	static void Tokens()
	{
		var desk = new Desk(multiple: true);
		desk.Box.WidthRequest = 440;
		desk.Box.SelectedValues = new object[] { 1, 2, 3 };
		desk.Open();
		desk.Changes = 0;
		Equal("Anna Smith|Ben Jones|Chloé Martin", desk.TokenTexts);
		desk.ClickCross(1);
		Equal("1 3", desk.Values);
		desk.Key("Left", "Left");
		True(desk.Tokens[0].IsFocused);
		desk.Key("Delete");
		Equal("3", desk.Values);
		desk.Key("Right", "Backspace");
		Equal("", desk.Values);
		desk.Key("Backspace", "Left");
		Equal((3, false), (desk.Changes, desk.Box.IsDropDownOpen));
	}

	static void Grows()
	{
		var desk = new Desk(multiple: true).Open();
		var height = desk.Box.Height;
		Equal(desk.Next.Height, height, "the height of an Entry");
		desk.Box.SelectedItems = desk.Items.ToList();
		Pump();
		Equal(height, desk.Box.Height);
		var shown = desk.Tokens.Length;
		True(shown is 1 or 2, "tokens " + shown);
		desk.Box.MaxTokenLines = 2;
		Pump();
		True(desk.Box.Height >= height + 14 && desk.Box.Height <= height + 34, $"{desk.Box.Height} after {height}");
		True(desk.Tokens.Length > shown);
		desk.Box.MaxTokenLines = 9;
		Pump();
		Equal(6, desk.Tokens.Length);
		// What is written gets a line of its own when it has no room.
		desk.Box.SelectedItems = desk.Items.Take(1).ToList();
		Pump();
		var high = desk.Box.Height;
		desk.Type("a text that is longer than all of the field");
		True(desk.Box.Height > high, "no room for the text");
		desk.Key("Escape");
		Equal(high, desk.Box.Height);
		desk.Box.SelectedItems = desk.Items.ToList();
		Pump();
		// An open list goes with the field.
		desk.Key("F4");
		var top = desk.Nodes.First(n => n.Role == MgSemanticRole.Grid).Bounds.Y;
		desk.ClickRow("Eve Brown");
		desk.ClickRow("Joanna Gray");
		desk.ClickRow("Dan Smith");
		True(desk.Nodes.First(n => n.Role == MgSemanticRole.Grid).Bounds.Y < top - 10, "the list stayed behind");
		desk.Key("Escape");
		desk.Box.SelectedItems = Array.Empty<object>();
		Pump();
		Equal(height, desk.Box.Height);

		// The number opens the list with the selected ones.
		desk.Box.MaxTokenLines = 1;
		desk.Box.SelectedItems = desk.Items.Take(5).ToList();
		Pump();
		desk.Click("Selected: 5");
		Equal("1 2 3 4 5", desk.Rows);
		desk.Box.SelectionDisplay = LookupSelectionDisplay.Count;
		Pump();
		Equal(0, desk.Tokens.Length);
		// In the wrapped lines of a narrow column it is as high as it needs.
		desk.Box.SelectionDisplay = LookupSelectionDisplay.Tokens;
		desk.Box.MaxTokenLines = 9;
		desk.Box.WidthRequest = 130;
		Pump();
		Equal(5, desk.Tokens.Length);
		var field = desk.Field.BoundsInRoot();
		True(desk.Tokens.All(t => field.Contains(t.Bounds)), "tokens beside the field");
	}

	static void Pasted()
	{
		var desk = new Desk(multiple: true).Open();
		desk.Root.OnTextInput("anna smith; 5;nobody;CHLOE MARTIN");
		Pump();
		Equal(("1 5 3", "nobody", 1), (desk.Values, desk.Written, desk.Changes));
		desk.Key("Tab");
		Equal(("1 5 3", ""), (desk.Values, desk.Written));
		desk.Box.Focus();
		desk.Box.ClearSelection();
		desk.Root.OnTextInput("Anna Smith\r\nEve Brown\r\nnobody\r\n");
		Pump();
		Equal(("1 5", "nobody"), (desk.Values, desk.Written));
	}

	static void NewItems()
	{
		var desk = new Desk(multiple: true).Open();
		desk.Box.AllowNewItems = true;
		desk.Box.NewItemRequested += (_, e) =>
		{
			if (e.Text == "bad")
				return;
			var made = new Person(100 + desk.Items.Count, e.Text, "");
			desk.Items.Add(made);
			e.Item = made;
		};
		desk.Type("Anna");
		// It isn't one of the two with this name in theirs.
		True(desk.Current is null);
		desk.Click("Add 'Anna'");
		Equal("106", desk.Values);
		desk.Type("Max;");
		Equal("106 107", desk.Values);
		desk.Type("bad");
		desk.Key("Tab");
		Equal(("106 107", "Anna|Max"), (desk.Values, desk.TokenTexts));

		desk.Box.SelectionMode = LookupSelectionMode.Single;
		desk.Box.Focus();
		desk.Rewrite("Kim");
		desk.Key("Enter");
		Equal((108, "Kim", false), ((int)desk.Box.SelectedValue!, desk.Written, desk.Box.IsDropDownOpen));
	}

	static void Most()
	{
		var desk = new Desk(multiple: true).Open();
		desk.Box.MaxSelectionCount = 2;
		desk.Key("F4");
		desk.ClickRow("Anna Smith");
		desk.ClickRow("Ben Jones");
		desk.ClickRow("Chloé Martin");
		Equal("1 2", desk.Values);
		desk.Click("Select all");
		Equal("1 2", desk.Values);
		desk.ClickRow("Anna Smith");
		desk.ClickRow("Chloé Martin");
		Equal("2 3", desk.Values);
	}

	// ── Items from a server ─

	static void Provider()
	{
		var desk = new Desk();
		List<(string Text, TaskCompletionSource<IEnumerable> Answer, CancellationToken Token)> asked = [];
		desk.Box.SearchDelay = 0;
		desk.Box.SearchProvider = (text, token) =>
		{
			asked.Add((text, new TaskCompletionSource<IEnumerable>(), token));
			return asked[^1].Answer.Task;
		};
		desk.Box.SelectedItem = new Person(50, "From before", "");
		desk.Open();
		desk.Rewrite("sm");
		Equal("s|sm", string.Join('|', asked.Select(a => a.Text)));
		True(asked[0].Token.IsCancellationRequested);

		// The first answer comes last and is of no interest. They can come on another thread.
		Task.Run(() => asked[1].Answer.SetResult(new[] { new Person(60, "Smart", ""), new Person(61, "Smith", "") })).Wait();
		Pump();
		asked[0].Answer.SetResult(new[] { new Person(62, "Sam", "") });
		Pump();
		Equal("60 61", desk.Rows);
		desk.Key("Down", "Enter");
		Equal((61, "Smith"), ((int)desk.Box.SelectedValue!, desk.Written));

		// The list goes, the value stays, also after a failure.
		desk.Key("F4");
		asked[^1].Answer.SetException(new InvalidOperationException("no server"));
		Pump();
		Equal("", desk.Rows);
		desk.Key("Escape");
		Equal((61, "Smith"), ((int)desk.Box.SelectedValue!, desk.Written));
		// Asked once, after the user stopped.
		desk.Box.SearchDelay = 60;
		desk.Key("F4");
		var before = asked.Count;
		desk.Type("abc");
		s_app.WaitUntil(() => asked.Count > before);
		Equal((before + 1, "abc"), (asked.Count, asked[^1].Text));
	}

	// ── The rest ─

	static void Elsewhere()
	{
		var desk = new Desk().Open();
		desk.Type("ben");
		desk.Click(new Point(620, 560));
		Equal((false, ""), (desk.Box.IsDropDownOpen, desk.Written));
		desk.Key("F4");
		desk.Root.OnPointerWheel(new Point(620, 560), new(0, -30), MgKeyModifiers.None);
		Pump();
		True(!desk.Box.IsDropDownOpen, "the page scrolled under the list");
		desk.Key("F4");
		desk.Box.IsVisible = false;
		Pump();
		True(!desk.Box.IsDropDownOpen);
		desk.Box.IsVisible = true;
		Pump();
		desk.Box.Focus();
		desk.Key("F4");
		True(desk.Box.IsDropDownOpen);
		var root = desk.Root;
		// Something above it goes away: nobody tells the field.
		desk.Panel.IsVisible = false;
		Pump();
		Pump();
		True(!desk.Box.IsDropDownOpen && !root.Overlays.Any(), "a list without a field");
		desk.Panel.IsVisible = true;
		Pump();
		desk.Box.IsDropDownOpen = true;
		desk.Panel.Remove(desk.Box);
		Pump();
		True(!desk.Box.IsDropDownOpen && !root.Overlays.Any());
		// Asked for before it is in a window.
		desk.Box.IsDropDownOpen = true;
		desk.Panel.Add(desk.Box);
		Pump();
		Pump();
		True(root.Overlays.Any(), "it didn't open with its window");
	}

	static void Room()
	{
		var desk = new Desk().Open();
		var height = desk.Root.Height;
		AbsoluteLayout.SetLayoutBounds(desk.Box, new Rect(20, height - 90, AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize));
		Pump();
		desk.Key("F4");
		var (field, list) = (desk.Field.BoundsInRoot(), desk.Nodes.First(n => n.Role == MgSemanticRole.Grid).Bounds);
		True(list.Bottom <= field.Y && list.Bottom > field.Y - 14, $"{list} above {field}");
		True(desk.Rows == "1 2 3 4 5 6");
		// Its place changes: the list goes with it.
		AbsoluteLayout.SetLayoutBounds(desk.Box, new Rect(60, height - 120, AbsoluteLayout.AutoSize, AbsoluteLayout.AutoSize));
		Pump();
		Pump();
		var moved = desk.Nodes.First(n => n.Role == MgSemanticRole.Grid).Bounds;
		Equal((list.X + 40, list.Y - 30), (moved.X, moved.Y));
	}

	static void Mirrored()
	{
		var desk = new Desk(multiple: true);
		desk.Box.FlowDirection = FlowDirection.RightToLeft;
		desk.Box.SelectedValues = new object[] { 1, 2 };
		desk.Box.WidthRequest = 440;
		desk.Open();
		True(desk.Tokens[0].Bounds.X > desk.Tokens[1].Bounds.X);
		desk.Key("Right", "Right", "Delete");
		Equal("2", desk.Values);
		desk.ClickCross(0);
		Equal("", desk.Values);
		desk.Click("Open");
		True(desk.Part("Close").Bounds.X < 60);
		desk.ClickRow("Dan Smith");
		Equal("4", desk.Values);
	}

	static void Resized()
	{
		var desk = new Desk();
		desk.Box.DropDownResizable = true;
		desk.Open();
		desk.Key("F4");
		var size = Size();
		var grid = desk.Nodes.First(n => n.Role == MgSemanticRole.Grid).Bounds;
		var grip = new Point(grid.Right, grid.Bottom + 12);
		desk.Mouse(grip, true);
		desk.Mouse(grip + new Size(60, 40));
		desk.Mouse(grip + new Size(60, 40), false);
		Equal((size.Width + 60, size.Height + 40), (Size().Width, Size().Height));
		desk.Mouse(grip);
		Equal((size.Width + 60, size.Height + 40), (Size().Width, Size().Height));
		desk.Key("Escape", "F4");
		Equal((size.Width + 60, size.Height + 40), (Size().Width, Size().Height));

		Size Size() => desk.Nodes.First(n => n.Role == MgSemanticRole.Grid).Bounds.Size;
	}

	static void Touch()
	{
		var desk = new Desk();
		desk.Box.ItemsSource = Enumerable.Range(0, 60).Select(i => new Person(i, "N" + i, "")).ToList();
		desk.Open();
		desk.Click(new Point(60, 30), MgPointerDevice.Touch);
		True(desk.Box.IsDropDownOpen, "a tap on the text opens the list");
		var from = desk.RowAt("N6");
		desk.Mouse(from, true, MgPointerDevice.Touch);
		for (var i = 1; i <= 6; i++)
			desk.Mouse(new Point(from.X, from.Y - (i * 20)), device: MgPointerDevice.Touch);
		desk.Mouse(new Point(from.X, from.Y - 120), false, MgPointerDevice.Touch);
		Equal((true, null), (desk.Box.IsDropDownOpen, desk.Box.SelectedItem), "a scroll isn't a tap");
		True(desk.Nodes.All(n => n.Label != "N0"), "it didn't scroll");
		var settled = DateTime.UtcNow.AddMilliseconds(600);
		s_app.WaitUntil(() => DateTime.UtcNow > settled);
		Pump();
		var name = desk.Nodes.Last(n => n.Role == MgSemanticRole.Cell).Label;
		desk.ClickRow(name, MgPointerDevice.Touch);
		Equal((name, false), (desk.Box.Text, desk.Box.IsDropDownOpen));
		desk.Click(new Point(620, 560), MgPointerDevice.Touch);
		desk.Click("Open", MgPointerDevice.Touch);
		True(desk.Box.IsDropDownOpen);
		desk.Click("Close", MgPointerDevice.Touch);
		True(!desk.Box.IsDropDownOpen);
		CloseWindows();

		// A page that begins to scroll on the field doesn't open it.
		desk = new Desk();
		desk.Panel.HeightRequest = 3000;
		var scroll = new ScrollView { Content = desk.Panel };
		Host(scroll);
		foreach (var x in new[] { 60.0, 270 })
		{
			desk.Mouse(new Point(x, 30), true, MgPointerDevice.Touch);
			for (var i = 1; i <= 5; i++)
				desk.Mouse(new Point(x, 30 - (i * 5)), device: MgPointerDevice.Touch);
			desk.Mouse(new Point(x, 5), false, MgPointerDevice.Touch);
			True(scroll.ScrollY > 5 && !desk.Box.IsDropDownOpen, $"at {x}: scrolled by {scroll.ScrollY}, open: {desk.Box.IsDropDownOpen}");
			settled = DateTime.UtcNow.AddMilliseconds(500);
			s_app.WaitUntil(() => DateTime.UtcNow > settled);
			_ = scroll.ScrollToAsync(0, 0, false);
			Pump();
		}
	}

	static void ScreenReaders()
	{
		var desk = new Desk(multiple: true);
		SemanticProperties.SetDescription(desk.Box, "Team");
		desk.Box.WidthRequest = 440;
		desk.Box.SelectedValues = new object[] { 1, 2 };
		desk.Open();
		MgSemanticNode Box() => desk.Nodes.Single(n => n.Role == MgSemanticRole.ComboBox);
		Equal(("Team", "Anna Smith, Ben Jones", false, true), (Box().Label, Box().Value, Box().Expanded, Box().IsFocused));
		Equal("Anna Smith|Ben Jones", desk.TokenTexts);
		Equal(("Remove", 1, 2), (desk.Tokens[1].Hint, desk.Tokens[1].CollectionItem!.Value.Index, desk.Tokens[1].CollectionItem!.Value.SetSize));
		True(Do(desk.Tokens[0], MgSemanticAction.Activate));
		Equal("2", desk.Values);
		True(Do(Box(), MgSemanticAction.Expand));
		Equal((true, true), (Box().Expanded, desk.Box.IsDropDownOpen));
		MgSemanticNode Row(string name) => desk.Nodes.First(n => n.Role == MgSemanticRole.Cell && n.Label == name);
		Equal((true, false), (Row("Ben Jones").Checked, Row("Chloé Martin").Checked));
		True(Do(Row("Chloé Martin"), MgSemanticAction.Activate));
		Equal(("2 3", true), (desk.Values, Row("Chloé Martin").Checked));
		True(Do(desk.Part("Select all"), MgSemanticAction.Activate));
		Equal(6, desk.Box.SelectedValues.Count);
		True(Do(Box(), MgSemanticAction.Collapse));
		True(!desk.Box.IsDropDownOpen);
		desk.Box.ClearSelection();
		True(MgAccessibility.SetText(desk.Root, Box().Id, "eve brown"));
		Equal("5", desk.Values);

		bool Do(MgSemanticNode node, MgSemanticAction action)
		{
			var done = MgAccessibility.Perform(desk.Root, node.Id, action);
			Pump();
			return done;
		}
	}

	static void Agent()
	{
		var desk = new Desk(multiple: true, columns: true).Open();
		IAutomationActions actions = desk.Box;
		object? Do(string name, string? argument = null, string parameter = "item") => actions.Invoke(name, argument is null ? new Dictionary<string, object?>() : new Dictionary<string, object?> { [parameter] = argument });
		Do("select", "Ben Jones");
		Do("select", "5");
		Equal("2 5", desk.Values);
		Do("unselect", "ben jones");
		Equal("5", desk.Values);
		True(Refuses("select", "nobody"));
		Do("search", "smith", "text");
		var page = ((IAutomationData)desk.Box).GetData(1, 5);
		Equal((2, "Dan Smith"), (page.Count, page.Rows.Single()[0]));
		Equal("Text, Value, Selected, Name, City", string.Join(", ", page.Columns));
		Do("collapse");
		Do("clear");
		Equal("", desk.Values);
		desk.Box.IsReadOnly = true;
		True(Refuses("select", "Ben Jones"));

		bool Refuses(string name, string argument)
		{
			try
			{
				Do(name, argument);
				return false;
			}
			catch (AutomationException)
			{
				return true;
			}
		}
	}

	static void OtherThread()
	{
		var desk = new Desk().Open();
		desk.Box.SelectedValue = 9;
		Task.Run(() => desk.Items.Add(new Person(9, "Late", ""))).Wait();
		Pump();
		Equal("Late", desk.Written);
		desk.Key("F4");
		Task.Run(() => desk.Items.RemoveAt(0)).Wait();
		Pump();
		Equal("2 3 4 5 6 9", desk.Rows);
		// Also the list of a view model with what is selected.
		ObservableCollection<object> chosen = [2];
		desk.Box.SelectionMode = LookupSelectionMode.Multiple;
		desk.Box.SelectedValues = chosen;
		Pump();
		Task.Run(() => chosen.Add(5)).Wait();
		Pump();
		Equal(("2 5", "Ben Jones, Eve Brown"), (desk.Values, desk.Box.Text));
	}

	/// <summary>An item that comes while the list is open isn't offered as a new one.</summary>
	static void ComeWhileOpen()
	{
		var desk = new Desk(multiple: true);
		desk.Box.AllowNewItems = true;
		var asked = 0;
		desk.Box.NewItemRequested += (_, _) => asked++;
		desk.Open();
		desk.Type("Zoe");
		True(desk.Has("Add 'Zoe'"));
		desk.Items.Add(new Person(77, "Zoe", "Oslo"));
		Pump();
		True(!desk.Has("Add 'Zoe'"));
		desk.Key(CommandKey.Name + "+Enter");
		Equal((0, "77"), (asked, desk.Values));

		// So is one that has this name now.
		desk.Type("Zo");
		True(desk.Has("Add 'Zo'"));
		desk.Items[^1].Name = "Zo";
		Pump();
		True(!desk.Has("Add 'Zo'"));
	}

	static void ClosedEvent()
	{
		var desk = new Desk().Open();
		List<string> seen = [];
		desk.Box.DropDownOpened += (_, _) => seen.Add("opened");
		desk.Box.SelectionChangeCommitted += (_, _) => seen.Add("committed " + desk.Box.SelectedValue);
		desk.Box.DropDownClosed += (_, _) => seen.Add($"closed {desk.Box.SelectedValue} {desk.Box.IsDropDownOpen} {desk.Written}");
		desk.Key("F4", "Down", "Enter");
		Equal("opened, committed 1, closed 1 False Anna Smith", string.Join(", ", seen));
		// The application can close it at once, or take the field away.
		desk.Box.DropDownOpened += (_, _) => desk.Box.IsDropDownOpen = false;
		desk.Key("F4");
		True(!desk.Box.IsDropDownOpen && desk.List is null);
		desk.Box.DropDownOpened += (_, _) => desk.Panel.Remove(desk.Box);
		desk.Key("F4");
		True(!desk.Box.IsDropDownOpen);
	}

	static void NotHeld()
	{
		var items = People();
		var box = Use();
		// (a timer can still hold it for a moment)
		var until = DateTime.UtcNow.AddSeconds(3);
		while (box.IsAlive && DateTime.UtcNow < until)
		{
			s_app.DoEvents();
			GC.Collect();
			GC.WaitForPendingFinalizers();
			Thread.Sleep(20);
		}
		True(!box.IsAlive, "the field is still there");
		// What listened to the items ends with their next change.
		foreach (var item in items)
			item.Name += "!";
		Equal(0, items.Sum(i => i.Listeners));

		[MethodImpl(MethodImplOptions.NoInlining)]
		WeakReference Use()
		{
			var desk = new Desk(multiple: true);
			desk.Box.ItemsSource = items;
			desk.Open();
			desk.Type("smith");
			desk.Key(CommandKey.Name + "+a", "Enter");
			desk.Panel.Remove(desk.Box);
			Pump();
			return new WeakReference(desk.Box);
		}
	}

	/// <summary>Draws all there is in both themes, from right to left in the dark one. LOOKUPBOX_SHOTS names a folder for the pictures.</summary>
	static void Drawn()
	{
		var theme = Application.Current!.UserAppTheme;
		try
		{
			foreach (var dark in new[] { false, true })
			{
				Application.Current.UserAppTheme = dark ? AppTheme.Dark : AppTheme.Light;
				foreach (var kind in (string[])["single", "multiple", "tree"])
				{
					var desk = new Desk(multiple: kind != "single", columns: kind != "tree");
					desk.Box.WidthRequest = 360;
					desk.Box.FlowDirection = dark ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
					(desk.Box.ShowClearButton, desk.Box.DropDownResizable, desk.Box.AllowNewItems) = (true, true, kind == "multiple");
					desk.Box.IsEnabledSelector = i => ((Person)i).Id != 5;
					if (kind == "tree")
					{
						desk.Box.ItemsSource = new[] { new Person(1, "Sales", "", new Person(2, "Ann", ""), new Person(3, "Bob", "")), new Person(4, "Support", "", new Person(5, "Cid", "", new Person(6, "Bobby", ""))) };
						desk.Box.ChildrenMemberPath = "Team";
					}
					desk.Box.SelectedValues = new object[] { 3, 1, 6, 4, 2 }.Take(kind == "single" ? 1 : 5).ToArray();
					desk.Open();
					if (kind == "multiple")
						desk.Type("s");
					else
						desk.Key("F4");
					if (Environment.GetEnvironmentVariable("LOOKUPBOX_SHOTS") is { Length: > 0 } folder)
						File.WriteAllBytes(Path.Combine(folder, $"{kind}-{(dark ? "dark" : "light")}.png"), s_app.Screenshot(s_windows[^1]));
					CloseWindows();
				}
			}
		}
		finally
		{
			Application.Current.UserAppTheme = theme;
		}
	}

	/// <summary>Random moves of a user, compared after each with what the field must be.</summary>
	static void RandomInput()
	{
		s_quick = true;
		try
		{
			for (var seed = 1; seed <= 6; seed++)
			{
				RandomInput(seed, 300);
				CloseWindows();
			}
		}
		finally
		{
			s_quick = false;
		}
	}

	static void RandomInput(int seed, int steps)
	{
		var random = new Random(seed);
		var multiple = seed % 2 == 0;
		var desk = new Desk(multiple, columns: seed % 3 == 0);
		var box = desk.Box;
		box.FlowDirection = seed % 4 == 0 ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
		box.MaxTokenLines = 1 + (seed % 3);
		box.AllowNewItems = seed % 5 == 0;
		box.DropDownResizable = seed % 3 == 1;
		box.ShowClearButton = seed % 2 == 1;
		box.NewItemRequested += (_, e) =>
		{
			var made = new Person(1000 + desk.Items.Count + random.Next(100000), e.Text, "");
			desk.Items.Add(made);
			e.Item = made;
		};
		desk.Open();
		string[] keys = ["Down", "Up", "Enter", "Escape", "F4", "Backspace", "Delete", "Left", "Right", "Home", "End", "PageDown", "Tab", "F6", CommandKey.Name + "+a", CommandKey.Name + "+Enter", "Shift+Left", CommandKey.Name + "+z"];
		string[] texts = ["a", "s", "smith", "jo", " ", "é", ";", "xx", "1", "Eve Brown"];
		for (var step = 0; step < steps; step++)
		{
			var (before, changes) = (desk.Values, desk.Changes);
			var where = $"seed {seed}, step {step}";
			try
			{
				Step(step);
				Pump();
			}
			catch (Exception e) when (e is not Failed)
			{
				throw new Failed($"{where}: {e}");
			}
			True(multiple || box.SelectedValues.Count <= 1, where);
			True(box.SelectedValues.Cast<object>().Distinct().Count() == box.SelectedValues.Count, where + ": one twice");
			True((before != desk.Values) == (changes != desk.Changes), $"{where}: {before} to {desk.Values}, {desk.Changes - changes} events");
			True(box.IsDropDownOpen == (desk.List is not null), where + ": the list");
			True(!box.IsDropDownOpen || box.IsFocused, where + ": open without the focus");
			True(desk.Items.All(i => box.IsSelected(i) == box.SelectedValues.Contains(i.Id)), where + ": IsSelected");
			if (!box.IsFocused)
				True(desk.Written == (multiple ? "" : box.Text), $"{where}: '{desk.Written}', '{box.Text}'");
			if (step % 20 == 0)
			{
				s_app.Screenshot(s_windows[^1]);
				var field = desk.Field.BoundsInRoot().Inflate(0.5, 0.5);
				True(desk.Tokens.All(t => field.Contains(t.Bounds)), where + ": a token beside the field");
			}
		}

		void Step(int step)
		{
			switch (random.Next(12))
			{
				case < 5:
					desk.Key(keys[random.Next(keys.Length)]);
					break;
				case < 8:
					desk.Type(texts[random.Next(texts.Length)]);
					break;
				case 8:
					desk.Click(new Point(20 + random.Next((int)box.Width), 20 + random.Next((int)box.Height)));
					break;
				case 9 when box.IsDropDownOpen:
					var list = desk.Nodes.First(n => n.Role == MgSemanticRole.Grid).Bounds;
					desk.Click(new Point(list.X + random.Next((int)list.Width), list.Y + random.Next((int)list.Height + 30)));
					break;
				case 10 when random.Next(4) == 0:
					if (desk.Items.Count > 3 && random.Next(2) == 0)
						desk.Items.RemoveAt(random.Next(desk.Items.Count));
					else
						desk.Items.Insert(0, new Person(200 + step, "New " + step, "Paris"));
					break;
				case 11 when random.Next(4) == 0:
					box.SelectedValue = random.Next(8);
					break;
				default:
					box.Focus();
					break;
			}
		}
	}

	static void ManyItems()
	{
		var desk = new Desk(multiple: true, columns: true).Open();
		List<Person> many = [.. Enumerable.Range(0, 100_000).Select(i => new Person(i, $"Person {i % 977} {i}", $"City {i % 313}"))];
		desk.Box.ItemsSource = many;
		long Time(Action action)
		{
			var from = Stopwatch.GetTimestamp();
			action();
			Pump();
			return (long)Stopwatch.GetElapsedTime(from).TotalMilliseconds;
		}
		long[] times =
		[
			Time(() => desk.Key("F4")), Time(() => desk.Type("9")), Time(() => desk.Type("9")), Time(() => desk.Type(" city 12")),
			Time(() => desk.Rewrite("")), Time(() => { desk.Key("Delete"); desk.Key(CommandKey.Name + "+a"); }), Time(() => desk.ClickRow(many[1].Name)), Time(() => desk.Box.SelectedValue = 99_999),
		];
		Equal("99999", desk.Values);
		Console.WriteLine("LookupBox, 100,000 items, ms (open, first letter, second, 8 letters, no search, all, one of them, value): " + string.Join(", ", times));
		True(times.Max() < 4000, "ms: " + string.Join(", ", times));
	}
}
