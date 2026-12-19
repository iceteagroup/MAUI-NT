// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>An option of a <see cref="SegmentedButton"/>.</summary>
public class Segment
{
	public Segment()
	{
	}

	public Segment(string text) => Text = text;

	/// <summary>Gets or sets the text.</summary>
	public string Text { get; set; } = "";

	/// <summary>Gets or sets whether the option can be picked.</summary>
	public bool IsEnabled { get; set; } = true;

	/// <summary>Gets or sets a value for the application.</summary>
	public object? Tag { get; set; }

	public override string ToString() => Text;
}

/// <summary>Looks of a <see cref="SegmentedButton"/>.</summary>
public enum SegmentAppearance
{
	/// <summary>A tinted track with the selected option raised on a white tab.</summary>
	Default,
	/// <summary>Bordered options, the selected one filled with the accent.</summary>
	Primary,
	/// <summary>A dark pill with the selected option on a white pill.</summary>
	Pill,
}

/// <summary>
/// A row of mutually exclusive options (Day / Week / Month). Palette names <c>SegmentedButton.Track</c>,
/// <c>SegmentedButton.Selected</c>, <c>SegmentedButton.Text</c>, <c>SegmentedButton.Primary</c>,
/// <c>SegmentedButton.Pill</c>, <c>SegmentedButton.PillText</c>, <c>SegmentedButton.Border</c>.
/// </summary>
[ContentProperty(nameof(Segments))]
[Category("Modern")]
[ToolboxItem(true)]
public partial class SegmentedButton : ModernView
{
	public static readonly BindableProperty SelectedIndexProperty = Prop<SegmentedButton, int>(nameof(SelectedIndex), 0, mode: BindingMode.TwoWay, changed: (b, _, _) => b.OnSelectedIndexChanged());
	public static readonly BindableProperty AppearanceProperty = Prop<SegmentedButton, SegmentAppearance>(nameof(Appearance), SegmentAppearance.Default, measure: true);
	public static readonly BindableProperty StretchProperty = Prop<SegmentedButton, bool>(nameof(Stretch), false, measure: true);
	public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(SegmentedButton));

	public SegmentedButton()
	{
		Segments.CollectionChanged += (_, _) => Refresh();
	}

	/// <summary>Gets the options.</summary>
	public ObservableCollection<Segment> Segments { get; } = new();

	/// <summary>Sets the options from texts (for code and bindings: <c>Items="Day,Week,Month"</c>).</summary>
	public string Items
	{
		get => string.Join(",", Segments.Select(s => s.Text));
		set
		{
			Segments.Clear();
			foreach (var text in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
				Segments.Add(new Segment(text));
		}
	}

	/// <summary>Gets or sets the selected option's index (-1 for none).</summary>
	public int SelectedIndex { get => (int)GetValue(SelectedIndexProperty); set => SetValue(SelectedIndexProperty, value); }

	/// <summary>Gets the selected option.</summary>
	public Segment? SelectedSegment => SelectedIndex >= 0 && SelectedIndex < Segments.Count ? Segments[SelectedIndex] : null;

	/// <summary>Gets or sets the look.</summary>
	public SegmentAppearance Appearance { get => (SegmentAppearance)GetValue(AppearanceProperty); set => SetValue(AppearanceProperty, value); }

	/// <summary>Gets or sets whether the options share the whole width.</summary>
	public bool Stretch { get => (bool)GetValue(StretchProperty); set => SetValue(StretchProperty, value); }

	/// <summary>Gets or sets a command run with the selected option when the selection changes.</summary>
	public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

	/// <summary>Raised when the selected option changes.</summary>
	public event EventHandler? SelectedIndexChanged;

	void OnSelectedIndexChanged()
	{
		SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
		if (Command?.CanExecute(SelectedSegment) == true)
			Command.Execute(SelectedSegment);
	}

	const float FontSizeValue = 13.5f;

	float Height0 => Appearance == SegmentAppearance.Pill ? 40 : 36;

	float[] Widths() => Segments.Select(s => MeasureText(s.Text, FontSizeValue, FontWeights.Medium).Width + 30).ToArray();

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var widths = Widths();
		var inset = Appearance == SegmentAppearance.Primary ? 0 : 8;
		var width = (Stretch ? widths.DefaultIfEmpty(0).Max() * widths.Length : widths.Sum()) + inset;
		return new Size(Stretch && !double.IsInfinity(widthConstraint) ? widthConstraint : width, Height0);
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var widths = Widths();
		if (widths.Length == 0)
			return;
		var height = Math.Min(Height0, bounds.Height);
		var box = new RectF(bounds.X + 0.5f, bounds.Y + (bounds.Height - height) / 2 + 0.5f, bounds.Width - 1, height - 1);
		var inset = Appearance == SegmentAppearance.Primary ? 0f : 4f;
		var inner = box.Inflate(-inset, -inset);
		var scale = Stretch || widths.Sum() > inner.Width ? inner.Width / widths.Sum() : 1;
		if (Stretch)
			widths = widths.Select(_ => inner.Width / widths.Length / scale).ToArray();
		var radius = Appearance == SegmentAppearance.Pill ? box.Height / 2 : 8f;
		var text = Palette("SegmentedButton.Text", "#13213B", "#E2E8F0", "ControlForeground");
		var muted = ModernTones.Muted(this, "SegmentedButton");
		var primary = Palette("SegmentedButton.Primary", "#4F46E5", "#7C75FF", "Accent");

		switch (Appearance)
		{
			case SegmentAppearance.Pill:
				canvas.FillColor = Palette("SegmentedButton.Pill", "#1C2030", "#0E1016");
				canvas.FillRoundedRectangle(box, radius);
				break;
			case SegmentAppearance.Primary:
				canvas.FillColor = Palette("SegmentedButton.Background", "#FFFFFF", "#1E222A", "ControlBackground");
				canvas.FillRoundedRectangle(box, radius);
				break;
			default:
				canvas.FillColor = ModernTheme.SoftTrack(this, "SegmentedButton.Track", "#E9ECF3", "#2A2F3A");
				canvas.FillRoundedRectangle(box, radius);
				break;
		}

		var x = inner.X;
		for (var i = 0; i < Segments.Count; i++)
		{
			var w = widths[i] * scale;
			var seg = new RectF(x, inner.Y, w, inner.Height);
			SetPart($"seg:{i}", seg);
			var selected = i == SelectedIndex;
			var hover = HoverPart == $"seg:{i}";
			var segment = Segments[i];
			Color fore;
			switch (Appearance)
			{
				case SegmentAppearance.Pill:
					if (selected)
					{
						canvas.FillColor = Palette("SegmentedButton.PillSelected", "#FFFFFF", "#E8ECF4");
						canvas.FillRoundedRectangle(seg, seg.Height / 2);
						fore = Palette("SegmentedButton.PillSelectedText", "#13213B", "#13213B");
					}
					else
					{
						fore = hover ? Colors.White : Palette("SegmentedButton.PillText", "#CCD3E5", "#AEB6C8");
					}
					break;
				case SegmentAppearance.Primary:
				{
					var r = i == 0 ? new CornerRadius(radius, 0, radius, 0) : i == Segments.Count - 1 ? new CornerRadius(0, radius, 0, radius) : new CornerRadius(0);
					if (selected || hover)
					{
						canvas.FillColor = selected ? primary : ModernTheme.WithOpacity(primary, 0.08);
						canvas.FillRoundedRectangle(seg, (float)r.TopLeft, (float)r.TopRight, (float)r.BottomLeft, (float)r.BottomRight);
					}
					fore = selected ? Palette("SegmentedButton.PrimaryText", "#FFFFFF", "#FFFFFF", "OnAccent") : text;
					if (i > 0)
					{
						canvas.StrokeColor = Palette("SegmentedButton.Border", "#C7CFDF", "#4A5263", "ControlBorder");
						canvas.StrokeSize = 1;
						canvas.DrawLine(seg.X, seg.Y, seg.X, seg.Bottom);
					}
					break;
				}
				default:
					if (selected)
					{
						canvas.SetShadow(new SizeF(0, 1), 3, Palette("SegmentedButton.Shadow", "#33A3ABC2", "#66000000"));
						canvas.FillColor = Palette("SegmentedButton.Selected", "#FFFFFF", "#454C5C", "ViewBackground");
						canvas.FillRoundedRectangle(seg, radius - 2);
						canvas.SetShadow(SizeF.Zero, 0, null);
					}
					else if (hover)
					{
						canvas.FillColor = ModernTheme.WithOpacity(text, 0.05);
						canvas.FillRoundedRectangle(seg, radius - 2);
					}
					fore = selected || hover ? text : muted;
					break;
			}
			if (!segment.IsEnabled)
				fore = ModernTheme.WithOpacity(fore, 0.45);
			DrawText(canvas, segment.Text, seg.X, seg.Y, FontSizeValue, fore, FontWeights.Medium, HorizontalAlignment.Center, seg.Width, seg.Height);
			x += w;
		}
		if (Appearance == SegmentAppearance.Primary)
		{
			canvas.StrokeColor = Palette("SegmentedButton.Border", "#C7CFDF", "#4A5263", "ControlBorder");
			canvas.StrokeSize = 1;
			canvas.DrawRoundedRectangle(box, radius);
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part is not null && int.TryParse(part.AsSpan(4), out var index) && index < Segments.Count && Segments[index].IsEnabled)
			SelectedIndex = index;
	}
}
