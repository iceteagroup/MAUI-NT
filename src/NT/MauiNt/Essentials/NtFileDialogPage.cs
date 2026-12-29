using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using MauiNt.Platform.Dialogs;
using MauiApplication = Microsoft.Maui.Controls.Application;

namespace MauiNt.Essentials;

/// <summary>
/// MAUI NT's own file dialog, drawn with MAUI's controls in a modal page (so it takes the application's theme and
/// works on every backend): a folder bar with Up, the user's places, the folder's entries (folders first), the file
/// types, a file name for saving, and Cancel and Open (or Save). Used when the platform has no file dialog of its own
/// (a Linux desktop without the XDG portal, the headless backend without a test answer).
/// </summary>
sealed class NtFileDialogPage : ContentPage
{
	readonly PlatformFileDialogRequest _request;
	readonly TaskCompletionSource<IReadOnlyList<string>> _done = new();
	readonly Entry _folderEntry = new() { AutomationId = "FileDialogFolder" };
	readonly CollectionView _list;
	readonly Picker _types = new() { AutomationId = "FileDialogTypes", MinimumWidthRequest = 180 };
	readonly Entry _name = new() { AutomationId = "FileDialogName", Placeholder = "File name" };
	readonly Button _accept;
	string _folder;

	const double NarrowWidth = 560;

	sealed record Item(string Path, string Name, bool IsFolder, string Detail)
	{
		public string Glyph => IsFolder ? "📁" : "📄";
	}

	NtFileDialogPage(PlatformFileDialogRequest request)
	{
		_request = request;
		Title = string.IsNullOrEmpty(request.Title) ? request.Kind switch
		{
			PlatformFileDialogKind.Save => "Save",
			PlatformFileDialogKind.Folder => "Choose a folder",
			_ => "Open",
		} : request.Title;
		_folder = Directory.Exists(request.StartDirectory) ? request.StartDirectory : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		if (string.IsNullOrEmpty(_folder) || !Directory.Exists(_folder))
			_folder = Directory.GetCurrentDirectory();

		_list = new CollectionView
		{
			AutomationId = "FileDialogList",
			SelectionMode = request.Multiselect ? SelectionMode.Multiple : SelectionMode.Single,
			ItemTemplate = new DataTemplate(() =>
			{
				var glyph = new Label { WidthRequest = 28, VerticalOptions = LayoutOptions.Center };
				glyph.SetBinding(Label.TextProperty, nameof(Item.Glyph));
				var name = new Label { VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.TailTruncation };
				name.SetBinding(Label.TextProperty, nameof(Item.Name));
				var detail = new Label { VerticalOptions = LayoutOptions.Center, Opacity = 0.6, FontSize = 12, HorizontalTextAlignment = TextAlignment.End };
				detail.SetBinding(Label.TextProperty, nameof(Item.Detail));
				var row = new Grid { Padding = new Thickness(10, 6), ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)], ColumnSpacing = 4 };
				row.Add(glyph, 0);
				row.Add(name, 1);
				row.Add(detail, 2);
				var open = new TapGestureRecognizer { NumberOfTapsRequired = 2 };
				open.Tapped += (s, _) => { if ((s as BindableObject)?.BindingContext is Item item) Activate(item); };
				row.GestureRecognizers.Add(open);
				return row;
			}),
		};
		_list.SelectionChanged += (_, e) =>
		{
			if (_request.Kind == PlatformFileDialogKind.Save && e.CurrentSelection.FirstOrDefault() is Item { IsFolder: false } file)
				_name.Text = file.Name;
			UpdateAccept();
		};

		foreach (var filter in request.Filters)
			_types.Items.Add(filter.Name);
		_types.IsVisible = request.Filters.Count > 0 && request.Kind != PlatformFileDialogKind.Folder;
		if (_types.Items.Count > 0)
			_types.SelectedIndex = Math.Clamp(request.FilterIndex, 1, _types.Items.Count) - 1;
		_types.SelectedIndexChanged += (_, _) => Load();

		_name.IsVisible = request.Kind == PlatformFileDialogKind.Save;
		_name.Text = request.ProposedName;
		_name.TextChanged += (_, _) => UpdateAccept();
		_name.Completed += (_, _) => Accept();

		_folderEntry.Completed += (_, _) =>
		{
			if (Directory.Exists(_folderEntry.Text))
				Navigate(_folderEntry.Text!);
		};

		var up = new Button { Text = "↑", AutomationId = "FileDialogUp", WidthRequest = 44 };
		up.Clicked += (_, _) =>
		{
			if (Directory.GetParent(_folder) is { } parent)
				Navigate(parent.FullName);
		};

		var cancel = new Button { Text = "Cancel", AutomationId = "FileDialogCancel" };
		cancel.Clicked += (_, _) => Finish([]);
		_accept = new Button
		{
			Text = request.Kind switch { PlatformFileDialogKind.Save => "Save", PlatformFileDialogKind.Folder => "Choose", _ => "Open" },
			AutomationId = "FileDialogAccept",
		};
		_accept.Clicked += (_, _) => Accept();

		var places = new StackLayout { Spacing = 2 };
		foreach (var (label, path) in Places())
		{
			var place = new Button { Text = label, HorizontalOptions = LayoutOptions.Fill, BackgroundColor = Colors.Transparent };
			place.SetDynamicResource(Button.TextColorProperty, "TextColor");
			place.Clicked += (_, _) => Navigate(path);
			places.Add(place);
		}

		var title = new Label { Text = Title, FontSize = 18, FontAttributes = FontAttributes.Bold };
		var bar = new Grid { ColumnSpacing = 8, ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
		bar.Add(up, 0);
		bar.Add(_folderEntry, 1);
		var body = new Grid { ColumnSpacing = 12, RowSpacing = 8, RowDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
		var placesView = new ScrollView { Content = places };
		body.Add(placesView);
		body.Add(_list);
		var bottom = new Grid { ColumnSpacing = 8, RowSpacing = 8, RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto)], ColumnDefinitions = [new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Auto)] };
		bottom.Add(_name);
		bottom.Add(_types, 1, 1);
		bottom.Add(cancel, 2, 1);
		bottom.Add(_accept, 3, 1);

		// In a window as narrow as a phone the places are a row over the list, and the name has a line of its own: beside them neither had room for a name.
		bool? narrow = null;
		void Arrange()
		{
			if (Width <= 0 || narrow == Width < NarrowWidth)
				return;
			narrow = Width < NarrowWidth;
			places.Orientation = narrow.Value ? StackOrientation.Horizontal : StackOrientation.Vertical;
			places.WidthRequest = narrow.Value ? -1 : 170;
			placesView.Orientation = narrow.Value ? ScrollOrientation.Horizontal : ScrollOrientation.Vertical;
			Place(placesView, 0, 0, columns: narrow.Value ? 2 : 1, rows: narrow.Value ? 1 : 2);
			Place(_list, narrow.Value ? 1 : 0, narrow.Value ? 0 : 1, columns: narrow.Value ? 2 : 1, rows: narrow.Value ? 1 : 2);
			Place(_name, narrow.Value ? 0 : 1, 0, columns: narrow.Value ? 4 : 1);
		}

		static void Place(View view, int row, int column, int columns = 1, int rows = 1)
		{
			Grid.SetRow(view, row);
			Grid.SetColumn(view, column);
			Grid.SetColumnSpan(view, columns);
			Grid.SetRowSpan(view, rows);
		}

		SizeChanged += (_, _) => Arrange();

		var layout = new Grid
		{
			Padding = 16,
			RowSpacing = 12,
			RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)],
		};
		layout.Add(title, 0, 0);
		layout.Add(bar, 0, 1);
		layout.Add(body, 0, 2);
		layout.Add(bottom, 0, 3);
		Content = layout;
		Load();
	}

	/// <summary>Shows the dialog over the application's window and returns the chosen paths (none when cancelled).</summary>
	internal static async Task<IReadOnlyList<string>> ShowAsync(PlatformFileDialogRequest request)
	{
		var window = MauiApplication.Current?.Windows.LastOrDefault();
		var navigation = (window?.Page?.Navigation) ?? throw NtEssentials.NotSupported("A file dialog without a window");
		var page = new NtFileDialogPage(request);
		await navigation.PushModalAsync(page, animated: false).ConfigureAwait(true);
		return await page._done.Task.ConfigureAwait(true);
	}

	protected override bool OnBackButtonPressed()
	{
		Finish([]);
		return true;
	}

	static IEnumerable<(string Label, string Path)> Places()
	{
		var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		if (Directory.Exists(home))
		{
			yield return ("Home", home);
			foreach (var name in new[] { "Desktop", "Documents", "Downloads", "Pictures", "Music", "Videos" })
			{
				var path = Path.Combine(home, name);
				if (Directory.Exists(path))
					yield return (name, path);
			}
		}
		foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Network).Take(6))
		{
			if (OperatingSystem.IsWindows() || drive.Name == "/" || drive.Name.StartsWith("/media", StringComparison.Ordinal) || drive.Name.StartsWith("/mnt", StringComparison.Ordinal) || drive.Name.StartsWith("/Volumes", StringComparison.Ordinal))
				yield return (drive.Name == "/" ? "Computer" : drive.Name, drive.RootDirectory.FullName);
		}
	}

	void Navigate(string folder)
	{
		_folder = folder;
		Load();
	}

	void Load()
	{
		_folderEntry.Text = _folder;
		var filter = _types.SelectedIndex >= 0 && _types.SelectedIndex < _request.Filters.Count ? _request.Filters[_types.SelectedIndex] : null;
		var items = new List<Item>();
		try
		{
			var info = new DirectoryInfo(_folder);
			foreach (var folder in info.EnumerateDirectories().Where(Visible).OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase))
				items.Add(new Item(folder.FullName, folder.Name, true, "Folder"));
			if (_request.Kind != PlatformFileDialogKind.Folder)
			{
				foreach (var file in info.EnumerateFiles().Where(Visible).Where(f => filter is null || filter.Matches(f.Name)).OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase))
					items.Add(new Item(file.FullName, file.Name, false, Size(file.Length)));
			}
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
		}
		_list.SelectedItems?.Clear();
		_list.SelectedItem = null;
		_list.ItemsSource = items;
		UpdateAccept();
	}

	bool Visible(FileSystemInfo info) => _request.ShowHiddenItems || (!info.Name.StartsWith('.') && !info.Attributes.HasFlag(FileAttributes.Hidden));

	static string Size(long bytes) => bytes switch
	{
		< 1024 => $"{bytes} B",
		< 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
		< 1024L * 1024 * 1024 => $"{bytes / (1024.0 * 1024):0.#} MB",
		_ => $"{bytes / (1024.0 * 1024 * 1024):0.#} GB",
	};

	IEnumerable<Item> Selected => _request.Multiselect
		? _list.SelectedItems?.OfType<Item>() ?? []
		: _list.SelectedItem is Item item ? [item] : [];

	void UpdateAccept() => _accept.IsEnabled = _request.Kind switch
	{
		PlatformFileDialogKind.Save => !string.IsNullOrWhiteSpace(_name.Text),
		PlatformFileDialogKind.Folder => true,
		_ => Selected.Any(),
	};

	void Activate(Item item)
	{
		if (item.IsFolder)
			Navigate(item.Path);
		else if (_request.Kind == PlatformFileDialogKind.Open)
			Finish([item.Path]);
	}

	async void Accept()
	{
		switch (_request.Kind)
		{
			case PlatformFileDialogKind.Folder:
				Finish([Selected.FirstOrDefault(i => i.IsFolder)?.Path ?? _folder]);
				return;
			case PlatformFileDialogKind.Save:
				var name = _name.Text?.Trim();
				if (string.IsNullOrEmpty(name))
					return;
				if (Path.GetExtension(name).Length == 0 && _request.DefaultExtension.Length > 0)
					name += "." + _request.DefaultExtension.TrimStart('.');
				var path = Path.Combine(_folder, name);
				if (_request.OverwritePrompt && File.Exists(path)
					&& !await DisplayAlertAsync("Replace file", $"{name} already exists. Do you want to replace it?", "Replace", "Cancel"))
					return;
				Finish([path]);
				return;
			default:
				var selected = Selected.ToList();
				if (selected.Count == 1 && selected[0].IsFolder)
				{
					Navigate(selected[0].Path);
					return;
				}
				var files = selected.Where(i => !i.IsFolder).Select(i => i.Path).ToList();
				if (files.Count > 0)
					Finish(files);
				return;
		}
	}

	async void Finish(IReadOnlyList<string> paths)
	{
		if (_done.Task.IsCompleted)
			return;
		try
		{
			await Navigation.PopModalAsync(animated: false);
		}
		finally
		{
			_done.TrySetResult(paths);
		}
	}
}
