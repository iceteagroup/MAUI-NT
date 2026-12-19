// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections.ObjectModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>A part of a stacked <see cref="MeterBar"/>.</summary>
public class MeterSegment
{
	public MeterSegment()
	{
	}

	public MeterSegment(double value, ModernTone tone, string? label = null)
	{
		Value = value;
		Tone = tone;
		Label = label;
	}

	/// <summary>Gets or sets the value.</summary>
	public double Value { get; set; }

	/// <summary>Gets or sets the tone.</summary>
	public ModernTone Tone { get; set; }

	/// <summary>Gets or sets a custom color (replaces the tone's).</summary>
	public Color? Color { get; set; }

	/// <summary>Gets or sets the label (the tooltip).</summary>
	public string? Label { get; set; }
}

/// <summary>A threshold of a <see cref="MeterBar"/>: from <see cref="Value"/> on, the bar takes <see cref="Tone"/>.</summary>
public class MeterThreshold
{
	public double Value { get; set; }

	public ModernTone Tone { get; set; }
}

/// <summary>
/// A horizontal meter: a value on a track, or stacked <see cref="Segments"/>, with a label and a value text above.
/// <see cref="Thresholds"/> switch the tone by value (storage over 80% turns orange, over 95% red). Palette names
/// <c>MeterBar.&lt;Tone&gt;</c>, <c>MeterBar.Track</c>, <c>MeterBar.Text</c>, <c>MeterBar.Muted</c>.
/// </summary>
[ContentProperty(nameof(Segments))]
[Category("Modern")]
[ToolboxItem(true)]
public partial class MeterBar : ModernView
{
	public static readonly BindableProperty ValueProperty = Prop<MeterBar, double>(nameof(Value), 0.0, mode: BindingMode.TwoWay);
	public static readonly BindableProperty MaximumProperty = Prop<MeterBar, double>(nameof(Maximum), 100.0);
	public static readonly BindableProperty ToneProperty = Prop<MeterBar, ModernTone>(nameof(Tone), ModernTone.Primary);
	public static readonly BindableProperty LabelProperty = Prop<MeterBar, string?>(nameof(Label), null, measure: true);
	public static readonly BindableProperty ValueTextProperty = Prop<MeterBar, string?>(nameof(ValueText), null, measure: true);
	public static readonly BindableProperty ShowValueProperty = Prop<MeterBar, bool>(nameof(ShowValue), true, measure: true);
	public static readonly BindableProperty BarHeightProperty = Prop<MeterBar, double>(nameof(BarHeight), 8.0, measure: true);

	public MeterBar()
	{
		Segments.CollectionChanged += (_, _) => Refresh();
		Thresholds.CollectionChanged += (_, _) => Refresh();
	}

	/// <summary>Gets or sets the value (ignored with <see cref="Segments"/>).</summary>
	public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

	/// <summary>Gets or sets the maximum.</summary>
	public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

	/// <summary>Gets or sets the tone (thresholds may override it).</summary>
	public ModernTone Tone { get => (ModernTone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }

	/// <summary>Gets or sets the label at the top left.</summary>
	public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

	/// <summary>Gets or sets the text at the top right; null shows the percentage.</summary>
	public string? ValueText { get => (string?)GetValue(ValueTextProperty); set => SetValue(ValueTextProperty, value); }

	/// <summary>Gets or sets whether the value text shows.</summary>
	public bool ShowValue { get => (bool)GetValue(ShowValueProperty); set => SetValue(ShowValueProperty, value); }

	/// <summary>Gets or sets the bar's thickness.</summary>
	public double BarHeight { get => (double)GetValue(BarHeightProperty); set => SetValue(BarHeightProperty, value); }

	/// <summary>Gets the stacked segments.</summary>
	public ObservableCollection<MeterSegment> Segments { get; } = new();

	/// <summary>Gets the thresholds.</summary>
	public ObservableCollection<MeterThreshold> Thresholds { get; } = new();

	bool HasHeader => !string.IsNullOrEmpty(Label) || ShowValue;

	float FontSizeValue => ModernTheme.FontSize;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) =>
		new(200, BarHeight + (HasHeader ? FontSizeValue * 1.35 + 6 : 0));

	ModernTone EffectiveTone
	{
		get
		{
			var tone = Tone;
			foreach (var t in Thresholds.OrderBy(t => t.Value))
			{
				if (Value >= t.Value)
					tone = t.Tone;
			}
			return tone;
		}
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		var max = Maximum <= 0 ? 1 : Maximum;
		var total = Segments.Count > 0 ? Segments.Sum(s => s.Value) : Value;
		var y = bounds.Y;
		if (HasHeader)
		{
			var lh = FontSizeValue * 1.35f;
			DrawText(canvas, Label, bounds.X, y, FontSizeValue, ModernTones.Text(this, "MeterBar"), width: bounds.Width * 0.6f, height: lh);
			if (ShowValue)
			{
				var text = ValueText ?? $"{Math.Round(total / max * 100)}%";
				DrawText(canvas, text, bounds.X, y, FontSizeValue, ModernTones.Muted(this, "MeterBar"), align: HorizontalAlignment.Right, width: bounds.Width, height: lh);
			}
			y += lh + 6;
		}
		var h = (float)BarHeight;
		var track = new RectF(bounds.X, y, bounds.Width, h);
		canvas.FillColor = ModernTones.Track(this, "MeterBar");
		canvas.FillRoundedRectangle(track, h / 2);

		canvas.SaveState();
		var clip = new PathF();
		clip.AppendRoundedRectangle(track, h / 2);
		canvas.ClipPath(clip);
		if (Segments.Count > 0)
		{
			var x = track.X;
			ClearParts();
			for (var i = 0; i < Segments.Count; i++)
			{
				var s = Segments[i];
				var w = (float)(Math.Clamp(s.Value / max, 0, 1) * track.Width);
				canvas.FillColor = s.Color ?? ModernTones.Strong(this, "MeterBar", s.Tone);
				canvas.FillRectangle(x, track.Y, w + (i < Segments.Count - 1 ? 0.5f : 0), h);
				SetPart($"seg:{i}", new RectF(x, bounds.Y, w, bounds.Height));
				x += w;
			}
		}
		else
		{
			var w = (float)(Math.Clamp(Value / max, 0, 1) * track.Width);
			canvas.FillColor = ModernTones.Strong(this, "MeterBar", EffectiveTone);
			canvas.FillRoundedRectangle(track.X, track.Y, w, h, h / 2);
		}
		canvas.RestoreState();
		if (HoverPart is { } part && part.StartsWith("seg:", StringComparison.Ordinal))
		{
			var s = Segments[int.Parse(part[4..])];
			ToolTipProperties.SetText(this, $"{s.Label} {ModernTheme.Format(s.Value, null)}".Trim());
		}
	}
}
