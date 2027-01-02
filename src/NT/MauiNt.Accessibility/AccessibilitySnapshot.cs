// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Globalization;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Accessibility;

/// <summary>
/// The accessibility trees of the application's windows at one moment, as a bridge reads them: the UI thread takes it
/// from each window's <see cref="MgSemanticsMonitor"/>, and the platform's thread answers from it without touching MAUI.
/// </summary>
internal sealed class AccessibilitySnapshot(Dictionary<string, AccessibleNode> nodes, List<string> windows, string? focused)
{
	public static AccessibilitySnapshot Empty { get; } = new([], [], null);

	public Dictionary<string, AccessibleNode> Nodes { get; } = nodes;

	/// <summary>The ids of the window nodes, oldest first: the children of the application.</summary>
	public List<string> Windows { get; } = windows;

	/// <summary>The id of the node with the keyboard focus, or null.</summary>
	public string? Focused { get; } = focused;

	public AccessibleNode? Get(string? id) => id is null ? null : Nodes.GetValueOrDefault(id);
}

/// <summary>A window, or one item of its accessibility tree. Bounds are screen device pixels.</summary>
internal sealed class AccessibleNode
{
	/// <summary>The id in the platform's tree: letters, digits and underscores (a D-Bus path element).</summary>
	public required string Id { get; init; }

	/// <summary>The parent's id; null for windows (their parent is the application).</summary>
	public string? ParentId { get; init; }

	public required AccessibleWindow Window { get; init; }

	/// <summary>The item in the drawn scene's tree; null for a window.</summary>
	public MgSemanticNode? Item { get; init; }

	public List<string> Children { get; } = [];

	public required string Name { get; init; }

	public string Description { get; init; } = "";

	public Rect Bounds { get; init; }

	/// <summary>The text of a field, label or picker; null for a node without text. A password's is bullets.</summary>
	public string? Text { get; init; }

	/// <summary>The window is the application's active one.</summary>
	public bool IsActive { get; init; }

	public bool IsWindow => Item is null;

	public bool IsShown => Item is not { IsOffscreen: true };

	public bool CanSetText => Item is { } item && item.Capabilities.HasFlag(MgSemanticCapabilities.SetText);

	/// <summary>A container whose children can be selected.</summary>
	public bool HasSelection => Item is { Role: MgSemanticRole.TabList } or { Collection.SelectionMode: not MgSemanticSelectionMode.None };

	public bool IsMultipleSelection => Item?.Collection?.SelectionMode == MgSemanticSelectionMode.Multiple;

	/// <summary>The size of a grid.</summary>
	public (int Rows, int Columns)? Table => Item is { Role: MgSemanticRole.Grid, Collection: { } c } ? (c.RowCount, c.ColumnCount) : null;

	/// <summary>The place of a grid's cell.</summary>
	public MgSemanticCollectionItem? Cell => Item is { Role: MgSemanticRole.Cell, CollectionItem: { Row: >= 0, Column: >= 0 } cell } ? cell : null;
}

/// <summary>An open window and what the bridge keeps for it (UI thread).</summary>
internal sealed class AccessibleWindow : IDisposable
{
	static int s_nextId;

	readonly Action _changed;

	public AccessibleWindow(IWindow window, MgRoot root, MgSemanticsOptions options, Action changed)
	{
		Id = "w" + (++s_nextId).ToString(CultureInfo.InvariantCulture);
		Window = window;
		Root = root;
		Monitor = new MgSemanticsMonitor(root, options with { Delay = TimeSpan.FromMilliseconds(80) });
		_changed = changed;
		root.LayoutUpdated += OnSceneChanged;
		root.FrameRendered += OnSceneChanged;
		if (window is INotifyPropertyChanged properties)
			properties.PropertyChanged += OnPropertyChanged;
	}

	public string Id { get; }

	public IWindow Window { get; }

	public MgRoot Root { get; }

	public MgSemanticsMonitor Monitor { get; }

	/// <summary>The scene changed since the last snapshot.</summary>
	public bool IsStale { get; set; } = true;

	void OnSceneChanged(object? sender, EventArgs e) => IsStale = true;

	void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(IWindow.Title))
			_changed();
	}

	public void Dispose()
	{
		Root.LayoutUpdated -= OnSceneChanged;
		Root.FrameRendered -= OnSceneChanged;
		if (Window is INotifyPropertyChanged properties)
			properties.PropertyChanged -= OnPropertyChanged;
		Monitor.Dispose();
	}
}

/// <summary>Takes snapshots of the open windows (UI thread).</summary>
internal static class SnapshotBuilder
{
	/// <summary>The platform id of an item: a virtual part's "12.3" becomes "12_3".</summary>
	public static string NodeId(string semanticId) => semanticId.Replace('.', '_');

	public static AccessibilitySnapshot Build(IEnumerable<AccessibleWindow> windows, IWindow? active)
	{
		var nodes = new Dictionary<string, AccessibleNode>();
		var ids = new List<string>();
		string? focused = null;
		foreach (var window in windows)
		{
			window.IsStale = false;
			var scale = window.Root.Host.Scale;
			var frame = window.Root.Host is IMgPositionedWindowHost positioned ? positioned.WindowFrame : new Rect(Point.Zero, window.Root.Host.Size);
			var top = new AccessibleNode
			{
				Id = window.Id,
				Window = window,
				Name = window.Window.Title ?? "",
				Bounds = Scaled(frame, scale),
				IsActive = window.Window == active,
			};
			nodes[top.Id] = top;
			ids.Add(top.Id);
			// Parents come before what they hold.
			foreach (var item in window.Monitor.Nodes)
			{
				var parent = item.ParentId is { } parentId && nodes.TryGetValue(NodeId(parentId), out var found) ? found : top;
				var node = new AccessibleNode
				{
					Id = NodeId(item.Id),
					ParentId = parent.Id,
					Window = window,
					Item = item,
					Name = item.Label,
					Description = string.Join(". ", new[] { item.Hint, item.ErrorText }.Where(t => !string.IsNullOrEmpty(t))),
					Bounds = Scaled(item.Bounds.Offset(frame.X, frame.Y), scale),
					Text = TextOf(item),
				};
				nodes[node.Id] = node;
				parent.Children.Add(node.Id);
				if (item.IsFocused && top.IsActive)
					focused = node.Id;
			}
		}
		return new AccessibilitySnapshot(nodes, ids, focused);
	}

	static string? TextOf(MgSemanticNode item) => item.Role switch
	{
		MgSemanticRole.TextField when item.IsPassword => new string('•', item.TextLength),
		MgSemanticRole.TextField => item.Value ?? "",
		MgSemanticRole.ComboBox => item.Value ?? "",
		MgSemanticRole.Text or MgSemanticRole.Header or MgSemanticRole.Link => item.Label,
		_ => null,
	};

	static Rect Scaled(Rect r, double scale) => new(r.X * scale, r.Y * scale, r.Width * scale, r.Height * scale);
}
