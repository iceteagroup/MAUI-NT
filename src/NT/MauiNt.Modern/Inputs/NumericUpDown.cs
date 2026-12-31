// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.MauiGraphics;

namespace MauiNt.Modern;

/// <summary>
/// A number box (WinUI's <c>NumberBox</c>): an entry with the numeric keyboard and
/// minus and plus buttons. The value is clamped to <see cref="Minimum"/> and <see cref="Maximum"/> and rounded to
/// <see cref="DecimalPlaces"/>; typed text is committed when the entry completes or loses focus (text that is not a
/// number puts the value back). Palette names <c>NumericUpDown.Button</c>, <c>NumericUpDown.Glyph</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public class NumericUpDown : ContentView, IAutomationActions
{
	public static readonly BindableProperty ValueProperty = BindableProperty.Create(nameof(Value), typeof(double), typeof(NumericUpDown), 0.0, BindingMode.TwoWay,
		coerceValue: (b, v) => ((NumericUpDown)b).Coerce((double)v), propertyChanged: (b, o, n) => ((NumericUpDown)b).OnValueChanged((double)o, (double)n));
	public static readonly BindableProperty MinimumProperty = BindableProperty.Create(nameof(Minimum), typeof(double), typeof(NumericUpDown), 0.0, propertyChanged: Recoerce);
	public static readonly BindableProperty MaximumProperty = BindableProperty.Create(nameof(Maximum), typeof(double), typeof(NumericUpDown), 100.0, propertyChanged: Recoerce);
	public static readonly BindableProperty IncrementProperty = BindableProperty.Create(nameof(Increment), typeof(double), typeof(NumericUpDown), 1.0);
	public static readonly BindableProperty DecimalPlacesProperty = BindableProperty.Create(nameof(DecimalPlaces), typeof(int), typeof(NumericUpDown), 0, propertyChanged: Recoerce);
	public static readonly BindableProperty FormatProperty = BindableProperty.Create(nameof(Format), typeof(string), typeof(NumericUpDown), null, propertyChanged: (b, o, n) => ((NumericUpDown)b).ShowValue());

	readonly Entry _entry;
	readonly StepButtons _buttons;

	public NumericUpDown()
	{
		_entry = new Entry { Keyboard = Keyboard.Numeric, HorizontalTextAlignment = TextAlignment.End, VerticalOptions = LayoutOptions.Center };
		_entry.Completed += (s, e) => Commit();
		_entry.Unfocused += (s, e) => Commit();
		_buttons = new StepButtons(this) { WidthRequest = 72, VerticalOptions = LayoutOptions.Fill };
		var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 4 };
		grid.Add(_entry, 0);
		grid.Add(_buttons, 1);
		Content = grid;
		// The field is what a screen reader reads: it takes the control's name, the frame around it has none.
		MgSemanticProperties.SetRole(this, MgSemanticRole.None);
		ShowValue();
	}

	protected override void OnPropertyChanged(string? propertyName = null)
	{
		base.OnPropertyChanged(propertyName);
		if (propertyName == SemanticProperties.DescriptionProperty.PropertyName && _entry is not null)
			SemanticProperties.SetDescription(_entry, SemanticProperties.GetDescription(this));
	}

	/// <summary>Gets or sets the value.</summary>
	public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }

	/// <summary>Gets or sets the smallest value.</summary>
	public double Minimum { get => (double)GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }

	/// <summary>Gets or sets the largest value.</summary>
	public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }

	/// <summary>Gets or sets the step of the buttons.</summary>
	public double Increment { get => (double)GetValue(IncrementProperty); set => SetValue(IncrementProperty, value); }

	/// <summary>Gets or sets the decimals kept.</summary>
	public int DecimalPlaces { get => (int)GetValue(DecimalPlacesProperty); set => SetValue(DecimalPlacesProperty, value); }

	/// <summary>Gets or sets the .NET format of the value shown ("C2", "0.0 kg"); null: the decimals.</summary>
	public string? Format { get => (string?)GetValue(FormatProperty); set => SetValue(FormatProperty, value); }

	/// <summary>The entry the value is typed in.</summary>
	public Entry Entry => _entry;

	/// <summary>Raised when the value changed.</summary>
	public event EventHandler<ValueChangedEventArgs>? ValueChanged;

	static void Recoerce(BindableObject b, object o, object n) => b.CoerceValue(ValueProperty);

	double Coerce(double value)
	{
		if (double.IsNaN(value))
			value = Minimum;
		return Math.Round(Math.Clamp(value, Minimum, Math.Max(Minimum, Maximum)), Math.Clamp(DecimalPlaces, 0, 15));
	}

	void OnValueChanged(double old, double value)
	{
		ShowValue();
		_buttons?.Refresh();
		ValueChanged?.Invoke(this, new ValueChangedEventArgs(old, value));
	}

	string Shown => Format is { } format
		? (format.Contains('0', StringComparison.Ordinal) || format.Contains('#', StringComparison.Ordinal) || format.Length <= 3 ? Value.ToString(format, CultureInfo.CurrentCulture) : string.Format(CultureInfo.CurrentCulture, format, Value))
		: Value.ToString("F" + Math.Clamp(DecimalPlaces, 0, 15), CultureInfo.CurrentCulture);

	void ShowValue()
	{
		if (_entry is not null)
			_entry.Text = Shown;
	}

	void Commit()
	{
		var text = new string((_entry.Text ?? "").Where(c => char.IsDigit(c) || c is '-' or '+' || CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator.Contains(c, StringComparison.Ordinal)).ToArray());
		if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value))
			Value = value;
		ShowValue();
	}

	/// <summary>Adds <paramref name="steps"/> increments (negative to step down).</summary>
	public void Step(int steps) => Value += steps * Increment;

	IEnumerable<AutomationActionInfo> IAutomationActions.GetActions() =>
	[
		new("set_value", $"Sets the value ({Minimum} to {Maximum}).", [new("value", typeof(double), "The value.")]),
		new("step_up", "Clicks the plus button."),
		new("step_down", "Clicks the minus button."),
	];

	object? IAutomationActions.Invoke(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		if (!IsEnabled)
			throw new AutomationException("the NumericUpDown is disabled");
		switch (action)
		{
			case "set_value":
				Value = Convert.ToDouble(arguments.GetValueOrDefault("value") ?? 0, CultureInfo.InvariantCulture);
				break;
			case "step_up":
				Step(1);
				break;
			case "step_down":
				Step(-1);
				break;
			default:
				throw new AutomationException($"unknown action '{action}'");
		}
		return new Dictionary<string, object?> { ["value"] = Value, ["text"] = Shown };
	}

	/// <summary>The minus and plus buttons.</summary>
	sealed class StepButtons(NumericUpDown owner) : ModernView
	{
		protected override Size MeasureContent(double widthConstraint, double heightConstraint) => new(72, 36);

		private protected override ModernNodeInfo? Describe() => new(MgSemanticRole.Group);

		private protected override bool HasStops => true;

		private protected override void DescribeParts(ModernParts parts)
		{
			parts.Add(MgSemanticRole.Button, ModernText.Decrease, "down", enabled: owner.Value > owner.Minimum);
			parts.Add(MgSemanticRole.Button, ModernText.Increase, "up", enabled: owner.Value < owner.Maximum);
		}

		protected override void Draw(ICanvas canvas, RectF bounds)
		{
			ClearParts();
			var size = Math.Min(bounds.Height, 36);
			var y = bounds.Y + (bounds.Height - size) / 2;
			DrawButton(canvas, "down", new RectF(bounds.X, y, size, size), owner.Value > owner.Minimum);
			DrawButton(canvas, "up", new RectF(bounds.Right - size, y, size, size), owner.Value < owner.Maximum);
		}

		void DrawButton(ICanvas canvas, string part, RectF r, bool enabled)
		{
			SetPart(part, r);
			var fill = Palette("NumericUpDown.Button", "#EEF1F7", "#2B313C", "ButtonBackground");
			canvas.FillColor = HoverPart == part && enabled ? ModernTheme.Mix(fill, ModernTones.Text(this, "NumericUpDown"), 0.08) : fill;
			canvas.FillRoundedRectangle(r, 6);
			canvas.StrokeColor = ModernTheme.WithOpacity(Palette("NumericUpDown.Glyph", "#14213A", "#E6EAF2", "WindowForeground"), enabled ? 1 : 0.35);
			canvas.StrokeSize = 2;
			canvas.StrokeLineCap = LineCap.Round;
			var c = r.Center;
			canvas.DrawLine(c.X - 6, c.Y, c.X + 6, c.Y);
			if (part == "up")
				canvas.DrawLine(c.X, c.Y - 6, c.X, c.Y + 6);
		}

		protected override void OnClicked(PointF point, string? part)
		{
			if (part == "up")
				owner.Step(1);
			else if (part == "down")
				owner.Step(-1);
		}
	}
}
