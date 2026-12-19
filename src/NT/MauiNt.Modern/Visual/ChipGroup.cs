// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>How chips of a <see cref="ChipGroup"/> are selected.</summary>
public enum ChipSelectionMode
{
	None,
	Single,
	Multiple,
}

/// <summary>
/// A wrapping set of chips (filters, tags, categories) that can be selected one or several at a time, and closed
/// when <see cref="Closable"/>. The items are any objects; a chip shows their text.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class ChipGroup : ModernView
{
	readonly List<(object Item, RectF Bounds, RectF Close)> _layout = new();

	public static readonly BindableProperty ItemsSourceProperty = Prop<ChipGroup, IEnumerable?>(nameof(ItemsSource), null, measure: true, changed: (g, o, n) => g.OnItemsSourceChanged(o, n));
	public static readonly BindableProperty SelectionModeProperty = Prop<ChipGroup, ChipSelectionMode>(nameof(SelectionMode), ChipSelectionMode.Multiple);
	public static readonly BindableProperty ToneProperty = Prop<ChipGroup, ModernTone>(nameof(Tone), ModernTone.Primary);
	public static readonly BindableProperty VariantProperty = Prop<ChipGroup, ChipVariant>(nameof(Variant), ChipVariant.Outline);
	public static readonly BindableProperty ClosableProperty = Prop<ChipGroup, bool>(nameof(Closable), false, measure: true);
	public static readonly BindableProperty SpacingProperty = Prop<ChipGroup, double>(nameof(Spacing), 8.0, measure: true);
	public static readonly BindableProperty SelectedItemProperty = Prop<ChipGroup, object?>(nameof(SelectedItem), null, mode: BindingMode.TwoWay);

	public ChipGroup()
	{
		SelectedItems.CollectionChanged += (_, _) =>
		{
			SelectedItem = SelectedItems.FirstOrDefault();
			SelectionChanged?.Invoke(this, EventArgs.Empty);
			Invalidate();
		};
	}

	/// <summary>Gets or sets the items (strings, or objects shown by their ToString).</summary>
	public IEnumerable? ItemsSource { get => (IEnumerable?)GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }

	/// <summary>Gets or sets how chips are selected.</summary>
	public ChipSelectionMode SelectionMode { get => (ChipSelectionMode)GetValue(SelectionModeProperty); set => SetValue(SelectionModeProperty, value); }

	/// <summary>Gets or sets the tone of selected chips.</summary>
	public ModernTone Tone { get => (ModernTone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }

	/// <summary>Gets or sets the fill of selected chips.</summary>
	public ChipVariant Variant { get => (ChipVariant)GetValue(VariantProperty); set => SetValue(VariantProperty, value); }

	/// <summary>Gets or sets whether chips have a close button (<see cref="ItemClosed"/>).</summary>
	public bool Closable { get => (bool)GetValue(ClosableProperty); set => SetValue(ClosableProperty, value); }

	/// <summary>Gets or sets the space between chips.</summary>
	public double Spacing { get => (double)GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

	/// <summary>Gets or sets the first selected item.</summary>
	public object? SelectedItem { get => GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }

	/// <summary>Gets the selected items.</summary>
	public ObservableCollection<object> SelectedItems { get; } = new();

	/// <summary>Raised when the selection changes.</summary>
	public event EventHandler? SelectionChanged;

	/// <summary>Raised when a chip's close button is clicked; the item is the sender's argument.</summary>
	public event EventHandler<ChipGroupItemEventArgs>? ItemClosed;

	void OnItemsSourceChanged(IEnumerable? oldValue, IEnumerable? newValue)
	{
		if (oldValue is INotifyCollectionChanged o)
			o.CollectionChanged -= OnItemsChanged;
		if (newValue is INotifyCollectionChanged n)
			n.CollectionChanged += OnItemsChanged;
	}

	void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Refresh();

	IEnumerable<object> Items => ItemsSource?.Cast<object>() ?? [];

	const float ChipHeight = 28f;
	const float FontSizeValue = 13f;

	float ChipWidth(object item) => MeasureText(item.ToString(), FontSizeValue, FontWeights.Medium).Width + 24 + (Closable ? 20 : 0);

	float Arrange(float width)
	{
		_layout.Clear();
		float x = 0, y = 0;
		var spacing = (float)Spacing;
		foreach (var item in Items)
		{
			var w = ChipWidth(item);
			if (x > 0 && x + w > width)
			{
				x = 0;
				y += ChipHeight + spacing;
			}
			var bounds = new RectF(x, y, w, ChipHeight);
			var close = Closable ? new RectF(bounds.Right - 24, bounds.Y + 4, 20, 20) : RectF.Zero;
			_layout.Add((item, bounds, close));
			x += w + spacing;
		}
		return _layout.Count == 0 ? 0 : y + ChipHeight;
	}

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var width = double.IsInfinity(widthConstraint) ? 10000 : widthConstraint;
		var height = Arrange((float)width);
		var used = _layout.Count == 0 ? 0 : _layout.Max(l => l.Bounds.Right);
		return new Size(double.IsInfinity(widthConstraint) ? used : Math.Min(used, width), height);
	}

	protected override string? HitTest(PointF point)
	{
		for (var i = 0; i < _layout.Count; i++)
		{
			if (Closable && _layout[i].Close.Contains(point))
				return $"close:{i}";
			if (_layout[i].Bounds.Contains(point))
				return $"chip:{i}";
		}
		return null;
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		Arrange(bounds.Width);
		var strong = ModernTones.Strong(this, "ChipGroup", Tone);
		var soft = ModernTones.Soft(this, "ChipGroup", Tone);
		var neutral = ModernTones.Soft(this, "ChipGroup", ModernTone.Neutral);
		var text = ModernTones.Text(this, "ChipGroup");
		var muted = ModernTones.Muted(this, "ChipGroup");
		for (var i = 0; i < _layout.Count; i++)
		{
			var (item, chip, close) = _layout[i];
			var selected = SelectedItems.Contains(item);
			var hover = HoverPart == $"chip:{i}" || HoverPart == $"close:{i}";
			var r = chip.Height / 2;
			Color fore;
			if (selected && Variant == ChipVariant.Filled)
			{
				canvas.FillColor = strong;
				canvas.FillRoundedRectangle(chip, r);
				fore = Colors.White;
			}
			else if (selected)
			{
				canvas.FillColor = soft;
				canvas.FillRoundedRectangle(chip, r);
				canvas.StrokeColor = strong;
				canvas.StrokeSize = Variant == ChipVariant.Outline ? 1.5f : 0;
				if (Variant == ChipVariant.Outline)
					canvas.DrawRoundedRectangle(chip.Inflate(-0.75f, -0.75f), r);
				fore = strong;
			}
			else
			{
				canvas.FillColor = hover ? ModernTheme.Mix(neutral, text, 0.06) : neutral;
				canvas.FillRoundedRectangle(chip, r);
				fore = hover ? text : ModernTheme.Mix(text, muted, 0.4);
			}
			DrawText(canvas, item.ToString(), chip.X + 12, chip.Y, FontSizeValue, fore, FontWeights.Medium, width: chip.Width - 24 - (Closable ? 20 : 0), height: chip.Height);
			if (Closable)
			{
				if (HoverPart == $"close:{i}")
				{
					canvas.FillColor = ModernTheme.WithOpacity(fore, 0.15);
					canvas.FillEllipse(close.Inflate(-2, -2));
				}
				var c = close.Center;
				canvas.StrokeColor = fore;
				canvas.StrokeSize = 1.5f;
				canvas.StrokeLineCap = LineCap.Round;
				canvas.DrawLine(c.X - 3.5f, c.Y - 3.5f, c.X + 3.5f, c.Y + 3.5f);
				canvas.DrawLine(c.X - 3.5f, c.Y + 3.5f, c.X + 3.5f, c.Y - 3.5f);
			}
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part is null)
			return;
		var index = int.Parse(part[(part.IndexOf(':') + 1)..]);
		if (index >= _layout.Count)
			return;
		var item = _layout[index].Item;
		if (part.StartsWith("close:", StringComparison.Ordinal))
		{
			SelectedItems.Remove(item);
			ItemClosed?.Invoke(this, new ChipGroupItemEventArgs(item));
			if (ItemsSource is IList { IsReadOnly: false, IsFixedSize: false } list)
				list.Remove(item);
			return;
		}
		switch (SelectionMode)
		{
			case ChipSelectionMode.Single:
				if (!SelectedItems.Contains(item))
				{
					SelectedItems.Clear();
					SelectedItems.Add(item);
				}
				break;
			case ChipSelectionMode.Multiple:
				if (!SelectedItems.Remove(item))
					SelectedItems.Add(item);
				break;
		}
	}
}

/// <summary>An item of a <see cref="ChipGroup"/>.</summary>
public sealed class ChipGroupItemEventArgs(object item) : EventArgs
{
	public object Item { get; } = item;
}
