// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using MauiNt.Automation;
using MauiNt.Suite;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace FluentMarkup;

/// <summary>
/// The TreeDataGrid of IceTeaGroup.MAUI-NT.Suite (docs/SUITE.md): rows, columns, bindings, mouse, touch, keys, editing,
/// dragging, templates, screen readers and agents.
/// </summary>
static class TreeDataGridChecks
{
	public sealed class Node(string name, int size = 0, params Node[] children) : INotifyPropertyChanged
	{
		string _name = name;
		int _size = size;
		bool? _done = false;
		bool _open;
		public string Name { get => _name; set => Set(ref _name, value); }
		public int Size { get => _size; set => Set(ref _size, value); }
		public bool? Done { get => _done; set => Set(ref _done, value); }
		public bool IsOpen { get => _open; set => Set(ref _open, value); }
		public ObservableCollection<Node> Children { get; } = [.. children];
		public event PropertyChangedEventHandler? PropertyChanged;
		internal int Listeners => PropertyChanged?.GetInvocationList().Length ?? 0;
		void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
		{
			field = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
		}
		public override string ToString() => Name;
	}

	public sealed class Model : INotifyPropertyChanged
	{
		Node? _selected;
		ObservableCollection<Node>? _items;
		bool _showsSize = true;
		public ObservableCollection<Node>? Items { get => _items; set => Set(ref _items, value); }
		public Node? Selected { get => _selected; set => Set(ref _selected, value); }
		public ObservableCollection<Node> Chosen { get; } = [];
		public bool ShowsSize { get => _showsSize; set => Set(ref _showsSize, value); }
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
			("rows open with the arrow and the keyboard", RowsOpen),
			("changes of the lists show", ListsChange),
			("expansion is bound to the items and can be cancelled", ExpansionIsBound),
			("a table is shown, sorted and edited", Table),
			("another thread changes the lists", OtherThread),
			("headers order the rows", Headers),
			("the keyboard orders and resizes columns", ColumnKeys),
			("a filter keeps what is above", Filter),
			("rows are selected with mouse and keys", SelectRows),
			("cells are selected and copied", SelectCells),
			("typed letters search", Search),
			("a view model is bound in XAML", Xaml),
			("bindings convert both ways", Converters),
			("a cell is edited", Edit),
			("gestures start the editing", Gestures),
			("check boxes are clicked", CheckBoxes),
			("rows are activated", Activate),
			("a view in a cell can keep a double click", IgnoreActivation),
			("rows are dragged", DragRows),
			("a row opens while one rests on it, and the grid scrolls", DragOpens),
			("Alt and arrows move rows", MoveByKeys),
			("columns share the width", ShareWidth),
			("auto columns grow with their cells", AutoColumns),
			("frozen columns stay", Frozen),
			("wrapped texts give rows their height", Wrapped),
			("views are used again", ViewsUsedAgain),
			("a template edits its cell", TemplateEdits),
			("header templates and row numbers", HeaderTemplates),
			("a source brings its columns and is shared", SharedSource),
			("only items in view are followed", ItemsFollowed),
			("a grid isn't held by its source", NotHeld),
			("the application changes how cells look", Formatting),
			("a finger scrolls, selects and moves rows", Touch),
			("screen readers see a table that opens", ScreenReaders),
			("an agent reads and changes it", Agent),
			("it is drawn", Drawn),
			("random input keeps it whole", RandomInput),
			("100,000 rows stay fast", ManyRows),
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
				Console.WriteLine($"TreeDataGrid: {name}: {(e is Failed ? e.Message + At(e) : e)}");
				ok = false;
			}
			CloseWindows();
			check("TreeDataGrid: " + name, ok);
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

	static void Near(double expected, double actual, double by = 0.6, string what = "") => True(Math.Abs(expected - actual) <= by, $"{what} expected about {expected}, but it is {actual}");

	static void Same(string expected, IEnumerable<object?> actual) => Equal(expected, string.Join(", ", actual));

	static ObservableCollection<Node> Tree() =>
	[
		new("Berries", 30, new Node("Raspberry", 3), new Node("Blueberry", 1, new Node("Wild", 7), new Node("Garden", 5)), new Node("Currant", 2)),
		new("Apples", 10, new Node("Cox", 4), new Node("Gala", 9)),
		new("Citrus", 20),
	];

	static bool s_quick;

	/// <summary>Most checks need the work done, not the frames drawn.</summary>
	static void Pump()
	{
		s_app.DoEvents();
		if (!s_quick)
			s_app.Screenshot(s_windows[^1]);
	}

	static Window Host(View view, double width, double height)
	{
		(view.WidthRequest, view.HeightRequest, view.HorizontalOptions, view.VerticalOptions) = (width, height, LayoutOptions.Start, LayoutOptions.Start);
		var window = s_app.Show(new ContentPage { Content = view });
		s_windows.Add(window);
		Pump();
		Pump();
		return window;
	}

	sealed class Desk
	{
		internal readonly TreeDataGrid Grid = new() { CanUserReorderRows = true, ChildrenMemberPath = "Children" };
		internal readonly ObservableCollection<Node> Items;
		internal Window Window = null!;

		internal Desk(ObservableCollection<Node>? items = null)
		{
			Items = items ?? Tree();
			Grid.Columns.AddText("Name", "Name", 200);
			Grid.Columns.AddText("Size", "Size", 80).TextAlignment = TreeDataGridTextAlignment.End;
			Grid.Columns.AddCheckBox("Done", "Done", 60);
			Grid.ItemsSource = Items;
		}

		internal Desk Open(double width = 500, double height = 300)
		{
			Window = Host(Grid, width, height);
			Grid.Focus();
			Pump();
			return this;
		}

		internal MgScrollView Surface => (MgScrollView)Grid.Handler!.PlatformView!;
		internal string Names => string.Join(' ', Grid.Rows.Select(r => r.Item));
		internal string Selected => string.Join(' ', Grid.SelectedRows.Select(r => r.Item));
		internal TreeDataGridRow Row(string name) => Grid.Rows.Single(r => ((Node)r.Item).Name == name);
		internal Rect Cell(string name, int column = 0) => Grid.GetCellBounds(Row(name), Grid.Columns[column]);

		/// <summary>The text that a cell shows, as an agent reads it.</summary>
		internal string? Text(string name, int column) => ((IAutomationData)Grid).GetData(Row(name).Index, 1).Rows[0][4 + column]?.ToString();

		internal Point At(string name, int column = 0)
		{
			var cell = Cell(name, column);
			return new Point(cell.Right - 12, cell.Y + (cell.Height / 2));
		}

		internal Point Expander(string name)
		{
			var cell = Cell(name);
			var x = (Row(name).Level * Grid.Indent) + 10;
			return new Point(Grid.FlowDirection == FlowDirection.RightToLeft ? cell.Right - x : cell.X + x, cell.Y + (cell.Height / 2));
		}

		internal Point Header(int column) => Grid.GetHeaderBounds(Grid.Columns[column]).Center;

		internal void Mouse(Point p, bool? down = null, MgKeyModifiers keys = MgKeyModifiers.None, MgPointerButtons button = MgPointerButtons.Primary, MgPointerDevice device = MgPointerDevice.Mouse)
		{
			var root = Surface.Root!;
			var id = device == MgPointerDevice.Mouse ? 0 : 7;
			var at = Surface.BoundsInRoot().Location + new Size(p.X, p.Y);
			if (down == true)
				root.OnPointerPressed(id, at, device, button, keys);
			else if (down == false)
				root.OnPointerReleased(id, at, device, button, keys);
			else
				root.OnPointerMoved(id, at, device, button, keys);
			Pump();
		}

		internal void Click(Point p, MgKeyModifiers keys = MgKeyModifiers.None, MgPointerButtons button = MgPointerButtons.Primary, MgPointerDevice device = MgPointerDevice.Mouse)
		{
			Mouse(p, true, keys, button, device);
			Mouse(p, false, keys, button, device);
		}

		/// <summary>A click that isn't the second one of a double click.</summary>
		internal void Tap(Point p, MgKeyModifiers keys = MgKeyModifiers.None, MgPointerButtons button = MgPointerButtons.Primary)
		{
			Click(new Point(Grid.Width - 3, 3), button: MgPointerButtons.Middle);
			Click(p, keys, button);
		}

		internal void DoubleClick(Point p)
		{
			Tap(p);
			Click(p);
		}

		internal void Drag(Point from, params Point[] to)
		{
			Mouse(from, true);
			foreach (var p in to)
				Mouse(p);
			Mouse(to[^1], false);
		}

		internal void Key(params string[] keys)
		{
			foreach (var key in keys)
				s_app.Press(key);
			Pump();
		}

		internal InputView Editor => (InputView?)MauiEditor() ?? throw new Failed("no editor is open");

		object? MauiEditor()
		{
			try { return s_app.Find<InputView>("TreeDataGridEditor"); }
			catch (InvalidOperationException) { return null; }
		}
	}

	// ── Rows ─

	static void RowsOpen()
	{
		var desk = new Desk().Open();
		Equal("Berries Apples Citrus", desk.Names);
		desk.Click(desk.Expander("Berries"));
		Equal("Berries Raspberry Blueberry Currant Apples Citrus", desk.Names);
		desk.Click(desk.At("Blueberry"));
		desk.Key("Right");
		Equal("Berries Raspberry Blueberry Wild Garden Currant Apples Citrus", desk.Names);
		desk.Key("Right");
		Equal("Wild", desk.Selected);
		desk.Key("Left");
		Equal("Blueberry", desk.Selected);
		desk.Key("Left");
		Equal("Berries Raspberry Blueberry Currant Apples Citrus", desk.Names);
		desk.Key("Left", "Left");
		Equal("Berries Apples Citrus", desk.Names);
		// A leaf has no arrow: the click selects it.
		desk.Click(desk.Expander("Citrus"));
		Equal("Citrus", desk.Selected);
	}

	static void ListsChange()
	{
		var desk = new Desk().Open();
		desk.Items[2].Children.Add(new Node("Lemon"));
		Pump();
		desk.Click(desk.Expander("Citrus"));
		Equal("Berries Apples Citrus Lemon", desk.Names);
		desk.Items[2].Children.Clear();
		desk.Items.Insert(0, new Node("Nuts"));
		desk.Items.RemoveAt(1);
		Equal("Nuts Apples Citrus", desk.Names);
		desk.Items.Clear();
		Pump();
		Equal(0, desk.Grid.Rows.Count);
		desk.Key("Down", "Enter", "F2", "Space", "End");
		desk.Click(new Point(50, 60));
		desk.Items.Add(new Node("Again"));
		desk.Key("Down");
		Equal("Again", desk.Selected);
	}

	static void ExpansionIsBound()
	{
		var desk = new Desk();
		desk.Items[1].IsOpen = true;
		desk.Grid.IsExpandedMemberPath = "IsOpen";
		desk.Open();
		Equal("Berries Apples Cox Gala Citrus", desk.Names);
		desk.Click(desk.Expander("Apples"));
		True(!desk.Items[1].IsOpen);
		desk.Grid.RowExpanding += (_, e) => e.Cancel = ((Node)e.Item).Name == "Berries";
		desk.Click(desk.Expander("Berries"));
		Equal("Berries Apples Citrus", desk.Names);
		desk.Items[0].IsOpen = true;
		Equal("Berries Raspberry Blueberry Currant Apples Citrus", desk.Names);
	}

	static void Table()
	{
		using DataTable table = new();
		table.Columns.Add("Id", typeof(int));
		table.Columns.Add("Text");
		table.Rows.Add(2, "b");
		table.Rows.Add(1, "a");
		var grid = new TreeDataGrid { ItemsSource = table };
		grid.Columns.AddText("Id", "Id");
		grid.Columns.AddText("Text", "[Text]");
		Host(grid, 300, 200);
		grid.ActualSource.SortBy(new TreeDataGridSortDescription("Id"));
		Same("a, b", grid.Rows.Select(r => grid.Columns[1].Definition.GetText(r)));
		table.Rows.Add(0, "c");
		True(grid.BeginEdit(grid.Rows[0], grid.Columns[1]));
		Pump();
		s_app.Find<Entry>("TreeDataGridEditor").Text = "z";
		True(grid.CommitEdit());
		Equal("z", table.Rows[2]["Text"]);
	}

	static void OtherThread()
	{
		var desk = new Desk().Open();
		var thread = new Thread(() =>
		{
			for (var i = 0; i < 100; i++)
				desk.Items.Insert(0, new Node("t" + i));
			desk.Items[^1].Name = "Lemons";
		});
		thread.Start();
		thread.Join();
		Pump();
		Equal(103, desk.Grid.Rows.Count);
		Equal("t99", desk.Grid.Rows[0].Item.ToString());
	}

	// ── Order and filter ─

	static void Headers()
	{
		var desk = new Desk().Open();
		List<string> events = [];
		desk.Grid.ColumnSorting += (_, e) => events.Add(e.Column?.Header + " " + e.SortDescriptions.Count);
		desk.Click(desk.Header(1));
		Equal("Apples Citrus Berries", desk.Names);
		desk.Click(desk.Header(1));
		Equal("Berries Citrus Apples", desk.Names);
		desk.Grid.AllowTriStateSorting = true;
		desk.Click(desk.Header(1));
		Equal("Berries Apples Citrus", desk.Names);

		desk.Click(desk.Header(2));
		desk.Click(desk.Header(0), MgKeyModifiers.Shift);
		Equal("Apples Berries Citrus", desk.Names);
		Same("Done, Name", desk.Grid.ActualSource.SortDescriptions.Select(d => d.SortMemberPath));
		desk.Click(desk.Header(0), CommandKey.Modifier);
		True(!desk.Grid.ActualSource.IsSorted);
		Same("Size 1, Size 1, Size 0, Done 1, Name 2,  0", events);

		desk.Grid.ColumnSorting += (_, e) => e.Cancel = true;
		desk.Click(desk.Header(0));
		True(!desk.Grid.ActualSource.IsSorted);
	}

	static void ColumnKeys()
	{
		var desk = new Desk().Open();
		desk.Tap(desk.At("Berries"));
		desk.Key(CommandKey.Name + "+Right", "F3");
		Equal("Apples Citrus Berries", desk.Names);
		var width = desk.Grid.Columns[1].ActualWidth;
		desk.Key(CommandKey.Name + "+=", CommandKey.Name + "+=", CommandKey.Name + "+-");
		Equal(width + 10, desk.Grid.Columns[1].ActualWidth);
	}

	static void Filter()
	{
		var desk = new Desk().Open();
		desk.Grid.Filter = item => ((Node)item).Name.Contains('W');
		Equal("Berries Blueberry Wild", desk.Names);
		Pump();
		desk.Click(desk.Expander("Blueberry"));
		Equal("Berries Blueberry", desk.Names);
		desk.Grid.Filter = null;
		Equal("Berries Apples Citrus", desk.Names);
	}

	// ── Selection ─

	static void SelectRows()
	{
		var desk = new Desk();
		desk.Grid.SelectionMode = TreeDataGridSelectionMode.Multiple;
		desk.Open(height: 400);
		desk.Grid.ActualSource.ExpandAll();
		Pump();
		desk.Tap(desk.At("Raspberry"));
		desk.Tap(desk.At("Garden"), MgKeyModifiers.Shift);
		Equal("Raspberry Blueberry Wild Garden", desk.Selected);
		desk.Tap(desk.At("Wild"), CommandKey.Modifier);
		desk.Tap(desk.At("Citrus"), CommandKey.Modifier);
		Equal("Raspberry Blueberry Garden Citrus", desk.Selected);
		desk.Tap(desk.At("Garden"));
		Equal("Garden", desk.Selected);
		desk.Key("Shift+Down", "Shift+Down");
		Equal("Garden Currant Apples", desk.Selected);
		desk.Key(CommandKey.Name + "+A");
		Equal(desk.Grid.Rows.Count, desk.Grid.SelectedRows.Count);
		desk.Tap(desk.At("Cox"), button: MgPointerButtons.Secondary);
		Equal(desk.Grid.Rows.Count, desk.Grid.SelectedRows.Count);
		desk.Key("Home");
		Equal("Berries", desk.Selected);
		desk.Tap(desk.At("Cox"), button: MgPointerButtons.Secondary);
		Equal("Cox", desk.Selected);
	}

	static void SelectCells()
	{
		var desk = new Desk();
		desk.Grid.SelectionMode = TreeDataGridSelectionMode.Multiple;
		desk.Grid.SelectionUnit = TreeDataGridSelectionUnit.Cell;
		desk.Grid.CanUserReorderRows = false;
		desk.Open();
		desk.Drag(desk.At("Berries"), desk.At("Apples", 1));
		Equal(4, desk.Grid.SelectedCells.Count);
		desk.Key(CommandKey.Name + "+C");
		var copied = Clipboard.Default.GetTextAsync();
		s_app.WaitUntil(() => copied.IsCompleted);
		Equal("Berries\t30|Apples\t10", copied.Result?.TrimEnd().ReplaceLineEndings("|"));
		desk.Key("Right");
		Equal("Done", desk.Grid.SelectedCells.Single().Column.Header);
		desk.Key("Home");
		desk.Key("Shift+End");
		Equal(3, desk.Grid.SelectedCells.Count);
	}

	static void Search()
	{
		var desk = new Desk().Open();
		desk.Grid.ActualSource.ExpandAll();
		Pump();
		desk.Key("c", "u");
		Equal("Currant", desk.Selected);
		desk.Grid.IsTextSearchEnabled = false;
		desk.Key("g");
		Equal("Currant", desk.Selected);
	}

	static void Xaml()
	{
		var grid = new TreeDataGrid().LoadFromXaml("""
			<suite:TreeDataGrid xmlns="http://schemas.microsoft.com/dotnet/2021/maui" xmlns:x="http://schemas.microsoft.com/winfx/2009/xaml" xmlns:suite="http://schemas.iceteagroup.com/maui-nt/suite"
			    ItemsSource="{Binding Items}" ChildrenMemberPath="Children" SelectionMode="Multiple" SelectedItem="{Binding Selected}" SelectedItems="{Binding Chosen}">
			  <suite:TreeDataGridTextColumn Header="Name" Binding="{Binding Name}" Width="*"/>
			  <suite:TreeDataGridTextColumn Header="Size" Binding="{Binding Size, StringFormat='{0:N1}'}" Width="80" IsVisible="{Binding ShowsSize}"/>
			  <suite:TreeDataGridTemplateColumn Header="Bar" Width="90" SortMemberPath="Size">
			    <DataTemplate><Button Text="{Binding Size}" Padding="2,0"/></DataTemplate>
			  </suite:TreeDataGridTemplateColumn>
			</suite:TreeDataGrid>
			""");
		var items = Tree();
		Dictionary<TreeDataGridRow, View> views = [];
		grid.CellPrepared += (_, e) => views[e.Row] = e.View;

		// The selection is there before the items.
		var model = new Model { Selected = items[1] };
		grid.BindingContext = model;
		Host(grid, 500, 300);
		Same("", grid.SelectedRows);
		Equal("Apples", model.Selected?.Name);
		model.Items = items;
		Pump();
		Same("Apples", grid.SelectedRows.Select(r => r.Item));
		Same("Apples", model.Chosen);
		model.Chosen.Add(items[2]);
		Same("Apples, Citrus", grid.SelectedRows.Select(r => r.Item));
		grid.ActualSource.SelectRows([grid.Rows[0]]);
		Same("Berries", model.Chosen);
		Equal("Berries", model.Selected?.Name);
		Equal("30.0", grid.Columns[1].Definition.GetText(grid.Rows[0]).Replace(',', '.'));
		Equal(80, grid.GetCellBounds(grid.Rows[0], grid.Columns[1]).Width);
		model.ShowsSize = false;
		Pump();
		True(grid.GetCellBounds(grid.Rows[0], grid.Columns[1]).IsEmpty);
		var button = (Button)views[grid.Rows[1]];
		Equal("10", button.Text);
		// A click into a view of a cell selects its row.
		s_app.Click(button);
		Same("Apples", model.Chosen);
	}

	static void Converters()
	{
		var desk = new Desk();
		desk.Grid.Columns[1] = new TreeDataGridTextColumn { Header = "Twice", Width = 80, Binding = new Binding("Size", converter: new Twice()) };
		desk.Grid.Columns[0].IsEnabledBinding = new Binding("Done", converter: new Not());
		desk.Grid.Columns.Add(new TreeDataGridTextColumn { Header = "Both", Binding = new MultiBinding { StringFormat = "{0}/{1}", Bindings = { new Binding("Name"), new Binding("Size") } } });
		desk.Grid.Columns.Add(new TreeDataGridTextColumn { Header = "Typed", Binding = Microsoft.Maui.Controls.Binding.Create(static (Node n) => n.Name, BindingMode.TwoWay) });
		desk.Open(800);
		Equal("20", desk.Text("Apples", 1));
		True(desk.Grid.BeginEdit(desk.Row("Apples"), desk.Grid.Columns[1]));
		desk.Editor.Text = "50";
		True(desk.Grid.CommitEdit());
		Equal(25, desk.Items[1].Size);
		True(desk.Grid.BeginEdit(desk.Row("Apples"), desk.Grid.Columns[0]));
		desk.Items[1].Done = true;
		True(!desk.Grid.IsEditing, "a cell that is disabled is edited");
		True(!desk.Grid.BeginEdit(desk.Row("Apples"), desk.Grid.Columns[0]));
		Equal("Apples/25", desk.Text("Apples", 3));
		True(desk.Grid.BeginEdit(desk.Row("Apples"), desk.Grid.Columns[4]));
		desk.Editor.Text = "Pears";
		True(desk.Grid.CommitEdit());
		Equal("Pears", desk.Items[1].Name);
	}

	sealed class Twice : IValueConverter
	{
		public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => (int)value! * 2;
		public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => int.Parse((string)value!, culture) / 2;
	}

	sealed class Not : IValueConverter
	{
		public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
		public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
	}

	// ── Editing ─

	static void Edit()
	{
		var desk = new Desk().Open();
		desk.Click(desk.At("Apples", 1));
		desk.Key("F2");
		var box = desk.Editor;
		Equal("10", box.Text);
		True(box.IsFocused, "the editor has no focus");
		box.Text = "ten";
		desk.Key("Enter");
		True(desk.Grid.IsEditing);
		True((MgSemanticProperties.GetErrorText(box) ?? "").Contains("ten", StringComparison.Ordinal), "no error text");
		box.Text = "11";
		desk.Key("Tab");
		Equal(11, desk.Items[1].Size);

		// Tab goes on in the next cell that can be edited: not the check box.
		Equal("Citrus", desk.Editor.Text);
		desk.Editor.Text = "x";
		desk.Key("Escape");
		True(!desk.Grid.IsEditing);
		Equal("Citrus", desk.Items[2].Name);
		True(desk.Grid.IsFocused, "the grid has no focus after an edit");

		desk.DoubleClick(desk.At("Apples"));
		desk.Editor.Text = "Pears";
		desk.Tap(desk.At("Berries"));
		Equal("Pears", desk.Items[1].Name);
		desk.Grid.IsReadOnly = true;
		desk.Key("F2");
		True(!desk.Grid.IsEditing);
	}

	static void Gestures()
	{
		var desk = new Desk().Open();
		((TreeDataGridTextColumn)desk.Grid.Columns[0]).BeginEditGestures = TreeDataGridEditGestures.Tap | TreeDataGridEditGestures.WhenSelected | TreeDataGridEditGestures.Typing;
		desk.Tap(desk.At("Apples"));
		True(!desk.Grid.IsEditing);
		desk.Tap(desk.At("Apples"));
		True(desk.Grid.IsEditing);
		desk.Key("Escape", "q");
		Equal("q", desk.Editor.Text);
		desk.Key("w");
		Equal("qw", desk.Editor.Text);
		desk.Key("Enter");
		Equal("qw", desk.Items[1].Name);
	}

	static void CheckBoxes()
	{
		var desk = new Desk().Open();
		var box = desk.Cell("Apples", 2).Center;
		desk.Tap(box);
		Equal(true, desk.Items[1].Done);
		desk.Key("Space");
		Equal(false, desk.Items[1].Done);
		((TreeDataGridCheckBoxColumn)desk.Grid.Columns[2]).IsThreeState = true;
		desk.Tap(box);
		desk.Tap(box);
		Equal(null, desk.Items[1].Done);
	}

	static void Activate()
	{
		var desk = new Desk().Open();
		List<string?> activated = [];
		desk.Grid.RowActivated += (_, e) => activated.Add(e.Item.ToString());
		desk.Grid.RowActivationCommandParameter = "p";
		desk.Grid.RowActivationCommand = new Command<object>(p => activated.Add(p.ToString()));
		((TreeDataGridTextColumn)desk.Grid.Columns[0]).BeginEditGestures = TreeDataGridEditGestures.F2;
		desk.DoubleClick(desk.At("Apples"));
		desk.Key("Down", "Enter");
		desk.Grid.RowActivationGestures = TreeDataGridActivationGestures.Tap;
		desk.Tap(desk.At("Berries"));
		desk.Key("Enter");
		Same("Apples, p, Citrus, p, Berries, p", activated);
	}

	static void IgnoreActivation()
	{
		var desk = new Desk();
		desk.Grid.Columns.AddTemplate("Quiet", new DataTemplate(() =>
		{
			var label = new Label();
			label.SetBinding(Label.TextProperty, "Name");
			TreeDataGrid.SetIgnoreRowActivation(label, true);
			return label;
		}), 100);
		desk.Open();
		var activated = 0;
		desk.Grid.RowActivated += (_, _) => activated++;
		desk.DoubleClick(desk.Cell("Apples", 3).Location + new Size(12, 14));
		Equal((0, "Apples"), (activated, desk.Selected));
		desk.DoubleClick(desk.Cell("Apples", 2).Location + new Size(4, 14));
		Equal(1, activated);
	}

	// ── Dragging ─

	static void DragRows()
	{
		var desk = new Desk().Open(height: 400);
		desk.Grid.ActualSource.ExpandAll();
		Pump();
		desk.Mouse(desk.At("Cox"), true);
		var above = new Point(60, desk.Cell("Blueberry").Y + 2);
		desk.Mouse(above);
		Equal("Berries Raspberry Blueberry Wild Garden Currant Apples Cox Gala Citrus", desk.Names);
		desk.Mouse(above, false);
		Equal("Berries Raspberry Cox Blueberry Wild Garden Currant Apples Gala Citrus", desk.Names);
		Equal("Cox", desk.Selected);
		// Into a row, with everything below it.
		desk.Drag(desk.At("Blueberry"), new Point(60, desk.Cell("Citrus").Center.Y));
		Equal("Berries Raspberry Cox Currant Apples Gala Citrus Blueberry Wild Garden", desk.Names);
		// Not into itself, and Escape leaves everything.
		desk.Drag(desk.At("Citrus"), new Point(60, desk.Cell("Wild").Center.Y));
		desk.Mouse(desk.At("Gala"), true);
		desk.Mouse(new Point(60, desk.Cell("Citrus").Center.Y));
		desk.Key("Escape");
		desk.Mouse(new Point(60, desk.Cell("Citrus").Center.Y), false);
		Equal("Berries Raspberry Cox Currant Apples Gala Citrus Blueberry Wild Garden", desk.Names);
	}

	static void DragOpens()
	{
		var desk = new Desk().Open(height: 170);
		desk.Mouse(desk.At("Citrus"), true);
		var middle = new Point(60, desk.Cell("Berries").Center.Y);
		desk.Mouse(middle);
		s_app.WaitUntil(() => desk.Grid.Rows.Count == 6);
		desk.Mouse(new Point(60, desk.Grid.Height - 4));
		s_app.WaitUntil(() =>
		{
			s_app.Screenshot(desk.Window);
			return !desk.Cell("Citrus").IsEmpty;
		});
		desk.Mouse(middle, false);
	}

	static void MoveByKeys()
	{
		var desk = new Desk().Open();
		desk.Click(desk.At("Citrus"));
		desk.Key("Alt+Up", "Alt+Right");
		Equal("Berries Raspberry Blueberry Currant Citrus Apples", desk.Names);
		desk.Key("Alt+Left");
		Same("Berries, Citrus, Apples", desk.Items);
		Equal("Citrus", desk.Selected);
	}

	// ── Columns ─

	static void ShareWidth()
	{
		var desk = new Desk();
		desk.Grid.Columns[0].Width = TreeDataGridLength.Star(2);
		desk.Grid.Columns[1].Width = TreeDataGridLength.Parse("*");
		desk.Open();
		var (a, b, c) = (desk.Grid.Columns[0], desk.Grid.Columns[1], desk.Grid.Columns[2]);
		Near(500, a.ActualWidth + b.ActualWidth + c.ActualWidth, 2);
		Near(a.ActualWidth, 2 * b.ActualWidth, 2);
		Equal(60, c.ActualWidth);
		b.IsVisible = false;
		Near(440, a.ActualWidth, 2);
		// Dragging the edge gives it a width of its own.
		var before = a.ActualWidth;
		var header = desk.Grid.GetHeaderBounds(a);
		desk.Drag(new Point(header.Right - 1, 10), new Point(header.Right - 101, 10));
		Equal(before - 100, a.ActualWidth);
		True(!desk.Grid.ActualSource.IsSorted);
		Equal(before - 100, a.Width.Value);
		desk.Grid.ColumnFitting = TreeDataGridColumnFitting.FitToViewport;
		Near(500, a.ActualWidth + c.ActualWidth, 2);
	}

	static void AutoColumns()
	{
		var desk = new Desk();
		desk.Grid.Columns[0].Width = TreeDataGridLength.Auto;
		desk.Open();
		var width = desk.Grid.Columns[0].ActualWidth;
		desk.Items[0].Name = new string('m', 40);
		True(desk.Grid.Columns[0].ActualWidth > width + 100);
		desk.Items[0].Name = "b";
		desk.Grid.Columns[0].Width = 150;
		var header = desk.Grid.GetHeaderBounds(desk.Grid.Columns[0]);
		desk.DoubleClick(new Point(header.Right - 1, 10));
		True(desk.Grid.Columns[0].ActualWidth < width + 10, $"{desk.Grid.Columns[0].ActualWidth} after {width}");
	}

	static void Frozen()
	{
		foreach (var rtl in new[] { false, true })
		{
			var desk = new Desk();
			desk.Grid.FrozenColumnCount = 1;
			desk.Grid.Columns[0].Width = 100;
			desk.Grid.Columns[1].Width = 200;
			desk.Grid.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
			desk.Open(260);
			var frozen = desk.Cell("Apples");
			Equal(rtl ? 160 : 0, frozen.X);
			desk.Click(frozen.Center);
			Equal("Apples", desk.Selected);
			True(desk.Cell("Apples", 2).IsEmpty);
			var next = rtl ? CommandKey.Name + "+Left" : CommandKey.Name + "+Right";
			desk.Key(next, next);
			Equal(60.0, desk.Cell("Apples", 2).Width);
			Equal(frozen, desk.Cell("Apples"));
			desk.Click(desk.Expander("Berries"));
			Equal(6, desk.Grid.Rows.Count);
			CloseWindows();
		}
	}

	static void Wrapped()
	{
		var desk = new Desk(new(Enumerable.Range(0, 200).Select(i => new Node(string.Join(' ', Enumerable.Repeat("word", i % 7 == 0 ? 40 : 1)) + i))));
		((TreeDataGridTextColumn)desk.Grid.Columns[0]).WrapsText = true;
		desk.Open();
		True(desk.Grid.GetRowBounds(desk.Grid.Rows[0]).Height > 60);
		True(desk.Grid.GetRowBounds(desk.Grid.Rows[1]).Height is > 20 and < 48);
		foreach (var index in (int[])[150, 199, 100, 0, 77])
		{
			desk.Grid.ScrollIntoView(desk.Items[index]);
			True(desk.Grid.GetRowBounds(desk.Grid.Rows[index]).Height > (index % 7 == 0 ? 60 : 19), "row " + index);
		}
		// Going up moves what is in view by as much, also when rows above turn out to be higher.
		desk.Grid.ScrollIntoView(desk.Items[199]);
		desk.Grid.ScrollIntoView(desk.Items[120]);
		Pump();
		var seen = desk.Grid.HitTest(new Point(50, 60)).Row!;
		var y = desk.Grid.GetRowBounds(seen).Bottom;
		desk.Surface.ScrollTo(0, desk.Surface.ScrollOffset.Y - 80, false);
		Pump();
		var moved = desk.Grid.GetRowBounds(seen).Bottom - y;
		Near(80, moved, 1, "moved");
	}

	static void ViewsUsedAgain()
	{
		var desk = new Desk(new(Enumerable.Range(0, 1000).Select(i => new Node("n" + i, i % 100))));
		int made = 0, prepared = 0, cleared = 0;
		Dictionary<TreeDataGridRow, Label> shown = [];
		desk.Grid.Columns.AddTemplate("Bar", new DataTemplate(() =>
		{
			made++;
			var label = new Label();
			label.SetBinding(Label.TextProperty, "Size");
			return label;
		}), 90);
		desk.Grid.CellPrepared += (_, e) =>
		{
			prepared++;
			shown[e.Row] = (Label)e.View;
		};
		desk.Grid.CellClearing += (_, e) =>
		{
			cleared++;
			shown.Remove(e.Row);
		};
		desk.Open();
		for (var i = 0; i < 1000; i += 50)
		{
			desk.Grid.ScrollIntoView(desk.Items[i]);
			Pump();
		}
		True(made is > 5 and < 30, "made " + made);
		True(prepared > 100, "prepared " + prepared);
		Equal(prepared - cleared, desk.Grid.Rows.Count(r => !desk.Grid.GetRowBounds(r).IsEmpty));
		desk.Items[950].Size = 77;
		Equal(("77", "77"), (desk.Text("n950", 1)!, shown[desk.Grid.Rows[950]].Text));
		desk.Grid.ItemsSource = null;
		Pump();
		Equal(prepared, cleared);
	}

	static void TemplateEdits()
	{
		var desk = new Desk();
		var column = desk.Grid.Columns.AddTemplate("Level", new DataTemplate(() => Bound(new Label(), Label.TextProperty)), 80);
		column.CellEditingTemplate = new DataTemplate(() => Bound(new Entry { AutomationId = "Mine" }, Entry.TextProperty));
		desk.Open();
		desk.DoubleClick(desk.At("Apples", 3));
		True(desk.Grid.IsEditing);
		var mine = s_app.Find<Entry>("Mine");
		True(mine.IsFocused, "the field of the template has no focus");
		mine.Text = "12";
		desk.Key("Enter");
		True(!desk.Grid.IsEditing);
		Equal(12, desk.Items[1].Size);

		static T Bound<T>(T view, BindableProperty property) where T : View
		{
			view.SetBinding(property, "Size");
			return view;
		}
	}

	static void HeaderTemplates()
	{
		var desk = new Desk();
		desk.Grid.Columns[1].HeaderTemplate = new DataTemplate(() =>
		{
			var label = new Label { AutomationId = "Head" };
			label.SetBinding(Label.TextProperty, ".");
			return label;
		});
		desk.Grid.Columns.Insert(0, new TreeDataGridRowNumberColumn { Width = 40 });
		desk.Open();
		Equal("Size", s_app.Find<Label>("Head").Text);
		desk.Click(desk.Header(2));
		Equal("Apples Citrus Berries", desk.Names);
		Equal("2", desk.Grid.Columns[0].Definition.GetText(desk.Row("Citrus")));
		desk.Grid.Columns[2].Header = "Weight";
		Pump();
		Equal("Weight", s_app.Find<Label>("Head").Text);
	}

	static void SharedSource()
	{
		var source = new TreeDataGridSource<Node>(Tree(), n => n.Children)
			.WithRowNumberColumn()
			.WithTextColumn("Name", n => n.Name, (n, v) => n.Name = v, c => c.Width = TreeDataGridLength.Star())
			.WithCheckBoxColumn("Done", n => n.Done, (n, v) => n.Done = v)
			.WithTemplateColumn("Size", "size");
		TreeDataGrid a = new() { Source = source, HeightRequest = 200 }, b = new() { Source = source, HeightRequest = 200 };
		List<View> views = [];
		a.CellPrepared += (_, e) => views.Add(e.View);
		var both = new VerticalStackLayout { Children = { a, b } };
		both.Resources["size"] = new DataTemplate(() =>
		{
			var label = new Label();
			label.SetBinding(Label.TextProperty, "Size");
			return label;
		});
		Host(both, 600, 400);
		source.Expand(source.Rows[1]);
		source.SelectedItem = source.Items!.Cast<Node>().First();
		source.SortCommand.Execute("Name");
		Pump();
		Same("Apples, Cox, Gala, Berries, Citrus", b.Rows.Select(r => r.Item));
		Equal("Berries", a.SelectedItem!.ToString());
		Equal(3, Columns(a));
		Equal("10", views.OfType<Label>().Single(l => l.BindingContext == a.Rows[0].Item).Text);
		source.Columns.RemoveAt(3);
		Pump();
		Equal(2, Columns(a));
		source.ResetSortCommand.Execute(null);
		Equal("Berries", b.Rows[0].Item.ToString());

		// The view model can hide a column.
		source.Columns[2].IsVisible = false;
		Equal(1, Columns(b));
		b.Source = null;
		Equal(0, b.Rows.Count);

		// (without the row numbers)
		static int Columns(TreeDataGrid grid) => ((IAutomationData)grid).GetData(0, 1).Columns.Count - 4;
	}

	// ── Around it ─

	static void ItemsFollowed()
	{
		var items = new ObservableCollection<Node>(Enumerable.Range(0, 5000).Select(i => new Node("n" + i)));
		var desk = new Desk(items).Open();
		True(items.Sum(i => i.Listeners) is > 5 and < 40, "listeners " + items.Sum(i => i.Listeners));
		desk.Grid.ScrollIntoView(items[4000]);
		Pump();
		Equal(0, items[0].Listeners);
		desk.Grid.ItemsSource = null;
		Pump();
		Equal(0, items.Sum(i => i.Listeners));
	}

	static void NotHeld()
	{
		var source = new TreeDataGridSource<Node>(Tree(), n => n.Children);
		source.WithTextColumn("Size", n => n.Size);
		var panel = new VerticalStackLayout();
		Host(panel, 300, 200);
		var grid = Shown();
		Pump();
		panel.Children.Clear();
		for (var i = 0; i < 10 && grid.IsAlive; i++)
		{
			Pump();
			GC.Collect();
			GC.WaitForPendingFinalizers();
		}
		True(!grid.IsAlive, "the grid is still there");
		source.Expand(source.Rows[0]);

		[MethodImpl(MethodImplOptions.NoInlining)]
		WeakReference Shown()
		{
			var made = new TreeDataGrid { Source = source, HeightRequest = 150 };
			made.Columns.AddText("Name", "Name");
			made.Columns.AddTemplate("Bar", new DataTemplate(() => new Label()), 50);
			panel.Children.Add(made);
			return new WeakReference(made);
		}
	}

	static void Formatting()
	{
		var desk = new Desk();
		int painted = 0, headers = 0;
		desk.Grid.CellFormatting += (_, e) =>
		{
			if (((Node)e.Item).Size > 15 && e.Column.Header as string == "Size")
				(e.Text, e.BackgroundColor) = (e.Text + "!", Colors.Lime);
		};
		desk.Grid.CellPainting += (_, e) =>
		{
			painted++;
			if (e.Column.Header as string != "Done")
				return;
			e.Canvas.FillColor = Colors.Red;
			e.Canvas.FillRectangle(e.Bounds);
			e.Handled = true;
		};
		desk.Grid.HeaderPainting += (_, _) => headers++;
		desk.Open();
		True(MgAccessibility.Collect(desk.Surface.Root!).Any(n => n.Role == MgSemanticRole.Cell && n.Label == "30!"), "a screen reader doesn't get the text");
		True(painted > 0 && headers > 0);
		Equal((0, 255, 0), Pixel(desk, desk.Cell("Citrus", 1).Location + new Size(6, 10)));
		Equal((255, 0, 0), Pixel(desk, desk.Cell("Apples", 2).Center));
	}

	static (int R, int G, int B) Pixel(Desk desk, Point p)
	{
		using var stream = new MemoryStream(s_app.Screenshot(desk.Window));
		using var picture = new System.Drawing.Bitmap(stream);
		var scale = picture.Width / desk.Surface.Root!.Width;
		var at = desk.Surface.BoundsInRoot().Location + new Size(p.X, p.Y);
		var color = picture.GetPixel((int)(at.X * scale), (int)(at.Y * scale));
		return (color.R, color.G, color.B);
	}

	static void Touch()
	{
		var desk = new Desk(new(Enumerable.Range(0, 60).Select(i => new Node("N" + i)))).Open();
		void Finger(Point p, bool? down = null) => desk.Mouse(p, down, device: MgPointerDevice.Touch);
		desk.Click(desk.At("N2"), device: MgPointerDevice.Touch);
		Equal("N2", desk.Selected);
		Move(desk.At("N6"), desk.At("N1"));
		True(desk.Surface.ScrollOffset.Y > 50, "a drag of a finger doesn't scroll");
		Equal(("N2", "N6"), (desk.Selected, desk.Items[6].Name));
		desk.Surface.ScrollTo(0, 0, false);
		var settled = DateTime.UtcNow.AddMilliseconds(400);
		s_app.WaitUntil(() => DateTime.UtcNow > settled);
		desk.Surface.ScrollTo(0, 0, false);
		Pump();
		Finger(desk.At("N5"), true);
		var held = DateTime.UtcNow.AddMilliseconds(700);
		s_app.WaitUntil(() => DateTime.UtcNow > held);
		var above = new Point(desk.At("N2").X, desk.Cell("N2").Y + 2);
		Finger(above);
		Finger(above, false);
		Equal(("N5", "N4"), (desk.Items[2].Name, desk.Items[5].Name));

		void Move(Point from, Point to)
		{
			Finger(from, true);
			for (var i = 1; i <= 6; i++)
				Finger(new Point(from.X, from.Y + ((to.Y - from.Y) * i / 6)));
			Finger(to, false);
		}
	}

	static void ScreenReaders()
	{
		var desk = new Desk().Open();
		var root = desk.Surface.Root!;
		MgSemanticNode Find(MgSemanticRole role, string name, string? hint = null) => MgAccessibility.Collect(root).First(n => n.Role == role && n.Label == name && (hint is null || n.Hint == hint));
		var berries = Find(MgSemanticRole.Cell, "Berries");
		Equal((false, "Level 1", "Name"), (berries.Expanded, berries.Value, berries.Hint));
		True(MgAccessibility.Perform(root, berries.Id, MgSemanticAction.Expand) && desk.Grid.Rows.Count == 6);
		Pump();
		Equal(true, Find(MgSemanticRole.Cell, "Berries").Expanded);
		Equal("Level 2", Find(MgSemanticRole.Cell, "Raspberry").Value);
		Equal("Size", Find(MgSemanticRole.Cell, "30").Hint);
		MgAccessibility.Perform(root, Find(MgSemanticRole.CheckBox, "Done", "Berries").Id, MgSemanticAction.Activate);
		Pump();
		Equal((true, true), (desk.Items[0].Done, Find(MgSemanticRole.CheckBox, "Done", "Berries").Checked));
		MgAccessibility.Perform(root, Find(MgSemanticRole.Header, "Size").Id, MgSemanticAction.Activate);
		Pump();
		Equal(("Sorted ascending", "Apples"), (Find(MgSemanticRole.Header, "Size").Value, desk.Grid.Rows[0].Item.ToString()));
		MgAccessibility.Perform(root, Find(MgSemanticRole.Cell, "Apples").Id, MgSemanticAction.Activate);
		Pump();
		Equal(("Apples", true), (desk.Selected, Find(MgSemanticRole.Cell, "Apples").Selected));
	}

	static void Agent()
	{
		var desk = new Desk().Open();
		IAutomationActions grid = desk.Grid;
		object? Do(string action, params (string, object?)[] arguments) => grid.Invoke(action, arguments.ToDictionary(a => a.Item1, a => a.Item2));
		Do("expand", ("row", "Berries"));
		var page = ((IAutomationData)desk.Grid).GetData(0, 3);
		Same("Path, Level, Expanded, Selected, Name, Size, Done", page.Columns);
		Equal((6, "0.0"), (page.Count, page.Rows[1][0]));
		Do("set_value", ("row", "0.1"), ("column", "Size"), ("value", "42"));
		Equal(42, desk.Items[0].Children[1].Size);
		Do("move", ("row", "Citrus"), ("target", "0"), ("position", "before"));
		Equal("Citrus", desk.Items[0].Name);
		Do("sort", ("column", "Size"), ("descending", true));
		Equal("Berries", desk.Grid.Rows[0].Item.ToString());
		var refused = false;
		try { Do("expand", ("row", "Citrus")); } catch (AutomationException) { refused = true; }
		True(refused, "a leaf opened");
	}

	/// <summary>Draws all there is in both themes, from right to left in the dark one. TREEDATAGRID_SHOTS names a folder for the pictures.</summary>
	static void Drawn()
	{
		var theme = Application.Current!.UserAppTheme;
		try
		{
			foreach (var dark in new[] { false, true })
			{
				Application.Current.UserAppTheme = dark ? AppTheme.Dark : AppTheme.Light;
				var desk = new Desk();
				desk.Grid.FlowDirection = dark ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
				desk.Grid.AlternatingRows = true;
				desk.Grid.GridLines = TreeDataGridLines.All;
				desk.Grid.SelectionMode = TreeDataGridSelectionMode.Multiple;
				desk.Open(height: 380);
				desk.Grid.ActualSource.ExpandAll();
				desk.Grid.ActualSource.SortBy(new("Size"), new("Name", ListSortDirection.Descending));
				desk.Items[0].Done = null;
				desk.Items[1].Done = true;
				Pump();
				desk.Click(desk.At("Apples"));
				desk.Click(desk.At("Wild"), CommandKey.Modifier);
				desk.Grid.BeginEdit(desk.Row("Citrus"), desk.Grid.Columns[1]);
				desk.Editor.Text = "ten";
				True(!desk.Grid.CommitEdit());
				Pump();
				if (Environment.GetEnvironmentVariable("TREEDATAGRID_SHOTS") is { Length: > 0 } folder)
					File.WriteAllBytes(Path.Combine(folder, dark ? "dark.png" : "light.png"), s_app.Screenshot(desk.Window));
				CloseWindows();
			}
		}
		finally
		{
			Application.Current.UserAppTheme = theme;
		}
	}

	static void RandomInput()
	{
		s_quick = true;
		try
		{
			for (var seed = 1; seed <= 4; seed++)
			{
				RandomInput(seed, 400);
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
		var desk = new Desk();
		var grid = desk.Grid;
		Dictionary<TreeDataGridRow, View> views = [];
		grid.SelectionMode = TreeDataGridSelectionMode.Multiple;
		var bar = grid.Columns.AddTemplate("Bar", new DataTemplate(() =>
		{
			var button = new Button { Padding = 0 };
			button.SetBinding(Button.TextProperty, "Size");
			return button;
		}), 90);
		grid.CellPrepared += (_, e) => views.Add(e.Row, e.View);
		grid.CellClearing += (_, e) => views.Remove(e.Row);
		((TreeDataGridTextColumn)grid.Columns[0]).WrapsText = seed % 2 == 0;
		grid.FlowDirection = seed == 3 ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
		desk.Open(380, 260);
		string[] keys = ["Up", "Down", "Left", "Right", "Home", "End", "PageUp", "PageDown", "F2", "F3", "Enter", "Escape", "Tab", "Space", "a", "OemPlus", "-", "Multiply"];
		string[] with = ["", "", "Shift+", CommandKey.Name + "+", "Alt+"];
		MgKeyModifiers[] held = [MgKeyModifiers.None, MgKeyModifiers.None, MgKeyModifiers.Shift, CommandKey.Modifier, MgKeyModifiers.Alt];
		for (var i = 0; i < steps; i++)
		{
			var p = Anywhere();
			var step = $"seed {seed}, step {i}";
			var kind = random.Next(15);
			try
			{
				Step(kind, p, i);
				Pump();
				Check(step);
			}
			catch (Exception e) when (e is not Failed)
			{
				throw new Failed($"{step} ({kind}): {e}");
			}
		}

		Point Anywhere() => new(random.Next((int)grid.Width), random.Next((int)grid.Height));

		void Step(int kind, Point p, int i)
		{
			switch (kind)
			{
				case 0 or 1 or 2:
					desk.Click(p, held[random.Next(held.Length)]);
					break;
				case 3:
					desk.DoubleClick(p);
					break;
				case 4 or 5 or 6:
					desk.Key(with[random.Next(with.Length)] + keys[random.Next(keys.Length)]);
					if (random.Next(3) == 0)
						grid.Focus();
					break;
				case 7:
					desk.Mouse(p, true);
					desk.Mouse(Anywhere());
					if (random.Next(4) == 0)
						desk.Key("Escape");
					desk.Mouse(Anywhere(), false);
					break;
				case 8:
					desk.Key("b", "5");
					break;
				case 9:
					var column = grid.Columns[random.Next(grid.Columns.Count)];
					column.IsVisible = !column.IsVisible;
					grid.Columns[random.Next(grid.Columns.Count)].Width = random.Next(3) switch { 0 => TreeDataGridLength.Auto, 1 => TreeDataGridLength.Star(), _ => random.Next(150) };
					break;
				case 10:
					grid.Filter = random.Next(2) == 0 ? null : n => ((Node)n).Size % 2 == 0;
					grid.SelectionUnit = (TreeDataGridSelectionUnit)random.Next(2);
					grid.FrozenColumnCount = random.Next(3);
					break;
				case 11:
					grid.Columns.Move(random.Next(grid.Columns.Count), random.Next(grid.Columns.Count));
					break;
				case 12:
					desk.Items.Insert(random.Next(desk.Items.Count + 1), new Node("b" + i, i, new Node("child " + i, i)));
					break;
				case 13 when desk.Items.Count > 0:
					desk.Items.RemoveAt(random.Next(desk.Items.Count));
					break;
				case 14:
					desk.Click(p, device: MgPointerDevice.Touch);
					desk.Surface.ScrollTo(desk.Surface.ScrollOffset.X + random.Next(-60, 60), desk.Surface.ScrollOffset.Y + random.Next(-90, 90), false);
					break;
			}
		}

		void Check(string step)
		{
			True(grid.SelectedRows.All(r => grid.ActualSource.FindRow(r.Item) == r), step + ": selected rows that are gone");
			Equal(grid.SelectedRows.Count, grid.SelectedItems.Count, step);
			var bottom = grid.GetHeaderBounds(grid.Columns.FirstOrDefault(c => !grid.GetHeaderBounds(c).IsEmpty) ?? bar).Bottom;
			var last = double.NaN;
			foreach (var row in grid.Rows)
			{
				var bounds = grid.GetRowBounds(row);
				if (bounds.IsEmpty)
					continue;
				if (!double.IsNaN(last))
					Near(last, bounds.Y, 0.6, step + ": rows with a gap,");
				last = bounds.Bottom;
				var cell = grid.GetCellBounds(row, bar);
				if (cell.IsEmpty)
					continue;
				True(views.TryGetValue(row, out var view) && view.BindingContext == row.Item && ((Button)view).Text == ((Node)row.Item).Size.ToString(CultureInfo.CurrentCulture), $"{step}: the view of {row}");
				var node = (MgView)view!.Handler!.PlatformView!;
				var at = node.BoundsInRoot().Location - (Size)desk.Surface.BoundsInRoot().Location;
				True(node.IsVisible && at.Y > cell.Y - 1 && at.Y < cell.Bottom && at.X >= cell.Right - bar.ActualWidth - 1 && at.X <= cell.Right + 1 || cell.Y < bottom + 1 || cell.Width < 20, $"{step}: the view of {row} is at {at}, its cell {cell}");
			}
		}
	}

	static void ManyRows()
	{
		var items = new ObservableCollection<Node>(Enumerable.Range(0, 1000).Select(i => new Node("Group " + i, i, [.. Enumerable.Range(0, 99).Select(k => new Node($"Item {i}.{k}", ((i * 7919) + (k * 104729)) % 100000))])));
		var desk = new Desk(items).Open(800, 600);
		Report("expand all", () => desk.Grid.ActualSource.ExpandAll(), 1500);
		Equal(100000, desk.Grid.Rows.Count);
		Report("sort", () => desk.Grid.ActualSource.SortBy(new TreeDataGridSortDescription("Size")), 3000);
		Report("filter", () => desk.Grid.Filter = i => ((Node)i).Size % 10 == 3, 1500);
		desk.Grid.Filter = null;
		var row = 0;
		Report("scroll, a page each of 50 times", () =>
		{
			for (var i = 0; i < 50; i++)
			{
				desk.Grid.ScrollIntoView(desk.Grid.Rows[row = (row + 1997) % 100000]);
				s_app.Screenshot(desk.Window);
			}
		}, 5000);

		void Report(string what, Action action, int limit)
		{
			var watch = Stopwatch.StartNew();
			action();
			s_app.DoEvents();
			Console.WriteLine($"TreeDataGrid 100,000 rows, {what}: {watch.Elapsed.TotalMilliseconds:F0} ms");
			True(watch.ElapsedMilliseconds < limit * 4, $"{what}: {watch.ElapsedMilliseconds} ms");
		}
	}
}
