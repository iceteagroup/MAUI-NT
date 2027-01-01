// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using MauiNt.Automation;
using MauiNt.Suite;
using MauiNt.Testing;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace FluentMarkup;

/// <summary>The TreeView of IceTeaGroup.MAUI-NT.Suite (docs/SUITE.md): nodes, items, input, dragging, screen readers and agents.</summary>
static class TreeViewChecks
{
	sealed class Folder(string name, params Folder[] children) : INotifyPropertyChanged
	{
		bool _open;
		string _name = name;
		public string Name { get => _name; set { _name = value; Raise(nameof(Name)); } }
		public bool Open { get => _open; set { _open = value; Raise(nameof(Open)); } }
		public ObservableCollection<Folder> Children { get; } = [.. children];
		public event PropertyChangedEventHandler? PropertyChanged;
		void Raise(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
		public override string ToString() => "Folder " + Name;
	}

	const double RowHeight = 32;

	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		void Check(string name, bool ok) => check("TreeView: " + name, ok);
		Nodes(app, Check);
		Mouse(app, Check);
		Keyboard(app, Check);
		Checks(app, Check);
		Items(app, Check);
		Templates(app, Check);
		Filtering(app, Check);
		Loading(app, Check);
		Labels(app, Check);
		Dragging(app, Check);
		TouchInput(app, Check);
		Accessibility(app, Check);
		Agents(app, Check);
		ManyNodes(app, Check);
		Memory(app, Check);
	}

	static TreeNode[] Sample() =>
	[
		new("Animals", new TreeNode("Birds", new TreeNode("Eagle"), new TreeNode("Owl")), new TreeNode("Cat"), new TreeNode("Dog")),
		new("Plants", new TreeNode("Fern"), new TreeNode("Oak")),
		new("Stones"),
	];

	static (Window Window, TreeView Tree) Show(HeadlessApp app, Action<TreeView>? set = null, bool sample = true, FlowDirection flow = FlowDirection.LeftToRight)
	{
		var tree = new TreeView { WidthRequest = 300, HeightRequest = 320, ItemHeight = RowHeight, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start, FlowDirection = flow };
		if (sample)
			tree.Nodes.AddRange(Sample());
		set?.Invoke(tree);
		var window = app.Show(new ContentPage { Content = tree });
		Settle(app, window);
		return (window, tree);
	}

	static void Close(HeadlessApp app, Window window)
	{
		Application.Current!.CloseWindow(window);
		app.DoEvents();
	}

	static void Settle(HeadlessApp app, Window window)
	{
		for (var i = 0; i < 3; i++)
		{
			app.DoEvents();
			app.Screenshot(window);
		}
	}

	static MgScrollView Node(TreeView tree) => (MgScrollView)tree.Handler!.PlatformView!;

	static string Rows(TreeView tree) => string.Join(" ", ((IAutomationData)tree).GetData(0, 1000).Rows.Select(r => new string('.', (int)r[2]!) + r[1]));

	static string Names(IEnumerable<TreeNode> nodes) => string.Join(" ", nodes.Select(n => n.Text));

	static Point At(TreeView tree, int row, double x) => Node(tree).BoundsInRoot().Location + new Size(x, ((row + 0.5) * RowHeight) - Node(tree).ScrollOffset.Y);

	static void Click(HeadlessApp app, TreeView tree, int row, double x, MgKeyModifiers modifiers = MgKeyModifiers.None, MgPointerDevice device = MgPointerDevice.Mouse, MgPointerButtons button = MgPointerButtons.Primary)
	{
		var root = Node(tree).Root!;
		root.OnPointerPressed(device == MgPointerDevice.Mouse ? 0 : 7, At(tree, row, x), device, button, modifiers);
		root.OnPointerReleased(device == MgPointerDevice.Mouse ? 0 : 7, At(tree, row, x), device, button, modifiers);
		app.DoEvents();
	}

	static void Nodes(HeadlessApp app, Action<string, bool> check)
	{
		var (window, tree) = Show(app);
		check("shows the nodes at the top", Rows(tree) == "Animals Plants Stones");
		tree.Nodes[0].IsExpanded = true;
		tree.Nodes[0].Nodes[0].Expand();
		check("shows the children of what is expanded", Rows(tree) == "Animals .Birds ..Eagle ..Owl .Cat .Dog Plants Stones");
		var owl = tree.FindPath("Animals\\Birds\\Owl")!;
		check("a node knows its place", owl is { Level: 2, Index: 1, FullPath: "Animals\\Birds\\Owl" } && owl.Parent == tree.Nodes[0].Nodes[0] && owl.TreeView == tree && owl.IsDescendantOf(tree.Nodes[0]));
		tree.Nodes[0].Nodes.Insert(1, new TreeNode("Bee"));
		tree.Nodes[0].Nodes.RemoveAt(2);
		tree.Nodes[2].Nodes.Add("Flint");
		tree.Nodes[2].Expand();
		check("nodes that come and go show at once", Rows(tree) == "Animals .Birds ..Eagle ..Owl .Bee .Dog Plants Stones .Flint" && owl.Index == 1 && tree.Nodes[0].Nodes[2].Index == 2);
		tree.SelectedNode = owl;
		owl.Remove();
		check("a node that leaves isn't selected any more", tree.SelectedNode is null && !owl.IsSelected && owl.TreeView is null && tree.SelectedNodes.Count == 0);
		var twice = false;
		try { tree.Nodes.Add(tree.Nodes[0].Nodes[0]); } catch (InvalidOperationException) { twice = true; }
		check("a node can't be at two places", twice);
		tree.CollapseAll();
		check("CollapseAll", Rows(tree) == "Animals Plants Stones");
		tree.ExpandAll();
		check("ExpandAll", Rows(tree) == "Animals .Birds ..Eagle .Bee .Dog Plants .Fern .Oak Stones .Flint");
		tree.NodeSorter = Comparer<TreeNode>.Create((a, b) => string.CompareOrdinal(b.Text, a.Text));
		check("a sorter orders the siblings", Rows(tree) == "Stones .Flint Plants .Oak .Fern Animals .Dog .Birds ..Eagle .Bee");
		tree.Nodes[0].Text = "Zebras";
		check("and follows a new text", Rows(tree).StartsWith("Zebras .Dog", StringComparison.Ordinal));
		tree.NodeSorter = null;
		check("without it the own order is back", Rows(tree).StartsWith("Zebras .Birds", StringComparison.Ordinal));
		Close(app, window);
	}

	static void Mouse(HeadlessApp app, Action<string, bool> check)
	{
		var events = new List<string>();
		var (window, tree) = Show(app, t =>
		{
			t.SelectionChanged += (_, e) => events.Add($"+{Names(e.AddedNodes)}-{Names(e.RemovedNodes)}");
			t.NodeActivated += (_, e) => events.Add("activated " + e.Node.Text);
			t.NodeExpanding += (_, e) => e.Cancel = e.Node.Text == "Plants";
		});
		Click(app, tree, 0, 16);
		check("a click on the arrow expands and doesn't select", Rows(tree) == "Animals .Birds .Cat .Dog Plants Stones" && tree.SelectedNode is null);
		Click(app, tree, 2, 100);
		check("and gives the tree the focus", tree.IsFocused);
		check("a click selects", tree.SelectedNode?.Text == "Cat" && Equals(tree.SelectedItem, tree.SelectedNode) && events.SequenceEqual(["+Cat-"]));
		Click(app, tree, 3, 100);
		check("one at a time", Names(tree.SelectedNodes) == "Dog" && events[^1] == "+Dog-Cat");
		Click(app, tree, 4, 16);
		check("NodeExpanding can keep it closed", !tree.Nodes[1].IsExpanded);
		Click(app, tree, 1, 100);
		Click(app, tree, 1, 100);
		check("a double click activates and expands", events[^1] == "activated Birds" && tree.Nodes[0].Nodes[0].IsExpanded);
		tree.Nodes[0].IsExpanded = false;
		check("the node that closes over the selection gets it", tree.SelectedNode == tree.Nodes[0]);
		tree.Nodes[2].IsEnabled = false;
		Click(app, tree, 2, 100);
		check("a disabled node can't be selected", tree.SelectedNode == tree.Nodes[0]);
		Click(app, tree, 1, 100, button: MgPointerButtons.Secondary);
		check("the other button selects for the menu", tree.ContextNode == tree.Nodes[1] && tree.SelectedNode == tree.Nodes[1]);

		tree.SelectionMode = SelectionMode.Multiple;
		tree.Nodes[2].IsEnabled = true;
		tree.Nodes[0].IsExpanded = true;
		app.DoEvents();
		// Animals .Birds ..Eagle ..Owl .Cat .Dog Plants Stones
		Click(app, tree, 1, 200);
		Click(app, tree, 4, 100, CommandKey.Modifier);
		check("Ctrl adds", Names(tree.SelectedNodes) == "Birds Cat" && tree.SelectedNode?.Text == "Cat");
		Click(app, tree, 1, 100, CommandKey.Modifier);
		check("Ctrl takes away", Names(tree.SelectedNodes) == "Cat");
		Click(app, tree, 4, 100);
		Click(app, tree, 6, 100, MgKeyModifiers.Shift);
		check("Shift selects up to there", Names(tree.SelectedNodes) == "Cat Dog Plants");
		Click(app, tree, 2, 100, MgKeyModifiers.Shift);
		check("from where it began", Names(tree.SelectedNodes) == "Cat Owl Eagle");
		Click(app, tree, 3, 100);
		check("a click selects one again", Names(tree.SelectedNodes) == "Owl");
		tree.SelectionMode = SelectionMode.None;
		Click(app, tree, 3, 100);
		check("with SelectionMode None nothing is selected", tree.SelectedNodes.Count == 0 && tree.SelectedItem is null);
		tree.ExpandOnTap = true;
		Click(app, tree, 6, 100);
		Click(app, tree, 0, 100);
		check("ExpandOnTap", !tree.Nodes[0].IsExpanded);
		Close(app, window);

		(window, tree) = Show(app, flow: FlowDirection.RightToLeft);
		Click(app, tree, 0, 16);
		var left = tree.Nodes[0].IsExpanded;
		Click(app, tree, 0, 300 - 16);
		check("from right to left the arrow is on the right", !left && tree.Nodes[0].IsExpanded);
		Close(app, window);
	}

	static void Keyboard(HeadlessApp app, Action<string, bool> check)
	{
		var activated = "";
		var (window, tree) = Show(app, t => t.NodeActivated += (_, e) => activated = e.Node.Text);
		tree.Focus();
		string Press(params string[] keys)
		{
			foreach (var key in keys)
				app.Press(key);
			return tree.SelectedNode?.Text ?? "";
		}
		check("the first arrow goes to the first node", tree.IsFocused && Press("Down") == "Animals");
		check("right expands, then goes in", Press("Right") == "Animals" && tree.Nodes[0].IsExpanded && Press("Right") == "Birds");
		check("left goes out, then collapses", Press("Left") == "Animals" && Press("Left") == "Animals" && !tree.Nodes[0].IsExpanded);
		check("End and Home", Press("End") == "Stones" && Press("Home") == "Animals" && Press("Up") == "Animals");
		check("letters find a node", Press("s") == "Stones" && Press("Home", "p", "l") == "Plants" && Press("Enter") == "Plants" && activated == "Plants");
		Press("Home", "Right");
		check("PageDown and PageUp", Press("PageDown") == "Stones" && Press("PageUp") == "Animals");
		tree.SelectionMode = SelectionMode.Multiple;
		Press("Home", "Shift+Down", "Shift+Down");
		check("Shift extends", Names(tree.SelectedNodes) == "Animals Birds Cat");
		Press(CommandKey.Name + "+Down", CommandKey.Name + "+Down", "Space");
		check("Ctrl moves without selecting, Space adds", Names(tree.SelectedNodes) == "Animals Birds Cat Plants");
		Press(CommandKey.Name + "+A");
		check("Ctrl+A selects all that show", tree.SelectedNodes.Count == 6);
		tree.CheckBoxes = true;
		Press("Home", "Space");
		check("Space checks", tree.Nodes[0].IsChecked == true);
		Close(app, window);
	}

	static void Checks(HeadlessApp app, Action<string, bool> check)
	{
		var changed = new List<string>();
		var (window, tree) = Show(app, t =>
		{
			t.CheckBoxes = true;
			t.NodeCheckedChanged += (_, e) => changed.Add(e.Node.Text);
		});
		tree.ExpandAll();
		app.DoEvents();
		// Animals .Birds ..Eagle ..Owl .Cat .Dog Plants ...
		Click(app, tree, 1, 4 + 20 + 24 + 9);
		var birds = tree.Nodes[0].Nodes[0];
		check("a check goes down, and up it shows as partly checked", birds.IsChecked == true && birds.Nodes.All(n => n.IsChecked == true) && tree.Nodes[0].IsChecked is null && tree.SelectedNode is null);
		check("one click is one event", changed.SequenceEqual(["Birds"]));
		tree.Nodes[0].Nodes[1].IsChecked = tree.Nodes[0].Nodes[2].IsChecked = true;
		check("with all children the parent is checked", tree.Nodes[0].IsChecked == true && Names(tree.GetCheckedNodes()) == "Animals Birds Eagle Owl Cat Dog");
		birds.Nodes[0].IsChecked = false;
		check("and partly without one", birds.IsChecked is null && tree.Nodes[0].IsChecked is null);
		birds.Nodes[0].Remove();
		check("a node that leaves counts no more", birds.IsChecked == true && tree.Nodes[0].IsChecked == true);
		Click(app, tree, 0, 4 + 24 + 9);
		check("a click takes all checks away", !tree.GetCheckedNodes().Any());
		tree.Nodes.Add(new TreeNode("New", new TreeNode("X") { IsChecked = true }, new TreeNode("Y")));
		tree.Nodes.Add(new TreeNode("All", new TreeNode("Z", new TreeNode("ZZ"))) { IsChecked = true });
		check("nodes that come with checks show them above, and below", tree.Nodes[3].IsChecked is null && tree.Nodes[4].Nodes[0].Nodes[0].IsChecked == true);
		tree.Nodes[4].Remove();
		tree.Nodes[3].Remove();
		tree.CascadeChecks = false;
		tree.Nodes[0].IsChecked = true;
		check("without CascadeChecks each is on its own", Names(tree.GetCheckedNodes()) == "Animals");
		Close(app, window);
	}

	static void Items(HeadlessApp app, Action<string, bool> check)
	{
		var folders = new ObservableCollection<Folder> { new("A", new("A1", new Folder("A1a")), new("A2")), new("B"), new("C", new Folder("C1")) };
		var (window, tree) = Show(app, t =>
		{
			t.TextBinding = new Binding(nameof(Folder.Name));
			t.ChildrenBinding = new Binding(nameof(Folder.Children));
			t.IsExpandedBinding = new Binding(nameof(Folder.Open));
			t.ItemsSource = folders;
		}, sample: false);
		check("shows items", Rows(tree) == "A B C" && tree.Nodes[0].HasChildren && !tree.Nodes[1].HasChildren);
		folders[0].Open = true;
		check("an item expands its node", Rows(tree) == "A .A1 .A2 B C");
		Click(app, tree, 0, 16);
		check("and a node its item", !folders[0].Open);
		folders[0].Open = true;
		folders[0].Children[1].Name = "A2 new";
		folders[0].Children.Insert(0, new Folder("A0"));
		folders.RemoveAt(1);
		check("follows texts and collections", Rows(tree) == "A .A0 .A1 .A2 new C");
		tree.SelectedItem = folders[0].Children[1].Children[0];
		check("SelectedItem finds its node", tree.SelectedNode?.FullPath == "A\\A1\\A1a");
		tree.ScrollTo(tree.SelectedNode!);
		check("ScrollTo opens the way", Rows(tree) == "A .A0 .A1 ..A1a .A2 new C");
		folders[0].Children.Move(1, 2);
		check("a node that moves in its collection keeps its state", Rows(tree) == "A .A0 .A2 new .A1 ..A1a C" && tree.SelectedNode?.Text == "A1a");
		var readOnly = false;
		try { tree.Nodes.Add("X"); } catch (InvalidOperationException) { readOnly = true; }
		check("nodes of items change in their collection", readOnly);
		folders.Clear();
		check("an empty collection empties the tree", Rows(tree) == "" && tree.SelectedNode is null);
		tree.TextBinding = null;
		folders.Add(new Folder("Z"));
		check("without TextBinding the text is ToString", Rows(tree) == "Folder Z");
		var later = new Folder("Later");
		tree.SelectedItem = later;
		check("an item can be selected before it is there", tree.SelectedNode is null);
		folders.Add(new Folder("Y"));
		folders.Add(later);
		check("its node is selected when it comes", tree.SelectedNode?.Item == later);
		tree.ItemsSource = null;
		tree.Nodes.Add("Own");
		check("without items the own nodes are back", Rows(tree) == "Own");
		Close(app, window);
	}

	static void Templates(HeadlessApp app, Action<string, bool> check)
	{
		var made = 0;
		var folders = Enumerable.Range(0, 1000).Select(i => new Folder("F" + i)).ToList();
		var labels = new List<Label>();
		var clicked = "";
		var (window, tree) = Show(app, t =>
		{
			t.ItemTemplate = new DataTemplate(() =>
			{
				made++;
				var label = new Label { VerticalOptions = LayoutOptions.Center };
				label.SetBinding(Label.TextProperty, nameof(Folder.Name));
				labels.Add(label);
				var button = new Button { Text = "+", Padding = 0, WidthRequest = 30, HeightRequest = 24 };
				button.Clicked += (s, _) => clicked = ((Folder)((Button)s!).BindingContext).Name;
				return new Grid { ColumnDefinitions = { new(GridLength.Star), new(40) }, Children = { label, button.Column(1) } };
			});
			t.TextBinding = new Binding(nameof(Folder.Name));
			t.ItemsSource = folders;
		}, sample: false);
		check("a template makes only the views in sight", made is >= 10 and <= 14 && labels.Exists(l => l.Text == "F0" && l.Width > 0));
		Node(tree).ScrollTo(0, 500 * RowHeight, false);
		Settle(app, window);
		check("and uses them again after a scroll", made <= 24 && labels.Exists(l => l.Text == "F500") && Math.Abs(Node(tree).ScrollOffset.Y - (500 * RowHeight)) < 1);
		Click(app, tree, 503, 60);
		check("a click beside its controls selects", (tree.SelectedItem as Folder)?.Name == "F503");
		Click(app, tree, 504, 270);
		check("its controls work", clicked == "F504");
		Close(app, window);
	}

	static void Filtering(HeadlessApp app, Action<string, bool> check)
	{
		var (window, tree) = Show(app);
		tree.FilterText = "OAK";
		check("a filter shows what it finds and the way to it", Rows(tree) == "Plants .Oak" && tree.GetMatchCount() == 1 && !tree.Nodes[1].IsExpanded);
		tree.FilterText = "a";
		check("follows the text", Rows(tree) == "Animals .Birds ..Eagle .Cat Plants .Oak" && tree.GetMatchCount() == 5);
		tree.Nodes[2].Text = "Agate";
		check("a text that fits now shows", Rows(tree).EndsWith(" Agate", StringComparison.Ordinal));
		tree.FilterText = null;
		check("without it all is as before", Rows(tree) == "Animals Plants Agate");
		tree.Filter = n => n.Text.Length == 3;
		check("a filter can be a function", Rows(tree) == "Animals .Birds ..Owl .Cat .Dog Plants .Oak");
		tree.FilterText = "nothing";
		check("nothing found, nothing shown", Rows(tree) == "" && tree.GetMatchCount() == 0);
		Settle(app, window);
		Close(app, window);
	}

	static void Loading(HeadlessApp app, Action<string, bool> check)
	{
		var requests = new List<string>();
		var answer = new TaskCompletionSource<System.Collections.IEnumerable?>();
		Exception? failed = null;
		var (window, tree) = Show(app, t =>
		{
			t.Nodes.Add("Root");
			t.Nodes.Add(new TreeNode("Leaf") { IsLeaf = true });
			t.LoadChildren = (node, _) =>
			{
				requests.Add(node.Text);
				return answer.Task;
			};
			t.LoadFailed += (_, e) => failed = e.Exception;
		}, sample: false);
		var root = tree.Nodes[0];
		check("a node that can load has an arrow, a leaf none", root.HasChildren && !tree.Nodes[1].HasChildren && requests.Count == 0);
		Click(app, tree, 0, 16);
		Settle(app, window);
		check("expanding loads", requests.SequenceEqual(["Root"]) && root.IsLoading);
		answer.SetException(new InvalidOperationException("offline"));
		app.WaitUntil(() => !root.IsLoading);
		check("a failure shows and closes the node", failed?.Message == "offline" && root.LoadError == failed && !root.IsExpanded);
		answer = new();
		Click(app, tree, 0, 16);
		app.DoEvents();
		answer.SetResult(new[] { new TreeNode("One"), new TreeNode("Two") { IsLeaf = true } });
		app.WaitUntil(() => !root.IsLoading);
		check("expanding again tries again", requests.Count == 2 && Rows(tree) == "Root .One .Two Leaf" && root.LoadError is null);
		root.Collapse();
		root.Expand();
		app.DoEvents();
		check("children load once", requests.Count == 2);
		answer = new();
		root.Nodes[0].Expand();
		app.DoEvents();
		root.Nodes[0].Collapse();
		answer.SetResult(new[] { new TreeNode("Late") });
		app.DoEvents();
		check("collapsing cancels", !root.Nodes[0].IsLoading && root.Nodes[0].Nodes.Count == 0);
		tree.LoadChildren = (_, _) => Task.FromResult<System.Collections.IEnumerable?>(new[] { new TreeNode("At once") { IsLeaf = true } });
		root.Nodes[0].Expand();
		app.Screenshot(window);
		app.DoEvents();
		check("children can be there at once", Rows(tree) == "Root .One ..At once .Two Leaf");
		Close(app, window);
	}

	static void Labels(HeadlessApp app, Action<string, bool> check)
	{
		var edits = new List<string>();
		var (window, tree) = Show(app, t =>
		{
			t.LabelEdit = true;
			t.LabelEdited += (_, e) =>
			{
				edits.Add($"{e.OldText}>{e.NewText}");
				e.Cancel = e.NewText.Length == 0;
			};
		});
		tree.SelectedNode = tree.Nodes[1];
		tree.Focus();
		app.Press("F2");
		Settle(app, window);
		var editor = app.Find<Entry>("TreeViewLabelEditor");
		check("F2 opens an editor with the text", editor.Text == "Plants" && editor.IsFocused);
		editor.Text = "Trees";
		app.Press("Enter");
		Settle(app, window);
		check("Enter keeps the text, the tree has the focus again", tree.Nodes[1].Text == "Trees" && tree.IsFocused && edits.SequenceEqual(["Plants>Trees"]));
		app.Press("F2");
		app.Find<Entry>("TreeViewLabelEditor").Text = "Nothing";
		app.Press("Escape");
		check("Escape doesn't", tree.Nodes[1].Text == "Trees" && edits.Count == 1);
		app.Press("F2");
		app.Find<Entry>("TreeViewLabelEditor").Text = "";
		app.Press("Enter");
		check("the application can refuse a text", tree.Nodes[1].Text == "Trees" && edits.Count == 2);
		app.Press("F2");
		app.Find<Entry>("TreeViewLabelEditor").Text = "Woods";
		Click(app, tree, 0, 100);
		Settle(app, window);
		check("a click elsewhere keeps it", tree.Nodes[1].Text == "Woods" && tree.SelectedNode == tree.Nodes[0]);
		Close(app, window);
	}

	static void Drag(HeadlessApp app, Window window, TreeView tree, int from, double to, MgPointerDevice device = MgPointerDevice.Mouse, int hold = 0)
	{
		var root = Node(tree).Root!;
		var id = device == MgPointerDevice.Mouse ? 0 : 7;
		var (a, b) = (At(tree, from, 100), At(tree, 0, 100) + new Size(0, (to - 0.5) * RowHeight));
		root.OnPointerPressed(id, a, device, MgPointerButtons.Primary, MgKeyModifiers.None);
		if (hold > 0)
		{
			var end = DateTime.UtcNow.AddMilliseconds(hold);
			app.WaitUntil(() => DateTime.UtcNow > end);
		}
		for (var i = 1; i <= 6; i++)
		{
			root.OnPointerMoved(id, new Point(a.X, a.Y + ((b.Y - a.Y) * i / 6)), device, MgPointerButtons.Primary, MgKeyModifiers.None);
			app.Screenshot(window);
		}
		root.OnPointerReleased(id, b, device, MgPointerButtons.Primary, MgKeyModifiers.None);
		app.DoEvents();
	}

	static void Dragging(HeadlessApp app, Action<string, bool> check)
	{
		var moved = 0;
		var (window, tree) = Show(app, t => t.NodeMoved += (_, _) => moved++);
		tree.Nodes[0].Expand();
		app.DoEvents();
		// Animals .Birds .Cat .Dog Plants Stones: places in rows, 1.5 is the middle of Birds
		Drag(app, window, tree, 5, 0.1);
		check("nodes stay without CanReorderNodes", Rows(tree) == "Animals .Birds .Cat .Dog Plants Stones" && moved == 0);
		tree.CanReorderNodes = true;
		Drag(app, window, tree, 5, 0.1);
		check("a drag to the edge of a node goes before it", Rows(tree) == "Stones Animals .Birds .Cat .Dog Plants" && moved == 1 && tree.SelectedNode?.Text == "Stones");
		Drag(app, window, tree, 3, 5.5);
		check("a drag to its middle goes into it", Rows(tree) == "Stones Animals .Birds .Dog Plants .Fern .Oak .Cat");
		Drag(app, window, tree, 1, 2.5);
		check("not into itself", Rows(tree) == "Stones Animals .Birds .Dog Plants .Fern .Oak .Cat");
		tree.NodeDropping += (_, e) => e.Cancel = e.Node.Text == "Cat";
		Drag(app, window, tree, 7, 0.5);
		check("the application can refuse a place", Rows(tree) == "Stones Animals .Birds .Dog Plants .Fern .Oak .Cat");
		tree.SelectionMode = SelectionMode.Multiple;
		tree.SelectNodes([tree.FindPath("Plants\\Fern")!, tree.FindPath("Plants\\Oak")!]);
		Drag(app, window, tree, 6, 2.1);
		check("several nodes move together", Rows(tree) == "Stones Animals .Fern .Oak .Birds .Dog Plants .Cat" && Names(tree.SelectedNodes) == "Fern Oak");
		tree.SelectionMode = SelectionMode.Single;
		tree.SelectedNode = tree.FindPath("Animals\\Oak");
		tree.Focus();
		app.Press("Alt+Up");
		check("Alt and an arrow move a node among its siblings", Rows(tree) == "Stones Animals .Oak .Fern .Birds .Dog Plants .Cat");
		app.Press("Alt+Left");
		check("and out", Rows(tree) == "Stones Animals .Fern .Birds .Dog Oak Plants .Cat");
		app.Press("Alt+Right");
		check("and in", Rows(tree) == "Stones Animals .Fern .Birds .Dog .Oak Plants .Cat");
		check("and it stays selected", tree.SelectedNode?.Text == "Oak");
		check("a node can't move into itself in code", !tree.MoveNode(tree.Nodes[1], tree.Nodes[1].Nodes[0]));
		Close(app, window);

		var folders = new ObservableCollection<Folder> { new("A", new Folder("A1"), new Folder("A2")), new("B", new Folder("B1")) };
		(window, tree) = Show(app, t =>
		{
			t.CanReorderNodes = true;
			t.TextBinding = new Binding(nameof(Folder.Name));
			t.ChildrenBinding = new Binding(nameof(Folder.Children));
			t.ItemsSource = folders;
		}, sample: false);
		tree.ExpandAll();
		app.DoEvents();
		var node = tree.FindPath("A\\A1")!;
		// A .A1 .A2 B .B1
		Drag(app, window, tree, 1, 3.5);
		check("items move in their collections", folders[0].Children.Count == 1 && folders[1].Children.Count == 2 && folders[1].Children[1].Name == "A1" && Rows(tree) == "A .A2 B .B1 .A1");
		check("the node stays the same", tree.FindPath("B\\A1") == node && tree.SelectedNode == node);
		Close(app, window);
	}

	static void TouchInput(HeadlessApp app, Action<string, bool> check)
	{
		var (window, tree) = Show(app, t =>
		{
			t.CanReorderNodes = true;
			t.Nodes.AddRange(Enumerable.Range(0, 60).Select(i => new TreeNode("N" + i)));
		}, sample: false);
		Click(app, tree, 2, 100, device: MgPointerDevice.Touch);
		check("a tap selects", tree.SelectedNode?.Text == "N2");
		Drag(app, window, tree, 6, 1.5, MgPointerDevice.Touch);
		check("a drag of a finger scrolls", Node(tree).ScrollOffset.Y > 50 && tree.SelectedNode?.Text == "N2" && tree.Nodes[6].Text == "N6");
		Node(tree).ScrollTo(0, 0, false);
		Settle(app, window);
		Drag(app, window, tree, 5, 2.1, MgPointerDevice.Touch, hold: 650);
		check("after a hold it moves the node", tree.Nodes[2].Text == "N5" && tree.Nodes[5].Text == "N4");
		tree.SelectionMode = SelectionMode.Multiple;
		tree.ClearSelection();
		Node(tree).ScrollTo(0, 0, false);
		Settle(app, window);
		Click(app, tree, 0, 100, device: MgPointerDevice.Touch);
		Click(app, tree, 1, 100, device: MgPointerDevice.Touch);
		check("with several taps add", Names(tree.SelectedNodes) == "N0 N1");
		Close(app, window);
	}

	static void Accessibility(HeadlessApp app, Action<string, bool> check)
	{
		var (window, tree) = Show(app, t => t.CheckBoxes = true);
		var root = Node(tree).Root!;
		MgSemanticNode Find(MgSemanticRole role, string name) => MgAccessibility.Collect(root).First(n => n.Role == role && n.Label == name);
		var animals = Find(MgSemanticRole.ListItem, "Animals");
		check("a node tells its text, level and whether it is open", animals.Expanded == false && animals.Value == "Level 1" && animals.Selected == false);
		check("a screen reader can expand it", MgAccessibility.Perform(root, animals.Id, MgSemanticAction.Expand) && tree.Nodes[0].IsExpanded && tree.SelectedNode is null);
		app.DoEvents();
		check("the open node tells so", Find(MgSemanticRole.ListItem, "Animals").Expanded == true && Find(MgSemanticRole.ListItem, "Birds").Value == "Level 2");
		MgAccessibility.Perform(root, Find(MgSemanticRole.CheckBox, "Cat").Id, MgSemanticAction.Activate);
		app.DoEvents();
		check("and check its box", tree.FindPath("Animals\\Cat")!.IsChecked == true && Find(MgSemanticRole.CheckBox, "Animals").Value == "Partly checked");
		MgAccessibility.Perform(root, Find(MgSemanticRole.ListItem, "Dog").Id, MgSemanticAction.Activate);
		app.DoEvents();
		check("and select it", tree.SelectedNode?.Text == "Dog" && Find(MgSemanticRole.ListItem, "Dog").Selected == true);
		Close(app, window);
	}

	static void Agents(HeadlessApp app, Action<string, bool> check)
	{
		var (window, tree) = Show(app, t => t.CheckBoxes = t.LabelEdit = t.CanReorderNodes = true);
		var actions = (IAutomationActions)tree;
		object? Do(string action, params (string, object?)[] arguments) => actions.Invoke(action, arguments.ToDictionary(a => a.Item1, a => a.Item2));
		Do("expand", ("node", "Animals"));
		Do("select", ("node", "Animals\\Cat"));
		Do("set_checked", ("node", "Dog"), ("checked", true));
		Do("rename", ("node", "Cat"), ("text", "Lynx"));
		Do("move", ("node", "Stones"), ("parent", "Plants"), ("index", 0));
		check("an agent expands, selects, checks, renames and moves", Rows(tree) == "Animals .Birds .Lynx .Dog Plants .Stones .Fern .Oak" && tree.SelectedNode?.Text == "Lynx" && tree.FindPath("Animals\\Dog")!.IsChecked == true);
		var error = "";
		try { Do("expand", ("node", "Nowhere")); } catch (AutomationException e) { error = e.Message; }
		check("and reads what went wrong", error.Contains("Nowhere", StringComparison.Ordinal));
		Do("filter", ("text", "oak"));
		var data = ((IAutomationData)tree).GetData(0, 10);
		check("and reads the rows", data.Count == 2 && data.Rows[1][0] as string == "Plants\\Oak");
		Close(app, window);
	}

	static void ManyNodes(HeadlessApp app, Action<string, bool> check)
	{
		var (window, tree) = Show(app, t => t.Nodes.AddRange(Enumerable.Range(0, 300).Select(i => new TreeNode("G" + i, [.. Enumerable.Range(0, 100).Select(j => new TreeNode($"G{i}.{j}"))]))), sample: false);
		tree.ScrollTo(tree.Nodes[200]);
		Settle(app, window);
		var top = Node(tree).ScrollOffset.Y;
		tree.Nodes[5].Expand();
		Settle(app, window);
		check("what is in sight stays when nodes above it open", Math.Abs(Node(tree).ScrollOffset.Y - top - (100 * RowHeight)) < 1);
		tree.Nodes[5].Collapse();
		Settle(app, window);
		check("and when they close", Math.Abs(Node(tree).ScrollOffset.Y - top) < 1);
		tree.ScrollTo(tree.Nodes[299].Nodes[99]);
		Settle(app, window);
		check("ScrollTo reaches the last node", Math.Abs(Node(tree).ScrollOffset.Y + 320 - (400 * RowHeight)) < 1);
		tree.CollapseAll();
		Settle(app, window);
		check("the end of a shorter tree is in reach", Math.Abs(Node(tree).ScrollOffset.Y + 320 - (300 * RowHeight)) < 1);
		Close(app, window);
	}

	static void Memory(HeadlessApp app, Action<string, bool> check)
	{
		var folders = new ObservableCollection<Folder> { new("A", new Folder("A1")) };
		// The last closed window may stay until the next one: two of three must be gone.
		WeakReference[] closed = [ShowAndClose(folders), ShowAndClose(folders), ShowAndClose(folders)];
		for (var i = 0; i < 10 && closed.Count(r => r.IsAlive) > 1; i++)
		{
			var watch = System.Diagnostics.Stopwatch.StartNew();
			app.WaitUntil(() => watch.ElapsedMilliseconds > 100);
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();
		}
		check("a closed tree goes though its items stay", closed.Count(r => r.IsAlive) <= 1);
	}

	// Its own frame: no local keeps the tree alive. Its own HeadlessApp: one holds the windows it showed until it is disposed.
	[MethodImpl(MethodImplOptions.NoInlining)]
	static WeakReference ShowAndClose(ObservableCollection<Folder> folders)
	{
		using var app = HeadlessApp.Start(Program.CreateMauiApp);
		var (window, tree) = Show(app, t =>
		{
			t.TextBinding = new Binding(nameof(Folder.Name));
			t.ChildrenBinding = new Binding(nameof(Folder.Children));
			t.ItemTemplate = new DataTemplate(() => new Label());
			t.ItemsSource = folders;
		}, sample: false);
		tree.ExpandAll();
		Settle(app, window);
		return new WeakReference(tree);
	}
}
