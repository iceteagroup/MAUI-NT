// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.

using System.ComponentModel;
using System.Collections.ObjectModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace MauiNt.Modern;

/// <summary>The state of a <see cref="Step"/>.</summary>
public enum StepStatus
{
	/// <summary>From <see cref="ProgressStepper.CurrentIndex"/>: done before it, current at it, pending after it.</summary>
	Auto,
	Pending,
	Current,
	Completed,
	Error,
	Skipped,
}

/// <summary>How a <see cref="ProgressStepper"/> lays out its steps.</summary>
public enum StepperLayout
{
	/// <summary>Numbered circles joined by lines, in a row.</summary>
	Horizontal,
	/// <summary>A bar per step with the title below.</summary>
	Bars,
	/// <summary>Circles in a column.</summary>
	Vertical,
}

/// <summary>A step of a <see cref="ProgressStepper"/>.</summary>
public class Step
{
	public Step()
	{
	}

	public Step(string title, string? description = null)
	{
		Title = title;
		Description = description;
	}

	/// <summary>Gets or sets the title.</summary>
	public string Title { get; set; } = "";

	/// <summary>Gets or sets the line under the title.</summary>
	public string? Description { get; set; }

	/// <summary>Gets or sets the state (Auto follows the stepper's current index).</summary>
	public StepStatus Status { get; set; }

	/// <summary>Gets or sets whether a click can jump to it.</summary>
	public bool IsEnabled { get; set; } = true;

	public override string ToString() => Title;
}

/// <summary>
/// Progress through the steps of a process (account, billing, delivery, review). Wisej calls it
/// <c>Stepper</c>; MAUI has a <c>Stepper</c> (a numeric up/down), hence the name. Palette names
/// <c>Stepper.Primary</c>, <c>Stepper.Success</c>, <c>Stepper.Danger</c>, <c>Stepper.Track</c>, <c>Stepper.Text</c>,
/// <c>Stepper.Muted</c>.
/// </summary>
[ContentProperty(nameof(Steps))]
[Category("Modern")]
[ToolboxItem(true)]
public partial class ProgressStepper : ModernView
{
	public static readonly BindableProperty CurrentIndexProperty = Prop<ProgressStepper, int>(nameof(CurrentIndex), 0, mode: BindingMode.TwoWay, changed: (s, _, _) => s.CurrentIndexChanged?.Invoke(s, EventArgs.Empty));
	public static readonly BindableProperty ArrangementProperty = Prop<ProgressStepper, StepperLayout>(nameof(Arrangement), StepperLayout.Horizontal, measure: true);
	public static readonly BindableProperty AllowJumpProperty = Prop<ProgressStepper, bool>(nameof(AllowJump), true);

	public ProgressStepper()
	{
		Steps.CollectionChanged += (_, _) => Refresh();
	}

	/// <summary>Gets the steps.</summary>
	public ObservableCollection<Step> Steps { get; } = new();

	/// <summary>Gets or sets the current step.</summary>
	public int CurrentIndex { get => (int)GetValue(CurrentIndexProperty); set => SetValue(CurrentIndexProperty, value); }

	/// <summary>Gets or sets the layout.</summary>
	public StepperLayout Arrangement { get => (StepperLayout)GetValue(ArrangementProperty); set => SetValue(ArrangementProperty, value); }

	/// <summary>Gets or sets whether a click on a step makes it current.</summary>
	public bool AllowJump { get => (bool)GetValue(AllowJumpProperty); set => SetValue(AllowJumpProperty, value); }

	/// <summary>Raised when the current step changes.</summary>
	public event EventHandler? CurrentIndexChanged;

	/// <summary>Raised on a click on a step.</summary>
	public event EventHandler<StepClickedEventArgs>? StepClicked;

	/// <summary>Moves to the next step.</summary>
	public void Next() => CurrentIndex = Math.Min(Steps.Count, CurrentIndex + 1);

	/// <summary>Moves to the previous step.</summary>
	public void Previous() => CurrentIndex = Math.Max(0, CurrentIndex - 1);

	/// <summary>The effective state of step <paramref name="index"/>.</summary>
	public StepStatus StatusOf(int index)
	{
		var s = Steps[index].Status;
		return s != StepStatus.Auto ? s : index < CurrentIndex ? StepStatus.Completed : index == CurrentIndex ? StepStatus.Current : StepStatus.Pending;
	}

	protected override Size MeasureContent(double widthConstraint, double heightConstraint) => Arrangement switch
	{
		StepperLayout.Vertical => new Size(260, Math.Max(1, Steps.Count) * 64),
		StepperLayout.Bars => new Size(480, 56),
		_ => new Size(480, 48),
	};

	Color StatusColor(StepStatus status) => status switch
	{
		StepStatus.Completed => ModernTones.Strong(this, "Stepper", ModernTone.Success),
		StepStatus.Error => ModernTones.Strong(this, "Stepper", ModernTone.Danger),
		StepStatus.Current => ModernTones.Strong(this, "Stepper", ModernTone.Primary),
		_ => ModernTones.Track(this, "Stepper"),
	};

	void DrawMarker(ICanvas canvas, PointF c, float r, int index, StepStatus status)
	{
		var color = StatusColor(status);
		var onColor = Palette("Stepper.OnColor", "#FFFFFF", "#FFFFFF", "OnAccent");
		canvas.StrokeLineCap = LineCap.Round;
		canvas.StrokeLineJoin = LineJoin.Round;
		switch (status)
		{
			case StepStatus.Completed:
				canvas.FillColor = color;
				canvas.FillCircle(c, r);
				canvas.StrokeColor = onColor;
				canvas.StrokeSize = 2;
				var check = new PathF();
				check.MoveTo(c.X - r * 0.4f, c.Y);
				check.LineTo(c.X - r * 0.1f, c.Y + r * 0.32f);
				check.LineTo(c.X + r * 0.42f, c.Y - r * 0.3f);
				canvas.DrawPath(check);
				break;
			case StepStatus.Error:
				canvas.FillColor = color;
				canvas.FillCircle(c, r);
				DrawText(canvas, "!", c.X - r, c.Y - r, r * 1.1f, onColor, FontWeights.Bold, HorizontalAlignment.Center, r * 2, r * 2);
				break;
			case StepStatus.Current:
				canvas.FillColor = color;
				canvas.FillCircle(c, r);
				DrawText(canvas, (index + 1).ToString(System.Globalization.CultureInfo.CurrentCulture), c.X - r, c.Y - r, r * 0.95f, onColor, FontWeights.SemiBold, HorizontalAlignment.Center, r * 2, r * 2);
				break;
			default:
				canvas.FillColor = ModernTones.Background(this, "Stepper");
				canvas.FillCircle(c, r);
				canvas.StrokeColor = ModernTones.Border(this, "Stepper");
				canvas.StrokeSize = 1.5f;
				canvas.DrawCircle(c, r - 0.75f);
				DrawText(canvas, (index + 1).ToString(System.Globalization.CultureInfo.CurrentCulture), c.X - r, c.Y - r, r * 0.95f, ModernTones.Muted(this, "Stepper"), FontWeights.Medium, HorizontalAlignment.Center, r * 2, r * 2);
				break;
		}
	}

	protected override void Draw(ICanvas canvas, RectF bounds)
	{
		ClearParts();
		if (Steps.Count == 0)
			return;
		var text = ModernTones.Text(this, "Stepper");
		var muted = ModernTones.Muted(this, "Stepper");
		var n = Steps.Count;
		switch (Arrangement)
		{
			case StepperLayout.Vertical:
			{
				var row = Math.Min(64f, bounds.Height / n);
				for (var i = 0; i < n; i++)
				{
					var status = StatusOf(i);
					var c = new PointF(bounds.X + 14, bounds.Y + i * row + 14);
					if (i < n - 1)
					{
						canvas.StrokeColor = status == StepStatus.Completed ? StatusColor(status) : ModernTones.Track(this, "Stepper");
						canvas.StrokeSize = 2;
						canvas.DrawLine(c.X, c.Y + 18, c.X, c.Y + row - 18);
					}
					DrawMarker(canvas, c, 12, i, status);
					var fore = status == StepStatus.Pending ? muted : text;
					DrawText(canvas, Steps[i].Title, c.X + 24, c.Y - 10, 13.5f, fore, status == StepStatus.Current ? FontWeights.SemiBold : FontWeights.Medium, width: bounds.Width - 40, height: 20);
					DrawText(canvas, Steps[i].Description, c.X + 24, c.Y + 9, 12, muted, width: bounds.Width - 40, height: 18);
					SetPart($"step:{i}", new RectF(bounds.X, bounds.Y + i * row, bounds.Width, row));
				}
				break;
			}
			case StepperLayout.Bars:
			{
				var w = (bounds.Width - (n - 1) * 8) / n;
				for (var i = 0; i < n; i++)
				{
					var status = StatusOf(i);
					var x = bounds.X + i * (w + 8);
					canvas.FillColor = StatusColor(status);
					canvas.FillRoundedRectangle(x, bounds.Y, w, 4, 2);
					var fore = status == StepStatus.Pending ? muted : text;
					DrawText(canvas, Steps[i].Title, x, bounds.Y + 12, 13, fore, status == StepStatus.Current ? FontWeights.SemiBold : FontWeights.Medium, width: w, height: 18);
					DrawText(canvas, Steps[i].Description, x, bounds.Y + 31, 12, muted, width: w, height: 17);
					SetPart($"step:{i}", new RectF(x, bounds.Y, w, bounds.Height));
				}
				break;
			}
			default:
			{
				var w = bounds.Width / n;
				for (var i = 0; i < n; i++)
				{
					var status = StatusOf(i);
					var x = bounds.X + i * w;
					var c = new PointF(x + 12, bounds.Y + 13);
					DrawMarker(canvas, c, 11, i, status);
					var titleWidth = MeasureText(Steps[i].Title, 13, FontWeights.Medium).Width;
					var fore = status == StepStatus.Pending ? muted : text;
					DrawText(canvas, Steps[i].Title, c.X + 18, c.Y - 9, 13, fore, status == StepStatus.Current ? FontWeights.SemiBold : FontWeights.Medium, width: w - 36, height: 18);
					DrawText(canvas, Steps[i].Description, c.X + 18, c.Y + 10, 12, muted, width: w - 30, height: 17);
					if (i < n - 1)
					{
						var lx = c.X + 18 + Math.Min(titleWidth, w - 36) + 10;
						canvas.StrokeColor = status == StepStatus.Completed ? StatusColor(status) : status == StepStatus.Current ? StatusColor(status) : ModernTones.Track(this, "Stepper");
						canvas.StrokeSize = 2;
						if (x + w - 6 > lx)
							canvas.DrawLine(lx, c.Y, x + w - 6, c.Y);
					}
					SetPart($"step:{i}", new RectF(x, bounds.Y, w, bounds.Height));
				}
				break;
			}
		}
		if (HoverPart is { } part && AllowJump)
		{
			var index = int.Parse(part[5..]);
			ToolTipProperties.SetText(this, Steps[index].Title);
		}
	}

	protected override void OnClicked(PointF point, string? part)
	{
		if (part is null || !int.TryParse(part.AsSpan(5), out var index) || index >= Steps.Count)
			return;
		StepClicked?.Invoke(this, new StepClickedEventArgs(index, Steps[index]));
		if (AllowJump && Steps[index].IsEnabled)
			CurrentIndex = index;
	}
}

/// <summary>A click on a step.</summary>
public sealed class StepClickedEventArgs(int index, Step step) : EventArgs
{
	public int Index { get; } = index;

	public Step Step { get; } = step;
}
