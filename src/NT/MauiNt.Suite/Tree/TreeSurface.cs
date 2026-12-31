// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;
using Microsoft.Maui.Platform.MauiGraphics;
using Microsoft.Maui.Platform.MauiGraphics.Controls;

namespace MauiNt.Suite;

/// <summary>What a <see cref="TreeView"/> shows: it scrolls, and draws only the rows in view.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed partial class TreeSurface : MgScrollView
{
	const double MaximumNaturalHeight = 800;

	sealed class Hosted
	{
		internal required View View;
		internal required MgView Node;
		internal required DataTemplate Template;
		internal required EventHandler Resized;
		internal TreeNode? Row;
	}

	readonly TreeView _tree;
	readonly Dictionary<TreeNode, Hosted> _hosted = new(ReferenceEqualityComparer.Instance);
	readonly Dictionary<DataTemplate, List<Hosted>> _pool = [];
	readonly Action _iconLoaded;
	(TreeNode Node, double Offset)? _place;
	bool _updateQueued;
	bool _updating;
	bool _connected;

	internal TreeSurface(TreeView tree)
	{
		_tree = tree;
		_iconLoaded = Invalidate;
		IsFocusable = true;
		HandlesInput = true;
		Semantics.Role = MgSemanticRole.List;
		Scrolled += (_, _) => OnScrolled();
	}

	internal void Connect()
	{
		_connected = true;
		MgAccessibilitySettings.Changed += SettingsChanged;
		QueueUpdate();
	}

	internal void Disconnect()
	{
		EndEdit(cancel: true);
		_connected = false;
		MgAccessibilitySettings.Changed -= SettingsChanged;
		EndDrag();
		ReleaseViews();
	}

	void SettingsChanged(object? sender, EventArgs e) => _tree.InvalidateSize();

	// ── Sizes ─

	internal double TextSize => _tree.FontSize > 0 ? _tree.FontSize : MauiNt.Modern.ModernTheme.FontSize;

	internal double RowHeight
	{
		get
		{
			if (_tree.ItemHeight > 0)
				return _tree.ItemHeight;
			var isTouch = DeviceInfo.Idiom == DeviceIdiom.Phone || DeviceInfo.Idiom == DeviceIdiom.Tablet;
			return Math.Max(isTouch ? 44 : 32, Math.Ceiling(MgAccessibilitySettings.ScaleFontSize(TextSize) * 1.4) + 8);
		}
	}

	public override Size ContentSize => new(Width, _tree.Rows.Count * RowHeight);

	/// <summary>All rows, up to a height at which scrolling here is better than in what is around it.</summary>
	public override Size Measure(double widthConstraint, double heightConstraint)
	{
		var width = double.IsInfinity(widthConstraint) ? 240 : Math.Min(widthConstraint, 240);
		var height = Math.Max(RowHeight, Math.Min(_tree.Rows.Count * RowHeight, MaximumNaturalHeight));
		return new Size(width, Math.Min(height, heightConstraint));
	}

	/// <summary>The rows in view: the first one and the one after the last.</summary>
	(int First, int End) InView
	{
		get
		{
			var height = RowHeight;
			var count = _tree.Rows.Count;
			var first = Math.Clamp((int)(ScrollOffset.Y / height), 0, count);
			return (first, Math.Clamp((int)Math.Ceiling((ScrollOffset.Y + Height) / height), first, count));
		}
	}

	internal double TopOf(TreeNode node) => (node.Row * RowHeight) - ScrollOffset.Y;

	internal TreeNode? NodeAt(double y)
	{
		var row = (int)Math.Floor((y + ScrollOffset.Y) / RowHeight);
		return row >= 0 && row < _tree.Rows.Count ? _tree.Rows[row] : null;
	}

	// ── Following the tree ─

	/// <summary>Rows came or went. What the user looks at stays where it is.</summary>
	internal void RowsChanged()
	{
		if (!_connected)
			return;
		QueueUpdate();
	}

	/// <summary>Something looks different.</summary>
	internal void Update() => QueueUpdate();

	void QueueUpdate()
	{
		Invalidate();
		if (_updateQueued || !_connected)
			return;
		_updateQueued = true;
		_tree.Dispatcher.Dispatch(() =>
		{
			_updateQueued = false;
			if (_connected)
				UpdateNow();
		});
	}

	int _measuredRows = -1;

	void UpdateNow()
	{
		if (_updating)
			return;
		_updating = true;
		try
		{
			var rows = _tree.Rows;
			// The node at the top stays there when others come or go above it.
			if (_place is { } place && ScrollOffset.Y > 0 && _tree.IsRow(place.Node) && Math.Abs((place.Node.Row * RowHeight) + place.Offset - ScrollOffset.Y) > 0.01)
				ScrollTo(0, (place.Node.Row * RowHeight) + place.Offset, false);
			else
				Clamp();
			if (rows.Count != _measuredRows)
			{
				_measuredRows = rows.Count;
				if (Height < MaximumNaturalHeight || rows.Count * RowHeight < Height)
					((IView)_tree).InvalidateMeasure();
			}
			NotePlace();
			UpdateViews();
			UpdateEditor();
		}
		finally
		{
			_updating = false;
		}
		Invalidate();
	}

	void NotePlace()
	{
		var first = InView.First;
		_place = first < _tree.Rows.Count ? (_tree.Rows[first], ScrollOffset.Y - (first * RowHeight)) : null;
	}

	void OnScrolled()
	{
		if (_updating)
			return;
		NotePlace();
		_updating = true;
		try
		{
			UpdateViews();
			UpdateEditor();
		}
		finally
		{
			_updating = false;
		}
		if (_dragging)
			MoveDrag(_dragPosition);
	}

	protected override void OnSizeChanged()
	{
		base.OnSizeChanged();
		QueueUpdate();
		if (_connected && !_updating)
			OnScrolled();
	}

	protected override void OnThemeChanged()
	{
		base.OnThemeChanged();
		_texts.Clear();
		QueueUpdate();
	}

	/// <summary>Scrolls just so far that a node is in view.</summary>
	internal void Reveal(TreeNode node, bool animate)
	{
		if (!_tree.IsRow(node) || Height <= 0)
			return;
		// The change that makes it a row may still wait: the place at the top isn't kept then.
		_place = null;
		var (top, height) = (node.Row * RowHeight, RowHeight);
		if (top < ScrollOffset.Y || height > Height)
			ScrollTo(0, top, animate);
		else if (top + height > ScrollOffset.Y + Height)
			ScrollTo(0, top + height - Height, animate);
		else
			NotePlace();
	}

	// ── The views of ItemTemplate ─

	internal void TemplateChanged()
	{
		ReleaseViews();
		QueueUpdate();
	}

	void ReleaseViews()
	{
		foreach (var hosted in _hosted.Values.Concat(_pool.Values.SelectMany(p => p)).ToList())
		{
			Remove(hosted.Node);
			((VisualElement)hosted.View).MeasureInvalidated -= hosted.Resized;
			_tree.RemoveLogicalChild(hosted.View);
			hosted.View.DisconnectHandlers();
		}
		_hosted.Clear();
		_pool.Clear();
	}

	void UpdateViews()
	{
		if (_tree.ItemTemplate is not { } template || _tree.Handler?.MauiContext is not { } context || Width <= 0)
			return;
		var (first, end) = InView;
		var shown = new HashSet<TreeNode>(_tree.Rows.GetRange(first, end - first), ReferenceEqualityComparer.Instance);
		foreach (var (node, hosted) in _hosted.Where(h => !shown.Contains(h.Key)).ToList())
		{
			_hosted.Remove(node);
			Remove(hosted.Node);
			hosted.Row = null;
			if (!_pool.TryGetValue(hosted.Template, out var pool))
				_pool[hosted.Template] = pool = [];
			pool.Add(hosted);
		}
		foreach (var node in shown)
		{
			if (!_hosted.TryGetValue(node, out var hosted))
			{
				var item = node.Item ?? node;
				var chosen = template is DataTemplateSelector selector ? selector.SelectTemplate(item, _tree) : template;
				hosted = Host(chosen, item, context);
				if (hosted is null)
					continue;
				hosted.Row = node;
				_hosted[node] = hosted;
				Add(hosted.Node);
			}
			Place(hosted, node);
		}
	}

	Hosted? Host(DataTemplate template, object item, IMauiContext context)
	{
		if (_pool.TryGetValue(template, out var pool) && pool.Count > 0)
		{
			var again = pool[^1];
			pool.RemoveAt(pool.Count - 1);
			again.View.BindingContext = item;
			return again;
		}
		if (template.CreateContent() is not View view)
			return null;
		view.BindingContext = item;
		_tree.AddLogicalChild(view);
		var hosted = new Hosted { View = view, Node = (MgView)view.ToPlatform(context), Template = template, Resized = (_, _) => QueueUpdate() };
		view.MeasureInvalidated += hosted.Resized;
		return hosted;
	}

	void Place(Hosted hosted, TreeNode node)
	{
		var parts = PartsOf(node);
		var width = Math.Max(0, parts.End - parts.Content);
		var height = RowHeight;
		((IView)hosted.View).Measure(width, height);
		((IView)hosted.View).Arrange(new Rect(IsRightToLeft ? Width - parts.End : parts.Content, node.Row * height, width, height));
		hosted.Node.IsEnabled = node.IsEnabled && hosted.View.IsEnabled;
		// The row says what a view without anything to use shows.
		hosted.Node.Semantics.IsExcluded = !HasInput(hosted.Node);
		var state = node.Selected ? VisualStateManager.CommonStates.Selected : VisualStateManager.CommonStates.Normal;
		VisualStateManager.GoToState(hosted.View, state);
	}

	static bool HasInput(MgView view) => view.IsFocusable || view.Children.Any(HasInput);

	// ── Changing a text ─

	Entry? _editor;
	MgView? _editorNode;
	TreeNode? _edited;

	internal bool IsEditing => _editor is not null;

	internal bool BeginEdit(TreeNode node)
	{
		if (_tree.Handler?.MauiContext is not { } context || !_tree.IsRow(node))
			return false;
		EndEdit(cancel: false);
		_edited = node;
		_editor = new Entry
		{
			Text = node.Text,
			FontSize = TextSize,
			FontFamily = _tree.FontFamily,
			ReturnType = ReturnType.Done,
			MinimumHeightRequest = 0,
			AutomationId = "TreeViewLabelEditor",
		};
		SemanticProperties.SetDescription(_editor, SuiteText.Format("Edit", node.Text));
		_tree.AddLogicalChild(_editor);
		_editorNode = (MgView)_editor.ToPlatform(context);
		_editorNode.ZIndex = 1;
		_editorNode.KeyDown += OnEditorKey;
		_editorNode.FocusChanged += OnEditorFocus;
		Add(_editorNode);
		UpdateEditor();
		_editor.Focus();
		_editor.CursorPosition = 0;
		_editor.SelectionLength = node.Text.Length;
		Invalidate();
		return true;
	}

	void UpdateEditor()
	{
		if (_editor is null || _edited is null)
			return;
		if (!_tree.IsRow(_edited))
		{
			EndEdit(cancel: true);
			return;
		}
		var parts = PartsOf(_edited);
		var x = parts.Text - 8;
		var width = Math.Max(60, Math.Min(parts.End - x, 360));
		var height = RowHeight - 2;
		((IView)_editor).Measure(width, height);
		((IView)_editor).Arrange(new Rect(IsRightToLeft ? Width - x - width : x, (_edited.Row * RowHeight) + 1, width, height));
	}

	void OnEditorKey(object? sender, MgKeyEventArgs e)
	{
		if (e.Key is not ("Enter" or "Escape" or "Tab"))
			return;
		e.Handled = true;
		EndEdit(cancel: e.Key == "Escape");
		Root?.Focus(this);
	}

	void OnEditorFocus(object? sender, bool focused)
	{
		// (not while the focus is on its way)
		if (!focused && _editor is { } editor)
			_tree.Dispatcher.Dispatch(() =>
			{
				if (_editor == editor)
					EndEdit(cancel: false);
			});
	}

	internal void EndEdit(bool cancel)
	{
		if (_editor is not { } editor || _editorNode is not { } view || _edited is not { } node)
			return;
		(_editor, _editorNode, _edited) = (null, null, null);
		view.KeyDown -= OnEditorKey;
		view.FocusChanged -= OnEditorFocus;
		var hadFocus = view.IsFocused;
		var text = editor.Text ?? "";
		Remove(view);
		_tree.RemoveLogicalChild(editor);
		editor.DisconnectHandlers();
		if (hadFocus && Root is { } root)
			root.Focus(this);
		if (!cancel)
			_tree.Rename(node, text);
		Invalidate();
	}
}
