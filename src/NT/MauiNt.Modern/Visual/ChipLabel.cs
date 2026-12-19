// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Windows.Input;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>How a chip is filled.</summary>
public enum ChipVariant
{
	/// <summary>A tinted background with the tone's text.</summary>
	Soft,
	/// <summary>The tone's color with white text.</summary>
	Filled,
	/// <summary>A border in the tone's color.</summary>
	Outline,
}

/// <summary>Chip sizes.</summary>
public enum ChipSize
{
	Small,
	Medium,
	Large,
}

/// <summary>
/// A status or tag label: a rounded chip with a tone, an optional status dot and an optional close button
/// (<see cref="Closed"/>). Palette names <c>ChipLabel.&lt;Tone&gt;</c>, <c>ChipLabel.&lt;Tone&gt;Soft</c>,
/// <c>ChipLabel.FilledText</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class ChipLabel : ModernView
{
	public static readonly BindableProperty TextProperty = Prop<ChipLabel, string>(nameof(Text), "", measure: true);
	public static readonly BindableProperty ToneProperty = Prop<ChipLabel, ModernTone>(nameof(Tone), ModernTone.Neutral);
	public static readonly BindableProperty VariantProperty = Prop<ChipLabel, ChipVariant>(nameof(Variant), ChipVariant.Soft);
	public static readonly BindableProperty SizeProperty = Prop<ChipLabel, ChipSize>(nameof(Size), ChipSize.Medium, measure: true);
	public static readonly BindableProperty ShowDotProperty = Prop<ChipLabel, bool>(nameof(ShowDot), false, measure: true);
	public static readonly BindableProperty ClosableProperty = Prop<ChipLabel, bool>(nameof(Closable), false, measure: true);
	public static readonly BindableProperty IsSelectedProperty = Prop<ChipLabel, bool>(nameof(IsSelected), false, mode: BindingMode.TwoWay);
	public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(ChipLabel));
	public static readonly BindableProperty CommandParameterProperty = BindableProperty.Create(nameof(CommandParameter), typeof(object), typeof(ChipLabel));

	/// <summary>Gets or sets the text.</summary>
	public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

	/// <summary>Gets or sets the tone.</summary>
	public ModernTone Tone { get => (ModernTone)GetValue(ToneProperty); set => SetValue(ToneProperty, value); }

	/// <summary>Gets or sets the fill.</summary>
	public ChipVariant Variant { get => (ChipVariant)GetValue(VariantProperty); set => SetValue(VariantProperty, value); }

	/// <summary>Gets or sets the size.</summary>
	public ChipSize Size { get => (ChipSize)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }

	/// <summary>Gets or sets whether a status dot shows before the text.</summary>
	public bool ShowDot { get => (bool)GetValue(ShowDotProperty); set => SetValue(ShowDotProperty, value); }

	/// <summary>Gets or sets whether a close button shows after the text.</summary>
	public bool Closable { get => (bool)GetValue(ClosableProperty); set => SetValue(ClosableProperty, value); }

	/// <summary>Gets or sets whether the chip is selected (a ring in the tone's color).</summary>
	public bool IsSelected { get => (bool)GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }

	/// <summary>Gets or sets the command run on a click.</summary>
	public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

	/// <summary>Gets or sets the command's parameter.</summary>
	public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }

	/// <summary>Raised on a click on the chip (not its close button).</summary>
	public event EventHandler? Clicked;

	/// <summary>Raised on a click on the close button.</summary>
	public event EventHandler? Closed;

	float FontSizeValue => Size switch { ChipSize.Small => 11f, ChipSize.Large => 15f, _ => 12.5f };

	float ChipHeight => Size switch { ChipSize.Small => 20f, ChipSize.Large => 32f, _ => 24f };

	float PaddingX => Size switch { ChipSize.Small => 7f, ChipSize.Large => 13f, _ => 10f };

	internal float DesiredWidth
	{
		get
		{
			var width = MeasureText(Text, FontSizeValue, FontWeights.Medium).Width + PaddingX * 2;
			if (ShowDot)
				width += 12;
			if (Closable)
				width += FontSizeValue + 6;
			return width;
		}
	}

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) => new(DesiredWidth, ChipHeight);

	public override string ToString() => Text;

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		var strong = ModernTones.Strong(this, "ChipLabel", Tone);
		var soft = ModernTones.Soft(this, "ChipLabel", Tone);
		var height = Math.Min(ChipHeight, bounds.Height);
		var chip = new RectF(bounds.X + 0.5f, bounds.Y + (bounds.Height - height) / 2 + 0.5f, bounds.Width - 1, height - 1);
		var radius = chip.Height / 2;
		var hover = HoverPart is not null;

		var fore = strong;
		switch (Variant)
		{
			case ChipVariant.Filled:
				canvas.FillColor = hover ? ModernTheme.Mix(strong, Colors.Black, 0.1) : strong;
				canvas.FillRoundedRectangle(chip, radius);
				fore = Palette("ChipLabel.FilledText", "#FFFFFF", "#FFFFFF");
				break;
			case ChipVariant.Outline:
				if (hover)
				{
					canvas.FillColor = soft;
					canvas.FillRoundedRectangle(chip, radius);
				}
				canvas.StrokeColor = strong;
				canvas.StrokeSize = 1;
				canvas.DrawRoundedRectangle(chip, radius);
				break;
			default:
				canvas.FillColor = hover ? ModernTheme.Mix(soft, strong, 0.12) : soft;
				canvas.FillRoundedRectangle(chip, radius);
				break;
		}
		if (IsSelected)
		{
			canvas.StrokeColor = strong;
			canvas.StrokeSize = 2;
			canvas.DrawRoundedRectangle(chip.Inflate(-1, -1), radius - 1);
		}

		var x = chip.X + PaddingX;
		if (ShowDot)
		{
			canvas.FillColor = Variant == ChipVariant.Filled ? fore : strong;
			canvas.FillCircle(x + 3, chip.Center.Y, 3);
			x += 12;
		}
		var closeSize = Closable ? FontSizeValue + 6 : 0;
		DrawText(canvas, Text, x, chip.Y, FontSizeValue, fore, FontWeights.Medium, width: chip.Right - PaddingX - closeSize - x + 1, height: chip.Height);

		ClearParts();
		SetPart("chip", bounds);
		if (Closable)
		{
			var cx = chip.Right - PaddingX - FontSizeValue / 2 + 2;
			var cy = chip.Center.Y;
			var close = new RectF(cx - FontSizeValue / 2 - 2, cy - FontSizeValue / 2 - 2, FontSizeValue + 4, FontSizeValue + 4);
			SetPart("close", close);
			if (HoverPart == "close")
			{
				canvas.FillColor = Variant == ChipVariant.Filled ? Palette("ChipLabel.CloseHover", "#33FFFFFF", "#33FFFFFF") : ModernTheme.WithOpacity(strong, 0.18);
				canvas.FillEllipse(close);
			}
			var d = FontSizeValue * 0.26f;
			canvas.StrokeColor = fore;
			canvas.StrokeSize = 1.5f;
			canvas.StrokeLineCap = LineCap.Round;
			canvas.DrawLine(cx - d, cy - d, cx + d, cy + d);
			canvas.DrawLine(cx - d, cy + d, cx + d, cy - d);
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part == "close")
		{
			Closed?.Invoke(this, EventArgs.Empty);
			return;
		}
		Clicked?.Invoke(this, EventArgs.Empty);
		if (Command?.CanExecute(CommandParameter) == true)
			Command.Execute(CommandParameter);
	}
}
