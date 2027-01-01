// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Suite;

// The views of template columns and headers, the editor, and which items are in view.
public sealed partial class TreeDataGridSurface
{
	sealed class Hosted
	{
		internal required View View;
		internal required MgView Node;
		internal required EventHandler Resized;
		internal DataTemplate? Template;
		internal TreeDataGridRow? Row;
	}

	/// <summary>The part of a view that isn't below the headers or frozen columns.</summary>
	sealed class Seen(Rect part) : IShape
	{
		internal Rect Part => part;

		public PathF PathForBounds(Rect bounds)
		{
			var path = new PathF();
			path.AppendRectangle(part);
			return path;
		}
	}

	readonly Dictionary<(TreeDataGridRow Row, TreeDataGridColumn Column), Hosted> _cells = [];
	readonly Dictionary<(TreeDataGridColumn Column, DataTemplate Template), List<Hosted>> _spare = [];
	readonly Dictionary<TreeDataGridColumn, Hosted> _headers = [];

	// ── Rows in view ─

	/// <summary>Follows the items in view, and gives their template cells views.</summary>
	void Realize()
	{
		HashSet<TreeDataGridRow> now = [];
		for (var i = _firstRow; i <= _lastRow && i < _rows.Count; i++)
			now.Add(_rows[i]);
		foreach (var row in _inView.Keys.Where(r => !now.Contains(r)).ToList())
			LeaveView(row);
		// The views that aren't needed go first, so that they are used for the others.
		var part = ScrolledPart(0, 1);
		var templates = Columns.OfType<TreeDataGridTemplateColumn>()
			.Where(c => c.Template is not null && (((ITreeDataGridViewColumn)c).IsFrozen || ColumnBounds(c, 0, 1).IntersectsWith(part))).ToList();
		foreach (var key in _cells.Keys.Where(k => !now.Contains(k.Row) || !templates.Contains(k.Column)).ToList())
			Release(key.Row, key.Column);
		List<string[]>? paths = null;
		foreach (var row in now)
		{
			if (!_inView.ContainsKey(row))
			{
				paths ??= [.. Columns.Select(c => c.Definition.Accessor?.Segments ?? []).Where(p => p.Length > 0)];
				_inView[row] = new TreeDataGridItemWatch(row, paths, all: true, static (source, changed, property) => source.RowContentChanged(changed, property));
				_grid.OnRowPrepared(row);
			}
			foreach (var column in templates)
			{
				if (_stale.Contains(row) && column.Template is DataTemplateSelector && _cells.TryGetValue((row, column), out var had) && had.Template != Choose(column, row))
					Release(row, column);
				if (HostOf(row, column) is { } hosted)
					Place(hosted, row, column);
			}
		}
		_stale.Clear();
		foreach (var column in Columns)
		{
			if (HeaderOf(column) is { } header)
				PlaceHeader(header, column);
		}
	}

	void LeaveView(TreeDataGridRow row)
	{
		if (!_inView.Remove(row, out var watch))
			return;
		watch.End();
		_grid.OnRowClearing(row);
	}

	void EndWatches()
	{
		foreach (var row in _inView.Keys.ToList())
			LeaveView(row);
	}

	// ── The views of cells ─

	DataTemplate? Choose(TreeDataGridTemplateColumn column, TreeDataGridRow row) => column.Template is DataTemplateSelector selector ? selector.SelectTemplate(row.Item, _grid) : column.Template;

	Hosted? HostOf(TreeDataGridRow row, TreeDataGridTemplateColumn column)
	{
		if (_cells.TryGetValue((row, column), out var hosted))
			return hosted;
		if (Choose(column, row) is not { } template)
			return null;
		if (_spare.TryGetValue((column, template), out var spare) && spare.Count > 0)
		{
			hosted = spare[^1];
			spare.RemoveAt(spare.Count - 1);
			hosted.View.BindingContext = row.Item;
			hosted.Node.IsVisible = true;
		}
		else if (template.CreateContent() is View view)
		{
			view.BindingContext = row.Item;
			hosted = Host(view);
		}
		if (hosted is null)
			return null;
		(hosted.Template, hosted.Row) = (template, row);
		_cells[(row, column)] = hosted;
		_grid.OnCellPrepared(new TreeDataGridCellViewEventArgs(row, column, hosted.View));
		return hosted;
	}

	Hosted? Host(View view)
	{
		if (_grid.Handler?.MauiContext is not { } context)
			return null;
		_grid.AddLogicalChild(view);
		Hosted? made = null;
		var hosted = made = new Hosted
		{
			View = view,
			Node = (MgView)view.ToPlatform(context),
			Resized = (_, _) =>
			{
				if (_layingOut)
					return;
				if (made?.Row is { } row)
					_measured.Remove(row);
				Relayout();
			},
		};
		view.MeasureInvalidated += hosted.Resized;
		Add(hosted.Node);
		return hosted;
	}

	void Place(Hosted hosted, TreeDataGridRow row, TreeDataGridColumn column)
	{
		var line = RowBounds(row.Index);
		var content = ContentOf(row, column, ColumnBounds(column, line.Y, Math.Max(0, line.Height - 1)));
		PlaceNode(hosted.View, hosted.Node, content, ((ITreeDataGridViewColumn)column).IsFrozen ? Body : ScrolledPart(_header, BodyHeight));
		hosted.Node.IsVisible = !(_editor is not null && _edited.Row == row && _edited.Column == column.Definition);
		hosted.Node.IsEnabled = column.Definition.IsEnabledFor(row.Item) && hosted.View.IsEnabled;
		// The cell says what a view without anything to use shows.
		hosted.Node.Semantics.IsExcluded = !HasInput(hosted.Node);
		VisualStateManager.GoToState(hosted.View, row.IsSelected ? VisualStateManager.CommonStates.Selected : VisualStateManager.CommonStates.Normal);
	}

	/// <summary>Gives a view its place, and hides what of it is below headers and frozen columns.</summary>
	void PlaceNode(View view, MgView node, Rect place, Rect part)
	{
		((IView)view).Measure(place.Width, place.Height);
		((IView)view).Arrange(new Rect(place.X + ScrollOffset.X, place.Y + ScrollOffset.Y, place.Width, place.Height));
		var seen = Rect.Intersect(place, part);
		if (seen == place)
		{
			if (node.Clip is Seen)
				node.Clip = null;
			return;
		}
		var frame = node.Frame;
		var clip = new Rect(seen.X + ScrollOffset.X - frame.X, seen.Y + ScrollOffset.Y - frame.Y, Math.Max(0, seen.Width), Math.Max(0, seen.Height));
		if (node.Clip is not Seen { Part: var had } || had != clip)
			node.Clip = new Seen(clip);
	}

	static bool HasInput(MgView view) => view.IsFocusable || view.Children.Any(HasInput);

	void Release(TreeDataGridRow row, TreeDataGridColumn column)
	{
		if (!_cells.Remove((row, column), out var hosted))
			return;
		if (Root?.FocusedView is { } focused && (focused == hosted.Node || hosted.Node.IsAncestorOf(focused)))
			Root.Focus(this);
		_grid.OnCellClearing(new TreeDataGridCellViewEventArgs(row, column, hosted.View));
		hosted.Node.IsVisible = false;
		hosted.Row = null;
		if (!_spare.TryGetValue((column, hosted.Template!), out var spare))
			_spare[(column, hosted.Template!)] = spare = [];
		spare.Add(hosted);
	}

	void Drop(Hosted hosted)
	{
		Remove(hosted.Node);
		hosted.View.MeasureInvalidated -= hosted.Resized;
		_grid.RemoveLogicalChild(hosted.View);
		hosted.View.DisconnectHandlers();
	}

	/// <summary>The views of a column aren't used any more: another template, or it has left.</summary>
	internal void DropViews(TreeDataGridColumn column)
	{
		foreach (var key in _cells.Keys.Where(k => k.Column == column).ToList())
			Release(key.Row, key.Column);
		foreach (var key in _spare.Keys.Where(k => k.Column == column).ToList())
		{
			_spare[key].ForEach(Drop);
			_spare.Remove(key);
		}
		DropHeader(column);
	}

	void DropAllViews()
	{
		foreach (var column in _cells.Keys.Select(k => k.Column).Concat(_spare.Keys.Select(k => k.Column)).Distinct().ToList())
			DropViews(column);
		DropHeaders();
	}

	// ── The views of headers ─

	Hosted? HeaderOf(TreeDataGridColumn column)
	{
		if (_headers.TryGetValue(column, out var hosted))
			return hosted;
		if (!_grid.HeadersVisible || column.HeaderTemplate is null && column.Header is not View)
			return null;
		var view = column.Header as View;
		if (column.HeaderTemplate is { } template)
		{
			view = (template is DataTemplateSelector selector ? selector.SelectTemplate(column.Header, _grid) : template).CreateContent() as View;
			if (view is not null && column.Header is { } header)
				view.BindingContext = header;
		}
		if (view is null || Host(view) is not { } made)
			return null;
		made.Node.ZIndex = 1;
		_headers[column] = made;
		return made;
	}

	void PlaceHeader(Hosted hosted, TreeDataGridColumn column)
	{
		var bounds = ColumnBounds(column, 0, Math.Max(0, _header - 1));
		var sort = Controller.DirectionOf(column.Definition) is null ? 0 : Math.Min(bounds.Width, SortRoom(column));
		PlaceNode(hosted.View, hosted.Node, new Rect(IsRightToLeft ? bounds.X + sort : bounds.X, bounds.Y, bounds.Width - sort, bounds.Height),
			((ITreeDataGridViewColumn)column).IsFrozen ? new Rect(0, 0, Width, _header) : ScrolledPart(0, _header));
		hosted.Node.IsVisible = _header > 0;
		hosted.Node.Semantics.IsExcluded = !HasInput(hosted.Node);
	}

	internal void DropHeader(TreeDataGridColumn column)
	{
		if (_headers.Remove(column, out var hosted))
			Drop(hosted);
	}

	void DropHeaders()
	{
		foreach (var column in _headers.Keys.ToList())
			DropHeader(column);
	}

	// ── The editor ─

	View? _editor;
	TreeDataGridCellInfo _edited;
	MgView? _editorNode;
	string? _error;

	internal object? EditorValue => _editor is InputView input && _edited.Column.Kind != TreeDataGridColumnKind.Template ? input.Text ?? "" : null;

	internal bool OpenEditor(TreeDataGridCellInfo cell, string? text)
	{
		if (Controller.ViewColumn(cell.Column) is not TreeDataGridColumn column || _grid.Handler?.MauiContext is not { } context)
			return false;
		HideToolTip();
		InputView? input = null;
		if (column is TreeDataGridTemplateColumn template)
		{
			_editor = template.EditingTemplate switch
			{
				DataTemplateSelector selector => selector.SelectTemplate(cell.Row.Item, _grid).CreateContent() as View,
				{ } own => own.CreateContent() as View,
				_ => null,
			};
			if (_editor is null)
				return false;
			_editor.BindingContext = cell.Row.Item;
		}
		else
		{
			var alignment = column.TextAlignment switch { TreeDataGridTextAlignment.Center => Microsoft.Maui.TextAlignment.Center, TreeDataGridTextAlignment.End => Microsoft.Maui.TextAlignment.End, _ => Microsoft.Maui.TextAlignment.Start };
			_editor = input = cell.Column.WrapsText
				? new Editor { HorizontalTextAlignment = alignment, FontSize = TextSize, FontFamily = _grid.FontFamily }
				: new Entry { HorizontalTextAlignment = alignment, FontSize = TextSize, FontFamily = _grid.FontFamily, ReturnType = ReturnType.Done };
			// (what was typed comes as text after its key: into the editor, which has the focus by then)
			input.Text = text is null ? cell.Column.GetEditText(cell.Row) : "";
			input.MinimumHeightRequest = 0;
			input.AutomationId = "TreeDataGridEditor";
			SemanticProperties.SetDescription(input, SuiteText.Format("Edit", column.Definition.HeaderText));
		}
		_error = null;
		_edited = cell;
		_grid.AddLogicalChild(_editor);
		_editorNode = (MgView)_editor.ToPlatform(context);
		_editorNode.ZIndex = 2;
		Add(_editorNode);
		foreach (var node in Fields(_editorNode))
		{
			node.KeyDown += OnEditorKey;
			node.FocusChanged += OnEditorFocus;
		}
		_dirty = true;
		EnsureLayout();
		if (input is not null)
		{
			input.Focus();
			input.CursorPosition = 0;
			input.SelectionLength = input.Text?.Length ?? 0;
		}
		else if (Fields(_editorNode).FirstOrDefault() is { } first)
			Root?.Focus(first);
		Invalidate();
		return true;
	}

	static IEnumerable<MgView> Fields(MgView view)
	{
		if (view.IsFocusable)
			yield return view;
		foreach (var field in view.Children.SelectMany(Fields))
			yield return field;
	}

	void PlaceEditor()
	{
		if (_editor is null || _editorNode is null || Controller.ViewColumn(_edited.Column) is not TreeDataGridColumn column || _edited.Row.Index is not (>= 0 and var index) || index >= _heights.Count)
			return;
		var line = RowBounds(index);
		var content = ContentOf(_edited.Row, column, ColumnBounds(column, line.Y, Math.Max(0, line.Height - 1)));
		// A narrow column has too little room for writing.
		if (_editor is InputView && content.Width < 60)
			content = new Rect(IsRightToLeft ? content.Right - 60 : content.X, content.Y, 60, content.Height);
		PlaceNode(_editor, _editorNode, content, ((ITreeDataGridViewColumn)column).IsFrozen ? Body : ScrolledPart(_header, BodyHeight));
	}

	void OnEditorKey(object? sender, MgKeyEventArgs e)
	{
		var key = e.Key switch { "Enter" when !(e.Shift && _editor is Editor) => TreeDataGridKey.Enter, "Escape" => TreeDataGridKey.Escape, "Tab" => TreeDataGridKey.Tab, _ => TreeDataGridKey.None };
		if (key == TreeDataGridKey.None || !Controller.EditorKey(key, new(e.Shift, e.Command, e.Modifiers.HasFlag(MgKeyModifiers.Alt))))
			return;
		e.Handled = true;
		_byKeyboard = true;
		Invalidate();
	}

	void OnEditorFocus(object? sender, bool focused)
	{
		// (not while the focus is on its way: it may only go to another field of the template)
		if (!focused && _editorNode is { } editor)
			_grid.Dispatcher.Dispatch(() =>
			{
				if (_editorNode == editor && !HasFocus(editor))
					Controller.EndEdit(cancel: false);
			});
	}

	bool HasFocus(MgView node) => Root?.FocusedView is { } focused && (focused == node || node.IsAncestorOf(focused));

	internal void CloseEditor()
	{
		if (_editor is not { } editor || _editorNode is not { } node)
			return;
		(_editor, _editorNode, _error) = (null, null, null);
		foreach (var field in Fields(node))
		{
			field.KeyDown -= OnEditorKey;
			field.FocusChanged -= OnEditorFocus;
		}
		var focused = HasFocus(node);
		Remove(node);
		_grid.RemoveLogicalChild(editor);
		editor.DisconnectHandlers();
		if (focused)
			Root?.Focus(this);
		_measured.Clear();
		Relayout();
	}

	internal void ShowEditorError(string message)
	{
		_error = message;
		if (_editor is not null)
			MgSemanticProperties.SetErrorText(_editor, message);
		Invalidate();
	}
}
