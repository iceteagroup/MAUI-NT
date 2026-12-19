// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Globalization;
using MauiNt.Automation;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>
/// A star rating (as WinUI's <c>RatingControl</c>): <see cref="MaxRating"/> stars, the value filled (halves
/// with <see cref="AllowHalf"/>), a hover preview, a click sets the value (a click on the current value clears it when
/// <see cref="IsClearEnabled"/>), an optional caption after the stars. Read-only shows the value only. Palette names
/// <c>Rating.Filled</c>, <c>Rating.Empty</c>, <c>Rating.Text</c>.
/// </summary>
[Category("Modern")]
[ToolboxItem(true)]
public partial class RatingControl : ModernView
{
	public static readonly BindableProperty ValueProperty = Prop<RatingControl, double>(nameof(Value), 0.0, mode: BindingMode.TwoWay,
		changed: (r, o, n) => r.ValueChanged?.Invoke(r, new ValueChangedEventArgs(o, n)));
	public static readonly BindableProperty MaxRatingProperty = Prop<RatingControl, int>(nameof(MaxRating), 5, measure: true);
	public static readonly BindableProperty AllowHalfProperty = Prop<RatingControl, bool>(nameof(AllowHalf), false);
	public static readonly BindableProperty IsReadOnlyProperty = Prop<RatingControl, bool>(nameof(IsReadOnly), false);
	public static readonly BindableProperty IsClearEnabledProperty = Prop<RatingControl, bool>(nameof(IsClearEnabled), true);
	public static readonly BindableProperty StarSizeProperty = Prop<RatingControl, double>(nameof(StarSize), 22.0, measure: true);
	public static readonly BindableProperty CaptionProperty = Prop<RatingControl, string?>(nameof(Caption), null, measure: true);

	/// <summary>Gets or sets the rating, 0 to <see cref="MaxRating"/>.</summary>
	public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, Math.Clamp(value, 0, MaxRating)); }

	/// <summary>Gets or sets the number of stars.</summary>
	public int MaxRating { get => (int)GetValue(MaxRatingProperty); set => SetValue(MaxRatingProperty, value); }

	/// <summary>Gets or sets whether half stars can be set.</summary>
	public bool AllowHalf { get => (bool)GetValue(AllowHalfProperty); set => SetValue(AllowHalfProperty, value); }

	/// <summary>Gets or sets whether the value only shows.</summary>
	public bool IsReadOnly { get => (bool)GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }

	/// <summary>Gets or sets whether a click on the current value clears it.</summary>
	public bool IsClearEnabled { get => (bool)GetValue(IsClearEnabledProperty); set => SetValue(IsClearEnabledProperty, value); }

	/// <summary>Gets or sets the size of a star.</summary>
	public double StarSize { get => (double)GetValue(StarSizeProperty); set => SetValue(StarSizeProperty, value); }

	/// <summary>Gets or sets the text after the stars ("4.6 · 128 reviews").</summary>
	public string? Caption { get => (string?)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }

	/// <summary>Raised when the value changed.</summary>
	public event EventHandler<ValueChangedEventArgs>? ValueChanged;

	const float Gap = 4;

	protected override bool TracksPointer => !IsReadOnly;

	protected override Size MeasureContent(double widthConstraint, double heightConstraint)
	{
		var size = (float)StarSize;
		var width = MaxRating * size + (MaxRating - 1) * Gap;
		if (!string.IsNullOrEmpty(Caption))
			width += 10 + MeasureText(Caption, 13).Width;
		return new Size(width + 2, size + 4);
	}

	double ValueAt(PointF point)
	{
		var size = (float)StarSize;
		var x = point.X;
		for (var i = 0; i < MaxRating; i++)
		{
			var left = i * (size + Gap);
			if (x < left + size + Gap / 2)
				return AllowHalf && x < left + size / 2 ? i + 0.5 : i + 1;
		}
		return MaxRating;
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		var size = (float)StarSize;
		var filled = Palette("Rating.Filled", "#F5A524", "#F5B13F");
		var empty = Palette("Rating.Empty", "#D5DAE4", "#3D4452", "Border");
		var shown = !IsReadOnly && PointerPosition is { } p && p.X <= MaxRating * (size + Gap) ? ValueAt(p) : Value;
		var y = bounds.Y + (bounds.Height - size) / 2;
		for (var i = 0; i < MaxRating; i++)
		{
			var star = new RectF(bounds.X + i * (size + Gap), y, size, size);
			SetPart($"star:{i + 1}", star);
			var path = StarPath(star);
			canvas.FillColor = empty;
			canvas.FillPath(path);
			var fraction = Math.Clamp(shown - i, 0, 1);
			if (fraction > 0)
			{
				canvas.SaveState();
				canvas.ClipRectangle(star.X, star.Y, (float)(star.Width * fraction), star.Height);
				canvas.FillColor = IsReadOnly || PointerPosition is null ? filled : ModernTheme.WithOpacity(filled, 0.85);
				canvas.FillPath(path);
				canvas.RestoreState();
			}
		}
		if (!string.IsNullOrEmpty(Caption))
			DrawText(canvas, Caption, bounds.X + MaxRating * (size + Gap) + 6, bounds.Y, 13, ModernTones.Muted(this, "Rating"), height: bounds.Height);
	}

	static PathF StarPath(RectF r)
	{
		var path = new PathF();
		var cx = r.Center.X;
		var cy = r.Center.Y + r.Height * 0.04f;
		var outer = r.Width / 2;
		var inner = outer * 0.45f;
		for (var i = 0; i < 10; i++)
		{
			var radius = i % 2 == 0 ? outer : inner;
			var angle = Math.PI / 5 * i - Math.PI / 2;
			var point = new PointF(cx + (float)(radius * Math.Cos(angle)), cy + (float)(radius * Math.Sin(angle)));
			if (i == 0)
				path.MoveTo(point);
			else
				path.LineTo(point);
		}
		path.Close();
		return path;
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (IsReadOnly || part is null)
			return;
		var value = ValueAt(point);
		Value = IsClearEnabled && Math.Abs(value - Value) < 0.01 ? 0 : value;
	}

	protected override IEnumerable<AutomationActionInfo> GetAutomationActions()
	{
		if (!IsReadOnly)
		{
			yield return Action("set_value", $"Sets the rating (0 to {MaxRating}{(AllowHalf ? ", halves" : "")}).", Param("value", typeof(double), "The rating."));
			yield return Action("clear", "Clears the rating.");
		}
	}

	protected override object? InvokeAutomation(string action, IReadOnlyDictionary<string, object?> arguments)
	{
		switch (action)
		{
			case "set_value" when !IsReadOnly:
				var value = Convert.ToDouble(arguments.GetValueOrDefault("value") ?? 0, CultureInfo.InvariantCulture);
				Value = AllowHalf ? Math.Round(value * 2) / 2 : Math.Round(value);
				return Report(("value", Value));
			case "clear" when !IsReadOnly:
				Value = 0;
				return Report(("value", Value));
			default:
				return base.InvokeAutomation(action, arguments);
		}
	}
}
