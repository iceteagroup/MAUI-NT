// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections;
using System.Globalization;
using System.Reflection;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>How a <see cref="DiffViewer"/> lays out a change.</summary>
public enum DiffViewerMode
{
	/// <summary>Field, old value and new value in three columns.</summary>
	SideBySide,

	/// <summary>The field, then the old value over the new one.</summary>
	Inline,
}

/// <summary>A field of a <see cref="DiffViewer"/>: its label and format, whether it can be reverted.</summary>
public sealed class DiffField
{
	/// <summary>Gets or sets the property or key.</summary>
	public required string Name { get; set; }

	/// <summary>Gets or sets the label (default: the name, split into words).</summary>
	public string? Text { get; set; }

	/// <summary>Gets or sets the .NET format of the values ("C2", "d").</summary>
	public string? Format { get; set; }

	/// <summary>Gets or sets whether the field can be reverted.</summary>
	public bool AllowRevert { get; set; } = true;
}

/// <summary>A row of a <see cref="DiffViewer"/>.</summary>
/// <param name="Name">The property or key.</param>
/// <param name="Label">What is shown.</param>
/// <param name="OldText">The old value as shown.</param>
/// <param name="NewText">The new value as shown.</param>
/// <param name="Changed">Whether the value changed.</param>
/// <param name="CanRevert">Whether it can be reverted.</param>
public sealed record DiffRow(string Name, string Label, string OldText, string NewText, bool Changed, bool CanRevert);

/// <summary>Raised by a <see cref="DiffViewer"/> for a field.</summary>
public sealed class DiffFieldEventArgs(DiffRow row) : EventArgs
{
	/// <summary>The row.</summary>
	public DiffRow Row { get; } = row;
}

/// <summary>
/// What changed between two versions of a record: <see cref="OldValue"/> and
/// <see cref="NewValue"/> (objects, compared by their public properties, or dictionaries, by key) are compared field by
/// field; a changed field shows the old value struck through on red and the new one on green, side by side or inline.
/// The header counts the changes and shows or hides the unchanged fields. With <see cref="AllowRevert"/> a changed field
/// has a Revert button that copies the old value back into <see cref="NewValue"/>. Palette names <c>Diff.Removed</c>,
/// <c>Diff.Added</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class DiffViewer : ModernView, IAutomationData
{
	public static readonly BindableProperty OldValueProperty = Prop<DiffViewer, object?>(nameof(OldValue), null, measure: true);
	public static readonly BindableProperty NewValueProperty = Prop<DiffViewer, object?>(nameof(NewValue), null, measure: true);
	public static readonly BindableProperty ModeProperty = Prop<DiffViewer, DiffViewerMode>(nameof(Mode), DiffViewerMode.SideBySide, measure: true);
	public static readonly BindableProperty ShowUnchangedProperty = Prop<DiffViewer, bool>(nameof(ShowUnchanged), false, measure: true);
	public static readonly BindableProperty AllowRevertProperty = Prop<DiffViewer, bool>(nameof(AllowRevert), false, measure: true);
	public static readonly BindableProperty CaptionProperty = Prop<DiffViewer, string?>(nameof(Caption), null, measure: true);

	/// <summary>Gets or sets the version before.</summary>
	public object? OldValue { get => GetValue(OldValueProperty); set => SetValue(OldValueProperty, value); }

	/// <summary>Gets or sets the version after.</summary>
	public object? NewValue { get => GetValue(NewValueProperty); set => SetValue(NewValueProperty, value); }

	/// <summary>Gets or sets the layout.</summary>
	public DiffViewerMode Mode { get => (DiffViewerMode)GetValue(ModeProperty); set => SetValue(ModeProperty, value); }

	/// <summary>Gets or sets whether the fields that did not change show.</summary>
	public bool ShowUnchanged { get => (bool)GetValue(ShowUnchangedProperty); set => SetValue(ShowUnchangedProperty, value); }

	/// <summary>Gets or sets whether changes can be reverted.</summary>
	public bool AllowRevert { get => (bool)GetValue(AllowRevertProperty); set => SetValue(AllowRevertProperty, value); }

	/// <summary>Gets or sets the title of the header ("Order 10482").</summary>
	public string? Caption { get => (string?)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }

	/// <summary>The fields shown, in order; empty: every property or key.</summary>
	public IList<DiffField> Fields { get; } = new List<DiffField>();

	/// <summary>Gets or sets the fields never compared.</summary>
	public IReadOnlyCollection<string> IgnoreFields { get; set; } = [];

	/// <summary>Gets or sets the text of a value that is null.</summary>
	public string NullText { get; set; } = "(empty)";

	/// <summary>Raised when a field is reverted.</summary>
	public event EventHandler<DiffFieldEventArgs>? Reverted;

	/// <summary>Raised when a field is clicked.</summary>
	public event EventHandler<DiffFieldEventArgs>? FieldClicked;

	const float Header = 40, Row = 34;

	/// <summary>Compares the two versions now (after their properties changed).</summary>
	public void RefreshComparison()
	{
		InvalidateMeasure();
		Refresh();
	}

	/// <summary>Every field compared, changed or not.</summary>
	public IReadOnlyList<DiffRow> Compare()
	{
		var names = Fields.Count > 0 ? Fields.Select(f => f.Name).ToList() : NamesOf(OldValue).Union(NamesOf(NewValue)).ToList();
		var rows = new List<DiffRow>();
		foreach (var name in names.Where(n => !IgnoreFields.Contains(n)))
		{
			var field = Fields.FirstOrDefault(f => f.Name == name);
			var (oldFound, oldValue) = Read(OldValue, name);
			var (newFound, newValue) = Read(NewValue, name);
			var oldText = oldFound ? Format(oldValue, field?.Format) : "(missing)";
			var newText = newFound ? Format(newValue, field?.Format) : "(missing)";
			var changed = !Equals(oldValue, newValue) && oldText != newText || oldFound != newFound;
			var canRevert = AllowRevert && changed && field?.AllowRevert != false && oldFound && CanWrite(NewValue, name);
			rows.Add(new DiffRow(name, field?.Text ?? Words(name), oldText, newText, changed, canRevert));
		}
		return rows;
	}

	IReadOnlyList<DiffRow> Shown => Compare().Where(r => r.Changed || ShowUnchanged).ToList();

	static IEnumerable<string> NamesOf(object? value) => value switch
	{
		null => [],
		IDictionary<string, object?> map => map.Keys,
		IDictionary map => map.Keys.Cast<object>().Select(k => Convert.ToString(k, CultureInfo.InvariantCulture) ?? ""),
		_ => value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanRead && p.GetIndexParameters().Length == 0).Select(p => p.Name),
	};

	static (bool Found, object? Value) Read(object? source, string name)
	{
		switch (source)
		{
			case null:
				return (false, null);
			case IDictionary<string, object?> map:
				return map.TryGetValue(name, out var value) ? (true, value) : (false, null);
			case IDictionary map:
				return map.Contains(name) ? (true, map[name]) : (false, null);
			default:
				var property = source.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
				return property is { CanRead: true } ? (true, property.GetValue(source)) : (false, null);
		}
	}

	static bool CanWrite(object? target, string name) => target switch
	{
		null => false,
		IDictionary<string, object?> or IDictionary => true,
		_ => target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance) is { CanWrite: true },
	};

	string Format(object? value, string? format) => value switch
	{
		null => NullText,
		IFormattable formattable when format is not null => formattable.ToString(format, CultureInfo.CurrentCulture),
		DateTime date => date.ToString(date.TimeOfDay == TimeSpan.Zero ? "d" : "g", CultureInfo.CurrentCulture),
		bool b => b ? "Yes" : "No",
		IEnumerable items and not string => string.Join(", ", items.Cast<object?>().Select(i => Format(i, format))),
		_ => Convert.ToString(value, CultureInfo.CurrentCulture) ?? NullText,
	};

	static string Words(string name)
	{
		var text = new System.Text.StringBuilder();
		for (var i = 0; i < name.Length; i++)
		{
			if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1]))
				text.Append(' ');
			text.Append(i > 0 && char.IsUpper(name[i]) && i + 1 < name.Length && char.IsLower(name[i + 1]) ? char.ToLowerInvariant(name[i]) : name[i]);
		}
		return text.ToString();
	}

	static string ChangesText(int changes) => changes == 1 ? "1 change" : $"{changes} changes";

	string ToggleText(int unchanged) => ShowUnchanged ? "Hide unchanged" : $"Show {unchanged} unchanged";

	float RowHeight => Mode == DiffViewerMode.Inline ? Row * 2 + 4 : Row;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var width = double.IsInfinity(widthConstraint) ? 560 : widthConstraint;
		var rows = Shown.Count;
		return new Size(width, Header + Math.Max(1, rows) * (RowHeight + 2) + 4);
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var text = ModernTones.Text(this, "Diff");
		var muted = ModernTones.Muted(this, "Diff");
		var border = ModernTones.Border(this, "Diff");
		var removed = Palette("Diff.Removed", "#FDECEC", "#4A2328");
		var added = Palette("Diff.Added", "#E7F6EC", "#1F3A2A");
		var removedText = ModernTones.Strong(this, "Diff", ModernTone.Danger);
		var addedText = ModernTones.Strong(this, "Diff", ModernTone.Success);
		var all = Compare();
		var changes = all.Count(r => r.Changed);
		var rows = all.Where(r => r.Changed || ShowUnchanged).ToList();

		// The header: the caption, the count, the toggle.
		DrawText(canvas, Caption, bounds.X, bounds.Y, 15, text, FontWeights.SemiBold, height: 28);
		var count = ChangesText(changes);
		var x = bounds.X + (string.IsNullOrEmpty(Caption) ? 0 : MeasureText(Caption, 15, FontWeights.SemiBold).Width + 12);
		var pill = new RectF(x, bounds.Y + 4, MeasureText(count, 12, FontWeights.SemiBold).Width + 16, 20);
		canvas.FillColor = ModernTones.Soft(this, "Diff", changes > 0 ? ModernTone.Warning : ModernTone.Success);
		canvas.FillRoundedRectangle(pill, 10);
		DrawText(canvas, count, pill.X, pill.Y, 12, ModernTones.Strong(this, "Diff", changes > 0 ? ModernTone.Warning : ModernTone.Success), FontWeights.SemiBold, HorizontalAlignment.Center, pill.Width, pill.Height);
		var unchanged = all.Count - changes;
		if (unchanged > 0)
		{
			var toggle = ToggleText(unchanged);
			var tw = MeasureText(toggle, 13, FontWeights.Medium).Width + 4;
			var t = new RectF(bounds.Right - tw, bounds.Y, tw, 28);
			SetPart("toggle", t);
			DrawText(canvas, toggle, t.X, t.Y, 13, HoverPart == "toggle" ? text : ModernTones.Strong(this, "Diff", ModernTone.Primary), FontWeights.Medium, height: 28);
		}

		var y = bounds.Y + Header;
		if (rows.Count == 0)
		{
			DrawText(canvas, "No changes.", bounds.X, y, 13, muted, height: Row);
			return;
		}
		var revertWidth = rows.Any(r => r.CanRevert) ? 76f : 0;
		var labelWidth = Math.Min(180, bounds.Width * 0.28f);
		var valueWidth = (bounds.Width - labelWidth - revertWidth - 16) / 2;
		for (var i = 0; i < rows.Count; i++)
		{
			var row = rows[i];
			var r = new RectF(bounds.X, y, bounds.Width, RowHeight);
			SetPart($"field:{row.Name}", r);
			canvas.StrokeColor = border;
			canvas.StrokeSize = 1;
			canvas.DrawLine(r.X, r.Y - 1, r.Right, r.Y - 1);
			DrawText(canvas, row.Label, r.X + 4, r.Y, 13, row.Changed ? text : muted, row.Changed ? FontWeights.Medium : FontWeights.Regular, width: labelWidth - 8, height: Row);
			if (Mode == DiffViewerMode.SideBySide)
			{
				DrawValue(canvas, row.OldText, new RectF(r.X + labelWidth, r.Y + 4, valueWidth - 4, Row - 8), row.Changed, removed, removedText, true, muted);
				DrawValue(canvas, row.NewText, new RectF(r.X + labelWidth + valueWidth + 4, r.Y + 4, valueWidth - 4, Row - 8), row.Changed, added, addedText, false, text);
			}
			else
			{
				var w = valueWidth * 2;
				DrawValue(canvas, row.OldText, new RectF(r.X + labelWidth, r.Y + 4, w, Row - 8), row.Changed, removed, removedText, true, muted);
				DrawValue(canvas, row.NewText, new RectF(r.X + labelWidth, r.Y + Row, w, Row - 8), row.Changed, added, addedText, false, text);
			}
			if (row.CanRevert)
			{
				var button = new RectF(r.Right - revertWidth + 8, r.Y + (Row - 26) / 2, revertWidth - 8, 26);
				var part = $"revert:{row.Name}";
				SetPart(part, button);
				canvas.FillColor = HoverPart == part ? ModernTones.Track(this, "Diff") : Colors.Transparent;
				canvas.FillRoundedRectangle(button, 6);
				canvas.StrokeColor = border;
				canvas.DrawRoundedRectangle(button, 6);
				DrawText(canvas, "Revert", button.X, button.Y, 12, text, FontWeights.Medium, HorizontalAlignment.Center, button.Width, button.Height);
			}
			y += RowHeight + 2;
		}
	}

	void DrawValue(ICanvas canvas, string value, RectF r, bool changed, Color fill, Color strong, bool old, Color plain)
	{
		if (!changed)
		{
			DrawText(canvas, value, r.X + 8, r.Y, 13, plain, width: r.Width - 16, height: r.Height);
			return;
		}
		canvas.FillColor = fill;
		canvas.FillRoundedRectangle(r, 5);
		DrawText(canvas, (old ? "− " : "+ ") + value, r.X + 8, r.Y, 13, strong, width: r.Width - 16, height: r.Height);
		if (old)
		{
			var width = Math.Min(r.Width - 16, MeasureText("− " + value, 13).Width);
			canvas.StrokeColor = ModernTheme.WithOpacity(strong, 0.7);
			canvas.StrokeSize = 1;
			canvas.DrawLine(r.X + 8 + MeasureText("− ", 13).Width, r.Center.Y + 1, r.X + 8 + width, r.Center.Y + 1);
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part == "toggle")
			ShowUnchanged = !ShowUnchanged;
		else if (part?.StartsWith("revert:", StringComparison.Ordinal) == true)
			Revert(part[7..]);
		else if (part?.StartsWith("field:", StringComparison.Ordinal) == true && Compare().FirstOrDefault(r => r.Name == part[6..]) is { } row)
			FieldClicked?.Invoke(this, new DiffFieldEventArgs(row));
	}

	/// <summary>Copies a field's old value back into <see cref="NewValue"/>.</summary>
	public void Revert(string name)
	{
		var row = Compare().FirstOrDefault(r => r.Name == name) ?? throw new ArgumentException($"No field '{name}'.", nameof(name));
		if (!row.CanRevert)
			throw new InvalidOperationException($"The field '{name}' cannot be reverted.");
		var (_, value) = Read(OldValue, name);
		switch (NewValue)
		{
			case IDictionary<string, object?> map:
				map[name] = value;
				break;
			case IDictionary map:
				map[name] = value;
				break;
			case { } target:
				target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance)!.SetValue(target, value);
				break;
		}
		RefreshComparison();
		Reverted?.Invoke(this, new DiffFieldEventArgs(row));
	}

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		yield return Action("set_show_unchanged", "Shows or hides the fields that did not change.", Param("show", typeof(bool), "Show them."));
		if (Compare().Any(r => r.CanRevert))
			yield return Action("revert", "Copies a field's old value back (" + string.Join(", ", Compare().Where(r => r.CanRevert).Select(r => r.Name)) + ").", Param("field", typeof(string), "The field's name or label."));
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "set_show_unchanged":
				ShowUnchanged = Arg(arguments, "show", true);
				return Report(("show_unchanged", ShowUnchanged));
			case "revert":
				var rows = Compare();
				var row = rows[IndexOf(rows, arguments.GetValueOrDefault("field"), r => r.Name)];
				Revert(row.Name);
				return Report(("reverted", row.Name), ("value", row.OldText), ("changes", Compare().Count(r => r.Changed)));
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}

	AutomationDataPage IAutomationData.GetData(int offset, int limit) =>
		Page("diff", ["Field", "Old", "New", "Changed"], Compare().Select(r => (IReadOnlyList<object?>)[r.Label, r.OldText, r.NewText, r.Changed]).ToList(), offset, limit,
			new() { ["changes"] = Compare().Count(r => r.Changed) });
}
