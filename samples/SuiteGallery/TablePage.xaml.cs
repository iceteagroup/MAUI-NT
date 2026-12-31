// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Suite;

namespace SuiteGallery;

/// <summary>A plan of projects in a TreeDataGrid: a tree with columns.</summary>
public partial class TablePage : ContentPage
{
	public TablePage()
	{
		InitializeComponent();
		BindingContext = new Plan();
	}

	/// <summary>What isn't approved yet is written in italics.</summary>
	void OnFormatting(object? sender, TreeDataGridCellFormattingEventArgs e)
	{
		if (e.Item is WorkItem { Approved: false })
			e.FontAttributes = FontAttributes.Italic;
	}

	void OnExpandAll(object? sender, EventArgs e) => Projects.ActualSource.ExpandAll();

	void OnCollapseAll(object? sender, EventArgs e) => Projects.ActualSource.CollapseAll();
}
