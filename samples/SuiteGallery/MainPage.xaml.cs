using System.Collections.ObjectModel;
using MauiNt.Suite;

namespace SuiteGallery;

/// <summary>A folder or a file of a project: what the first tree shows, renames and moves.</summary>
public sealed class ProjectItem(string name, params ProjectItem[] items)
{
	const string FolderIcon = "M4 6a2 2 0 0 1 2-2h4l2 2h6a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2z";
	const string FileIcon = "M6 3h8l5 5v12a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1zM13 3v6h6";

	public string Name { get; set; } = name;

	public bool IsOpen { get; set; } = items.Length > 0;

	public ObservableCollection<ProjectItem> Items { get; } = [.. items];

	public string Icon => Name.Contains('.', StringComparison.Ordinal) ? FileIcon : FolderIcon;
}

/// <summary>A folder or a file of the disk.</summary>
public sealed record Folder(string Path, string Name, bool IsFile, string Size);

public partial class MainPage : ContentPage
{
	public ObservableCollection<ProjectItem> Items { get; } =
	[
		new("Website",
			new("Pages", new ProjectItem("Home.xaml"), new ProjectItem("About.xaml"), new ProjectItem("Contact.xaml")),
			new("Images", new ProjectItem("Logo.svg"), new ProjectItem("Header.png")),
			new("App.xaml")),
		new("Service", new ProjectItem("Orders.cs"), new ProjectItem("Customers.cs")),
		new("Tests", new ProjectItem("OrderTests.cs")),
	];

	public MainPage()
	{
		InitializeComponent();
		BindingContext = this;
		Folders.LoadChildren = async (node, cancel) =>
		{
			var path = ((Folder)node.Item!).Path;
			return await Task.Run(() => Read(path), cancel);
		};
		Folders.LoadFailed += (_, e) => Status.Text = e.Exception.Message;
		Folders.ItemsSource = Read(AppContext.BaseDirectory);
	}

	static List<Folder> Read(string path) =>
	[
		.. new DirectoryInfo(path).EnumerateDirectories().OrderBy(d => d.Name).Select(d => new Folder(d.FullName, d.Name, false, "")),
		.. new DirectoryInfo(path).EnumerateFiles().OrderBy(f => f.Name).Select(f => new Folder(f.FullName, f.Name, true, $"{(f.Length + 1023) / 1024:N0} KB")),
	];

	void OnSelected(object? sender, TreeSelectionChangedEventArgs e) => Status.Text = Project.SelectedNodes.Count == 0 ? "" : "Selected: " + string.Join(", ", Project.SelectedNodes);

	void OnChecked(object? sender, TreeNodeEventArgs e) => Status.Text = "Checked: " + string.Join(", ", Features.GetCheckedNodes().Where(n => !n.HasChildren));

	void OnCollapse(object? sender, EventArgs e) => Folders.CollapseAll();
}
