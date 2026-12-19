using MauiNt.Modern;

namespace MauiNtGallery;

/// <summary>
/// Reflows a gallery page for a phone-width screen: grids of star columns (card rows, two-up panels) stack their cells
/// in one column, in reading order, and rows of three or more items (chips, buttons, option groups) wrap (WrapLayout). Applied to a
/// freshly created page (MainPage recreates the page when the layout mode changes).
/// </summary>
static class PhoneLayout
{
	public static void Apply(View page) => Visit(page);

	static void Visit(IView view)
	{
		switch (view)
		{
			case Grid grid:
				foreach (var child in grid.Children.ToArray())
					Visit(child);
				Stack(grid);
				break;
			case HorizontalStackLayout row:
				foreach (var child in row.Children.ToArray())
					Visit(child);
				if (row.Children.Count >= 3)
					Wrap(row);
				break;
			case Layout layout:
				foreach (var child in layout.Children.ToArray())
					Visit(child);
				break;
			case ScrollView scroll when scroll.Content is { } content:
				Visit(content);
				break;
			case Border border when border.Content is { } content:
				Visit(content);
				break;
			case ContentView contentView when contentView.Content is { } content:
				Visit(content);
				break;
		}
	}

	// A grid whose columns are all star columns: every cell gets a row of its own (the row's height when it had a fixed
	// one, the grid's height when the grid had one, else Auto), in reading order.
	static void Stack(Grid grid)
	{
		var columns = grid.ColumnDefinitions;
		if (columns.Count < 2 || columns.Any(c => !c.Width.IsStar))
			return;
		var rows = grid.RowDefinitions;
		double gridHeight = grid.HeightRequest;
		var cells = grid.Children.OfType<View>()
			.Select(v => (View: v, Row: Grid.GetRow(v), Column: Grid.GetColumn(v)))
			.OrderBy(c => c.Row).ThenBy(c => c.Column).ToList();
		var newRows = new RowDefinitionCollection();
		for (var i = 0; i < cells.Count; i++)
		{
			var (cell, row, _) = cells[i];
			var height = row < rows.Count && rows[row].Height.IsAbsolute ? rows[row].Height
				: gridHeight > 0 ? new GridLength(gridHeight)
				: GridLength.Auto;
			newRows.Add(new RowDefinition(height));
			Grid.SetRow(cell, i);
			Grid.SetColumn(cell, 0);
			Grid.SetColumnSpan(cell, 1);
			Grid.SetRowSpan(cell, 1);
		}
		grid.ColumnDefinitions = [new ColumnDefinition(GridLength.Star)];
		grid.RowDefinitions = newRows;
		if (grid.RowSpacing < grid.ColumnSpacing)
			grid.RowSpacing = grid.ColumnSpacing;
		grid.HeightRequest = -1;
	}

	// A row of items becomes a wrap layout (MauiNt.Modern.WrapLayout), with the row's spacing.
	static void Wrap(HorizontalStackLayout row)
	{
		var wrap = new WrapLayout { Spacing = row.Spacing, LineSpacing = Math.Max(8, row.Spacing) };
		wrap.HorizontalOptions = row.HorizontalOptions;
		wrap.Margin = row.Margin;
		wrap.Padding = row.Padding;
		Grid.SetRow(wrap, Grid.GetRow(row));
		Grid.SetColumn(wrap, Grid.GetColumn(row));
		Grid.SetRowSpan(wrap, Grid.GetRowSpan(row));
		Grid.SetColumnSpan(wrap, Grid.GetColumnSpan(row));
		foreach (var child in row.Children.ToArray())
		{
			row.Children.Remove(child);
			wrap.Children.Add(child);
		}
		switch (row.Parent)
		{
			case Layout parent:
				var index = parent.Children.IndexOf(row);
				parent.Children.RemoveAt(index);
				parent.Children.Insert(index, wrap);
				break;
			case ContentView parent:
				parent.Content = wrap;
				break;
			case Border parent:
				parent.Content = wrap;
				break;
			case ScrollView parent:
				parent.Content = wrap;
				break;
		}
	}
}
