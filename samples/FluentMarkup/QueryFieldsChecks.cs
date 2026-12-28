// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using MauiNt.Testing;

namespace FluentMarkup;

/// <summary>A QueryBuilder works before it has fields: they often come later, with the data.</summary>
static class QueryFieldsChecks
{
	public static void Run(HeadlessApp app, Action<string, bool> check)
	{
		var query = new QueryBuilder();
		Show(query, () =>
		{
			var add = app.Find<Button>("QueryAdd");
			app.Click(add);
			check("without fields, + Add condition is disabled and a click does nothing", !add.IsEnabled && query.Conditions.Count == 0);
			query.Fields.Add(new FilterField { Name = "Customer" });
			app.Click(add);
			check("the first field enables it", add.IsEnabled && query.Conditions is [{ Field: "Customer" }] && Rows(query) == 1);
			query.Fields.Clear();
			app.DoEvents();
			check("removing the fields disables it and hides the rows, the conditions stay", !add.IsEnabled && query.Conditions.Count == 1 && Rows(query) == 0);
		});

		var saved = new QueryBuilder();
		var changes = 0;
		saved.QueryChanged += (_, _) => changes++;
		Show(saved, () =>
		{
			saved.Conditions.Add(new FilterCondition { Field = "Amount", Operator = ">", Value = "100" });
			app.DoEvents();
			check("a condition can be added before its field", saved.Text.Length == 0 && saved.Matches(new { Amount = 50 }));
			changes = 0;
			saved.Fields.Add(new FilterField { Name = "Amount", Type = FilterFieldType.Number });
			app.DoEvents();
			check("its row and the filter appear with the field", Rows(saved) == 1 && saved.Text == "Amount > 100" && !saved.Matches(new { Amount = 50 }) && changes == 1);
		});

		void Show(QueryBuilder view, Action look)
		{
			var window = app.Show(new ContentPage { Content = view });
			try
			{
				look();
			}
			catch (Exception e) when (e is ArgumentException or InvalidOperationException)
			{
				check($"a QueryBuilder without fields does not throw ({e.Message})", false);
			}
			finally
			{
				Application.Current!.CloseWindow(window);
				app.DoEvents();
			}
		}
	}

	// Each row has a picker for the field and one for the operator.
	static int Rows(QueryBuilder query) => query.GetVisualTreeDescendants().OfType<Picker>().Count() / 2;
}
